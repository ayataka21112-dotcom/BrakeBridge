using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;
using SharpDX.DirectInput;

namespace BrakeBridge
{
    public class MainForm : Form
    {
        private readonly AppConfig _config;
        private InputBridgeService? _service;

        // --- UI コントロール ---
        private ComboBox _cboDevice = null!;
        private Button _btnRefreshDevices = null!;
        private ComboBox _cboObject = null!;
        private TrackBar _trkThreshold = null!;
        private Label _lblThresholdValue = null!;
        private CheckBox _chkInvert = null!;
        private ProgressBar _pbLive = null!;
        private Label _lblLiveDigital = null!;
        private Button _btnResetRange = null!;
        private Label _lblRawDebug = null!;

        private ComboBox _cboXInput = null!;
        private ComboBox _cboTarget = null!;
        private Label _lblPadAxes = null!;
        private Label _lblRealControllerStatus = null!;
        private FlowLayoutPanel _padButtonsPanel = null!;
        private readonly Dictionary<string, Label> _padButtonLabels = new();
        private InputBridgeService.PadSnapshot? _lastPadSnapshot;

        private CheckBox _chkRunAtStartup = null!;
        private CheckBox _chkStartMinimized = null!;
        private CheckBox _chkAutoStart = null!;

        private Button _btnStartStop = null!;
        private Button _btnExitApp = null!;
        private Label _lblStatus = null!;

        private NotifyIcon _trayIcon = null!;
        private ContextMenuStrip _trayMenu = null!;
        private MenuStrip _menuStrip = null!;
        private FlowLayoutPanel _rootPanel = null!;
        private System.Windows.Forms.Timer _uiTimer = null!;

        private double _lastNormalized;
        private bool _lastDigitalPressed;
        private double _monitorNormalized;
        private bool _monitorDigitalPressed;
        private bool _exitRequested;
        private string _lastRawDebugText = "-";

        // ブリッジ未実行中でも、選択中のサイドブレーキの反応を確認できるようにするための
        // 軽量な監視用デバイスハンドル（InputBridgeServiceとは別に、常時軽く読み取るだけのもの）
        private DirectInput? _monitorDirectInput;
        private Joystick? _monitorJoystick;
        // _monitorJoystick を、UIの監視ポーリングと InputBridgeService の両方から
        // スレッドセーフに共有するためのラッパー。ハンドルは1つだけ開き、これを両者で使い回す
        // （同じ物理デバイスへ二重にAcquireすると一部の自作Arduino機器などで正しく動かないため）。
        private SharedJoystickReader? _monitorReader;
        private double _monitorObservedMin = double.NaN;
        private double _monitorObservedMax = double.NaN;

        private List<DeviceInstance> _devices = new();
        private List<JoystickObjectItem> _objects = new();

        /// <summary>
        /// 「実機の無線コントローラー」欄の1項目。XInputスロット指定、または
        /// DirectInputデバイス直接指定のどちらかを表す。
        /// </summary>
        private sealed class ControllerSourceItem
        {
            public string Display = "";
            public RealControllerMode Mode;
            public int XInputSlot;
            public Guid? DeviceGuid;
            public string? DeviceName;

            public override string ToString() => Display;
        }

        private List<ControllerSourceItem> _controllerSources = new();

        private const string StartupRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "BrakeBridge";

        public MainForm()
        {
            _config = AppConfig.Load();

            Text = "BrakeBridge - サイドブレーキ to コントローラー ブリッジ";

            try
            {
                // exeに埋め込まれているアイコン(app.ico)を、ウインドウ/タスクトレイのアイコンとしてそのまま使う。
                var extractedIcon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (extractedIcon != null)
                {
                    Icon = extractedIcon;
                }
            }
            catch
            {
                // 取得できなくても致命的ではない（既定のアイコンのままになるだけ）
            }

            // 実際のウインドウサイズは、中身のコントロールをすべて配置し終えたあとに
            // ApplyPreferredWindowSize() で内容量から自動計算する（画面解像度や文字サイズの
            // 違いで下部が見切れないようにするため）。ここでは仮のサイズだけ設定しておく。
            Width = 560;
            Height = 620;
            MinimumSize = new Size(560, 480);
            StartPosition = FormStartPosition.CenterScreen;

            BuildUi();
            WireEvents();
            LoadConfigIntoUi();
            RefreshDeviceList();
            RefreshControllerList();
            OpenMonitorDevice();

            ApplyPreferredWindowSize();

            if (_config.StartMinimized)
            {
                WindowState = FormWindowState.Minimized;
            }
        }

        /// <summary>
        /// 画面内に収まる範囲で、できるだけ全項目がスクロールなしで見えるように
        /// ウインドウサイズを自動調整する。
        /// 中身の実際のサイズ（文字サイズやDPI設定によって変わる）から必要なサイズを計算し、
        /// 画面（作業領域）より大きくならないように上限をかける。
        /// 画面が小さくてどうしても収まらない場合は、ルートパネルの AutoScroll により
        /// スクロールして残りを確認できる。
        /// </summary>
        private void ApplyPreferredWindowSize()
        {
            if (_rootPanel == null)
            {
                return;
            }

            Size preferredContent = _rootPanel.PreferredSize;

            int frameWidth = Math.Max(Width - ClientSize.Width, 16);
            int frameHeight = Math.Max(Height - ClientSize.Height, 39);
            int menuHeight = _menuStrip?.Height ?? 0;

            int desiredWidth = preferredContent.Width + frameWidth + 4;
            int desiredHeight = preferredContent.Height + frameHeight + menuHeight + 4;

            Rectangle workingArea = Screen.FromControl(this).WorkingArea;
            int maxWidth = Math.Max(workingArea.Width - 40, 560);
            int maxHeight = Math.Max(workingArea.Height - 40, 480);

            int width = Math.Min(Math.Max(desiredWidth, 560), maxWidth);
            int height = Math.Min(Math.Max(desiredHeight, 480), maxHeight);

            MinimumSize = new Size(560, 480);
            Width = width;
            Height = height;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            if (_config.StartMinimized)
            {
                Hide();
                ShowInTaskbar = false;
            }

            if (_config.AutoStartBridge)
            {
                TryStartBridge();
            }
        }

