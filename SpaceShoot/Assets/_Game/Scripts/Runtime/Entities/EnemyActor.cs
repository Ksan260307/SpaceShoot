using UnityEngine;

namespace GravityZero
{
    /// <summary>種類ごとの見た目(形・色・比率)。</summary>
    public sealed class EnemyLook
    {
        public Mesh Mesh;
        /// <summary>形の比率。突撃型は前後に尖り、蛇行型は横に広い刃形になる。</summary>
        public Vector3 ShapeScale = Vector3.one;
        /// <summary>装甲(陰影のつく本体)。</summary>
        public Material Shell;
        /// <summary>本体の少し外側に重ねるネオンの輪郭。</summary>
        public Material Glow;
        /// <summary>さらに外側の淡いハロー。</summary>
        public Material Halo;
        public Color Tint = Color.white;
    }

    /// <summary>
    /// 雑魚敵。思考は EnemyBrain(純ロジック)に委ね、ここでは見た目と当たり判定を持つ。
    ///
    /// 見た目は3層構成:
    ///   Shell … 陰影のつく装甲(形が分かる)
    ///   Glow  … 装甲の少し外側に重ねた加算合成のネオン(遠くからでも色で識別できる)
    ///   Halo  … さらに外側の淡い光(弾の点と違い「機体がいる」と分かる)
    /// </summary>
    public sealed class EnemyActor : PooledActor, ILockTarget
    {
        public EnemyState State;
        public float Hp;
        public float Size = 16f;
        public bool Grazed;
        public Color TintColor = Color.white;

        public Transform Shell;
        public Transform Glow;
        public Transform Halo;
        public MeshFilter ShellFilter;
        public MeshFilter GlowFilter;
        public MeshRenderer ShellRenderer;
        public MeshRenderer GlowRenderer;
        public MeshRenderer HaloRenderer;

        /// <summary>装甲に対するネオン輪郭の膨らみ。</summary>
        private const float GlowScale = 1.08f;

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

            if (look == null) return;
            TintColor = look.Tint;

            if (ShellFilter != null && look.Mesh != null) ShellFilter.sharedMesh = look.Mesh;
            if (GlowFilter != null && look.Mesh != null) GlowFilter.sharedMesh = look.Mesh;
            if (ShellRenderer != null && look.Shell != null) ShellRenderer.sharedMaterial = look.Shell;
            if (GlowRenderer != null && look.Glow != null) GlowRenderer.sharedMaterial = look.Glow;
            if (HaloRenderer != null && look.Halo != null) HaloRenderer.sharedMaterial = look.Halo;

            Vector3 shape = look.ShapeScale * Size;
            if (Shell != null) Shell.localScale = shape;
            if (Glow != null) Glow.localScale = shape * GlowScale;
            // ハローは加算合成なので、広げすぎると内蔵GPUで重くなる。控えめにする
            if (Halo != null) Halo.localScale = Vector3.one * (Size * 1.35f);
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

            // 進行方向へ機首を向けつつ、ゆっくり自転させて「機械」らしさを出す
            if (State.Velocity.sqrMagnitude > 1f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(State.Velocity.normalized, Vector3.up),
                    Mathf.Min(1f, dt * 4f));
            }

            // ロック中は輪郭を強く明滅させ、狙われていることを分かりやすくする
            if (Glow != null && Shell != null)
            {
                float pulse = IsLocked ? GlowScale + Mathf.PingPong(Time.time * 2.5f, 0.18f) : GlowScale;
                Glow.localScale = Shell.localScale * pulse;
            }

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
