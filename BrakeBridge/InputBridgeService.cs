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

        private double _observedMin = double.NaN;
        private double _observedMax = double.NaN;

        /// <summary>状態文字列が変わったときに通知される（UIスレッド外から呼ばれるので Invoke が必要）</summary>
        public event Action<string>? StatusChanged;

        /// <summary>サイドブレーキの現在値(0.0-1.0に正規化)とデジタル判定結果の通知</summary>
        public event Action<double, bool>? LiveValueChanged;

        /// <summary>回復不能なエラーが発生しループが停止したときの通知</summary>
        public event Action<Exception>? FaultOccurred;

        public bool IsRunning => _running;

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
        public void Start(SharedJoystickReader? handbrakeReader)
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

            if (_config.XInputIndex >= 0 && _config.XInputIndex <= 3)
            {
                var realController = new Controller((UserIndex)_config.XInputIndex);
                if (realController.IsConnected)
                {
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

            // ---- 3. 仮想パッドへ実機コントローラーの内容をそのまま反映 ----
            _pad.SetAxisValue(Xbox360Axis.LeftThumbX, lx);
            _pad.SetAxisValue(Xbox360Axis.LeftThumbY, ly);
            _pad.SetAxisValue(Xbox360Axis.RightThumbX, rx);
            _pad.SetAxisValue(Xbox360Axis.RightThumbY, ry);
            _pad.SetSliderValue(Xbox360Slider.LeftTrigger, lt);
            _pad.SetSliderValue(Xbox360Slider.RightTrigger, rt);

            _pad.SetButtonState(Xbox360Button.A, realA);
            _pad.SetButtonState(Xbox360Button.B, realB);
            _pad.SetButtonState(Xbox360Button.X, realX);
            _pad.SetButtonState(Xbox360Button.Y, realY);
            _pad.SetButtonState(Xbox360Button.LeftShoulder, realLb);
            _pad.SetButtonState(Xbox360Button.RightShoulder, realRb);
            _pad.SetButtonState(Xbox360Button.Start, realStart);
            _pad.SetButtonState(Xbox360Button.Back, realBack);
            _pad.SetButtonState(Xbox360Button.LeftThumb, realLThumb);
            _pad.SetButtonState(Xbox360Button.RightThumb, realRThumb);
            _pad.SetButtonState(Xbox360Button.Up, dUp);
            _pad.SetButtonState(Xbox360Button.Down, dDown);
            _pad.SetButtonState(Xbox360Button.Left, dLeft);
            _pad.SetButtonState(Xbox360Button.Right, dRight);

            // ---- 4. サイドブレーキの信号を、指定したボタン/トリガーに上書き合成する ----
            // ボタン系は「実機の入力 OR サイドブレーキ」なので、手でボタンを押すことでも従来通り動作する。
            // トリガー系は大きい方の値を採用する。
            switch (_config.Target)
            {
                case VirtualTargetButton.A:
                    _pad.SetButtonState(Xbox360Button.A, realA || digitalPressed);
                    break;
                case VirtualTargetButton.B:
                    _pad.SetButtonState(Xbox360Button.B, realB || digitalPressed);
                    break;
                case VirtualTargetButton.X:
                    _pad.SetButtonState(Xbox360Button.X, realX || digitalPressed);
                    break;
                case VirtualTargetButton.Y:
                    _pad.SetButtonState(Xbox360Button.Y, realY || digitalPressed);
                    break;
                case VirtualTargetButton.LeftShoulder:
                    _pad.SetButtonState(Xbox360Button.LeftShoulder, realLb || digitalPressed);
                    break;
                case VirtualTargetButton.RightShoulder:
                    _pad.SetButtonState(Xbox360Button.RightShoulder, realRb || digitalPressed);
                    break;
                case VirtualTargetButton.Start:
                    _pad.SetButtonState(Xbox360Button.Start, realStart || digitalPressed);
                    break;
                case VirtualTargetButton.Back:
                    _pad.SetButtonState(Xbox360Button.Back, realBack || digitalPressed);
                    break;
                case VirtualTargetButton.LeftThumb:
                    _pad.SetButtonState(Xbox360Button.LeftThumb, realLThumb || digitalPressed);
                    break;
                case VirtualTargetButton.RightThumb:
                    _pad.SetButtonState(Xbox360Button.RightThumb, realRThumb || digitalPressed);
                    break;
                case VirtualTargetButton.LeftTrigger:
                    _pad.SetSliderValue(Xbox360Slider.LeftTrigger, (byte)Math.Max(lt, (byte)(normalized * 255)));
                    break;
                case VirtualTargetButton.RightTrigger:
                    _pad.SetSliderValue(Xbox360Slider.RightTrigger, (byte)Math.Max(rt, (byte)(normalized * 255)));
                    break;

                // ---- スティックを片方向へアナログに押し込む割り当て ----
                // 実機側の入力(lx/ly/rx/ry)と比べて、より大きく倒れている方を採用する
                // （実機のスティック操作でも従来通り動作するようにするため）。
                case VirtualTargetButton.LeftStickUp:
                    _pad.SetAxisValue(Xbox360Axis.LeftThumbY, CombinePositiveAxis(ly, normalized));
                    break;
                case VirtualTargetButton.LeftStickDown:
                    _pad.SetAxisValue(Xbox360Axis.LeftThumbY, CombineNegativeAxis(ly, normalized));
                    break;
                case VirtualTargetButton.LeftStickLeft:
                    _pad.SetAxisValue(Xbox360Axis.LeftThumbX, CombineNegativeAxis(lx, normalized));
                    break;
                case VirtualTargetButton.LeftStickRight:
                    _pad.SetAxisValue(Xbox360Axis.LeftThumbX, CombinePositiveAxis(lx, normalized));
                    break;
                case VirtualTargetButton.RightStickUp:
                    _pad.SetAxisValue(Xbox360Axis.RightThumbY, CombinePositiveAxis(ry, normalized));
                    break;
                case VirtualTargetButton.RightStickDown:
                    _pad.SetAxisValue(Xbox360Axis.RightThumbY, CombineNegativeAxis(ry, normalized));
                    break;
                case VirtualTargetButton.RightStickLeft:
                    _pad.SetAxisValue(Xbox360Axis.RightThumbX, CombineNegativeAxis(rx, normalized));
                    break;
                case VirtualTargetButton.RightStickRight:
                    _pad.SetAxisValue(Xbox360Axis.RightThumbX, CombinePositiveAxis(rx, normalized));
                    break;
            }

            _pad.SubmitReport();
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
