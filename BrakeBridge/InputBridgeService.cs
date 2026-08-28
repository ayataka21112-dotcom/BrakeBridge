using System;
using System.Threading;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Exceptions;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using SharpDX.DirectInput;
using SharpDX.XInput;

namespace BrakeBridge
{
    /// <summary>
    /// サイドブレーキ(DirectInput)と実機の無線Xboxコントローラー(XInput)を読み取り、
    /// 両方を合成した「仮想Xbox360コントローラー」(ViGEmBus)として出力し続けるサービス。
    ///
    /// ゲーム側は仮想コントローラー1つだけを見ればよいので、
    /// 「サイドブレーキの信号を無線コントローラーの特定ボタンとして割り当てる」ことができる。
    /// </summary>
    public sealed class InputBridgeService : IDisposable
    {
        private readonly AppConfig _config;

        private Thread? _thread;
        private volatile bool _running;

        private ViGEmClient? _client;
        private IXbox360Controller? _pad;

        // サイドブレーキの読み取りは、MainForm側が既に開いている監視用ハンドルを
        // 共有して使う（このクラス自身では別のハンドルを新規に開かない）。
        // 一部のデバイスは同じ物理デバイスへの二重接続を正しく扱えないため。
        private SharedJoystickReader? _handbrakeReader;

        // 実機の無線コントローラーをDirectInput経由で読む場合に使うハンドル
        // （XInputに対応していないクローン/汎用品向け。ここは他と共有せず、このクラスが専有する）。
        private DirectInput? _realControllerDirectInput;
        private Joystick? _realControllerJoystick;

        private double _observedMin = double.NaN;
        private double _observedMax = double.NaN;

        /// <summary>状態文字列が変わったときに通知される（UIスレッド外から呼ばれるので Invoke が必要）</summary>
        public event Action<string>? StatusChanged;

        /// <summary>サイドブレーキの現在値(0.0-1.0に正規化)とデジタル判定結果の通知</summary>
        public event Action<double, bool>? LiveValueChanged;

        /// <summary>回復不能なエラーが発生しループが停止したときの通知</summary>
        public event Action<Exception>? FaultOccurred;

        /// <summary>
        /// 実際に仮想コントローラーへ送信した最終的な値の通知（デバッグ/確認用）。
        /// joy.cplやゲームを開かなくても、BrakeBridgeのUI上で「今何を送っているか」を確認できるようにするためのもの。
        /// バックグラウンドスレッドから呼ばれるのでUIを直接触らないこと。
        /// </summary>
        public event Action<PadSnapshot>? PadStateChanged;

        public bool IsRunning => _running;

        /// <summary>
        /// 仮想コントローラーへ実際に送信した最終的な状態のスナップショット。
        /// </summary>
        public readonly struct PadSnapshot
        {
            public short LeftThumbX { get; init; }
            public short LeftThumbY { get; init; }
            public short RightThumbX { get; init; }
            public short RightThumbY { get; init; }
            public byte LeftTrigger { get; init; }
            public byte RightTrigger { get; init; }
            public bool A { get; init; }
            public bool B { get; init; }
            public bool X { get; init; }
            public bool Y { get; init; }
            public bool LeftShoulder { get; init; }
            public bool RightShoulder { get; init; }
            public bool Start { get; init; }
            public bool Back { get; init; }
            public bool LeftThumb { get; init; }
            public bool RightThumb { get; init; }
            public bool Up { get; init; }
            public bool Down { get; init; }
            public bool Left { get; init; }
            public bool Right { get; init; }

            /// <summary>
            /// 実機コントローラーが選択されていて、かつ実際に認識/接続されているかどうか。
            /// falseのときはボタン/軸の値は常にゼロ（実機からの寄与なし）。
            /// </summary>
            public bool RealControllerConnected { get; init; }

            /// <summary>実機コントローラーの読み取り方式（None/XInput/DirectInput）</summary>
            public RealControllerMode ControllerMode { get; init; }
        }

        public InputBridgeService(AppConfig config)
        {
            _config = config;
        }

