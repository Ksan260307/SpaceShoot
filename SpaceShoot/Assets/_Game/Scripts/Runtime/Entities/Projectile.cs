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
        /// <summary>
        /// 一度きりの追尾。目標を通り過ぎたらそのまま直進して消える。
        /// (ロックオンレーザーが外したあとに旋回して戻ってくる「再追尾」を防ぐ)
        /// </summary>
        public bool SinglePass;
        public ILockTarget Target;

        /// <summary>
        /// いまの位置。当たり判定は 1フレームに何千回も位置を読むため、
        /// そのたびに Transform(ネイティブ側)へ問い合わせず、この写しを使う。
        /// </summary>
        public Vector3 Position { get; private set; }

        private TrailRenderer _trail;
        private Transform _model;
        private Vector3 _modelScale = Vector3.one;
        private float _age;
        /// <summary>これまでで目標に最も近づいた距離。通り過ぎ判定に使う。</summary>
        private float _closest = float.MaxValue;

        /// <summary>通り過ぎたと見なす距離の増加量。</summary>
        private const float PassedMargin = 15f;

        /// <summary>当たり判定の半径。</summary>
        public float Radius => Kind == ProjectileKind.PlayerBullet ? 8f : 12f;

        public bool IsPlayerWeapon => Kind != ProjectileKind.EnemyShot;

        private void Awake()
        {
            _trail = GetComponentInChildren<TrailRenderer>();
            _model = transform.Find("Model");
            if (_model != null) _modelScale = _model.localScale;
        }

        public void Launch(Vector3 position, Vector3 velocity, float damage, float life)
        {
            Position = position;
            transform.position = position;
            Velocity = velocity;
            Damage = damage;
            Life = life;
            if (velocity.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(velocity.normalized);
            if (_trail != null) _trail.Clear();
        }

        public override void OnSpawned()
        {
            _age = 0f;
            HomingDelay = 0f;
            Target = null;
            Retarget = false;
            SinglePass = false;
            _closest = float.MaxValue;
            if (_trail != null) _trail.Clear();
        }

        /// <summary>1フレーム進める。寿命が尽きたら false を返す。</summary>
        public bool Step(float dt)
        {
            Vector3 pos = Position;

            if (HomingDelay > 0f)
            {
                HomingDelay -= dt;
            }
            else if (CruiseSpeed > 0f)
            {
                bool hasTarget = Target != null && Target.IsAlive;
                if (hasTarget && SinglePass)
                {
                    // 最接近を過ぎたら追尾を打ち切る(旋回して戻ってこない)
                    float dist = (Target.TargetPosition - pos).magnitude;
                    if (dist < _closest) _closest = dist;
                    else if (dist > _closest + PassedMargin)
                    {
                        Target = null;
                        hasTarget = false;
                    }
                }

                Vector3 targetPos = hasTarget ? Target.TargetPosition : pos;
                Velocity = HomingSolver.Steer(Velocity, pos, targetPos,
                    hasTarget, CruiseSpeed, TurnRate, dt);
            }

            pos += Velocity * dt;
            Position = pos;
            transform.position = pos;
            if (Velocity.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(Velocity.normalized);

            // 敵弾は見落とすと理不尽なので、脈打たせて目に付くようにする
            _age += dt;
            if (Kind == ProjectileKind.EnemyShot && _model != null)
            {
                float pulse = 1f + Mathf.Sin(_age * 22f) * 0.22f;
                _model.localScale = new Vector3(_modelScale.x * pulse, _modelScale.y * pulse, _modelScale.z);
            }

            Life -= dt;
            return Life > 0f;
        }
    }
}
