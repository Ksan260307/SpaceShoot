using UnityEngine;

namespace GravityZero
{
    /// <summary>ボスがこのフレームに行う攻撃。</summary>
    public struct BossAction
    {
        /// <summary>自機を狙った3方向弾。</summary>
        public bool FireAimed;
        /// <summary>全方位の放射弾(レベル4以降)。</summary>
        public bool FireRadial;
    }

    /// <summary>
    /// ボスの思考。自機の周囲を一定距離で旋回しながら、狙い撃ちと放射弾を撒く。
    /// </summary>
    public sealed class BossBrain
    {
        public float Time { get; private set; }
        public float FireTimer { get; private set; }
        public float RadialTimer { get; private set; }

        public void Reset()
        {
            Time = 0f;
            FireTimer = 1.2f;
            RadialTimer = 3.5f;
        }

        /// <summary>
        /// 1フレーム進める。position は呼び出し側で受け取って反映する。
        /// </summary>
        public BossAction Step(float dt, ref Vector3 position, Vector3 playerPosition, int level,
            FlightStyle style = FlightStyle.Field)
        {
            Time += dt;

            float a = Time * 0.5f;
            float b = Time * 0.83f;

            Vector3 target;
            if (style == FlightStyle.Depth)
            {
                // 奥行型:自機の前方に居座り、左右へ大きく振れる
                target = new Vector3(
                    playerPosition.x * 0.2f + Mathf.Sin(a) * 160f,
                    playerPosition.y * 0.15f + Mathf.Sin(b) * 70f,
                    playerPosition.z + Tuning.BossKeepDistance);
            }
            else
            {
                // フィールド型:自機の周囲を、時間で揺れる軌道でうろつく
                Vector3 orbit = new Vector3(Mathf.Sin(a), Mathf.Sin(b) * 0.45f, Mathf.Cos(a));
                if (orbit.sqrMagnitude < 1e-4f) orbit = Vector3.forward;
                target = playerPosition + orbit.normalized * Tuning.BossKeepDistance;
            }

            position = Vector3.Lerp(position, target, Mathf.Min(1f, dt * 0.9f));

            var action = new BossAction();

            FireTimer -= dt;
            if (FireTimer <= 0f)
            {
                FireTimer = DifficultyCurve.BossFireInterval(level);
                action.FireAimed = true;
            }

            if (level >= Tuning.BossRadialLevel)
            {
                RadialTimer -= dt;
                if (RadialTimer <= 0f)
                {
                    RadialTimer = DifficultyCurve.BossRadialInterval(level);
                    action.FireRadial = true;
                }
            }

            return action;
        }

        /// <summary>3方向弾の速度を作る(中央と左右のばらけ)。</summary>
        public static Vector3[] AimedShotVelocities(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();

            var result = new Vector3[3];
            for (int i = -1; i <= 1; i++)
            {
                result[i + 1] = dir * Tuning.BossShotSpeed + side * (i * 60f);
            }
            return result;
        }

        /// <summary>放射弾の速度を作る(自機方向を軸にした円錐状のばら撒き)。</summary>
        public static Vector3[] RadialShotVelocities(Vector3 from, Vector3 to, float baseAngle)
        {
            Vector3 dir = to - from;
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();
            Vector3 up = Vector3.Cross(side, dir);

            var result = new Vector3[Tuning.BossRadialCount];
            for (int i = 0; i < Tuning.BossRadialCount; i++)
            {
                float ang = baseAngle + (i / (float)Tuning.BossRadialCount) * Mathf.PI * 2f;
                result[i] = (side * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * 150f
                            + dir * (Tuning.BossShotSpeed * 0.7f);
            }
            return result;
        }
    }
}
