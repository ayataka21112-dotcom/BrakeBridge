BrakeBridge
If this app helped you, ☕ support development on Ko-fi

Source code and the latest downloads: GitHub repository

A Windows tool that merges the signal from a USB side brake (handbrake) device into any button/trigger of a wireless Xbox controller, and exposes both as a single virtual Xbox 360 controller to the game.

For games like Assetto Corsa Rally that don't reliably recognize multiple input devices at once (or don't recognize a standalone handbrake device at all), BrakeBridge disguises "pulling the handbrake" as "pressing a specific button on the wireless controller," so the game only ever sees one connected controller.

How it works
[USB side brake] --(DirectInput)-->  ┐
                                      ├─> BrakeBridge ─(ViGEmBus)─> [Virtual Xbox 360 controller] --> Game
[Wireless Xbox controller] --(XInput)-->  ┘
All inputs from the real wireless controller (sticks, d-pad, every button, triggers) are copied straight through to the virtual controller.
In addition, the button (or left/right trigger) you choose is combined as "real controller button OR side brake signal." In other words, pulling the side brake and physically pressing that button are both treated as the same input.
The game only ever sees one virtual Xbox 360 controller, so it never runs into problems recognizing multiple simultaneous devices.
Requirements
Windows 10 / 11 (64-bit)
ViGEmBus driver The kernel driver used to create the virtual controller. Download and run the latest ViGEmBusSetup_x64.msi (requires administrator rights; a reboot afterward may be needed).
.NET 8 Desktop Runtime Not required if you publish a self-contained exe via build_and_publish.ps1.
A USB side brake / handbrake device (any device recognized by Windows as a DirectInput game controller should generally work).
A wireless Xbox controller (official Microsoft, or any XInput-compatible 2.4GHz/Bluetooth controller).
Installation
Option A: Download and run (recommended — most people should use this)
You don't need to build anything yourself. Grab a prebuilt zip from either:

GitHub Releases (a file like BrakeBridge-vX.X.X-win-x64.zip)
OverTake.gg listing
Steps:

To get it from GitHub, either:

Go directly to the Releases page (easiest), or
Open the repository homepage and click the latest version (e.g. "BrakeBridge v1.0.0") under the "Releases" box on the right side of the page.
On the release page, scroll down to the "Assets" section and click the file named something like BrakeBridge-vX.X.X-win-x64.zip to download it. (If using OverTake.gg instead, download the attached file from the listing page.)

Right-click the downloaded zip → "Extract All" and unzip it anywhere (e.g. your Desktop).

Install the ViGEmBus driver (first time only — download ViGEmBusSetup_x64.msi from here and run it; requires administrator rights; a reboot afterward may be needed).

Double-click BrakeBridge.exe inside the extracted folder to launch it.

Windows SmartScreen may show a warning like "Windows protected your PC" the first time. This is normal for small free/open-source tools without a paid code-signing certificate. Click "More info", then "Run anyway". If you'd like to verify the app first, the full source code is on GitHub.
That's it — installation is done. Continue to "Usage" below.

Option B: Build from source (developers / optional)
For anyone who wants to modify the app or compile it themselves instead of trusting a prebuilt binary. Most people don't need this — Option A above is enough.

This repository contains source code only (Windows-only).

B-1: PowerShell script (recommended)

Install the .NET 8 SDK on your Windows PC.

Right-click scripts\build_and_publish.ps1 → "Run with PowerShell", or run the following from a PowerShell prompt in the BrakeBridge folder:

.\scripts\build_and_publish.ps1
publish\BrakeBridge.exe will be produced (a standalone executable).

B-2: Visual Studio

Open BrakeBridge.sln in Visual Studio 2022 (17.8+).
Build with configuration Release / x64.
BrakeBridge\bin\Release\net8.0-windows\BrakeBridge.exe will be produced.
Usage
Using the BrakeBridge.exe you set up in "Installation" above:

Turn on your wireless Xbox controller and connect it to your PC.

Connect your side brake via USB.