        /// <summary>
        /// ブリッジを開始する。
        /// </summary>
        /// <param name="handbrakeReader">
        /// サイドブレーキ読み取り用の共有ハンドル（MainForm側の監視用ハンドルをそのまま渡す）。
        /// null の場合はサイドブレーキ側の入力なしで、実機コントローラーの中継のみ行う。
        /// </param>
        /// <param name="ownerWindowHandle">
        /// ControllerMode = DirectInput のとき、実機コントローラーをDirectInputで開くために必要な
        /// オーナーウィンドウのハンドル（MainFormのHandle）。XInputのみ使う場合は不要（IntPtr.Zeroで可）。
        /// </param>
        public void Start(SharedJoystickReader? handbrakeReader, IntPtr ownerWindowHandle = default)
        {
            if (_running)
            {
                return;
            }

            try
            {
                _client = new ViGEmClient();
            }
            catch (VigemBusNotFoundException ex)
            {
                throw new InvalidOperationException(
                    "ViGEmBus ドライバが見つかりません。先にドライバをインストールしてください。\n" +
                    "https://github.com/nefarius/ViGEmBus/releases", ex);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("ViGEmBus への接続に失敗しました: " + ex.Message, ex);
            }

            try
            {
                _pad = _client.CreateXbox360Controller();
                _pad.AutoSubmitReport = false;
                _pad.Connect();
            }
            catch (Exception ex)
            {
                Cleanup();
                throw new InvalidOperationException("仮想コントローラーの作成に失敗しました: " + ex.Message, ex);
            }

            _handbrakeReader = handbrakeReader;

            if (_config.ControllerMode == RealControllerMode.DirectInput && _config.RealControllerDeviceGuid.HasValue)
            {
                try
                {
                    _realControllerDirectInput = new DirectInput();
                    _realControllerJoystick = new Joystick(_realControllerDirectInput, _config.RealControllerDeviceGuid.Value);
                    _realControllerJoystick.Properties.BufferSize = 128;
                    _realControllerJoystick.SetCooperativeLevel(
                        ownerWindowHandle,
                        CooperativeLevel.NonExclusive | CooperativeLevel.Background);
                    _realControllerJoystick.Acquire();
                }
                catch (Exception ex)
                {
                    Cleanup();
                    throw new InvalidOperationException(
                        "実機コントローラー(DirectInput)への接続に失敗しました: " + ex.Message, ex);
                }
            }

            _observedMin = double.NaN;
            _observedMax = double.NaN;

            _running = true;
            _thread = new Thread(Loop)
            {
                IsBackground = true,
                Name = "BrakeBridge-Loop",
                Priority = ThreadPriority.AboveNormal,
            };
            _thread.Start();

            StatusChanged?.Invoke("実行中");
        }

        public void Stop()
        {
            if (!_running)
            {
                return;
            }

            _running = false;
            _thread?.Join(1000);
            _thread = null;

            Cleanup();
            StatusChanged?.Invoke("停止中");
        }

        private void Cleanup()
        {
            try { _pad?.Disconnect(); } catch { /* ignore */ }
            _pad = null;

            try { _client?.Dispose(); } catch { /* ignore */ }
            _client = null;

            // _handbrakeReader は MainForm 側が所有しているハンドルなので、
            // ここでは参照を外すだけで Dispose はしない。
            _handbrakeReader = null;

            // 実機コントローラー用のDirectInputハンドルは、このクラスが自分で開いたものなので
            // 自分でDispose/Unacquireする。
            try { _realControllerJoystick?.Unacquire(); } catch { /* ignore */ }
            try { _realControllerJoystick?.Dispose(); } catch { /* ignore */ }
            _realControllerJoystick = null;

            try { _realControllerDirectInput?.Dispose(); } catch { /* ignore */ }
            _realControllerDirectInput = null;
        }

        private void Loop()
        {
            while (_running)
            {
                try
                {
                    Tick();
                }
                catch (Exception ex)
                {
                    // デバイスの一時的な切断などはループを止めずに継続する。
                    // 連続的な致命的エラーの場合は呼び出し側に通知する。
                    FaultOccurred?.Invoke(ex);
                }

                Thread.Sleep(4); // 約250Hz
            }
        }

