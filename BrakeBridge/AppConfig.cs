using System;
using System.IO;
using System.Text.Json;

namespace BrakeBridge
{
    /// <summary>
    /// サイドブレーキの入力を「軸(アナログ)」として扱うか「ボタン(デジタル)」として扱うか
    /// </summary>
    public enum HandbrakeInputMode
    {
        Axis,
        Button
    }

    /// <summary>
    /// サイドブレーキの信号を割り当てる先の、仮想Xbox360コントローラー側のボタン/トリガー
    /// </summary>
    public enum VirtualTargetButton
    {
        A,
        B,
        X,
        Y,
        LeftShoulder,
        RightShoulder,
        Start,
        Back,
        LeftThumb,
        RightThumb,
        LeftTrigger,
        RightTrigger,

        // 左右スティックを特定の方向へアナログに押し込む割り当て（例: LTがアナログ非対応の
        // 無線コントローラーで、代わりに左スティックの上下/左右をサイドブレーキに使いたい場合）
        LeftStickUp,
        LeftStickDown,
        LeftStickLeft,
        LeftStickRight,
        RightStickUp,
        RightStickDown,
        RightStickLeft,
        RightStickRight
    }

    /// <summary>
    /// 実機の無線コントローラーをどの方式で読み取るか。
    /// XInput: 本物のXbox互換コントローラー向け（XInputスロット番号で指定）。
    /// DirectInput: XInputに対応していない汎用/クローン品のワイヤレスコントローラー向け
    /// （DirectInputデバイスとして直接読み取る）。
    /// </summary>
    public enum RealControllerMode
    {
        None,
        XInput,
        DirectInput,
    }

    /// <summary>
    /// アプリの全設定。%AppData%\BrakeBridge\config.json に保存される。
    /// </summary>
    public class AppConfig
    {
        // サイドブレーキデバイス
        public Guid? HandbrakeDeviceGuid { get; set; }
        public string? HandbrakeDeviceName { get; set; }

        // 使用する軸/ボタン
        public HandbrakeInputMode InputMode { get; set; } = HandbrakeInputMode.Axis;
        public string? ObjectName { get; set; }
        public int ObjectOffset { get; set; }

        // 変換設定
        public int ThresholdPercent { get; set; } = 50;
        public bool Invert { get; set; } = false;

        // 割り当て先
        public VirtualTargetButton Target { get; set; } = VirtualTargetButton.LeftThumb;

        // 実機の無線コントローラー (XInputスロット。-1 = 使用しない)
        public int XInputIndex { get; set; } = 0;

        // 実機の無線コントローラーの読み取り方式。既定は互換性のためXInput。
        public RealControllerMode ControllerMode { get; set; } = RealControllerMode.XInput;

        // ControllerMode = DirectInput のときに使う、実機コントローラーのデバイス情報
        public Guid? RealControllerDeviceGuid { get; set; }
        public string? RealControllerDeviceName { get; set; }

        // 動作設定
        public bool RunAtStartup { get; set; } = false;
        public bool StartMinimized { get; set; } = false;
        public bool AutoStartBridge { get; set; } = false;

        private static string ConfigDirectory =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BrakeBridge");

        private static string ConfigPath => Path.Combine(ConfigDirectory, "config.json");

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var json = File.ReadAllText(ConfigPath);
                    var cfg = JsonSerializer.Deserialize<AppConfig>(json);
                    if (cfg != null)
                    {
                        return cfg;
                    }
                }
            }
            catch
            {
                // 設定ファイルが壊れている場合は初期設定から開始する
            }

            return new AppConfig();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(ConfigDirectory);
                var options = new JsonSerializerOptions { WriteIndented = true };
                var json = JsonSerializer.Serialize(this, options);
                File.WriteAllText(ConfigPath, json);
            }
            catch
            {
                // 保存に失敗しても致命的ではないため無視する（次回起動時は既定値になる）
            }
        }
    }
}
