using System;
using SharpDX.DirectInput;

namespace BrakeBridge
{
    /// <summary>
    /// 1つの DirectInput Joystick ハンドルを、UIスレッド（ライブ表示用の監視ポーリング）と
    /// ブリッジの背景スレッド（InputBridgeService）の両方から安全に共有して読み取るための
    /// 薄いラッパー。
    ///
    /// 同じデバイスに対して2つの独立したハンドルを別々に Acquire すると、
    /// 一部の非標準的なUSB HIDスタック（自作Arduino機器など）では正しく同時動作せず、
    /// 片方が正常に読めなくなることがある。そのため、ハンドルは1つだけ開き、
    /// このクラス経由で全員がそれを共有する。
    /// </summary>
    public sealed class SharedJoystickReader
    {
        private readonly Joystick _joystick;
        private readonly object _lock = new();

        public SharedJoystickReader(Joystick joystick)
        {
            _joystick = joystick ?? throw new ArgumentNullException(nameof(joystick));
        }

        /// <summary>
        /// デバイスの最新状態を読み取る。呼び出しはスレッドセーフ。
        /// </summary>
        public bool TryReadState(out JoystickState state)
        {
            lock (_lock)
            {
                try
                {
                    _joystick.Poll();
                    state = _joystick.GetCurrentState();
                    return true;
                }
                catch
                {
                    state = default!;
                    return false;
                }
            }
        }
    }
}
