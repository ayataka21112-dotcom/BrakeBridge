# BrakeBridge ビルド・発行スクリプト (Windows / PowerShell)
#
# 使い方:
#   1. Windows PC に .NET 8 SDK をインストールする
#      https://dotnet.microsoft.com/download/dotnet/8.0
#      （インストール後、一度エクスプローラーやPowerShellを開き直してから実行してください）
#   2. このスクリプトをダブルクリック、またはこのフォルダで PowerShell を開いて実行する
#        .\build_and_publish.ps1
#   3. BrakeBridge\publish フォルダに単一の実行ファイル (BrakeBridge.exe) が生成される
#
# ※ このスクリプトは scripts フォルダ内にありますが、
#    どこから実行してもプロジェクトルート (BrakeBridge フォルダ) を自動的に見つけて動作します。
# ※ 実行結果は必ずこのウィンドウに表示されたまま残ります（自動では閉じません）。
#    また同じ内容が BrakeBridge\build_log.txt にも保存されるので、
#    うまくいかない場合はそのログの内容を共有してください。

function Pause-Exit {
    param([int]$Code = 0)
    Write-Host ""
    Write-Host "----------------------------------------"
    if ($Code -eq 0) {
        Write-Host "処理が完了しました。" -ForegroundColor Green
    }
    else {
        Write-Host "エラーで終了しました（終了コード: $Code）。上の内容を確認してください。" -ForegroundColor Red
    }
    Write-Host "----------------------------------------"
    Read-Host "Enterキーを押すとこのウィンドウを閉じます"
    exit $Code
}

# このスクリプト自身の場所から見て一つ上 = プロジェクトルート (BrakeBridge.sln があるフォルダ)
$RepoRoot = Split-Path -Parent $PSScriptRoot
$ProjectPath = Join-Path $RepoRoot "BrakeBridge\BrakeBridge.csproj"
$PublishDir = Join-Path $RepoRoot "publish"
$LogPath = Join-Path $RepoRoot "build_log.txt"

Start-Transcript -Path $LogPath -Force | Out-Null

try {
    Write-Host "== .NET SDK の確認 ==" -ForegroundColor Cyan
    $dotnetCmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $dotnetCmd) {
        Write-Host ".NET SDK が見つかりませんでした。" -ForegroundColor Red
        Write-Host "https://dotnet.microsoft.com/download/dotnet/8.0 から「.NET 8 SDK」をインストールし、" -ForegroundColor Yellow
        Write-Host "インストール後に一度PCを再起動するか、新しくPowerShellを開き直してから再実行してください。" -ForegroundColor Yellow
        Pause-Exit 1
    }
    dotnet --version

    Write-Host ""
    Write-Host "== NuGet パッケージの復元 ==" -ForegroundColor Cyan
    dotnet restore $ProjectPath
    if ($LASTEXITCODE -ne 0) { throw "dotnet restore に失敗しました (終了コード $LASTEXITCODE)" }

    Write-Host ""
    Write-Host "== ビルド (Release) ==" -ForegroundColor Cyan
    dotnet build $ProjectPath -c Release
    if ($LASTEXITCODE -ne 0) { throw "dotnet build に失敗しました (終了コード $LASTEXITCODE)" }

    # 前回発行した publish フォルダが残っている場合、中の exe がまだ使用中(ロック)だと
    # dotnet publish がわかりにくいエラーで失敗するため、先にここで削除できるか確認しておく。
    # (ウイルス対策ソフトの一時的なスキャンでロックされていることもあるため、数回リトライする)
    if (Test-Path $PublishDir) {
        Write-Host ""
        Write-Host "== 前回の publish フォルダを削除 ==" -ForegroundColor Cyan

        $deleted = $false
        for ($i = 1; $i -le 5; $i++) {
            try {
                Remove-Item -Path $PublishDir -Recurse -Force -ErrorAction Stop
                $deleted = $true
                break
            }
            catch {
                Write-Host "  削除できませんでした（$i/5回目）。1秒待って再試行します..." -ForegroundColor Yellow
                Start-Sleep -Seconds 1
            }
        }

        if (-not $deleted) {
            throw @"
publish フォルダを削除できませんでした。中の BrakeBridge.exe が何かに使われたままの可能性があります。
考えられる原因と対処:
  1. BrakeBridge.exe がまだ起動している
     -> タスクトレイのアイコンを右クリックして「終了」を選ぶ、またはタスクマネージャーで
        「BrakeBridge」プロセスを終了してから、もう一度このスクリプトを実行してください。
  2. エクスプローラーで publish フォルダを開いたままになっている
     -> そのフォルダを表示しているエクスプローラーのウィンドウを一度すべて閉じてください。
  3. ウイルス対策ソフト(Windows Defender等)がビルド直後のexeをスキャン中
     -> 数十秒待ってから、もう一度このスクリプトを実行してみてください。
  4. 上記で解決しない場合は、一度PCを再起動してから再実行してください。
"@
        }
    }

    Write-Host ""
    Write-Host "== 発行 (自己完結型 / 単一exe) ==" -ForegroundColor Cyan
    dotnet publish $ProjectPath `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -o $PublishDir
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish に失敗しました (終了コード $LASTEXITCODE)" }

    Write-Host ""
    Write-Host "完了しました。次のファイルが生成されました:" -ForegroundColor Green
    Write-Host "$PublishDir\BrakeBridge.exe" -ForegroundColor Green

    Stop-Transcript | Out-Null
    Pause-Exit 0
}
catch {
    Write-Host ""
    Write-Host "エラーが発生しました:" -ForegroundColor Red
    Write-Host $_.Exception.Message -ForegroundColor Red
    Write-Host ""
    Write-Host ("ログファイル: " + $LogPath) -ForegroundColor Yellow

    try { Stop-Transcript | Out-Null } catch { }
    Pause-Exit 1
}
