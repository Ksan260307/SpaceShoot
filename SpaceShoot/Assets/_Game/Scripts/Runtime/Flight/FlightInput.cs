using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 1フレーム分の操縦入力。MonoBehaviour から切り離してあるため、
    /// テストから任意の入力を流し込める。
    /// </summary>
    [System.Serializable]
    public struct FlightInput
    {
        /// <summary>前後スロットル。+1で前進、-1でブレーキ(逆噴射)。</summary>
        public float Throttle;
        /// <summary>左右スライド。+1で右。</summary>
        public float Strafe;
        /// <summary>上下スライド。+1で上。</summary>
        public float Lift;
        /// <summary>機首上下。+1で機首上げ。</summary>
        public float Pitch;
        /// <summary>左右旋回。+1で右旋回。</summary>
        public float Yaw;
        /// <summary>横転。+1で右ロール。</summary>
        public float Roll;

        public bool Boost;
        public bool Blink;
        public bool Fire;
        public bool Lock;
        public bool Sub;
        public bool ModeSwitch;

        /// <summary>推力の入力量(0〜1程度)。噴射炎の演出などに使う。</summary>
        public float ThrustMagnitude
            => Mathf.Clamp01(new Vector3(Strafe, Lift, Mathf.Max(0f, Throttle)).magnitude);

        /// <summary>方向入力があるか(ゼロシフトの発動条件)。</summary>
        public bool HasDirection
            => Mathf.Abs(Strafe) > 0.01f || Mathf.Abs(Lift) > 0.01f || Mathf.Abs(Throttle) > 0.01f;

        /// <summary>機体ローカル座標での方向入力。</summary>
        public Vector3 LocalDirection
        {
            get
            {
                var v = new Vector3(Strafe, Lift, Throttle);
                return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.zero;
            }
        }

        /// <summary>操作を受け付けない状態(硬直中など)にするため、移動系の入力を落とす。</summary>
        public FlightInput WithoutMovement()
        {
            var copy = this;
            copy.Throttle = 0f;
            copy.Strafe = 0f;
            copy.Lift = 0f;
            copy.Pitch = 0f;
            copy.Yaw = 0f;
            copy.Roll = 0f;
            copy.Boost = false;
            copy.Blink = false;
            return copy;
        }
    }
}
