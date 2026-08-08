using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// グラビティウェル:前方へ射出 → 一定距離で停留し、周囲の敵と敵弾を吸い込む重力球。
    /// ボスは質量が大きすぎて吸い込めない(元作と同じ仕様)。
    /// </summary>
    public sealed class GravityWellModel
    {
        public bool Active;
        public bool Anchored;
        public Vector3 Position;
        public Vector3 Direction = Vector3.forward;
        public float Life;
        /// <summary>射出地点からの飛距離。</summary>
        public float Traveled;

        /// <summary>直前の Step で消滅したか(爆発演出用)。</summary>
        public bool JustExpired;

        public void Reset()
        {
            Active = false;
            Anchored = false;
            Life = 0f;
            Traveled = 0f;
            JustExpired = false;
        }

        /// <summary>射出する。</summary>
        public void Fire(Vector3 origin, Vector3 forward)
        {
            Active = true;
            Anchored = false;
            Position = origin;
            Direction = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
            Life = Tuning.WellDuration;
            Traveled = 0f;
            JustExpired = false;
        }

        public void Step(float dt)
        {
            JustExpired = false;
            if (!Active) return;

            if (!Anchored)
            {
                float move = Tuning.WellTravelSpeed * dt;
                float remain = Tuning.WellTravelDistance - Traveled;
                if (move >= remain)
                {
                    move = remain;
                    Anchored = true;
                }
                Position += Direction * move;
                Traveled += move;
            }
            else
            {
                Life -= dt;
                if (Life <= 0f)
                {
                    Active = false;
                    Anchored = false;
                    JustExpired = true;
                }
            }
        }

        /// <summary>吸引による速度変化を返す(停留中のみ効く)。</summary>
        public Vector3 PullDelta(Vector3 targetPosition, float dt)
        {
            if (!Active || !Anchored) return Vector3.zero;
            Vector3 delta = Position - targetPosition;
            float d = delta.magnitude;
            if (d >= Tuning.WellPullRadius || d <= 1f) return Vector3.zero;
            float pull = (1f - d / Tuning.WellPullRadius) * Tuning.WellPullAccel;
            return delta / d * (pull * dt);
        }

        /// <summary>中心部の継続ダメージ範囲に入っているか。</summary>
        public bool IsInDamageRadius(Vector3 position, float radius = 0f)
        {
            if (!Active || !Anchored) return false;
            float r = Tuning.WellDamageRadius + radius;
            return (position - Position).sqrMagnitude < r * r;
        }

        /// <summary>敵弾を飲み込む範囲に入っているか。</summary>
        public bool EatsShotAt(Vector3 position)
        {
            if (!Active || !Anchored) return false;
            return (position - Position).sqrMagnitude < Tuning.WellShotEatRadius * Tuning.WellShotEatRadius;
        }
    }
}
