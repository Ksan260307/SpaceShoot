using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 雑魚敵。思考は EnemyBrain(純ロジック)に委ね、ここでは見た目と当たり判定を持つ。
    /// </summary>
    public sealed class EnemyActor : PooledActor, ILockTarget
    {
        public EnemyState State;
        public float Hp;
        public float Size = 10f;
        public bool Grazed;
        public Color TintColor = Color.white;

        private MeshRenderer _renderer;
        private Transform _model;

        public Vector3 TargetPosition => transform.position;
        public bool IsAlive => IsActive;
        public bool IsLocked { get; set; }

        public EnemyKind Kind => State.Kind;
        public bool IsLarge => Size > Tuning.EnemyLargeSize;
        /// <summary>弾との当たり半径。</summary>
        public float HitRadius => Size + 8f;
        /// <summary>追尾兵器との当たり半径(少し甘め)。</summary>
        public float ProjectileRadius => Size + 12f;

        private void Awake()
        {
            _renderer = GetComponentInChildren<MeshRenderer>();
            _model = _renderer != null ? _renderer.transform : transform;
        }

        public void Setup(EnemySpawnInfo info, Mesh mesh, Material material)
        {
            State = new EnemyState
            {
                Position = info.Position,
                Kind = info.Kind,
                WavePhase = info.WavePhase,
                FireTimer = info.FireTimer,
                CruiseSpeed = info.CruiseSpeed,
                Velocity = Vector3.zero,
            };
            Hp = info.Hp;
            Size = info.Size;
            Grazed = false;
            IsLocked = false;

            transform.position = info.Position;
            transform.rotation = Random.rotation;

            if (_renderer == null) _renderer = GetComponentInChildren<MeshRenderer>();
            if (_model == null) _model = _renderer != null ? _renderer.transform : transform;

            var filter = GetComponentInChildren<MeshFilter>();
            if (filter != null && mesh != null) filter.sharedMesh = mesh;
            if (_renderer != null && material != null)
            {
                _renderer.sharedMaterial = material;
                TintColor = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor")
                    : material.HasProperty("_Color") ? material.GetColor("_Color")
                    : Color.white;
            }
            if (_model != null) _model.localScale = Vector3.one * Size;
        }

        public override void OnSpawned()
        {
            Grazed = false;
            IsLocked = false;
        }

        public override void OnDespawned()
        {
            IsLocked = false;
        }

        /// <summary>1フレーム進める。</summary>
        public bool Step(float dt, Vector3 playerPosition, int level, out bool wantsFire)
        {
            EnemyBrain.Step(ref State, playerPosition, level, dt, out wantsFire);
            transform.position = State.Position;

            // 転がるように自転させて、静止した板に見えないようにする
            transform.Rotate(new Vector3(68f, 46f, 0f) * dt, Space.Self);

            return !EnemyBrain.ShouldDespawn(State.Position, playerPosition);
        }

        /// <summary>重力球に吸われる。</summary>
        public void ApplyPull(Vector3 delta)
        {
            State.Velocity += delta;
            State.WellPulled = true;
        }
    }
}