        private void Tick()
        {
            if (_pad == null)
            {
                return;
            }

            // ---- 1. 実機の無線コントローラーを読み取り、そのまま仮想パッドへ渡す ----
            bool realA = false, realB = false, realX = false, realY = false;
            bool realLb = false, realRb = false, realStart = false, realBack = false;
            bool realLThumb = false, realRThumb = false;
            bool dUp = false, dDown = false, dLeft = false, dRight = false;
            short lx = 0, ly = 0, rx = 0, ry = 0;
            byte lt = 0, rt = 0;

            // 実機コントローラーが「選択されていて、かつ実際に認識/接続されている」かどうか。
            // BrakeBridgeのUI上で「未接続」の状態をはっきり見せるために使う
            // （選択されていない/認識できていないときは、UI側で反応させない）。
            bool realControllerConnected = false;

            if (_config.ControllerMode == RealControllerMode.XInput
                && _config.XInputIndex >= 0 && _config.XInputIndex <= 3)
            {
                var realController = new Controller((UserIndex)_config.XInputIndex);
                if (realController.IsConnected)
                {
                    realControllerConnected = true;
                    var state = realController.GetState();
                    var gp = state.Gamepad;

                    lx = gp.LeftThumbX;
                    ly = gp.LeftThumbY;
                    rx = gp.RightThumbX;
                    ry = gp.RightThumbY;
                    lt = gp.LeftTrigger;
                    rt = gp.RightTrigger;

                    var b = gp.Buttons;
                    realA = (b & GamepadButtonFlags.A) != 0;
                    realB = (b & GamepadButtonFlags.B) != 0;
                    realX = (b & GamepadButtonFlags.X) != 0;
                    realY = (b & GamepadButtonFlags.Y) != 0;
                    realLb = (b & GamepadButtonFlags.LeftShoulder) != 0;
                    realRb = (b & GamepadButtonFlags.RightShoulder) != 0;
                    realStart = (b & GamepadButtonFlags.Start) != 0;
                    realBack = (b & GamepadButtonFlags.Back) != 0;
                    realLThumb = (b & GamepadButtonFlags.LeftThumb) != 0;
                    realRThumb = (b & GamepadButtonFlags.RightThumb) != 0;
                    dUp = (b & GamepadButtonFlags.DPadUp) != 0;
                    dDown = (b & GamepadButtonFlags.DPadDown) != 0;
                    dLeft = (b & GamepadButtonFlags.DPadLeft) != 0;
                    dRight = (b & GamepadButtonFlags.DPadRight) != 0;
                }
            }
            else if (_config.ControllerMode == RealControllerMode.DirectInput && _realControllerJoystick != null)
            {
                // XInputに対応していない汎用/クローン品の無線コントローラー向け。
                // DirectInputで直接読み取り、Xbox360互換の標準的な並びとしてマッピングする。
                try
                {
                    _realControllerJoystick.Poll();
                    var rstate = _realControllerJoystick.GetCurrentState();

                    JoystickHelper.MapXbox360StyleState(
                        rstate,
                        out lx, out ly, out rx, out ry,
                        out lt, out rt,
                        out realA, out realB, out realX, out realY,
                        out realLb, out realRb,
                        out realBack, out realStart,
                        out realLThumb, out realRThumb,
                        out dUp, out dDown, out dLeft, out dRight);

                    realControllerConnected = true;
                }
                catch
                {
                    // 読み取りに失敗した場合は「未接続」扱いにして「入力なし」のまま継続する。
                }
            }

            // 実機コントローラーのスティック軸に小さなデッドゾーンをかける。
            // 安価な汎用/クローン品コントローラーは、触っていなくても軸の値がわずかにドリフト/
            // ノイズすることがあり、これがゲーム側の「入力自動検出」を誤動作させる
            // （例: サイドブレーキを右スティック下に割り当てているのに、Xのわずかなブレを
            // ゲームが拾って「左右」として検出してしまう）ことがあるため。
            const short StickDeadzone = 2500;
            lx = ApplyDeadzone(lx, StickDeadzone);
            ly = ApplyDeadzone(ly, StickDeadzone);
            rx = ApplyDeadzone(rx, StickDeadzone);
            ry = ApplyDeadzone(ry, StickDeadzone);

            // ---- 2. サイドブレーキを読み取る ----
            double normalized = 0.0;
            bool digitalPressed = false;

            if (_handbrakeReader != null && _handbrakeReader.TryReadState(out var hbState))
            {
                var offset = (JoystickOffset)_config.ObjectOffset;

                if (_config.InputMode == HandbrakeInputMode.Axis)
                {
                    if (JoystickHelper.TryGetAxisValue(hbState, offset, out int raw))
                    {
                        // 実際の生値の範囲がデバイスによって異なるため、
                        // 動作中に観測した最小値・最大値を使って自動的に 0.0-1.0 へ正規化する。
                        if (double.IsNaN(_observedMin) || raw < _observedMin) _observedMin = raw;
                        if (double.IsNaN(_observedMax) || raw > _observedMax) _observedMax = raw;

                        double range = _observedMax - _observedMin;
                        normalized = range > 0.5 ? (raw - _observedMin) / range : 0.0;

                        if (_config.Invert)
                        {
                            normalized = 1.0 - normalized;
                        }

                        normalized = Math.Clamp(normalized, 0.0, 1.0);
                        // しきい値が0%だと「0%以上」は常に真になってしまうため、
                        // 「しきい値を超えたら」(>) で判定する（境界のみ厳密に扱う）。
                        digitalPressed = (normalized * 100.0) > _config.ThresholdPercent;
                    }
                }
                else
                {
                    if (JoystickHelper.TryGetButtonValue(hbState, offset, out bool pressed))
                    {
                        digitalPressed = _config.Invert ? !pressed : pressed;
                        normalized = digitalPressed ? 1.0 : 0.0;
                    }
                }
            }

            LiveValueChanged?.Invoke(normalized, digitalPressed);

            // ---- 3. 実機コントローラーの内容を初期値として使う ----
            short outLx = lx, outLy = ly, outRx = rx, outRy = ry;
            byte outLt = lt, outRt = rt;
            bool outA = realA, outB = realB, outX = realX, outY = realY;
            bool outLb = realLb, outRb = realRb, outStart = realStart, outBack = realBack;
            bool outLThumb = realLThumb, outRThumb = realRThumb;
            bool outUp = dUp, outDown = dDown, outLeft = dLeft, outRight = dRight;

            // ---- 4. サイドブレーキの信号を、指定したボタン/トリガーに上書き合成する ----
            // ボタン系は「実機の入力 OR サイドブレーキ」なので、手でボタンを押すことでも従来通り動作する。
            // トリガー系は大きい方の値を採用する。
            switch (_config.Target)
            {
                case VirtualTargetButton.A:
                    outA = realA || digitalPressed;
                    break;
                case VirtualTargetButton.B:
                    outB = realB || digitalPressed;
                    break;
                case VirtualTargetButton.X:
                    outX = realX || digitalPressed;
                    break;
                case VirtualTargetButton.Y:
                    outY = realY || digitalPressed;
                    break;
                case VirtualTargetButton.LeftShoulder:
                    outLb = realLb || digitalPressed;
                    break;
                case VirtualTargetButton.RightShoulder:
                    outRb = realRb || digitalPressed;
                    break;
                case VirtualTargetButton.Start:
                    outStart = realStart || digitalPressed;
                    break;
                case VirtualTargetButton.Back:
                    outBack = realBack || digitalPressed;
                    break;
                case VirtualTargetButton.LeftThumb:
                    outLThumb = realLThumb || digitalPressed;
                    break;
                case VirtualTargetButton.RightThumb:
                    outRThumb = realRThumb || digitalPressed;
                    break;
                case VirtualTargetButton.LeftTrigger:
                    outLt = (byte)Math.Max(lt, (byte)(normalized * 255));
                    break;
                case VirtualTargetButton.RightTrigger:
                    outRt = (byte)Math.Max(rt, (byte)(normalized * 255));
                    break;

                // ---- スティックを片方向へアナログに押し込む割り当て ----
                // 実機側の入力(lx/ly/rx/ry)と比べて、より大きく倒れている方を採用する
                // （実機のスティック操作でも従来通り動作するようにするため）。
                case VirtualTargetButton.LeftStickUp:
                    outLy = CombinePositiveAxis(ly, normalized);
                    break;
                case VirtualTargetButton.LeftStickDown:
                    outLy = CombineNegativeAxis(ly, normalized);
                    break;
                case VirtualTargetButton.LeftStickLeft:
                    outLx = CombineNegativeAxis(lx, normalized);
                    break;
                case VirtualTargetButton.LeftStickRight:
                    outLx = CombinePositiveAxis(lx, normalized);
                    break;
                case VirtualTargetButton.RightStickUp:
                    outRy = CombinePositiveAxis(ry, normalized);
                    break;
                case VirtualTargetButton.RightStickDown:
                    outRy = CombineNegativeAxis(ry, normalized);
                    break;
                case VirtualTargetButton.RightStickLeft:
                    outRx = CombineNegativeAxis(rx, normalized);
                    break;
                case VirtualTargetButton.RightStickRight:
                    outRx = CombinePositiveAxis(rx, normalized);
                    break;
            }

            // ---- 5. 仮想パッドへ最終的な値を反映 ----
            _pad.SetAxisValue(Xbox360Axis.LeftThumbX, outLx);
            _pad.SetAxisValue(Xbox360Axis.LeftThumbY, outLy);
            _pad.SetAxisValue(Xbox360Axis.RightThumbX, outRx);
            _pad.SetAxisValue(Xbox360Axis.RightThumbY, outRy);
            _pad.SetSliderValue(Xbox360Slider.LeftTrigger, outLt);
            _pad.SetSliderValue(Xbox360Slider.RightTrigger, outRt);

            _pad.SetButtonState(Xbox360Button.A, outA);
            _pad.SetButtonState(Xbox360Button.B, outB);
            _pad.SetButtonState(Xbox360Button.X, outX);
            _pad.SetButtonState(Xbox360Button.Y, outY);
            _pad.SetButtonState(Xbox360Button.LeftShoulder, outLb);
            _pad.SetButtonState(Xbox360Button.RightShoulder, outRb);
            _pad.SetButtonState(Xbox360Button.Start, outStart);
            _pad.SetButtonState(Xbox360Button.Back, outBack);
            _pad.SetButtonState(Xbox360Button.LeftThumb, outLThumb);
            _pad.SetButtonState(Xbox360Button.RightThumb, outRThumb);
            _pad.SetButtonState(Xbox360Button.Up, outUp);
            _pad.SetButtonState(Xbox360Button.Down, outDown);
            _pad.SetButtonState(Xbox360Button.Left, outLeft);
            _pad.SetButtonState(Xbox360Button.Right, outRight);

            // BrakeBridgeのUIから「実際に今何を送っているか」を確認できるようにするための通知。
            // joy.cplはXInputクラスの仮想デバイスに対して表示が更新されないことがあるため、
            // アプリ自身が今まさに送信した値をそのまま見せることで、より確実な確認手段にする。
            PadStateChanged?.Invoke(new PadSnapshot
            {
                LeftThumbX = outLx,
                LeftThumbY = outLy,
                RightThumbX = outRx,
                RightThumbY = outRy,
                LeftTrigger = outLt,
                RightTrigger = outRt,
                A = outA,
                B = outB,
                X = outX,
                Y = outY,
                LeftShoulder = outLb,
                RightShoulder = outRb,
                Start = outStart,
                Back = outBack,
                LeftThumb = outLThumb,
                RightThumb = outRThumb,
                Up = outUp,
                Down = outDown,
                Left = outLeft,
                Right = outRight,
                RealControllerConnected = realControllerConnected,
                ControllerMode = _config.ControllerMode,
            });

            _pad.SubmitReport();
        }

