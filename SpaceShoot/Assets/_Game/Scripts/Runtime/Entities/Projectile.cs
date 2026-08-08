using UnityEngine;

namespace GravityZero
{
    /// <summary>飛翔体の種類。当たり判定や見た目の切り替えに使う。</summary>
    public enum ProjectileKind
    {
        PlayerBullet,
        HomingLaser,
        Comet,
        Missile,
        EnemyShot,
    }

    /// <summary>
    /// 弾・レーザー・ミサイル・敵弾の共通クラス。
    /// 追尾の有無や巡航速度はスポーン時に設定する。
    /// </summary>
    public sealed class Projectile : PooledActor
    {
        public ProjectileKind Kind;
        public Vector3 Velocity;
        public float Damage = 1f;
        public float Life = 3f;
        /// <summary>追尾を始めるまでの待ち時間(円状に広がってから収束させるために使う)。</summary>
        public float HomingDelay;
        public float CruiseSpeed;
        public float TurnRate;
        /// <summary>目標を失ったとき、近くの敵へ乗り換えるか。</summary>
        public bool Retarget;
        public ILockTarget Target;

        private TrailRenderer _trail;

        /// <summary>当たり判定の半径。</summary>
        public float Radius => Kind == ProjectileKind.PlayerBullet ? 8f : 12f;

        public bool IsPlayerWeapon => Kind != ProjectileKind.EnemyShot;

        private void Awake()
        {
            _trail = GetComponentInChildren<TrailRenderer>();
        }

        public void Launch(Vector3 position, Vector3 velocity, float damage, float life)
        {
            transform.position = position;
            Velocity = velocity;
            Damage = damage;
            Life = life;
            if (velocity.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(velocity.normalized);
            if (_trail != null) _trail.Clear();
        }

        public override void OnSpawned()
        {
            HomingDelay = 0f;
            Target = null;
            Retarget = false;
            if (_trail != null) _trail.Clear();
        }

        /// <summary>1フレーム進める。寿命が尽きたら false を返す。</summary>
        public bool Step(float dt)
        {
            if (HomingDelay > 0f)
            {
                HomingDelay -= dt;
            }
            else if (CruiseSpeed > 0f)
            {
                bool hasTarget = Target != null && Target.IsAlive;
                Vector3 targetPos = hasTarget ? Target.TargetPosition : transform.position;
                Velocity = HomingSolver.Steer(Velocity, transform.position, targetPos,
                    hasTarget, CruiseSpeed, TurnRate, dt);
            }

            transform.position += Velocity * dt;
            if (Velocity.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(Velocity.normalized);

            Life -= dt;
            return Life > 0f;
        }
    }
}
