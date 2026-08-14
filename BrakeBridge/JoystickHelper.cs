using System;
using System.Collections.Generic;
using System.Linq;
using SharpDX.DirectInput;

namespace BrakeBridge
{
    /// <summary>
    /// 選択したデバイスオブジェクト（軸またはボタン）の情報。ComboBox の項目として使用する。
    /// </summary>
    public class JoystickObjectItem
    {
        public string Name { get; }
        public int Offset { get; }
        public bool IsAxis { get; }

        public JoystickObjectItem(string name, int offset, bool isAxis)
        {
            Name = name;
            Offset = offset;
            IsAxis = isAxis;
        }

        public override string ToString()
        {
            return (IsAxis ? "[軸] " : "[ボタン] ") + Name;
        }
    }

    /// <summary>
    /// DirectInput 経由でゲームコントローラー（サイドブレーキ機器など）を列挙・読み取るためのヘルパー。
    /// </summary>
    public static class JoystickHelper
    {
        /// <summary>
        /// 現在PCに接続されているゲームコントローラー系のDirectInputデバイス一覧を取得する。
        /// サイドブレーキ機器はメーカーによって Joystick / Gamepad / Driving など
        /// 様々な具体的タイプとして認識されるため、まず「ゲームコントローラー」クラス全体
        /// (DeviceClass.GameControl) を丸ごと列挙する。これは Joystick/Gamepad/Driving/
        /// Flight/1stPerson/Supplemental はもちろん、それ以外の一般的なUSB HIDコントローラー
        /// （安価なハンドブレーキ製品や自作Arduino機器など、はっきりした具体的タイプを
        /// 名乗らないデバイス）も含む、最も取りこぼしの少ない列挙方法。
        /// 念のため、具体的なDeviceType指定での列挙結果も合わせて重複排除しつつ統合する。
        /// </summary>
        public static List<DeviceInstance> EnumerateDevices()
        {
            using var directInput = new DirectInput();

            var result = new List<DeviceInstance>();
            var seen = new HashSet<Guid>();

            void AddAll(IList<DeviceInstance> devices)
            {
                foreach (var device in devices)
                {
                    if (seen.Add(device.InstanceGuid))
                    {
                        result.Add(device);
                    }
                }
            }

            // メイン: ゲームコントローラークラス全体（最も広くカバーする）
            AddAll(directInput.GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly));

            // 念のための補完（クラス指定で漏れる環境がある場合への保険）
            var deviceTypes = new[]
            {
                SharpDX.DirectInput.DeviceType.Joystick,
                SharpDX.DirectInput.DeviceType.Gamepad,
                SharpDX.DirectInput.DeviceType.Driving,
                SharpDX.DirectInput.DeviceType.Flight,
                SharpDX.DirectInput.DeviceType.FirstPerson,
                SharpDX.DirectInput.DeviceType.Supplemental,
            };

            foreach (var type in deviceTypes)
            {
                AddAll(directInput.GetDevices(type, DeviceEnumerationFlags.AttachedOnly));
            }

            return result;
        }

        /// <summary>
        /// 指定したデバイスが持つ軸・ボタンの一覧を取得する。
        /// </summary>
        public static List<JoystickObjectItem> EnumerateObjects(Guid deviceGuid)
        {
            var result = new List<JoystickObjectItem>();

            using var directInput = new DirectInput();
            using var joystick = new Joystick(directInput, deviceGuid);

            foreach (var obj in joystick.GetObjects(DeviceObjectTypeFlags.Axis))
            {
                if (IsSupportedAxisOffset((JoystickOffset)obj.Offset))
                {
                    result.Add(new JoystickObjectItem(obj.Name, obj.Offset, true));
                }
            }

            foreach (var obj in joystick.GetObjects(DeviceObjectTypeFlags.Button))
            {
                result.Add(new JoystickObjectItem(obj.Name, obj.Offset, false));
            }

            return result;
        }

        /// <summary>
        /// このアプリが値を読み取れる軸オフセットかどうか
        /// </summary>
        public static bool IsSupportedAxisOffset(JoystickOffset offset)
        {
            switch (offset)
            {
                case JoystickOffset.X:
                case JoystickOffset.Y:
                case JoystickOffset.Z:
                case JoystickOffset.RotationX:
                case JoystickOffset.RotationY:
                case JoystickOffset.RotationZ:
                case JoystickOffset.Sliders0:
                case JoystickOffset.Sliders1:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// JoystickState から指定オフセットの軸の生値を取得する。
        /// </summary>
        public static bool TryGetAxisValue(JoystickState state, JoystickOffset offset, out int value)
        {
            switch (offset)
            {
                case JoystickOffset.X:
                    value = state.X;
                    return true;
                case JoystickOffset.Y:
                    value = state.Y;
                    return true;
                case JoystickOffset.Z:
                    value = state.Z;
                    return true;
                case JoystickOffset.RotationX:
                    value = state.RotationX;
                    return true;
                case JoystickOffset.RotationY:
                    value = state.RotationY;
                    return true;
                case JoystickOffset.RotationZ:
                    value = state.RotationZ;
                    return true;
                case JoystickOffset.Sliders0:
                    value = state.Sliders != null && state.Sliders.Length > 0 ? state.Sliders[0] : 0;
                    return true;
                case JoystickOffset.Sliders1:
                    value = state.Sliders != null && state.Sliders.Length > 1 ? state.Sliders[1] : 0;
                    return true;
                default:
                    value = 0;
                    return false;
            }
        }

        /// <summary>
        /// JoystickState から指定オフセットのボタンの状態を取得する。
        /// </summary>
        public static bool TryGetButtonValue(JoystickState state, JoystickOffset offset, out bool pressed)
        {
            int index = (int)offset - (int)JoystickOffset.Buttons0;
            if (index >= 0 && state.Buttons != null && index < state.Buttons.Length)
            {
                pressed = state.Buttons[index];
                return true;
            }

            pressed = false;
            return false;
        }
    }
}