        /// <summary>
        /// 中央付近の小さな値を0に丸める（デッドゾーン）。
        /// ドリフト/ノイズのある安価なコントローラーで、触っていない軸に微小な値が
        /// 乗ったままゲーム側に伝わってしまうのを防ぐ。
        /// </summary>
        private static short ApplyDeadzone(short value, short threshold)
        {
            return Math.Abs((int)value) <= threshold ? (short)0 : value;
        }

        /// <summary>
        /// 現在のスティック軸の値(short)と、サイドブレーキの正規化値(0.0-1.0)を比べて、
        /// より大きく「正方向(右/上)」に倒れている方を採用する。
        /// </summary>
        private static short CombinePositiveAxis(short current, double normalized)
        {
            int desired = (int)Math.Round(Math.Clamp(normalized, 0.0, 1.0) * short.MaxValue);
            return (short)Math.Max(current, desired);
        }

        /// <summary>
        /// 現在のスティック軸の値(short)と、サイドブレーキの正規化値(0.0-1.0)を比べて、
        /// より大きく「負方向(左/下)」に倒れている方を採用する。
        /// </summary>
        private static short CombineNegativeAxis(short current, double normalized)
        {
            int desired = -(int)Math.Round(Math.Clamp(normalized, 0.0, 1.0) * 32768.0);
            return (short)Math.Min(current, desired);
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