Launch BrakeBridge.exe (if you haven't installed the ViGEmBus driver yet, do that first — see step 3 under "Installation").

Under "Handbrake Settings" (サイドブレーキ設定):

Device: select your side brake device (press "更新"/Refresh if it doesn't appear).
Axis/Button: choose [軸] (Axis) if the side brake is read as an analog pull amount, or [ボタン] (Button) if it's a simple on/off switch. If you're not sure, pull the brake and see which option makes the live "現在値" (current value) indicator move.
Threshold: for axis mode, the percentage of pull above which the button is considered "pressed" (default 50%).
Invert input: check this if the raw value decreases as you pull the brake.
Current value: shows a live bar and ON/OFF indicator so you can verify the device responds correctly while operating the brake.
Under "Controller Settings" (コントローラー設定):

Real wireless controller: usually "コントローラー1" (Controller 1).
Handbrake target: which button/axis on the virtual controller the side brake signal should be merged into (default: left stick click / LS). Pick a button the game isn't already using.
Click "ブリッジを開始" (Start Bridge).

If the ViGEmBus driver isn't found, an error message will appear — check the driver installation.
Optional behavior settings:

Run at Windows startup: automatically launches BrakeBridge on boot.
Start minimized to tray: starts minimized in the system tray.
Auto-start bridge on launch: starts the bridge automatically on launch.
Enabling all three lets BrakeBridge run continuously in the background whenever your PC is on.

Closing the window (×) does not exit the app — it minimizes to the tray. To fully quit, right-click the tray icon and choose "終了" (Exit), or use the "アプリを終了" (Exit App) button / Help menu.

Assetto Corsa Rally setup
While BrakeBridge is running, Windows sees two Xbox controllers at once: your real wireless controller, and the virtual Xbox 360 controller BrakeBridge creates.

In the game's control settings:

Open Assetto Corsa Rally's control settings screen.
Among the two "Xbox Controller" entries, select the one that reacts when you pull the side brake (i.e. BrakeBridge's virtual pad).
To tell them apart: operate the side brake while the game is in "waiting for input" mode for a binding — whichever device reacts is the virtual pad.
Bind the action you want (e.g. Handbrake) to the button you configured in BrakeBridge (e.g. Left Stick Click).
From then on, always use the same virtual pad for sticks and other buttons too (all real-controller input is also forwarded to the virtual pad, so normal play works fine using only the virtual pad).
Tip: the XInput slot number Windows assigns can depend on connection order. If detection isn't working, try: ① turn on and connect the wireless controller first, then ② launch BrakeBridge afterward.

Lessons learned from a real setup (worth reading if you have a generic/DIY brake)
This app exists because a generic (unbranded/DIY-style) USB side brake wasn't recognized correctly by Assetto Corsa Rally. If you're using a similar device, the notes below cover the exact snags encountered during real-world setup.

1. Prefer a stick direction over triggers (LT/RT) as the target
Some "generic" Xbox-compatible wireless controllers (non-first-party clones) have triggers (LT/RT) that don't actually support analog input. If that's the case, assigning the side brake to "LT (Analog)" won't respond gradually — it behaves as an on/off switch at best.

Assigning to a stick direction (e.g. "Left Stick Down (Analog)") is recommended, since sticks reliably support analog input even when the triggers on a given controller don't.

2. Find the correct axis/button for your side brake by testing, not by name
A generic/DIY side brake may list an entry that looks plausible by name (e.g. "[Axis] Rudder") while that axis actually stays at a fixed value and never changes — the real input is coming from a different axis. (In the case this app was built around, the correct axis turned out to be "[Axis] Y Rotation", not "[Axis] Rudder".)

Try each candidate axis one at a time while operating the side brake, and watch the "Current value" display — pick whichever axis actually moves. If the raw value never changes, that's not the right one.

3. In-game setup order: select & save the controller first, then click "Start Bridge"
Assetto Corsa Rally's "choose which controller to use" screen sometimes only reacts to a discrete button press, not to analog stick movement. If your side brake is already assigned to a stick direction at that point, the virtual controller may never get recognized/selected.

Recommended order:

Temporarily set BrakeBridge's "Handbrake target" to a plain button (e.g. "LB (Left Shoulder)") and click "Start Bridge".
On the game's "choose your controller" screen, press a button to select and save the virtual controller (any button works — this step only teaches the game which device to use; it has no effect on actual gameplay).
Once the controller is selected, click "Stop Bridge", switch "Handbrake target" back to the stick direction you actually want (e.g. "Left Stick Down"), and click "Start Bridge" again.
In the game's "Handbrake" binding, operate the side brake again so the game learns that specific axis.
Following this order lets the virtual controller get recognized smoothly, with the analog input reflected correctly afterward.

Troubleshooting
Symptom	Fix
"ViGEmBus driver not found" error	Run the ViGEmBus installer and reboot
Side brake doesn't show up in the device list	Click "更新" (Refresh). If it still doesn't appear, check Windows' "Game Controllers" settings (joy.cpl) to confirm the device is recognized
"Current value" never moves	You may have the wrong axis/button selected — try a different one
Not sure which controller is the virtual one in-game	Operate the side brake while the game is waiting for a control binding; whichever device reacts is the virtual pad
Button stays stuck on / doesn't respond	Review the "Threshold" and "Invert input" settings; use the live "Current value" display to fine-tune
Technical notes
The virtual controller is created using ViGEmBus / ViGEm.NET (Nefarius.ViGEm.Client).
The side brake is read via SharpDX.DirectInput; the wireless controller via SharpDX.XInput.
Since the raw axis range of a side brake varies by device, BrakeBridge automatically normalizes it to 0–100% using the minimum/maximum values observed while running (so it's a good idea to pull the brake fully once right after starting).
Settings are stored in %AppData%\BrakeBridge\config.json.
Known limitations
Windows only (assumes the PC/Steam version of Assetto Corsa Rally).
The virtual controller emulates an Xbox 360 controller, so the game must accept Xbox 360 / XInput controller input.
XInput supports at most 4 devices simultaneously; the real controller + virtual controller use 2 of those slots.
Disclaimer
This app uses a kernel-mode driver (ViGEmBus) to create a virtual game controller. Use it at your own risk. The author is not responsible for any direct or indirect damages (including but not limited to game malfunction, data loss, or any other harm) arising from the use of this app. This software is provided "AS IS", without warranty of any kind.

Trademark notice
This is an unofficial, fan-made tool with no affiliation, endorsement, or sponsorship from "Assetto Corsa Rally" or its developer/publisher, nor from "Xbox" or Microsoft. All such names are trademarks of their respective owners. Any mention of them in this README or within the app is solely to describe compatibility with the corresponding game/hardware.

Support development
BrakeBridge is free. If it helped you, consider supporting development with a coffee on Ko-fi — entirely optional, but appreciated.

Source code
github.com/ayataka21112-dotcom/BrakeBridge

License
BrakeBridge itself is released under the MIT License. Feel free to use, modify, and redistribute it.

BrakeBridge is built using the following open-source software. Full copyright notices and license text for each are included in THIRD-PARTY-NOTICES.txt.

ViGEmBus (BSD 3-Clause License)
Nefarius.ViGEm.Client (ViGEm.NET) (MIT License)
SharpDX (MIT License)


日本語版
# BrakeBridge

このアプリが役に立ったら、[☕ Ko-fiで開発を応援する](https://ko-fi.com/takasanlife)

ソースコード・最新版のダウンロードは [GitHub リポジトリ](https://github.com/ayataka21112-dotcom/BrakeBridge) から。

USB接続のサイドブレーキ（ハンドブレーキ）の信号を、**無線Xboxコントローラーの任意のボタン/トリガーに合成**して、
1つの仮想Xbox360コントローラーとしてゲームに渡すWindows用ツールです。

Assetto Corsa Rally のように、複数の入力デバイスを同時に認識しない・
サイドブレーキ単体をうまく認識できないゲームに対して、
「サイドブレーキを引く」という動作を「無線コントローラーの特定ボタンを押す」という
動作として偽装し、ゲーム側からは1つのコントローラーだけが繋がっているように見せかけます。

## 仕組み

```
[USBサイドブレーキ] --(DirectInput)-->  ┐
                                        ├─> BrakeBridge ─(ViGEmBus)─> [仮想Xbox360コントローラー] --> ゲーム
[無線Xboxコントローラー] --(XInput)-->  ┘
```

- 無線Xboxコントローラーの入力（スティック・十字キー・全ボタン・トリガー）はそのまま仮想コントローラーへコピーされます。
- それに加えて、選択したボタン（または左右トリガー）については
  「実機のボタン **OR** サイドブレーキの信号」として合成されます。
  つまり、サイドブレーキを引いても、手でそのボタンを押しても、同じ入力として扱われます。
- ゲームからは常に **1つの仮想Xbox360コントローラー** だけが見えるので、
  複数デバイスの同時認識に関する問題を回避できます。

## 必要なもの

1. **Windows 10 / 11 (64bit)**
2. **[ViGEmBus ドライバ](https://github.com/nefarius/ViGEmBus/releases)**
   仮想コントローラーを作るためのカーネルドライバです。最新の `ViGEmBusSetup_x64.msi` をダウンロードしてインストールしてください。
   （管理者権限が必要です。インストール後、必要であれば一度再起動してください）
3. **[.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)**
   `build_and_publish.ps1` で自己完結型（self-contained）exeとして発行した場合は不要です。
4. USB接続のサイドブレーキ（市販のハンドブレーキ製品。DirectInputのゲームコントローラーとして
   Windowsに認識されるものであれば基本的に対応します）
5. 無線Xboxコントローラー（Xbox純正、またはXInput互換の2.4GHz/Bluetoothコントローラー）

## インストール方法

### 方法A: ダウンロードしてすぐ使う（推奨・ほとんどの方はこちら）

自分でビルドする必要はありません。以下のいずれかから、ビルド済みのZIPファイルをダウンロードして使えます。

- [GitHub Releases](https://github.com/ayataka21112-dotcom/BrakeBridge/releases/latest)（`BrakeBridge-vX.X.X-win-x64.zip` のようなファイル）
- [OverTake.gg掲載ページ](https://www.overtake.gg/downloads/brakebridge-free-open-source-handbrake-to-controller-bridge-for-assetto-corsa-rally.86103/)

**手順：**

1. GitHubからダウンロードする場合は、次のどちらかの方法で辿り着けます。
   - 直接 [Releasesページ](https://github.com/ayataka21112-dotcom/BrakeBridge/releases/latest) を開く（一番簡単）
   - または、[リポジトリのトップページ](https://github.com/ayataka21112-dotcom/BrakeBridge)を開き、
     画面**右側**にある「Releases」欄の中の最新バージョン（例:「BrakeBridge v1.0.0」）をクリックする
2. リリースページの下の方にある **「Assets」** という項目の中から、
   `BrakeBridge-vX.X.X-win-x64.zip` のようなファイル名をクリックしてダウンロードする
   （OverTake.ggを使う場合は、掲載ページの添付ファイルからダウンロードしてください）
3. ダウンロードしたZIPを右クリック →「すべて展開」で、好きな場所（デスクトップなど）に展開（解凍）する
4. **ViGEmBusドライバをインストール**（初回のみ。[こちら](https://github.com/nefarius/ViGEmBus/releases)から `ViGEmBusSetup_x64.msi` をダウンロードして実行。管理者権限が必要です。インストール後、必要であれば一度再起動してください）
5. 展開したフォルダの中にある **`BrakeBridge.exe`** をダブルクリックして起動する

   - この時点でWindows SmartScreenが「発行元不明のため実行がブロックされました」のような警告を表示することがあります。これはコード署名証明書（有料）を取得していない無料・個人開発のソフトによく出る一般的な警告です。「詳細情報」をクリックし、「実行」ボタンを押せば起動できます。不安な場合は、[GitHubのソースコード](https://github.com/ayataka21112-dotcom/BrakeBridge)を確認いただければ、中身が公開されていることが分かります。

これでインストールは完了です。次の「使い方」に進んでください。

### 方法B: ソースコードから自分でビルドする（開発者向け・任意）

改造したい方や、ビルド済みファイルを信頼せず自分でコンパイルしたい方向けの方法です。通常は方法A で十分です。

このリポジトリにはソースコードが含まれています（Windows専用）。

**B-1: PowerShellスクリプトを使う（おすすめ）**

1. Windows PCに [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) をインストール
2. `scripts\build_and_publish.ps1` を右クリック →「PowerShellで実行」、
   またはPowerShellで `BrakeBridge` フォルダ直下に移動して次を実行

   ```powershell
   .\scripts\build_and_publish.ps1
   ```

3. `publish\BrakeBridge.exe` が生成されます（単体で動作する実行ファイルです）

**B-2: Visual Studio を使う**

1. `BrakeBridge.sln` を Visual Studio 2022 (17.8以降) で開く
2. 構成を `Release` / `x64` にしてビルド
3. `BrakeBridge\bin\Release\net8.0-windows\BrakeBridge.exe` が生成されます

## 使い方

「インストール方法」で用意した `BrakeBridge.exe` を使って設定していきます。

1. 無線Xboxコントローラーの電源を入れ、PCに接続する
2. サイドブレーキをUSB接続する
3. `BrakeBridge.exe` を起動する（まだViGEmBusドライバをインストールしていない場合は、先に「インストール方法」の手順3を行ってください）

4. 「サイドブレーキ設定」で:
   - **デバイス**: 接続したサイドブレーキ機器を選択（一覧に出ない場合は「更新」ボタンを押す）
   - **使用する軸/ボタン**: サイドブレーキが軸（アナログの引き量）として認識される場合は `[軸]` を、
     単純なON/OFFのボタンとして認識される場合は `[ボタン]` を選ぶ
     （わからない場合は、実際にサイドブレーキを引き引きして「現在値」の表示が動くものを選んでください）
   - **しきい値**: 軸を選んだ場合、この%以上引いたらボタンが押されたとみなします（初期値50%）
   - **入力を反転する**: サイドブレーキを引いた時に数値が減る機器の場合はチェックを入れる
   - **現在値**: 実際にサイドブレーキを操作しながら、バーとON/OFF表示で正しく反応するか確認できます

5. 「コントローラー設定」で:
   - **実機の無線コントローラー**: 通常は「コントローラー1」を選択
   - **サイドブレーキの割り当て先**: サイドブレーキの信号を割り当てたい仮想コントローラーのボタンを選択
     （初期値は「左スティック押し込み(LS)」。ゲーム内でまだ使っていないボタンを選ぶのがおすすめです）

6. **「ブリッジを開始」**ボタンを押す
   - 初回、ViGEmBusドライバが見つからない場合はエラーメッセージが表示されるので、
     ドライバのインストールを確認してください

7. 動作設定（お好みで）:
   - **Windows起動時に自動実行する**: PC起動時にBrakeBridgeを自動的に立ち上げる
   - **起動時にタスクトレイへ格納する**: 起動直後は最小化してタスクトレイに常駐させる
   - **アプリ起動時にブリッジを自動的に開始する**: 起動と同時にブリッジ処理を始める

   これらを全部ONにしておくと、PCを起動するだけで常にブリッジが動いている状態にできます。

   タスクトレイに格納したい場合は、ウィンドウ右上の最小化ボタンを使うか、上記の「起動時にタスクトレイへ
   格納する」設定を使ってください。ウィンドウを閉じる(×)ボタンを押すと、アプリは完全に終了します。

## Assetto Corsa Rally 側の設定

BrakeBridgeを起動すると、Windows上には
**実機の無線Xboxコントローラー** と **BrakeBridgeが作る仮想Xbox360コントローラー** の
2つのXboxコントローラーが同時に存在する状態になります。

ゲーム側のコントロール設定で以下を行ってください。

1. Assetto Corsa Rally のコントロール設定画面を開く
2. 使用するデバイスとして、2つある「Xboxコントローラー」のうち、
   **サイドブレーキを引くと反応する方**（＝BrakeBridgeの仮想パッド）を選ぶ
   - 見分け方: BrakeBridge側でサイドブレーキをテストしながら、ゲームのボタン検出（バインド待ち状態）を行うと、
     どちらのデバイスが反応するかで判別できます
3. 割り当てたいアクション（例: サイドブレーキ / ハンドブレーキ）に、
   BrakeBridgeで選択したボタン（例: 左スティック押し込み）を割り当てる
4. スティックやその他のボタンも、以後は必ず**同じ仮想パッド側**を使うようにしてください
   （実機コントローラーの入力はすべて仮想パッドにも転送されるため、通常操作は仮想パッド1つで完結します）

**ヒント**: 無線コントローラーの接続順によってWindowsに割り当てられるXInputスロット番号が変わることがあります。
うまく検出できない場合は、①先に無線コントローラーの電源を入れて接続 → ②その後にBrakeBridgeを起動、
という順序を試してください。

**重要: ゲーム側の「自動検出(AUTOMATIC)」が実機コントローラーの方を選んでしまう場合**

Windows上に「実機の無線コントローラー」と「BrakeBridgeの仮想コントローラー」の2つが同時に存在するため、
ゲーム側の自動検出機能が、意図せず実機コントローラーの方を選んでしまうことがあります
（この場合、サイドブレーキの信号がゲームに全く反映されません）。この場合は次の手順で仮想コントローラー側を
明示的に選ばせてください。

1. 実機の無線コントローラーの電源を切る（またはUSBケーブルを抜く）。これでWindows上には
   BrakeBridgeの仮想コントローラーだけが残ります
2. この状態でゲームのコントローラー設定・ボタン割り当て（バインド）をやり直す
3. バインドできたら、実機の無線コントローラーの電源を入れ直す。多くのゲームは一度選んだデバイスを
   記憶するため、以後は実機の電源を入れていても仮想コントローラー側の設定を使い続けてくれます

## 実際のセットアップでつまずいた点・コツ（実体験より）

このアプリは、**中華製（ノーブランドの自作/汎用）USBサイドブレーキがAssetto Corsa Rallyに正しく認識されなかった**
ことがきっかけで作られました。同じような機器をお使いの方向けに、実際の設定でつまずいた点と対処のコツを残しておきます。

### 1. 割り当て先はトリガー(LT/RT)ではなく、スティック方向がおすすめ

Xboxの「汎用」ワイヤレスコントローラー（純正品ではない互換品など）は、**LT/RTがアナログ入力に対応していない
個体がある**場合があります。この場合、サイドブレーキの割り当て先を「LT (左トリガー・アナログ)」等にしても、
段階的な入力として正しく反応しません。

**アナログ入力に確実に対応している、左右スティックの方向（例: 「左スティック 下 (アナログ)」）への
割り当てをおすすめします。** LT/RTがアナログ非対応でも、スティックであれば代替できます。

### 2. サイドブレーキの「使用する軸/ボタン」は、実際に試して探す

自作/汎用のサイドブレーキは、一覧に「[軸] ラダー」のようなそれらしい名前の項目があっても、実際にはその軸が
固定値のまま動かず、**別の軸が本当の入力を担っている**ことがあります（今回の実例では、「[軸] ラダー」ではなく
「[軸] Y回転」が正しい軸でした）。

候補になりそうな軸を一つずつ選び、サイドブレーキを操作しながら「現在値」の表示が実際に動くものを探してください。
生値が常に同じ数値のまま変化しない場合は、その軸ではありません。

### 3. ゲーム側の設定順序: 先に「コントローラーの選択・保存」を済ませてから「ブリッジを開始」

Assetto Corsa Rallyの「使用するコントローラーを選ぶ」画面は、スティックなどのアナログ入力の動きではなく、
**ボタンの押下でしか反応しない**ことがあります。そのため、いきなりサイドブレーキ（スティックへのアナログ割り当て）
だけの状態で仮想コントローラーを選択させようとすると、うまく認識されません。

**おすすめの手順:**

1. BrakeBridgeの「サイドブレーキの割り当て先」を、一旦ボタン系（例: 「LB (左肩ボタン)」）にしておいて
   「ブリッジを開始」する
2. ゲーム側の「使用するコントローラーを選ぶ」画面で、ボタンを押しながら仮想コントローラーを選択・保存する
   （どのボタンでもよく、ゲームの動作には影響しません。コントローラーそのものを認識・記憶させるためだけの操作です）
3. コントローラーの選択が終わったら、一度「ブリッジを停止」し、「サイドブレーキの割り当て先」を
   本来使いたいスティック方向（例: 「左スティック 下」）に戻して、再び「ブリッジを開始」する
4. ゲーム側の「ハンドブレーキ」の割り当て項目で、あらためてサイドブレーキを操作して軸を認識させる

この順番で進めると、仮想コントローラーがスムーズに認識され、アナログ入力も正しく反映されます。

## トラブルシューティング

| 症状 | 対処 |
|---|---|
| 「ViGEmBusドライバが見つかりません」と表示される | [ViGEmBusのインストーラ](https://github.com/nefarius/ViGEmBus/releases)を実行し、PCを再起動する |
| サイドブレーキがデバイス一覧に出てこない | 「更新」ボタンを押す。それでも出ない場合はWindowsの「コントローラー設定」(joy.cpl) で機器が認識されているか確認する |
| 「現在値」が全く動かない | 選んだ軸/ボタンが違う可能性があります。別の軸/ボタンを選び直してください |
| ゲーム側でどちらが仮想パッドかわからない | BrakeBridgeでサイドブレーキを操作しながらゲームのボタン検出を行うと、反応する方が仮想パッドです |
| ゲーム側が自動検出で実機コントローラーを選んでしまい、サイドブレーキが反映されない | 実機コントローラーを一時的に切った状態（電源OFF/USB抜線）でゲーム側のバインドをやり直し、その後実機の電源を入れ直す（詳細は「Assetto Corsa Rally 側の設定」参照） |
| ボタンが押しっぱなしになる/反応しない | 「しきい値」や「入力を反転する」の設定を見直してください。「現在値」のライブ表示で調整できます |
| 実機コントローラーのボタン・スティックを動かしても「仮想コントローラー出力」が反応しない | お使いの無線コントローラーがXInputに対応していない可能性があります。「実機の無線コントローラー」欄で、XInputスロットではなく一覧に出てくるデバイス名（末尾に"(DirectInput)"と付いているもの）を選んでみてください |

## 技術的な補足

- 仮想コントローラーの生成には [ViGEmBus](https://github.com/nefarius/ViGEmBus) / [ViGEm.NET (Nefarius.ViGEm.Client)](https://github.com/nefarius/ViGEm.NET) を使用しています。
- サイドブレーキの読み取りには `SharpDX.DirectInput` を使用しています。無線コントローラーの読み取りは
  通常 `SharpDX.XInput` ですが、XInputに対応していない汎用/クローン品のコントローラー向けに、
  `SharpDX.DirectInput` で直接読み取るモードも選択できます（「実機の無線コントローラー」欄で
  デバイス名を直接選ぶと、このモードになります）。
- サイドブレーキの軸の生値は機器ごとに範囲が異なるため、動作中に観測した最小値・最大値を使って
  自動的に0〜100%へ正規化しています（そのため起動直後は一度サイドブレーキを最大まで引いてみることをおすすめします）。
- 設定は `%AppData%\BrakeBridge\config.json` に保存されます。

## 既知の制限事項

- Windows専用です（Assetto Corsa RallyがPC/Steam版であることが前提です）。
- 仮想コントローラーはXbox360互換として作成されるため、ゲーム側がXbox360/XInputコントローラーの入力を
  受け付けられる必要があります。
- XInputは同時に最大4台までしか扱えません。実機コントローラー+仮想コントローラーで2枠を使用します。

## 免責事項

本アプリはカーネルドライバ（ViGEmBus）を利用して仮想的なゲームコントローラーを作成します。
本アプリの使用は自己責任でお願いします。本アプリの使用によって生じたいかなる直接的・間接的な
損害（ゲームの誤動作、データ消失、その他一切の損害を含みますがこれらに限りません）についても、
作者は責任を負いません。本ソフトウェアは現状有姿（"AS IS"）で提供され、いかなる保証もありません。

## 商標に関する注記

本アプリは、「Assetto Corsa Rally」およびその開発元・発行元、また「Xbox」およびMicrosoft社と、
いかなる提携・承認・後援関係もない非公式のファン制作ツールです。それぞれの名称はそれぞれの
権利者の商標です。本READMEおよびアプリ内での言及は、対応するゲーム・機器を説明する目的
（互換性の説明）に限られます。

## 開発を支援する

BrakeBridgeは無料で公開しています。役に立ったら、[Ko-fi](https://ko-fi.com/takasanlife) でコーヒー一杯分のご支援をいただけると、開発の励みになります（必須ではありません）。

## ソースコード

[github.com/ayataka21112-dotcom/BrakeBridge](https://github.com/ayataka21112-dotcom/BrakeBridge)

## ライセンス

BrakeBridge自体は [MITライセンス](LICENSE) で公開しています。自由に利用・改変・再配布いただけます。

BrakeBridgeは開発にあたり、次のオープンソースソフトウェアを利用しています。各ライブラリの
著作権表示・ライセンス全文は [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) に記載しています。

- [ViGEmBus](https://github.com/nefarius/ViGEmBus)（BSD 3-Clause License）
- [Nefarius.ViGEm.Client (ViGEm.NET)](https://github.com/nefarius/ViGEm.NET)（MIT License）
- [SharpDX](https://github.com/sharpdx/SharpDX)（MIT License）
