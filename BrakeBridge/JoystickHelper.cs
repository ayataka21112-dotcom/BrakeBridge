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

        /// <summary>
        /// XInputに対応していない汎用/クローン品の無線コントローラーを、DirectInput経由で
        /// 直接読み取るためのマッピング。
        ///
        /// 「Xbox 360 For Windows」互換のDirectInputレイアウト（X/Y=左スティック、
        /// Z=左右トリガーを1軸に合成、RotationX/RotationY=右スティック、
        /// ボタン1〜10=A,B,X,Y,LB,RB,Back,Start,LThumb,RThumb、POV=十字キー）という、
        /// 非常に広く使われている業界標準的な並びを前提にしている。
        /// これは実機によっては一致しない場合がある（その場合はボタンの並びがずれる）。
        /// </summary>
        public static void MapXbox360StyleState(
            JoystickState state,
            out short leftThumbX, out short leftThumbY,
            out short rightThumbX, out short rightThumbY,
            out byte leftTrigger, out byte rightTrigger,
            out bool a, out bool b, out bool x, out bool y,
            out bool leftShoulder, out bool rightShoulder,
            out bool back, out bool start,
            out bool leftThumbButton, out bool rightThumbButton,
            out bool up, out bool down, out bool left, out bool right)
        {
            const int center = 32767;

            static short ToSigned(int raw)
            {
                int centered = raw - 32768;
                return (short)Math.Clamp(centered, short.MinValue, short.MaxValue);
            }

            // DirectInputのY軸(上下)は「下に倒す=値が大きくなる」のが一般的だが、
            // Xbox360Axis(XInput規格)は「下に倒す=マイナス」を期待するため、Y軸だけ符号を反転する。
            static short ToSignedInvertedY(int raw)
            {
                int centered = 32768 - raw;
                return (short)Math.Clamp(centered, short.MinValue, short.MaxValue);
            }

            leftThumbX = ToSigned(state.X);
            leftThumbY = ToSignedInvertedY(state.Y);
            rightThumbX = ToSigned(state.RotationX);
            rightThumbY = ToSignedInvertedY(state.RotationY);

            int rawZ = state.Z;
            if (rawZ > center)
            {
                rightTrigger = (byte)Math.Clamp((rawZ - center) * 255 / (65535 - center), 0, 255);
                leftTrigger = 0;
            }
            else
            {
                leftTrigger = (byte)Math.Clamp((center - rawZ) * 255 / center, 0, 255);
                rightTrigger = 0;
            }

            bool[] btn = state.Buttons ?? Array.Empty<bool>();
            bool Btn(int index) => index < btn.Length && btn[index];

            a = Btn(0);
            b = Btn(1);
            x = Btn(2);
            y = Btn(3);
            leftShoulder = Btn(4);
            rightShoulder = Btn(5);
            back = Btn(6);
            start = Btn(7);
            leftThumbButton = Btn(8);
            rightThumbButton = Btn(9);

            up = down = left = right = false;
            var povs = state.PointOfViewControllers;
            int pov = povs != null && povs.Length > 0 ? povs[0] : -1;
            if (pov >= 0)
            {
                int deg = (pov / 100) % 360;
                up = deg == 0 || deg == 45 || deg == 315;
                right = deg == 90 || deg == 45 || deg == 135;
                down = deg == 180 || deg == 135 || deg == 225;
                left = deg == 270 || deg == 225 || deg == 315;
            }
        }
    }
}
