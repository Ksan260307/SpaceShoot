using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 追尾する飛翔体(ロックオンレーザー・コメット・ミサイル)の誘導計算。
    /// 速度の大きさは常に一定に保ち、曲がっても失速しないようにする(元作と同じ)。
    /// </summary>
    public static class HomingSolver
    {
        /// <summary>
        /// 1フレーム分の誘導を適用した速度を返す。
        /// </summary>
        /// <param name="velocity">現在の速度</param>
        /// <param name="position">現在位置</param>
        /// <param name="targetPosition">目標位置</param>
        /// <param name="hasTarget">目標が有効か(失っていれば直進)</param>
        /// <param name="cruiseSpeed">巡航速度</param>
        /// <param name="turnRate">旋回の効き</param>
        public static Vector3 Steer(Vector3 velocity, Vector3 position, Vector3 targetPosition,
            bool hasTarget, float cruiseSpeed, float turnRate, float dt)
        {
            if (hasTarget)
            {
                Vector3 delta = targetPosition - position;
                float dist = delta.magnitude;
                if (dist > 0.01f)
                {
                    Vector3 desired = delta / dist * cruiseSpeed;
                    velocity += (desired - velocity) * (turnRate * dt);
                }
            }

            float speed = velocity.magnitude;
            if (speed > 1e-5f) velocity *= cruiseSpeed / speed;
            return velocity;
        }

        /// <summary>複数の候補から最も近いものを返す。</summary>
        public static T FindNearest<T>(Vector3 origin, System.Collections.Generic.IEnumerable<T> candidates)
            where T : class, ILockTarget
        {
            T best = null;
            float bestDist = float.MaxValue;
            if (candidates == null) return null;

            foreach (var c in candidates)
            {
                if (c == null || !c.IsAlive) continue;
                float d = (c.TargetPosition - origin).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>
        /// 前方(視界内)で最も近いものを返す。ウィスプやコメットの照準に使う。
        /// </summary>
        public static T FindNearestInFront<T>(Vector3 origin, Vector3 forward,
            System.Collections.Generic.IEnumerable<T> candidates, float minDot = 0f)
            where T : class, ILockTarget
        {
            T best = null;
            float bestDist = float.MaxValue;
            if (candidates == null) return null;

            foreach (var c in candidates)
            {
                if (c == null || !c.IsAlive) continue;
                Vector3 delta = c.TargetPosition - origin;
                float dist = delta.magnitude;
                if (dist < 1e-4f) continue;
                if (Vector3.Dot(delta / dist, forward) < minDot) continue;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = c;
                }
            }
            return best;
        }
    }
}
