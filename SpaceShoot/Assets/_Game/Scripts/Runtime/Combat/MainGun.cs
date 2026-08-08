using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 主砲。モードごとの連射間隔と、撃破数による横列の増加(SINGLE/TWIN/TRIPLE)を扱う。
    /// </summary>
    public sealed class MainGun
    {
        /// <summary>次に撃てるまでの残り時間。</summary>
        public float Cooldown { get; private set; }

        private static readonly float[] Single = { 0f };
        private static readonly float[] Twin = { -7f, 7f };
        private static readonly float[] Triple = { -12f, 0f, 12f };

        public void Reset() => Cooldown = 0f;

        /// <summary>ショットレベルに応じた発射口の横オフセット。</summary>
        public static float[] Offsets(int shotLevel)
        {
            if (shotLevel >= 3) return Triple;
            if (shotLevel == 2) return Twin;
            return Single;
        }

        /// <summary>
        /// 発射判定。撃てたら true を返し、連射間隔をリセットする。
        /// </summary>
        public bool TryFire(float dt, bool pressed, bool allowed, FlightModeDef mode)
        {
            if (Cooldown > 0f) Cooldown -= dt;
            if (!pressed || !allowed || Cooldown > 0f) return false;
            Cooldown = mode.FireInterval;
            return true;
        }
    }
}
