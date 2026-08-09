using UnityEngine;

namespace GravityZero
{
    /// <summary>種類ごとの見た目(形・色・比率)。</summary>
    public sealed class EnemyLook
    {
        public Mesh Mesh;
        /// <summary>形の比率。突撃型は前後に尖り、蛇行型は横に広い刃形になる。</summary>
        public Vector3 ShapeScale = Vector3.one;
        /// <summary>装甲のサブメッシュ4枚ぶん(MaterialFactory.ShipMaterials の並び)。</summary>
        public Material[] Materials;
        public Color Tint = Color.white;
    }

    /// <summary>
    /// 雑魚敵。思考は EnemyBrain(純ロジック)に委ね、ここでは見た目と当たり判定を持つ。
    ///
    /// 見た目は機体メッシュ1枚だけ。発光部(目・噴射)はサブメッシュのマテリアルが受け持つ。
    /// 以前は外周に光の球を重ねていたが、機体が色の玉に見えてしまうため廃止した。
    /// ロック中であることは HUD のマーカーで示す。
    /// </summary>
    public sealed class EnemyActor : PooledActor, ILockTarget
    {
        public EnemyState State;
        public float Hp;
        public float Size = 16f;
        public bool Grazed;
        public Color TintColor = Color.white;

        public Transform Shell;
        public MeshFilter ShellFilter;
        public MeshRenderer ShellRenderer;

        public Vector3 TargetPosition => transform.position;
        public bool IsAlive => IsActive;
        public bool IsLocked { get; set; }

        public EnemyKind Kind => State.Kind;
        public bool IsLarge => Size > Tuning.EnemyLargeSize;
        /// <summary>弾との当たり半径。</summary>
        public float HitRadius => Size + 8f;
        /// <summary>追尾兵器との当たり半径(少し甘め)。</summary>
        public float ProjectileRadius => Size + 12f;

        public void Setup(EnemySpawnInfo info, EnemyLook look)
        {
            Vector3 forward = info.StationForward.sqrMagnitude > 1e-4f
                ? info.StationForward.normalized
                : Vector3.forward;

            State = new EnemyState
            {
                Position = info.Position,
                Kind = info.Kind,
                WavePhase = info.WavePhase,
                FireTimer = info.FireTimer,
                CruiseSpeed = info.CruiseSpeed,
                Velocity = Vector3.zero,

                // 進入から始め、持ち場(自機の前方)を目指す
                Phase = EnemyPhase.Approach,
                PhaseTimer = Tuning.EnemyApproachTimeout,
                StationForward = forward,
                StationLateral = info.Position - forward * Vector3.Dot(info.Position, forward),
                EngageDistance = info.EngageDistance > 1f
                    ? info.EngageDistance
                    : EnemyBrain.EngageDistance(info.Kind),
            };
            Hp = info.Hp;
            Size = info.Size;
            Grazed = false;
            IsLocked = false;

            transform.position = info.Position;
            transform.rotation = Random.rotation;

            if (look == null) return;
            TintColor = look.Tint;

            if (ShellFilter != null && look.Mesh != null) ShellFilter.sharedMesh = look.Mesh;
            if (ShellRenderer != null && look.Materials != null) ShellRenderer.sharedMaterials = look.Materials;

            if (Shell != null) Shell.localScale = look.ShapeScale * Size;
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
        public bool Step(float dt, PlayerAnchor player, int level, out EnemyFireOrder fire,
            FlightStyle style = FlightStyle.Field)
        {
            EnemyBrain.Step(ref State, player, level, dt, out fire);
            transform.position = State.Position;

            // 進行方向へ機首を向けつつ、ゆっくり自転させて「機械」らしさを出す
            if (State.Velocity.sqrMagnitude > 1f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(State.Velocity.normalized, Vector3.up),
                    Mathf.Min(1f, dt * 4f));
            }

            return !EnemyBrain.ShouldDespawn(State, player.Position, style);
        }

        /// <summary>重力球に吸われる。</summary>
        public void ApplyPull(Vector3 delta)
        {
            State.Velocity += delta;
            State.WellPulled = true;
        }
    }
}