        // =====================================================================
        // UI構築
        // =====================================================================

        private void BuildUi()
        {
            _menuStrip = new MenuStrip();
            var helpMenu = new ToolStripMenuItem("ヘルプ(&H)");
            var aboutItem = new ToolStripMenuItem("このアプリについて(&A)");
            aboutItem.Click += (_, _) => ShowAboutDialog();
            helpMenu.DropDownItems.Add(aboutItem);
            _menuStrip.Items.Add(helpMenu);
            Controls.Add(_menuStrip);
            MainMenuStrip = _menuStrip;

            _rootPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(12),
            };
            Controls.Add(_rootPanel);

            _rootPanel.Controls.Add(BuildHandbrakeGroup());
            _rootPanel.Controls.Add(BuildControllerGroup());
            _rootPanel.Controls.Add(BuildGeneralGroup());
            _rootPanel.Controls.Add(BuildBottomPanel());

            BuildTray();
        }

        private void ShowAboutDialog()
        {
            using var about = new AboutForm();
            about.ShowDialog(this);
        }

        private GroupBox BuildHandbrakeGroup()
        {
            var group = new GroupBox
            {
                Text = "サイドブレーキ設定",
                Width = 520,
                AutoSize = true,
                Padding = new Padding(10),
            };

            var layout = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                Location = new Point(10, 20),
            };
            group.Controls.Add(layout);

            // デバイス選択
            var row1 = NewRow();
            row1.Controls.Add(NewLabel("デバイス:", 110));
            _cboDevice = new ComboBox { Width = 300, DropDownStyle = ComboBoxStyle.DropDownList };
            row1.Controls.Add(_cboDevice);
            _btnRefreshDevices = new Button { Text = "更新", Width = 70 };
            row1.Controls.Add(_btnRefreshDevices);
            layout.Controls.Add(row1);

            // 軸/ボタン選択
            var row2 = NewRow();
            row2.Controls.Add(NewLabel("使用する軸/ボタン:", 110));
            _cboObject = new ComboBox { Width = 300, DropDownStyle = ComboBoxStyle.DropDownList };
            row2.Controls.Add(_cboObject);
            layout.Controls.Add(row2);

            // しきい値
            var row3 = NewRow();
            row3.Controls.Add(NewLabel("しきい値(軸のみ):", 110));
            _trkThreshold = new TrackBar { Minimum = 0, Maximum = 100, Width = 250, TickFrequency = 10, Value = 50 };
            row3.Controls.Add(_trkThreshold);
            _lblThresholdValue = new Label { Text = "50%", AutoSize = true, Padding = new Padding(6, 8, 0, 0) };
            row3.Controls.Add(_lblThresholdValue);
            layout.Controls.Add(row3);

            var row3b = NewRow();
            row3b.Controls.Add(NewLabel(
                "※ 軸(アナログ)を選んだ場合、しきい値以上引くとボタンが押されたことになります。",
                480, autoSize: true));
            layout.Controls.Add(row3b);

            // 反転
            var row4 = NewRow();
            _chkInvert = new CheckBox { Text = "入力を反転する", AutoSize = true };
            row4.Controls.Add(_chkInvert);
            layout.Controls.Add(row4);

            // ライブ値表示
            var row5 = NewRow();
            row5.Controls.Add(NewLabel("現在値:", 110));
            _pbLive = new ProgressBar { Width = 250, Minimum = 0, Maximum = 100, Value = 0 };
            row5.Controls.Add(_pbLive);
            _lblLiveDigital = new Label { Text = "OFF", AutoSize = true, Padding = new Padding(8, 4, 0, 0), ForeColor = Color.Gray };
            row5.Controls.Add(_lblLiveDigital);
            _btnResetRange = new Button { Text = "レンジをリセット", Width = 110, Margin = new Padding(12, 0, 0, 0) };
            row5.Controls.Add(_btnResetRange);
            layout.Controls.Add(row5);

            var row5c = NewRow();
            row5c.Controls.Add(NewLabel("生値(デバッグ):", 110));
            _lblRawDebug = new Label { Text = "-", AutoSize = true, Padding = new Padding(0, 6, 0, 0), ForeColor = Color.DimGray };
            row5c.Controls.Add(_lblRawDebug);
            layout.Controls.Add(row5c);

            var row5b = NewRow();
            row5b.Controls.Add(NewLabel(
                "※ 「ブリッジを開始」していなくても、ここでサイドブレーキの反応を確認できます。\n" +
                "　 動かない/数値がおかしい場合は「レンジをリセット」を押してから、\n" +
                "　 サイドブレーキを最大まで引き、そのあと戻してみてください。",
                480, autoSize: true));
            layout.Controls.Add(row5b);

