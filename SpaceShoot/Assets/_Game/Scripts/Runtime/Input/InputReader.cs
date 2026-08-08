using UnityEngine;
using UnityEngine.InputSystem;

namespace GravityZero
{
    /// <summary>
    /// キーボード/ゲームパッドから FlightInput を組み立てる。
    ///
    /// 操作(PC):
    ///   W / S         … スロットル(前進 / ブレーキ)。ダブルタップで宙返り / Uターン
    ///   A / D         … 旋回(横滑りを伴う)。ダブルタップでバレルロール
    ///   ↑ / ↓        … 機首の上げ下げ
    ///   ← / →        … ロール
    ///   左ALT + 方向  … 平行移動(スライド)
    ///   その他はキーコンフィグ(KeyConfig)に従う
    /// </summary>
    public sealed class InputReader : MonoBehaviour
    {
        [System.NonSerialized] public KeyConfig Keys = new KeyConfig();
        /// <summary>入力を止める(ポーズ中・タイトル中)。</summary>
        public bool Enabled = true;

        /// <summary>テストから任意の入力を流し込むための上書き。</summary>
        [System.NonSerialized] public FlightInput? Override;

        public FlightInput Read()
        {
            if (Override.HasValue) return Override.Value;
            var input = new FlightInput();
            if (!Enabled) return input;

            var kb = Keyboard.current;
            if (kb != null)
            {
                bool slide = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;

                float forward = Axis(kb.wKey.isPressed, kb.sKey.isPressed);
                float lateral = Axis(kb.dKey.isPressed, kb.aKey.isPressed);
                float pitch = Axis(kb.upArrowKey.isPressed, kb.downArrowKey.isPressed);
                float roll = Axis(kb.rightArrowKey.isPressed, kb.leftArrowKey.isPressed);

                input.Throttle = forward;
                if (slide)
                {
                    // スライド操作:旋回せず平行移動する
                    input.Strafe = lateral;
                    input.Lift = pitch;
                }
                else
                {
                    input.Yaw = lateral;
                    // 旋回に合わせて少し横滑りする(ANUBIS風の慣性)
                    input.Strafe = lateral;
                    input.Pitch = pitch;
                }
                input.Roll = roll;

                input.Fire = IsPressed(kb, Keys.Get(GameAction.Fire));
                input.Sub = IsPressed(kb, Keys.Get(GameAction.Sub));
                input.Lock = IsPressed(kb, Keys.Get(GameAction.Lock));
                input.Boost = IsPressed(kb, Keys.Get(GameAction.Boost));
                input.Blink = WasPressedThisFrame(kb, Keys.Get(GameAction.Blink));
                input.ModeSwitch = WasPressedThisFrame(kb, Keys.Get(GameAction.ModeSwitch));
            }

            var pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 left = pad.leftStick.ReadValue();
                Vector2 right = pad.rightStick.ReadValue();

                if (Mathf.Abs(left.x) > 0.15f) { input.Yaw = left.x; input.Strafe = left.x; }
                if (Mathf.Abs(left.y) > 0.15f) input.Pitch = left.y;
                if (Mathf.Abs(right.x) > 0.15f) input.Roll = right.x;
                if (Mathf.Abs(right.y) > 0.15f) input.Lift = right.y;

                float throttle = pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
                if (Mathf.Abs(throttle) > 0.05f) input.Throttle = throttle;

                input.Fire |= pad.buttonSouth.isPressed;
                input.Lock |= pad.rightShoulder.isPressed;
                input.Sub |= pad.buttonWest.isPressed;
                input.Boost |= pad.leftShoulder.isPressed;
                input.Blink |= pad.buttonEast.wasPressedThisFrame;
                input.ModeSwitch |= pad.buttonNorth.wasPressedThisFrame;
            }

            return input;
        }

        /// <summary>ヘルプ(ポーズ)キーが押されたか。</summary>
        public bool HelpPressed()
        {
            var kb = Keyboard.current;
            if (kb == null) return false;
            return WasPressedThisFrame(kb, Keys.Get(GameAction.Help));
        }

        private static float Axis(bool positive, bool negative)
            => (positive ? 1f : 0f) + (negative ? -1f : 0f);

        public static bool TryParseKey(string name, out Key key)
            => System.Enum.TryParse(name, out key) && key != Key.None;

        private static bool IsPressed(Keyboard kb, string keyName)
        {
            if (!TryParseKey(keyName, out var key)) return false;
            var control = kb[key];
            return control != null && control.isPressed;
        }

        private static bool WasPressedThisFrame(Keyboard kb, string keyName)
        {
            if (!TryParseKey(keyName, out var key)) return false;
            var control = kb[key];
            return control != null && control.wasPressedThisFrame;
        }
    }
}
