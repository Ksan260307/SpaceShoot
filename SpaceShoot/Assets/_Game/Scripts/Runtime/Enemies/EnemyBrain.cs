using UnityEngine;

namespace GravityZero
{
    /// <summary>敵1機ぶんの運動状態。MonoBehaviour から切り離してテストできるようにしている。</summary>
    [System.Serializable]
    public struct EnemyState
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public EnemyKind Kind;
        /// <summary>蛇行の位相。</summary>
        public float WavePhase;
        /// <summary>砲撃型の次弾までの時間。</summary>
        public float FireTimer;
        /// <summary>重力球に吸われているか(蛇行の上書きを止める)。</summary>
        public bool WellPulled;
        /// <summary>基準の突入速度。</summary>
        public float CruiseSpeed;
    }

    /// <summary>
    /// 敵の思考。フィールド型になったため、元作の「-Zへ直進」から
    /// 「自機へ向かう3D誘導」に置き換えている。
    ///
    ///   Rush   … まっすぐ突っ込む
    ///   Weave  … 進行方向に対して横へ大きく蛇行する
    ///   Gunner … 一定距離を保ちながら狙撃する
    ///
    /// 自機のすぐ近く(EnemyCommitDistance)では誘導をやめて軌道を確定させ、
    /// プレイヤーが進路を読んで回避できるようにする。
    /// </summary>
    public static class EnemyBrain
    {
        /// <summary>砲撃型が撃てる最大距離。</summary>
        public const float GunnerFireRange = 1100f;

        /// <summary>
        /// 1フレーム進める。撃つべきタイミングなら wantsFire に true が返る。
        /// </summary>
        public static void Step(ref EnemyState state, Vector3 playerPosition, int level, float dt, out bool wantsFire)
        {
            wantsFire = false;

            Vector3 delta = playerPosition - state.Position;
            float dist = delta.magnitude;
            Vector3 dir = dist > 1e-4f ? delta / dist : Vector3.forward;
            bool committed = dist < Tuning.EnemyCommitDistance;
            float steer = DifficultyCurve.EnemySteer(level);
            float cruise = state.CruiseSpeed > 1f ? state.CruiseSpeed : Tuning.EnemySpeedMin;

            switch (state.Kind)
            {
                case EnemyKind.Gunner:
                {
                    // 距離を取りつつ、ゆっくり横へ回り込む
                    float keep = Tuning.GunnerKeepDistance;
                    float radial = dist > keep * 1.15f ? 1f : dist < keep * 0.85f ? -1f : 0f;
                    Vector3 side = Vector3.Cross(dir, Vector3.up);
                    if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                    side.Normalize();

                    Vector3 desired = dir * (radial * cruise * Tuning.GunnerSpeedMult)
                                      + side * (cruise * Tuning.GunnerSpeedMult * 0.6f);
                    state.Velocity = Vector3.MoveTowards(state.Velocity, desired, steer * dt * 2f);

                    state.FireTimer -= dt;
                    if (state.FireTimer <= 0f && dist < GunnerFireRange)
                    {
                        state.FireTimer = Tuning.GunnerFireInterval;
                        wantsFire = true;
                    }
                    break;
                }
                case EnemyKind.Weave:
                {
                    state.WavePhase += dt * Tuning.WeaveRate;
                    Vector3 desired = dir * cruise;
                    if (!committed && !state.WellPulled)
                    {
                        Vector3 side = Vector3.Cross(dir, Vector3.up);
                        if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                        desired += side.normalized * (Mathf.Sin(state.WavePhase) * Tuning.WeaveAmplitude);
                    }
                    state.Velocity = Vector3.MoveTowards(state.Velocity, desired, steer * dt * 2f);
                    break;
                }
                default:
                {
                    if (!committed)
                    {
                        Vector3 desired = dir * cruise;
                        state.Velocity = Vector3.MoveTowards(state.Velocity, desired, steer * dt * 2f);
                    }
                    break;
                }
            }

            state.WellPulled = false; // 吸引フラグは1フレームで消費する
            state.Position += state.Velocity * dt;
        }

        /// <summary>敵が消滅すべきか(自機から離れすぎ、またはアリーナの外)。</summary>
        public static bool ShouldDespawn(Vector3 enemyPosition, Vector3 playerPosition)
        {
            if ((enemyPosition - playerPosition).sqrMagnitude > Tuning.DespawnDistance * Tuning.DespawnDistance) return true;
            return enemyPosition.sqrMagnitude > Tuning.ArenaHardRadius * Tuning.ArenaHardRadius * 1.44f;
        }
    }
}