            return group;
        }

        private GroupBox BuildControllerGroup()
        {
            var group = new GroupBox
            {
                Text = "コントローラー設定",
                Width = 520,
                AutoSize = true,
                Padding = new Padding(10),
            };

            var layout = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                Location = new Point(10, 20),
            };
            group.Controls.Add(layout);

            var row1 = NewRow();
            row1.Controls.Add(NewLabel("実機の無線コントローラー:", 170));
            _cboXInput = new ComboBox { Width = 300, DropDownStyle = ComboBoxStyle.DropDownList, DropDownWidth = 340 };
            row1.Controls.Add(_cboXInput);
            layout.Controls.Add(row1);

            var row2 = NewRow();
            row2.Controls.Add(NewLabel("サイドブレーキの割り当て先:", 170));
            _cboTarget = new ComboBox { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList, DropDownWidth = 260 };
            foreach (var name in TargetDisplayNames.Values)
            {
                _cboTarget.Items.Add(name);
            }
            row2.Controls.Add(_cboTarget);
            layout.Controls.Add(row2);

            var row3 = NewRow();
            row3.Controls.Add(NewLabel(
                "※ ゲーム側のコントロール設定では、この「BrakeBridge仮想Xboxコントローラー」を選び、\n" +
                "　 割り当てたボタンをテスト検出してください（実機と仮想の2つが並んで表示されます）。",
                480, autoSize: true));
            layout.Controls.Add(row3);

            var row4 = NewRow();
            row4.Controls.Add(NewLabel("仮想コントローラー出力:", 170));
            _lblPadAxes = new Label
            {
                Text = "(ブリッジ停止中)",
                AutoSize = true,
                Padding = new Padding(0, 4, 0, 0),
                Font = new Font(FontFamily.GenericMonospace, 8.5f),
            };
            row4.Controls.Add(_lblPadAxes);
            layout.Controls.Add(row4);

            var row4b = NewRow();
            row4b.Controls.Add(NewLabel("", 170));
            _lblRealControllerStatus = new Label
            {
                Text = "",
                AutoSize = true,
                Padding = new Padding(0, 0, 0, 4),
                ForeColor = Color.Gray,
            };
            row4b.Controls.Add(_lblRealControllerStatus);
            layout.Controls.Add(row4b);

            var row5 = NewRow();
            row5.Controls.Add(NewLabel("", 170));
            _padButtonsPanel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoSize = true,
                Width = 330,
            };
            foreach (var name in PadButtonDisplayOrder)
            {
                var lbl = new Label
                {
                    Text = name,
                    AutoSize = true,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Padding = new Padding(4, 2, 4, 2),
                    Margin = new Padding(2),
                    BorderStyle = BorderStyle.FixedSingle,
                    ForeColor = Color.Gray,
                };
                _padButtonLabels[name] = lbl;
                _padButtonsPanel.Controls.Add(lbl);
            }
            row5.Controls.Add(_padButtonsPanel);
            layout.Controls.Add(row5);

            var row6 = NewRow();
            row6.Controls.Add(NewLabel(
                "※ これはBrakeBridgeが実際に仮想コントローラーへ送信している値です。\n" +
                "　 joy.cplやゲームを開かなくても、ここで動作を確認できます。",
                480, autoSize: true));
            layout.Controls.Add(row6);

            return group;
        }

        private static readonly string[] PadButtonDisplayOrder =
        {
            "A", "B", "X", "Y", "LB", "RB", "Back", "Start", "LStick", "RStick", "↑", "↓", "←", "→"
        };

        private GroupBox BuildGeneralGroup()
        {
            var group = new GroupBox
            {
                Text = "動作設定",
                Width = 520,
                AutoSize = true,
                Padding = new Padding(10),
            };

            var layout = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                Location = new Point(10, 20),
            };
            group.Controls.Add(layout);

            _chkRunAtStartup = new CheckBox { Text = "Windows起動時に自動実行する", AutoSize = true };
            layout.Controls.Add(_chkRunAtStartup);

            _chkStartMinimized = new CheckBox { Text = "起動時にタスクトレイへ格納する", AutoSize = true };
            layout.Controls.Add(_chkStartMinimized);

            _chkAutoStart = new CheckBox { Text = "アプリ起動時にブリッジを自動的に開始する", AutoSize = true };
            layout.Controls.Add(_chkAutoStart);

            return group;
        }

        private Panel BuildBottomPanel()
        {
            var panel = new Panel { Width = 520, Height = 60 };

            _btnStartStop = new Button
            {
                Text = "ブリッジを開始",
                Width = 160,
                Height = 36,
                Location = new Point(0, 10),
            };
            panel.Controls.Add(_btnStartStop);

            _btnExitApp = new Button
            {
                Text = "アプリを終了",
                Width = 110,
                Height = 36,
                Location = new Point(170, 10),
            };
            panel.Controls.Add(_btnExitApp);

            _lblStatus = new Label
            {
                Text = "状態: 停止中",
                AutoSize = true,
                Location = new Point(290, 18),
                Font = new Font(Font, FontStyle.Bold),
            };
            panel.Controls.Add(_lblStatus);

            return panel;
        }

        private void BuildTray()
        {
            _trayMenu = new ContextMenuStrip();
            var openItem = _trayMenu.Items.Add("開く");
            openItem.Click += (_, _) => ShowFromTray();

            var toggleItem = _trayMenu.Items.Add("開始/停止");
            toggleItem.Click += (_, _) => ToggleBridge();

            _trayMenu.Items.Add(new ToolStripSeparator());

            var aboutItem = _trayMenu.Items.Add("このアプリについて");
            aboutItem.Click += (_, _) => ShowAboutDialog();

            _trayMenu.Items.Add(new ToolStripSeparator());

            var exitItem = _trayMenu.Items.Add("終了");
            exitItem.Click += (_, _) =>
            {
                _exitRequested = true;
                Close();
            };

            _trayIcon = new NotifyIcon
            {
                Icon = Icon ?? SystemIcons.Application,
                Text = "BrakeBridge",
                Visible = true,
                ContextMenuStrip = _trayMenu,
            };
            _trayIcon.DoubleClick += (_, _) => ShowFromTray();
        }

        private static FlowLayoutPanel NewRow()
        {
            return new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                Margin = new Padding(0, 4, 0, 4),
            };
        }

        private static Label NewLabel(string text, int width, bool autoSize = false)
        {
            var label = new Label
            {
                Text = text,
                Width = autoSize ? 0 : width,
                MaximumSize = autoSize ? new Size(width, 0) : Size.Empty,
                AutoSize = autoSize,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(0, 6, 0, 0),
            };
            return label;
        }

        // 表示名とマッピングの対応（順序が UI 上の表示順になる）
        private static readonly Dictionary<VirtualTargetButton, string> TargetDisplayNames = new()
        {
            { VirtualTargetButton.LeftThumb, "左スティック押し込み (LS)" },
            { VirtualTargetButton.RightThumb, "右スティック押し込み (RS)" },
            { VirtualTargetButton.LeftShoulder, "LB (左肩ボタン)" },
            { VirtualTargetButton.RightShoulder, "RB (右肩ボタン)" },
            { VirtualTargetButton.LeftTrigger, "LT (左トリガー・アナログ)" },
            { VirtualTargetButton.RightTrigger, "RT (右トリガー・アナログ)" },
            { VirtualTargetButton.LeftStickUp, "左スティック 上 (アナログ)" },
            { VirtualTargetButton.LeftStickDown, "左スティック 下 (アナログ)" },
            { VirtualTargetButton.LeftStickLeft, "左スティック 左 (アナログ)" },
            { VirtualTargetButton.LeftStickRight, "左スティック 右 (アナログ)" },
            { VirtualTargetButton.RightStickUp, "右スティック 上 (アナログ)" },
            { VirtualTargetButton.RightStickDown, "右スティック 下 (アナログ)" },
            { VirtualTargetButton.RightStickLeft, "右スティック 左 (アナログ)" },
            { VirtualTargetButton.RightStickRight, "右スティック 右 (アナログ)" },
            { VirtualTargetButton.A, "A ボタン" },
            { VirtualTargetButton.B, "B ボタン" },
            { VirtualTargetButton.X, "X ボタン" },
            { VirtualTargetButton.Y, "Y ボタン" },
            { VirtualTargetButton.Back, "Back / View ボタン" },
            { VirtualTargetButton.Start, "Start / Menu ボタン" },
        };

        // =====================================================================
        // イベント配線
        // =====================================================================

        private void WireEvents()
        {
            _btnRefreshDevices.Click += (_, _) =>
            {
                RefreshDeviceList();
                RefreshControllerList();
            };
            _cboDevice.SelectedIndexChanged += (_, _) =>
            {
                RefreshObjectList();
                OpenMonitorDevice();
                RefreshControllerList();
            };
            _cboObject.SelectedIndexChanged += (_, _) =>
            {
                _monitorObservedMin = double.NaN;
                _monitorObservedMax = double.NaN;
                _lastRawDebugText = "-";
            };
            _btnResetRange.Click += (_, _) =>
            {
                _monitorObservedMin = double.NaN;
                _monitorObservedMax = double.NaN;
                _lastRawDebugText = "-";
            };
            _trkThreshold.ValueChanged += (_, _) => _lblThresholdValue.Text = _trkThreshold.Value + "%";

            _btnStartStop.Click += (_, _) => ToggleBridge();
            _btnExitApp.Click += (_, _) =>
            {
                _exitRequested = true;
                Close();
            };

            FormClosing += MainForm_FormClosing;
            Resize += MainForm_Resize;

            _uiTimer = new System.Windows.Forms.Timer { Interval = 100 };
            _uiTimer.Tick += (_, _) => UpdateLiveDisplay();
            _uiTimer.Start();
        }

        /// <summary>
        /// 選択中のサイドブレーキデバイスを、監視用（ライブ値表示専用）に軽く開いておく。
        /// InputBridgeService とは別のハンドルなので、ブリッジを開始していなくても
        /// 「現在値」表示が動くようになる。NonExclusive で開くため、ブリッジ実行中の
        /// 読み取りとも同時に共存できる。
        /// </summary>
        private void OpenMonitorDevice()
        {
            CloseMonitorDevice();

            if (_cboDevice.SelectedIndex < 0 || _cboDevice.SelectedIndex >= _devices.Count)
            {
                return;
            }

            try
            {
                var device = _devices[_cboDevice.SelectedIndex];
                _monitorDirectInput ??= new DirectInput();
                _monitorJoystick = new Joystick(_monitorDirectInput, device.InstanceGuid);
                _monitorJoystick.Properties.BufferSize = 128;
                _monitorJoystick.SetCooperativeLevel(
                    Handle,
                    CooperativeLevel.NonExclusive | CooperativeLevel.Background);
                _monitorJoystick.Acquire();
                _monitorReader = new SharedJoystickReader(_monitorJoystick);
            }
            catch
            {
                // 監視専用の接続なので、失敗してもエラーダイアログは出さない
                // （ライブ表示が動かないだけで、実際のブリッジ動作には影響しない）
                _monitorJoystick = null;
                _monitorReader = null;
            }

            _monitorObservedMin = double.NaN;
            _monitorObservedMax = double.NaN;
            _lastRawDebugText = "-";
        }

        private void CloseMonitorDevice()
        {
            try { _monitorJoystick?.Unacquire(); } catch { /* ignore */ }
            try { _monitorJoystick?.Dispose(); } catch { /* ignore */ }
            _monitorJoystick = null;
            _monitorReader = null;
        }

        /// <summary>
        /// 監視用デバイスから直接ライブ値を読み取って _monitorNormalized / _monitorDigitalPressed
        /// と、デバッグ用の生値テキストを更新する。ブリッジの実行中/停止に関わらず常に呼び出してよい
        /// （監視用ハンドルは NonExclusive で開いているため、実行中のブリッジとも共存できる）。
        /// </summary>
        private void PollMonitorDevice()
        {
            if (_monitorReader == null)
            {
                return;
            }

            if (_cboObject.SelectedIndex < 0 || _cboObject.SelectedIndex >= _objects.Count)
            {
                return;
            }

            var obj = _objects[_cboObject.SelectedIndex];

            try
            {
                if (!_monitorReader.TryReadState(out var state))
                {
                    _lastRawDebugText = "読み取りエラー: デバイスから状態を取得できませんでした";
                    return;
                }

                var offset = (JoystickOffset)obj.Offset;

                double normalized = 0.0;
                bool digitalPressed = false;

                if (obj.IsAxis)
                {
                    if (JoystickHelper.TryGetAxisValue(state, offset, out int raw))
                    {
                        if (double.IsNaN(_monitorObservedMin) || raw < _monitorObservedMin) _monitorObservedMin = raw;
                        if (double.IsNaN(_monitorObservedMax) || raw > _monitorObservedMax) _monitorObservedMax = raw;

                        double range = _monitorObservedMax - _monitorObservedMin;
                        normalized = range > 0.5 ? (raw - _monitorObservedMin) / range : 0.0;

                        if (_chkInvert.Checked)
                        {
                            normalized = 1.0 - normalized;
                        }

                        normalized = Math.Clamp(normalized, 0.0, 1.0);
                        // しきい値が0%だと「0%以上」は常に真になってしまうため、
                        // 「しきい値を超えたら」(>) で判定する（InputBridgeServiceと同じ基準）。
                        digitalPressed = (normalized * 100.0) > _trkThreshold.Value;

                        _lastRawDebugText = $"生値: {raw}  (観測範囲: {(int)_monitorObservedMin} 〜 {(int)_monitorObservedMax})";
                    }
                    else
                    {
                        _lastRawDebugText = "この軸は読み取れませんでした";
                    }
                }
                else
                {
                    if (JoystickHelper.TryGetButtonValue(state, offset, out bool pressed))
                    {
                        digitalPressed = _chkInvert.Checked ? !pressed : pressed;
                        normalized = digitalPressed ? 1.0 : 0.0;

                        _lastRawDebugText = "ボタン状態: " + (pressed ? "押されている" : "押されていない");
                    }
                    else
                    {
                        _lastRawDebugText = "このボタンは読み取れませんでした";
                    }
                }

                _monitorNormalized = normalized;
                _monitorDigitalPressed = digitalPressed;
            }
            catch (Exception ex)
            {
                _lastRawDebugText = "読み取りエラー: " + ex.Message;
            }
        }

        private void MainForm_Resize(object? sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized)
            {
                Hide();
                ShowInTaskbar = false;
            }
        }

        private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            SaveUiIntoConfig();
            _config.Save();

            // 右上の×ボタンで閉じたときも、タスクトレイに格納せず必ずアプリを終了する。
            // （タスクトレイへ格納したい場合は、最小化ボタン(_)や「起動時にタスクトレイへ格納する」
            // 設定を使う。×ボタンは常に「終了」として扱う。）
            _service?.Stop();
            _service?.Dispose();
            CloseMonitorDevice();
            try { _monitorDirectInput?.Dispose(); } catch { /* ignore */ }
            _monitorDirectInput = null;
            _trayIcon.Visible = false;
        }

        private void ShowFromTray()
        {
            Show();
            ShowInTaskbar = true;
            WindowState = FormWindowState.Normal;
            Activate();
        }

        // =====================================================================
        // デバイス列挙
        // =====================================================================

        private void RefreshDeviceList()
        {
            _devices = JoystickHelper.EnumerateDevices();

            _cboDevice.Items.Clear();
            foreach (var d in _devices)
            {
                _cboDevice.Items.Add(d.InstanceName);
            }

            if (_devices.Count == 0)
            {
                _cboDevice.Items.Add("(デバイスが見つかりません)");
                _cboDevice.SelectedIndex = 0;
                _objects.Clear();
                _cboObject.Items.Clear();
                return;
            }

            int index = 0;
            if (_config.HandbrakeDeviceGuid.HasValue)
            {
                var found = _devices.FindIndex(d => d.InstanceGuid == _config.HandbrakeDeviceGuid.Value);
                if (found >= 0)
                {
                    index = found;
                }
            }

            _cboDevice.SelectedIndex = index;
            RefreshObjectList();
        }

        /// <summary>
        /// 「実機の無線コントローラー」欄の選択肢を作り直す。
        /// 固定のXInputスロット4つに加えて、現在接続されているDirectInputデバイス
        /// （XInputに対応していない汎用/クローン品のコントローラー向け）も列挙して追加する。
        /// サイドブレーキとして選択中のデバイスは、紛らわしいので候補から除外する。
        /// </summary>
        private void RefreshControllerList()
        {
            var previousSelection = _cboXInput.SelectedIndex >= 0 && _cboXInput.SelectedIndex < _controllerSources.Count
                ? _controllerSources[_cboXInput.SelectedIndex]
                : null;

            _controllerSources = new List<ControllerSourceItem>
            {
                new() { Display = "使用しない（サイドブレーキのみ出力）", Mode = RealControllerMode.None },
                new() { Display = "コントローラー 1 (XInputスロット0)", Mode = RealControllerMode.XInput, XInputSlot = 0 },
                new() { Display = "コントローラー 2 (XInputスロット1)", Mode = RealControllerMode.XInput, XInputSlot = 1 },
                new() { Display = "コントローラー 3 (XInputスロット2)", Mode = RealControllerMode.XInput, XInputSlot = 2 },
                new() { Display = "コントローラー 4 (XInputスロット3)", Mode = RealControllerMode.XInput, XInputSlot = 3 },
            };

            var handbrakeGuid = _cboDevice.SelectedIndex >= 0 && _cboDevice.SelectedIndex < _devices.Count
                ? _devices[_cboDevice.SelectedIndex].InstanceGuid
                : (Guid?)null;

            foreach (var d in _devices)
            {
                if (handbrakeGuid.HasValue && d.InstanceGuid == handbrakeGuid.Value)
                {
                    continue; // サイドブレーキとして使っているデバイスは除外
                }

                _controllerSources.Add(new ControllerSourceItem
                {
                    Display = d.InstanceName + " (DirectInput)",
                    Mode = RealControllerMode.DirectInput,
                    DeviceGuid = d.InstanceGuid,
                    DeviceName = d.InstanceName,
                });
            }

            _cboXInput.Items.Clear();
            foreach (var item in _controllerSources)
            {
                _cboXInput.Items.Add(item);
            }

            // 設定に保存されている内容、なければ直前の選択を復元する。
            int restoreIndex = FindControllerSourceIndex(
                _config.ControllerMode, _config.XInputIndex, _config.RealControllerDeviceGuid);
            if (restoreIndex < 0 && previousSelection != null)
            {
                restoreIndex = FindControllerSourceIndex(
                    previousSelection.Mode, previousSelection.XInputSlot, previousSelection.DeviceGuid);
            }

            _cboXInput.SelectedIndex = restoreIndex >= 0 ? restoreIndex : 1;
        }

        private int FindControllerSourceIndex(RealControllerMode mode, int xInputSlot, Guid? deviceGuid)
        {
            for (int i = 0; i < _controllerSources.Count; i++)
            {
                var item = _controllerSources[i];
                if (item.Mode != mode)
                {
                    continue;
                }

                if (mode == RealControllerMode.XInput && item.XInputSlot == xInputSlot)
                {
                    return i;
                }

                if (mode == RealControllerMode.DirectInput && deviceGuid.HasValue && item.DeviceGuid == deviceGuid.Value)
                {
                    return i;
                }

                if (mode == RealControllerMode.None)
                {
                    return i;
                }
            }

            return -1;
        }

        private void RefreshObjectList()
        {
            _cboObject.Items.Clear();
            _objects.Clear();

            if (_cboDevice.SelectedIndex < 0 || _cboDevice.SelectedIndex >= _devices.Count)
            {
                return;
            }

            var device = _devices[_cboDevice.SelectedIndex];

            try
            {
                _objects = JoystickHelper.EnumerateObjects(device.InstanceGuid);
            }
            catch
            {
                _objects = new List<JoystickObjectItem>();
            }

            foreach (var obj in _objects)
            {
                _cboObject.Items.Add(obj.ToString());
            }

            if (_objects.Count > 0)
            {
                int index = 0;
                var found = _objects.FindIndex(o =>
                    o.Offset == _config.ObjectOffset &&
                    o.IsAxis == (_config.InputMode == HandbrakeInputMode.Axis));
                if (found >= 0)
                {
                    index = found;
                }

                _cboObject.SelectedIndex = index;
            }
        }

        // =====================================================================
        // 設定 <-> UI
        // =====================================================================

        private void LoadConfigIntoUi()
        {
            _trkThreshold.Value = Math.Clamp(_config.ThresholdPercent, 0, 100);
            _lblThresholdValue.Text = _trkThreshold.Value + "%";
            _chkInvert.Checked = _config.Invert;

            // 「実機の無線コントローラー」欄は RefreshControllerList() 側で
            // _config の内容から選択状態を復元する（DirectInputデバイスの列挙が必要なため）。

            var targetKeys = TargetDisplayNames.Keys.ToList();
            int targetIndex = targetKeys.IndexOf(_config.Target);
            _cboTarget.SelectedIndex = targetIndex >= 0 ? targetIndex : 0;

            _chkRunAtStartup.Checked = _config.RunAtStartup;
            _chkStartMinimized.Checked = _config.StartMinimized;
            _chkAutoStart.Checked = _config.AutoStartBridge;
        }

        private void SaveUiIntoConfig()
        {
            if (_cboDevice.SelectedIndex >= 0 && _cboDevice.SelectedIndex < _devices.Count)
            {
                var device = _devices[_cboDevice.SelectedIndex];
                _config.HandbrakeDeviceGuid = device.InstanceGuid;
                _config.HandbrakeDeviceName = device.InstanceName;
            }

            if (_cboObject.SelectedIndex >= 0 && _cboObject.SelectedIndex < _objects.Count)
            {
                var obj = _objects[_cboObject.SelectedIndex];
                _config.ObjectOffset = obj.Offset;
                _config.ObjectName = obj.Name;
                _config.InputMode = obj.IsAxis ? HandbrakeInputMode.Axis : HandbrakeInputMode.Button;
            }

            _config.ThresholdPercent = _trkThreshold.Value;
            _config.Invert = _chkInvert.Checked;

            if (_cboXInput.SelectedIndex >= 0 && _cboXInput.SelectedIndex < _controllerSources.Count)
            {
                var source = _controllerSources[_cboXInput.SelectedIndex];
                _config.ControllerMode = source.Mode;
                _config.XInputIndex = source.Mode == RealControllerMode.XInput ? source.XInputSlot : -1;
                _config.RealControllerDeviceGuid = source.Mode == RealControllerMode.DirectInput ? source.DeviceGuid : null;
                _config.RealControllerDeviceName = source.Mode == RealControllerMode.DirectInput ? source.DeviceName : null;
            }

            var targetKeys = TargetDisplayNames.Keys.ToList();
            if (_cboTarget.SelectedIndex >= 0 && _cboTarget.SelectedIndex < targetKeys.Count)
            {
                _config.Target = targetKeys[_cboTarget.SelectedIndex];
            }

            _config.RunAtStartup = _chkRunAtStartup.Checked;
            _config.StartMinimized = _chkStartMinimized.Checked;
            _config.AutoStartBridge = _chkAutoStart.Checked;

            ApplyRunAtStartup(_config.RunAtStartup);
        }

        private static void ApplyRunAtStartup(bool enable)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(StartupRegistryKey, writable: true);
                if (key == null)
                {
                    return;
                }

                if (enable)
                {
                    string exePath = Application.ExecutablePath;
                    key.SetValue(StartupValueName, "\"" + exePath + "\"");
                }
                else
                {
                    if (key.GetValue(StartupValueName) != null)
                    {
                        key.DeleteValue(StartupValueName, throwOnMissingValue: false);
                    }
                }
            }
            catch
            {
                // レジストリ操作に失敗しても致命的ではない
            }
        }

        // =====================================================================
        // ブリッジ開始/停止
        // =====================================================================

        private void ToggleBridge()
        {
            if (_service != null && _service.IsRunning)
            {
                _service.Stop();
                _btnStartStop.Text = "ブリッジを開始";
                _lblStatus.Text = "状態: 停止中";
                _lblStatus.ForeColor = Color.Black;
                _lastPadSnapshot = null;
            }
            else
            {
                TryStartBridge();
            }
        }

        private void TryStartBridge()
        {
            SaveUiIntoConfig();
            _config.Save();

            // サイドブレーキの読み取りは、この監視用ハンドル(_monitorReader)をそのまま
            // InputBridgeService と共有する。開いていなければここで開いておく。
            if (_monitorReader == null)
            {
                OpenMonitorDevice();
            }

            _faultShownThisSession = false;

            _service?.Dispose();
            _service = new InputBridgeService(_config);
            _service.StatusChanged += OnServiceStatusChanged;
            _service.LiveValueChanged += OnLiveValueChanged;
            _service.FaultOccurred += OnServiceFault;
            _service.PadStateChanged += OnPadStateChanged;

            try
            {
                _service.Start(_monitorReader, Handle);
                _btnStartStop.Text = "ブリッジを停止";
                _lblStatus.Text = "状態: 実行中";
                _lblStatus.ForeColor = Color.Green;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    ex.Message,
                    "開始できませんでした",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                _lblStatus.Text = "状態: エラー";
                _lblStatus.ForeColor = Color.Red;
            }
        }

        private void OnServiceStatusChanged(string status)
        {
            // バックグラウンドスレッドから呼ばれるため直接UIを触らない。
            // ライブ表示は _uiTimer 側で定期的に更新するのでここでは何もしない。
        }

        private void OnLiveValueChanged(double normalized, bool digitalPressed)
        {
            _lastNormalized = normalized;
            _lastDigitalPressed = digitalPressed;
        }

        private void OnPadStateChanged(InputBridgeService.PadSnapshot snapshot)
        {
            // バックグラウンドスレッドから呼ばれる。UIには触らず、値を保持するだけにして、
            // 実際の反映は _uiTimer 側の UpdatePadDisplay() でまとめて行う。
            _lastPadSnapshot = snapshot;
        }

        private void UpdatePadDisplay()
        {
            bool running = _service != null && _service.IsRunning;
            var snap = _lastPadSnapshot;

            if (!running || snap == null)
            {
                _lblPadAxes.Text = "(ブリッジ停止中)";
                _lblRealControllerStatus.Text = "";
                foreach (var lbl in _padButtonLabels.Values)
                {
                    lbl.ForeColor = Color.Gray;
                    lbl.BackColor = Color.Transparent;
                }
                return;
            }

            var s = snap.Value;
            _lblPadAxes.Text =
                $"L:({s.LeftThumbX,6},{s.LeftThumbY,6})  R:({s.RightThumbX,6},{s.RightThumbY,6})  LT:{s.LeftTrigger,3}  RT:{s.RightTrigger,3}";

            // 実機コントローラーの認識状況を、joy.cplのように「未接続なら反応しない」と
            // はっきり分かるように表示する。
            switch (s.ControllerMode)
            {
                case RealControllerMode.None:
                    _lblRealControllerStatus.Text = "実機コントローラー: 使用しない設定（サイドブレーキのみ出力）";
                    _lblRealControllerStatus.ForeColor = Color.Gray;
                    break;
                case RealControllerMode.XInput:
                case RealControllerMode.DirectInput:
                    if (s.RealControllerConnected)
                    {
                        _lblRealControllerStatus.Text = "実機コントローラー: 認識中（操作が反映されます）";
                        _lblRealControllerStatus.ForeColor = Color.SeaGreen;
                    }
                    else
                    {
                        _lblRealControllerStatus.Text = "実機コントローラー: 未接続/未認識（サイドブレーキの分のみ出力）";
                        _lblRealControllerStatus.ForeColor = Color.Firebrick;
                    }
                    break;
            }

            // 実機が未接続/未認識のときは、実機側の入力は常にゼロ（InputBridgeService側で保証済み）
            // なので、ここでの表示はそのままでよい。割り当て先だけはサイドブレーキ分の反応が
            // 正しく乗った状態で表示される。
            void SetBtn(string key, bool pressed)
            {
                if (_padButtonLabels.TryGetValue(key, out var lbl))
                {
                    lbl.ForeColor = pressed ? Color.White : Color.Gray;
                    lbl.BackColor = pressed ? Color.OrangeRed : Color.Transparent;
                }
            }

            SetBtn("A", s.A);
            SetBtn("B", s.B);
            SetBtn("X", s.X);
            SetBtn("Y", s.Y);
            SetBtn("LB", s.LeftShoulder);
            SetBtn("RB", s.RightShoulder);
            SetBtn("Back", s.Back);
            SetBtn("Start", s.Start);
            SetBtn("LStick", s.LeftThumb);
            SetBtn("RStick", s.RightThumb);
            SetBtn("↑", s.Up);
            SetBtn("↓", s.Down);
            SetBtn("←", s.Left);
            SetBtn("→", s.Right);
        }

        private bool _faultShownThisSession;

        private void OnServiceFault(Exception ex)
        {
            // バックグラウンドスレッドから呼ばれるため、必ずUIスレッドへ切り替える。
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<Exception>(OnServiceFault), ex); } catch { /* フォーム破棄中など */ }
                return;
            }

            System.Diagnostics.Debug.WriteLine("BrakeBridge fault: " + ex);

            // 調査用: 発生した例外の詳細をファイルにも記録しておく
            // (%AppData%\BrakeBridge\lastfault.log)。
            try
            {
                var dir = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BrakeBridge");
                System.IO.Directory.CreateDirectory(dir);
                var path = System.IO.Path.Combine(dir, "lastfault.log");
                System.IO.File.AppendAllText(path,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]\n{ex}\n\n");
            }
            catch { /* ログ書き込みに失敗しても致命的ではない */ }

            // 同じセッション中に何度も表示されると邪魔なので、最初の1回だけダイアログで知らせる。
            if (!_faultShownThisSession)
            {
                _faultShownThisSession = true;
                MessageBox.Show(
                    this,
                    "ブリッジ動作中にエラーが発生しました（このセッションで最初の1回のみ表示）。\n" +
                    "詳細は %AppData%\\BrakeBridge\\lastfault.log にも記録されています。\n\n" +
                    ex,
                    "ブリッジエラー（調査用）",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        private void UpdateLiveDisplay()
        {
            // 「生値(デバッグ)」欄は、ブリッジの実行中/停止に関わらず常に監視用デバイスの
            // 生の読み取り結果を表示する（実際にブリッジが送っている値と一致するとは限らないが、
            // デバイスがそもそも反応しているかどうかの確認に使える）。
            PollMonitorDevice();

            bool running = _service != null && _service.IsRunning;

            // 「現在値」バー/ON-OFF表示は、実行中はブリッジが実際に送信している値を、
            // 停止中は監視用デバイスの値を表示する。
            double normalized = running ? _lastNormalized : _monitorNormalized;
            bool digitalPressed = running ? _lastDigitalPressed : _monitorDigitalPressed;

            int percent = (int)Math.Round(Math.Clamp(normalized, 0, 1) * 100.0);
            _pbLive.Value = Math.Clamp(percent, _pbLive.Minimum, _pbLive.Maximum);
            _lblLiveDigital.Text = digitalPressed ? "ON" : "OFF";
            _lblLiveDigital.ForeColor = digitalPressed ? Color.OrangeRed : Color.Gray;
            _lblRawDebug.Text = _lastRawDebugText;

            UpdatePadDisplay();
        }
    }
}
