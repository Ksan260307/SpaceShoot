using System.Collections.Generic;
using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// ゲーム全体の進行役。元作 (main.js) の Game クラスに相当し、
    /// 1フレームの更新順序をここに集約している。
    ///
    /// ロジックの本体は純粋なクラス(FlightModel / ScoreBoard / EnemyBrain など)にあり、
    /// このクラスはそれらをつなぎ、見た目と当たり判定を扱う。
    /// </summary>
    public sealed class GameDirector : MonoBehaviour
    {
        // ---------- 参照 ----------
        public GameAssets Assets;
        public InputReader Input;
        public ChaseCamera CameraRig;
        public GameUi Ui;
        public AudioDirector Audio;
        public VfxDirector Vfx;

        public IRandomSource Rng = UnityRandomSource.Shared;
        public IKeyValueStore Store = PlayerPrefsStore.Shared;

        // ---------- 状態 ----------
        public GameState State { get; private set; } = GameState.Title;
        public GameMode Mode { get; private set; } = GameMode.Normal;

        public readonly FlightModel Flight = new FlightModel();
        public readonly AerobaticsController Aerobatics = new AerobaticsController();
        public readonly ScoreBoard Score = new ScoreBoard();
        public readonly PlayerVitals Vitals = new PlayerVitals();
        public readonly MainGun Gun = new MainGun();
        public readonly LockOnController LockOn = new LockOnController();
        public readonly SubWeaponController Sub = new SubWeaponController();
        public readonly GravityWellModel Well = new GravityWellModel();
        public readonly BossDirector BossDirector = new BossDirector();
        public readonly KeyConfig Keys = new KeyConfig();

        public RankingBoard Ranking { get; private set; }
        public SpawnDirector Spawner { get; private set; }

        /// <summary>いまの飛び方(奥行型 / フィールド型)。</summary>
        public FlightStyle Style => Flight.Style;
        /// <summary>そのモードで使う飛び方。フリーフライトだけがフィールド型。</summary>
        public static FlightStyle StyleFor(GameMode mode)
            => mode == GameMode.Free ? FlightStyle.Field : FlightStyle.Depth;

        public int ModeIndex { get; private set; } = 1;
        public FlightModeDef CurrentMode => FlightModes.Get(ModeIndex);
        public int StartLevel { get; private set; } = 1;
        public float ChallengeTimeLeft { get; private set; }
        /// <summary>デバッグの無敵。</summary>
        public bool GodMode { get; set; }
        /// <summary>
        /// 通常ショット・レーザー・敵弾にも購入VFX(1個あたり4〜10個のパーティクルシステム)を使う。
        /// 見栄えは上がるが数が多いため重い。内蔵GPU向けに既定は false。
        /// </summary>
        public bool HeavyProjectileVfx = false;

        // ---------- 実体 ----------
        private PlayerShipView _ship;
        private BossActor _boss;
        private readonly List<MeteorActor> _meteors = new List<MeteorActor>();
        private readonly List<WispActor> _wisps = new List<WispActor>();

        private ActorPool<Projectile> _bullets;
        private ActorPool<Projectile> _lasers;
        private ActorPool<Projectile> _comets;
        private ActorPool<Projectile> _missiles;
        private ActorPool<Projectile> _enemyShots;
        private ActorPool<EnemyActor> _enemies;
        private ActorPool<PickupActor> _pickups;

        private BlinkTrailView _blinkTrail;
        private Transform _beam;
        private Transform _wellVisual;
        private readonly List<PatternSpawn> _pendingSpawns = new List<PatternSpawn>();
        private readonly List<ILockTarget> _targetBuffer = new List<ILockTarget>();
        private readonly List<EnemyActor> _enemyBuffer = new List<EnemyActor>();

        private EnemyLook[] _enemyLooks;
        private Material[] _pickupMaterials;

        private float _wispFireTimer;
        private float _damageFlash;
        private float _playerDeathTimer;
        private bool _resultPending;
        private float _time;
        private bool _built;

        // ---------- 公開情報(テスト・デバッグ用) ----------
        public int ActiveEnemyCount => _enemies != null ? _enemies.ActiveCount : 0;
        public int ActiveBulletCount => _bullets != null ? _bullets.ActiveCount : 0;
        public int ActiveLaserCount => _lasers != null ? _lasers.ActiveCount : 0;
        public int ActiveMissileCount => _missiles != null ? _missiles.ActiveCount : 0;
        public int ActiveCometCount => _comets != null ? _comets.ActiveCount : 0;
        public int ActiveEnemyShotCount => _enemyShots != null ? _enemyShots.ActiveCount : 0;
        public int ActivePickupCount => _pickups != null ? _pickups.ActiveCount : 0;
        public BossActor Boss => _boss;
        public bool IsBuilt => _built;
        /// <summary>ゼロシフトの軌跡(テスト・デバッグ用)。</summary>
        public BlinkTrailView BlinkTrail => _blinkTrail;
        /// <summary>出現待ちの機数(テスト・デバッグ用)。</summary>
        public int PendingSpawnCount => _pendingSpawns.Count;

        /// <summary>いま飛んでいる敵弾(テスト・デバッグ用)。</summary>
        public IEnumerable<Projectile> ActiveEnemyShots
        {
            get
            {
                if (_enemyShots == null) yield break;
                var items = _enemyShots.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i].IsActive) yield return items[i];
                }
            }
        }

        /// <summary>いま出ている敵(テスト・デバッグ用)。</summary>
        public IEnumerable<EnemyActor> ActiveEnemies
        {
            get
            {
                if (_enemies == null) yield break;
                var items = _enemies.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i].IsActive) yield return items[i];
                }
            }
        }

        public IReadOnlyList<MeteorActor> Meteors => _meteors;
        public IReadOnlyList<WispActor> Wisps => _wisps;

        // ==================================================================
        // 構築
        // ==================================================================

        private void Awake()
        {
            if (!_built) Build();
        }

        /// <summary>シーン上のオブジェクトを組み立てる。Awake から自動で呼ばれる。</summary>
        public void Build()
        {
            if (_built) return;
            _built = true;

            if (Assets == null) Assets = GameAssets.Load();
            Ranking = new RankingBoard(Store);
            Spawner = new SpawnDirector(Rng);
            Keys.Load(Store);
            StartLevel = Ranking.GetStartLevel();

            if (Input != null) Input.Keys = Keys;

            var world = new GameObject("World").transform;
            world.SetParent(transform, false);

            _ship = ActorFactory.CreatePlayerShip(world, CurrentMode.Color);
            _boss = ActorFactory.CreateBoss(world, Assets != null ? Assets.BossMesh : null);

            BuildEnemyAssets();
            BuildPools(world);
            BuildMeteors(world);
            BuildWisps(world);
            BuildBeam(world);
            BuildWellVisual(world);
            _blinkTrail = BlinkTrailView.Create(world, new Color(0.55f, 0.9f, 1f));

            if (Ui != null)
            {
                Ui.Build(Assets);
                Ui.SetTitleInfo(Ranking.GetBest(GameMode.Normal), StartLevel);
                Ui.SetHelpText(Keys, CurrentMode, Flight.Style);

                // 画面のボタンから操作できるようにする
                Ui.StartNormalRequested = () => StartGame(GameMode.Normal);
                Ui.StartChallengeRequested = () => StartGame(GameMode.Challenge);
                Ui.StartFreeFlightRequested = () => StartGame(GameMode.Free);
                Ui.CycleStartLevelRequested = CycleStartLevel;
                Ui.HelpRequested = ToggleHelp;
                Ui.RestartRequested = () => StartGame(Mode);
                Ui.ReturnToTitleRequested = ReturnToTitle;
            }
            if (Vfx != null) Vfx.Initialize(Assets);
            if (Audio != null) Audio.Initialize(Assets != null ? Assets.Bgm : null);

            ApplySkybox();
            ResetRun(GameMode.Normal);
            State = GameState.Title;
            if (Ui != null) { Ui.ShowTitle(true); Ui.ShowResult(false); Ui.ShowHelp(false); }
            SetCursorCaptured(false); // タイトルはボタン操作なのでカーソルを出す
        }

        private void BuildEnemyAssets()
        {
            Mesh ship = Assets != null ? Assets.EnemyMesh : null;

            // 種類ごとに色と比率を変え、一目で見分けられるようにする。
            // 機体メッシュには造形があるので、比率は形が壊れない範囲に留める
            // (無地の八面体だった頃は 2.3 倍まで潰しても成立していた)。
            _enemyLooks = ship != null
                ? new[]
                {
                    MakeLook(ship, new Vector3(0.90f, 0.90f, 1.25f),
                        new Color(1f, 0.25f, 0.35f)),   // 突撃型:前後に伸ばした紅
                    MakeLook(ship, new Vector3(1.30f, 0.85f, 0.90f),
                        new Color(1f, 0.62f, 0.15f)),   // 蛇行型:横に張った橙
                    MakeLook(ship, new Vector3(1.10f, 1.15f, 0.95f),
                        new Color(0.65f, 0.45f, 1f)),   // 砲撃型:寸胴で重厚な紫
                }
                // メッシュが無い環境(購入・生成アセット未整備)でも遊べるよう多面体で代用する
                : new[]
                {
                    MakeLook(ProcMesh.Octahedron(1f), new Vector3(0.8f, 0.8f, 1.9f),
                        new Color(1f, 0.25f, 0.35f)),
                    MakeLook(ProcMesh.Octahedron(1f), new Vector3(2.3f, 0.45f, 1.1f),
                        new Color(1f, 0.62f, 0.15f)),
                    MakeLook(ProcMesh.Icosahedron(1f), new Vector3(1.1f, 1.1f, 1.1f),
                        new Color(0.65f, 0.45f, 1f)),
                };
            _pickupMaterials = new[]
            {
                MaterialFactory.Emissive(new Color(0.35f, 1f, 0.5f), 3.5f),   // Repair
                MaterialFactory.Emissive(new Color(0.4f, 1f, 1f), 3.5f),      // Halberd
                MaterialFactory.Emissive(new Color(1f, 0.4f, 1f), 3.5f),      // Comet
                MaterialFactory.Emissive(new Color(1f, 0.67f, 0.2f), 3.5f),   // Missile
                MaterialFactory.Emissive(new Color(0.8f, 0.53f, 1f), 3.5f),   // Gravity
            };
        }

        /// <summary>敵の見た目(装甲・差し色・発光部)を1種類ぶん作る。</summary>
        private static EnemyLook MakeLook(Mesh mesh, Vector3 shape, Color color)
        {
            // サブメッシュ数より多くマテリアルを渡すと同じ面が二重に描かれるため、
            // 代用の多面体(サブメッシュ1つ)には装甲1枚だけを割り当てる
            Material[] materials = mesh != null && mesh.subMeshCount >= 4
                ? MaterialFactory.ShipMaterials(color)
                : new[] { MaterialFactory.Hull(color * 0.5f) };

            return new EnemyLook
            {
                Mesh = mesh,
                ShapeScale = shape,
                Materials = materials,
                Tint = color,
            };
        }

        private void BuildPools(Transform world)
        {
            var bulletRoot = new GameObject("Bullets").transform; bulletRoot.SetParent(world, false);
            var laserRoot = new GameObject("Lasers").transform; laserRoot.SetParent(world, false);
            var cometRoot = new GameObject("Comets").transform; cometRoot.SetParent(world, false);
            var missileRoot = new GameObject("Missiles").transform; missileRoot.SetParent(world, false);
            var enemyShotRoot = new GameObject("EnemyShots").transform; enemyShotRoot.SetParent(world, false);
            var enemyRoot = new GameObject("Enemies").transform; enemyRoot.SetParent(world, false);
            var pickupRoot = new GameObject("Pickups").transform; pickupRoot.SetParent(world, false);

            // 数が多い弾(通常ショット・レーザー・敵弾)は購入VFX(1個あたり4〜10個の
            // パーティクルシステム)を付けると内蔵GPUで重くなるため、軽い軌跡表示にしている。
            // 見せ場のコメット・ミサイル・重力球・爆発・発射炎には購入VFXを使う。
            GameObject shotVfx = HeavyProjectileVfx && Assets != null ? Assets.PlayerShotVfx : null;
            GameObject laserVfx = HeavyProjectileVfx && Assets != null ? Assets.LaserVfx : null;

            _bullets = new ActorPool<Projectile>(() => ActorFactory.CreateProjectile(bulletRoot,
                ProjectileKind.PlayerBullet, new Color(0.6f, 0.95f, 1f), 1.8f, shotVfx), 140);

            _lasers = new ActorPool<Projectile>(() => ActorFactory.CreateProjectile(laserRoot,
                ProjectileKind.HomingLaser, new Color(0.55f, 0.85f, 1f), 1.6f, laserVfx), 80);

            _comets = new ActorPool<Projectile>(() => ActorFactory.CreateProjectile(cometRoot,
                ProjectileKind.Comet, new Color(1f, 0.4f, 1f), 3f,
                Assets != null ? Assets.CometVfx : null), 12);

            _missiles = new ActorPool<Projectile>(() => ActorFactory.CreateProjectile(missileRoot,
                ProjectileKind.Missile, new Color(1f, 0.67f, 0.2f), 2.4f,
                Assets != null ? Assets.MissileVfx : null), 48);

            // 敵弾は「見えない・いつ当たったか分からない」を避けるため、
            // 自機の弾(細い青)と混ざらない大きめの赤紫にして、脈打たせる
            _enemyShots = new ActorPool<Projectile>(() => ActorFactory.CreateProjectile(enemyShotRoot,
                ProjectileKind.EnemyShot, new Color(1f, 0.22f, 0.55f), 9f,
                HeavyProjectileVfx && Assets != null ? Assets.EnemyShotVfx : null), 90);

            // 高レベルでは編隊が重なるので、同時に出せる数に余裕を持たせる
            _enemies = new ActorPool<EnemyActor>(() => ActorFactory.CreateEnemy(enemyRoot), 64);
            _pickups = new ActorPool<PickupActor>(() => ActorFactory.CreatePickup(pickupRoot), 16);

            _bullets.ReleaseAll();
            _enemies.ReleaseAll();
            _pickups.ReleaseAll();
        }

        private void BuildMeteors(Transform world)
        {
            var root = new GameObject("Meteors").transform;
            root.SetParent(world, false);
            for (int i = 0; i < Tuning.MeteorCount; i++)
            {
                var m = ActorFactory.CreateMeteor(root);
                m.Place(Rng.OnUnitSphere() * (Rng.Value01() * Tuning.MeteorFieldRadius),
                    Tuning.MeteorSizeMin + Rng.Value01() * Tuning.MeteorSizeRange, Rng);
                _meteors.Add(m);
            }
        }

        private void BuildWisps(Transform world)
        {
            var root = new GameObject("Wisps").transform;
            root.SetParent(world, false);
            for (int i = 0; i < Tuning.WispMax; i++)
            {
                var w = ActorFactory.CreateWisp(root, i);
                w.SetEquipped(false);
                _wisps.Add(w);
            }
        }

        private void BuildBeam(Transform world)
        {
            var go = ActorFactory.MakeMeshObject("Beam", ProcMesh.Cone(Tuning.BeamRadius, 1f, 12),
                MaterialFactory.Additive(new Color(0.4f, 1f, 1f), 3f), world);
            go.transform.localScale = new Vector3(1f, 1f, Tuning.BeamRange);
            go.SetActive(false);
            _beam = go.transform;
        }

        private void BuildWellVisual(Transform world)
        {
            var go = ActorFactory.MakeMeshObject("GravityWell", ProcMesh.Sphere(Tuning.WellDamageRadius * 0.5f, 2),
                MaterialFactory.Additive(new Color(0.8f, 0.53f, 1f), 1.6f), world);
            go.SetActive(false);
            _wellVisual = go.transform;

            if (Assets != null && Assets.GravityWellVfx != null)
            {
                var fx = Instantiate(Assets.GravityWellVfx, go.transform);
                ActorFactory.StripMissingScripts(fx);
                fx.transform.localPosition = Vector3.zero;
            }
        }

        private void ApplySkybox()
        {
            if (Assets != null && Assets.Skybox != null)
            {
                RenderSettings.skybox = Assets.Skybox;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.12f, 0.14f, 0.22f);
                RenderSettings.ambientEquatorColor = new Color(0.08f, 0.09f, 0.16f);
                RenderSettings.ambientGroundColor = new Color(0.03f, 0.03f, 0.06f);
            }
        }

        // ==================================================================
        // 進行
        // ==================================================================

        /// <summary>ゲームを開始する。</summary>
        public void StartGame(GameMode mode)
        {
            ResetRun(mode);
            State = GameState.Playing;
            if (Ui != null)
            {
                Ui.ShowTitle(false);
                Ui.ShowResult(false);
                Ui.ShowHelp(false);
            }
            if (Audio != null) Audio.StartBgm();
            SetCursorCaptured(true);
            RefreshHud();
        }

        /// <summary>
        /// マウスで照準(=機首=カメラ)を操作するため、プレイ中はカーソルを画面に固定する。
        /// </summary>
        public static void SetCursorCaptured(bool captured)
        {
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }

        /// <summary>タイトルへ戻る。</summary>
        public void ReturnToTitle()
        {
            ResetRun(GameMode.Normal);
            State = GameState.Title;
            if (Ui != null)
            {
                Ui.ShowTitle(true);
                Ui.ShowResult(false);
                Ui.ShowHelp(false);
                Ui.SetTitleInfo(Ranking.GetBest(GameMode.Normal), StartLevel);
            }
            SetCursorCaptured(false);
        }

        private void ResetRun(GameMode mode)
        {
            Mode = mode;
            Score.Reset(StartLevel);
            Vitals.Reset();
            Flight.Style = StyleFor(mode);
            Flight.Reset(Vector3.zero, Quaternion.identity);
            ApplyStyleToView();
            Aerobatics.Reset();
            Gun.Reset();
            LockOn.Reset();
            Sub.Reset();
            Well.Reset();
            BossDirector.Reset();
            Spawner.Reset();
            _pendingSpawns.Clear();

            ChallengeTimeLeft = Tuning.ChallengeTime;
            _damageFlash = 0f;
            _wispFireTimer = Tuning.WispFireInterval;
            _playerDeathTimer = 0f;
            _resultPending = false;

            _bullets?.ReleaseAll();
            _lasers?.ReleaseAll();
            _comets?.ReleaseAll();
            _missiles?.ReleaseAll();
            _enemyShots?.ReleaseAll();
            _enemies?.ReleaseAll();
            _pickups?.ReleaseAll();
            if (_boss != null) _boss.Deactivate();
            if (_beam != null) _beam.gameObject.SetActive(false);
            if (_wellVisual != null) _wellVisual.gameObject.SetActive(false);
            if (_ship != null)
            {
                _ship.SetVisible(true);
                _ship.ApplyModeColor(CurrentMode.Color);
            }
            foreach (var w in _wisps) w.SetEquipped(false);
            if (Audio != null) Audio.StopBeam();
            if (CameraRig != null) CameraRig.SnapToTarget(Flight);

            // 隕石は飛び方に合わせて配置し直す(奥行型では奥から流れてくる)
            for (int i = 0; i < _meteors.Count; i++) _meteors[i].Respawn(Flight.Position, Rng, Flight.Style);
        }

        /// <summary>飛び方に合わせてカメラの構えを変える。</summary>
        private void ApplyStyleToView()
        {
            if (CameraRig == null) return;
            CameraRig.LocalOffset = Flight.Style == FlightStyle.Depth
                ? new Vector3(0f, 26f, -230f)   // 奥行型:移動範囲が画面に収まる引き
                : new Vector3(0f, 17f, -95f);   // フィールド型:機体を追う近め
        }

        /// <summary>false にすると Update での自動更新を止める(テストで手動に切り替えるため)。</summary>
        public bool AutoTick = true;

        private void Update()
        {
            if (!AutoTick) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f); // 処理落ち時に飛びすぎないよう上限を設ける
            HandleMenuKeys();
            Tick(dt);
        }

        /// <summary>1フレーム分の更新(テストからも直接呼べる)。</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            _time += dt;

            if (State == GameState.Paused) return;

            var input = Input != null ? Input.Read() : new FlightInput();
            if (State != GameState.Playing) input = input.WithoutMovement();
            bool playing = State == GameState.Playing;

            // ---------- 機体モードの切り替え ----------
            if (playing && input.ModeSwitch) CycleFlightMode();

            // ---------- 曲技飛行と飛行モデル ----------
            // 曲技はフィールド型でのみ使える(奥行型では機首が固定されるため意味を成さない)
            bool allowManeuver = playing && Flight.FreezeTimer <= 0f && Flight.Style == FlightStyle.Field;
            var maneuver = Aerobatics.Step(dt, input, allowManeuver);
            if (Aerobatics.JustStarted && Audio != null) Audio.Play(Sfx.Maneuver);
            bool uturnDone = Aerobatics.JustFinished && Aerobatics.Current == ManeuverType.None;

            Vector3 previous = Flight.Position;
            Flight.Step(dt, input, CurrentMode, maneuver, uturnDone);
            if (Flight.BlinkedThisStep)
            {
                if (Audio != null) Audio.Play(Sfx.Blink);
                if (Vfx != null)
                {
                    Vfx.Play(VfxDirector.Muzzle, Flight.BlinkFrom, 2.2f);
                    Vfx.Play(VfxDirector.Muzzle, Flight.Position, 2.2f);
                }
                // 飛んだ軌跡を光の帯で残す
                if (_blinkTrail != null) _blinkTrail.Show(Flight.BlinkFrom, Flight.Position);
                if (CameraRig != null) CameraRig.AddShake(0.25f);
            }
            if (Flight.IsBoosting && Audio != null) Audio.Play(Sfx.Boost, 0.5f);

            if (_ship != null) _ship.Apply(Flight, input, dt);
            if (CameraRig != null)
            {
                CameraRig.Follow(Flight, dt, Flight.IsBoosting, Aerobatics.IsActive ? 0.55f : 0f);
            }

            if (playing)
            {
                Score.Tick(dt);
                UpdateWeapons(dt, input);
                UpdateWisps(dt);
                UpdateSpawning(dt);
            }

            UpdateProjectilePools(dt);
            UpdateEnemies(dt, playing);
            UpdateBoss(dt, playing);
            UpdateEnemyShots(dt, playing);
            UpdatePickups(dt, playing);
            UpdateMeteors(dt);
            UpdateWell(dt, playing);
            UpdateDeathSequence(dt);

            if (_damageFlash > 0f) _damageFlash = Mathf.Max(0f, _damageFlash - dt * 2.2f);

            if (playing && Mode == GameMode.Challenge)
            {
                ChallengeTimeLeft -= dt;
                if (ChallengeTimeLeft <= 0f)
                {
                    ChallengeTimeLeft = 0f;
                    GameOver();
                }
            }

            RefreshHud();
        }

        private void CycleFlightMode()
        {
            ModeIndex = FlightModes.Next(ModeIndex);
            if (_ship != null) _ship.ApplyModeColor(CurrentMode.Color);
            if (Ui != null) Ui.SetHelpText(Keys, CurrentMode, Flight.Style);
            if (Audio != null) Audio.Play(Sfx.Pickup, 0.5f);
        }

        // ==================================================================
        // 武装
        // ==================================================================

        private void UpdateWeapons(float dt, FlightInput input)
        {
            // ---------- 主砲 ----------
            if (Gun.TryFire(dt, input.Fire, Flight.FreezeTimer <= 0f, CurrentMode))
            {
                var offsets = MainGun.Offsets(Score.ShotLevel);
                foreach (float off in offsets)
                {
                    var b = _bullets.Get();
                    if (b == null) break;
                    Vector3 pos = Flight.Position + Flight.Rotation * new Vector3(off, 0f, 18f);
                    b.CruiseSpeed = 0f;
                    b.Launch(pos, Flight.Forward * Tuning.BulletSpeed + Flight.Velocity * 0.2f,
                        CurrentMode.BulletDamage, 2.2f);
                }
                if (Audio != null) Audio.Play(Sfx.Shot, 0.35f);
                if (Vfx != null) Vfx.Play(VfxDirector.Muzzle, Flight.Position + Flight.Forward * 18f, 0.6f);
            }

            // ---------- 一斉ロックオン ----------
            CollectTargets();
            int before = LockOn.LockedCount;
            var volley = LockOn.Step(dt, input.Lock, Flight.Position, Flight.Forward, _targetBuffer);
            if (LockOn.LockedCount > before && Audio != null) Audio.Play(Sfx.LockOn, 0.4f);

            if (volley.Length > 0)
            {
                foreach (var shot in volley)
                {
                    var l = _lasers.Get();
                    if (l == null) break;
                    l.CruiseSpeed = Tuning.LaserSpeed;
                    l.TurnRate = Tuning.LaserTurnRate;
                    l.Retarget = false;
                    l.SinglePass = true; // 外したら旋回して戻らず、そのまま飛び去る
                    l.Target = shot.Target;
                    l.HomingDelay = Tuning.LaserRingDelay;
                    l.Launch(Flight.Position + Flight.Forward * 15f,
                        LockOnController.VolleyLaunchVelocity(Flight.Rotation, Flight.Velocity, shot.Angle),
                        Tuning.LaserDamage, 4f);
                }
                Flight.FreezeTimer = Tuning.VolleyFreeze;
                if (Audio != null) Audio.Play(Sfx.Volley);
                if (CameraRig != null) CameraRig.AddShake(0.35f);
            }

            // ---------- サブ武器 ----------
            Sub.WellActive = Well.Active;
            var ev = Sub.Step(dt, input.Sub, Flight.FreezeTimer > 0f);
            if (ev.BeamStarted && Audio != null) Audio.StartBeam();
            if (ev.BeamStopped && Audio != null) Audio.StopBeam();

            if (ev.FiredComet) FireComet();
            if (ev.FiredMissiles) FireMissiles();
            if (ev.FiredWell)
            {
                Well.Fire(Flight.Position + Flight.Forward * 20f, Flight.Forward);
                if (Audio != null) Audio.Play(Sfx.Gravity);
            }

            UpdateBeamVisual();
        }

        private void FireComet()
        {
            CollectTargets();
            var target = HomingSolver.FindNearestInFront(Flight.Position, Flight.Forward, _targetBuffer, 0.2f);
            var c = _comets.Get();
            if (c == null) return;
            c.CruiseSpeed = Tuning.CometSpeed;
            c.TurnRate = 9f;
            c.Retarget = false;
            c.Target = target;
            c.HomingDelay = 0f;
            c.Launch(Flight.Position + Flight.Forward * 15f,
                Flight.Forward * Tuning.CometSpeed + Flight.Velocity * 0.3f, 3f, 3f);
            if (Audio != null) Audio.Play(Sfx.Comet);
        }

        private void FireMissiles()
        {
            CollectTargets();
            _targetBuffer.Sort((a, b) =>
                (a.TargetPosition - Flight.Position).sqrMagnitude
                .CompareTo((b.TargetPosition - Flight.Position).sqrMagnitude));

            for (int i = 0; i < Tuning.MissileCount; i++)
            {
                var m = _missiles.Get();
                if (m == null) break;
                float up = i % 2 == 0 ? 1f : -1f;
                Vector3 local = new Vector3(Rng.Signed() * 4f, up * 6f, 0f);
                Vector3 vel = Flight.Rotation * new Vector3(
                    Rng.Signed() * 30f,
                    up * (330f + Rng.Value01() * 130f),
                    -40f);

                m.CruiseSpeed = Tuning.MissileSpeed;
                m.TurnRate = 5.5f;
                m.Retarget = true;
                m.Target = _targetBuffer.Count > 0 ? _targetBuffer[i % _targetBuffer.Count] : null;
                m.HomingDelay = 0.25f + i * 0.04f;
                m.Launch(Flight.Position + Flight.Rotation * local, vel, 2f, 6f);
            }
            if (Audio != null) Audio.Play(Sfx.MissileLaunch);
            if (CameraRig != null) CameraRig.AddShake(0.3f);
        }

        private void UpdateBeamVisual()
        {
            if (_beam == null) return;
            bool on = Sub.BeamActive;
            if (_beam.gameObject.activeSelf != on) _beam.gameObject.SetActive(on);
            if (!on) return;
            _beam.position = Flight.Position + Flight.Forward * 18f;
            _beam.rotation = Flight.Rotation;
            float pulse = 0.88f + Random.value * 0.24f;
            _beam.localScale = new Vector3(pulse, pulse, Tuning.BeamRange);
        }

        private void CollectTargets()
        {
            _targetBuffer.Clear();
            _enemies.ForEachActive(e => _targetBuffer.Add(e));
            if (_boss != null && _boss.Active) _targetBuffer.Add(_boss);
        }

        // ==================================================================
        // ウィスプ
        // ==================================================================

        private void UpdateWisps(float dt)
        {
            for (int i = 0; i < _wisps.Count; i++)
            {
                bool equipped = i < Score.WispCount;
                _wisps[i].SetEquipped(equipped);
                if (equipped) _wisps[i].Follow(dt, Flight.Position, Flight.Rotation, _time);
            }

            if (Score.WispCount <= 0) return;

            _wispFireTimer -= dt;
            if (_wispFireTimer > 0f) return;
            _wispFireTimer = Tuning.WispFireInterval;

            CollectTargets();
            for (int i = 0; i < Score.WispCount; i++)
            {
                var b = _bullets.Get();
                if (b == null) break;
                Vector3 origin = _wisps[i].transform.position;
                var target = HomingSolver.FindNearestInFront(origin, Flight.Forward, _targetBuffer, -0.2f);
                Vector3 dir = target != null
                    ? (target.TargetPosition - origin).normalized
                    : Flight.Forward;
                b.CruiseSpeed = 0f;
                b.Launch(origin + dir * 8f, dir * Tuning.BulletSpeed, CurrentMode.BulletDamage, 2.2f);
            }
            if (Audio != null) Audio.Play(Sfx.Shot, 0.25f);
        }

        // ==================================================================
        // 出現
        // ==================================================================

        private void UpdateSpawning(float dt)
        {
            bool bossActive = _boss != null && _boss.Active;

            // 編隊(10種)を抽選して、時間差つきの出現予約に展開する。
            // 敵は倒すまで居座るので、画面が飽和しないよう同時出現数で頭打ちにする
            var pattern = Spawner.Step(dt, Score.Level, bossActive, Mode);
            bool crowded = ActiveEnemyCount + _pendingSpawns.Count
                           >= DifficultyCurve.MaxLiveEnemies(Score.Level);
            if (pattern != null && !crowded)
            {
                _pendingSpawns.AddRange(Spawner.BuildWave(
                    pattern, Score.Level, Flight.Position, Flight.Rotation, Flight.Style));
            }

            for (int i = _pendingSpawns.Count - 1; i >= 0; i--)
            {
                var pending = _pendingSpawns[i];
                pending.Delay -= dt;
                if (pending.Delay > 0f)
                {
                    _pendingSpawns[i] = pending;
                    continue;
                }
                SpawnFromInfo(pending.Info);
                _pendingSpawns.RemoveAt(i);
            }

            if (BossDirector.ShouldSpawn(Score.Score, bossActive, _boss != null && _boss.Dying, Mode))
            {
                SpawnBoss();
            }
        }

        /// <summary>設定どおりに敵を1機出す。</summary>
        private EnemyActor SpawnFromInfo(EnemySpawnInfo info)
        {
            var actor = _enemies.Get();
            if (actor == null) return null;
            actor.Setup(info, _enemyLooks[(int)info.Kind]);
            return actor;
        }

        /// <summary>敵を1機出現させる(テスト・デバッグからも呼べる)。</summary>
        public EnemyActor SpawnEnemy(EnemyKind? forced = null)
        {
            var info = Spawner.PickInfo(Score.Level, Flight.Position, Flight.Forward, Flight.Style);
            if (forced.HasValue)
            {
                info.Kind = forced.Value;
                info.Hp = DifficultyCurve.EnemyHp(info.Size, info.Kind, Score.Level);
            }
            return SpawnFromInfo(info);
        }

        /// <summary>編隊を即座に出す(デバッグ・テスト用)。</summary>
        public void SpawnPattern(EnemyPattern pattern)
        {
            if (pattern == null) return;
            _pendingSpawns.AddRange(Spawner.BuildWave(
                pattern, Score.Level, Flight.Position, Flight.Rotation, Flight.Style));
        }

        /// <summary>ボスを出現させる。</summary>
        public void SpawnBoss()
        {
            if (_boss == null) return;
            Vector3 pos = Flight.Position + Flight.Forward * (Tuning.SpawnDistance + 200f);
            _boss.Spawn(pos, Score.Level);
            if (Audio != null) Audio.Play(Sfx.Alarm);
            if (CameraRig != null) CameraRig.AddShake(0.4f);
        }

        // ==================================================================
        // 飛翔体
        // ==================================================================

        private void UpdateProjectilePools(float dt)
        {
            StepProjectiles(_bullets, dt);
            StepProjectiles(_lasers, dt);
            StepProjectiles(_comets, dt);
            StepProjectiles(_missiles, dt);
        }

        private void StepProjectiles(ActorPool<Projectile> pool, float dt)
        {
            pool.ForEachActive(p =>
            {
                if (p.Retarget && (p.Target == null || !p.Target.IsAlive))
                {
                    CollectTargets();
                    p.Target = HomingSolver.FindNearest(p.transform.position, _targetBuffer);
                }
                if (!p.Step(dt) || (p.transform.position - Flight.Position).sqrMagnitude >
                    Tuning.DespawnDistance * Tuning.DespawnDistance)
                {
                    pool.Release(p);
                }
            });
        }

        // ==================================================================
        // 敵
        // ==================================================================

        private void UpdateEnemies(float dt, bool playing)
        {
            _enemies.ForEachActive(enemy =>
            {
                if (!enemy.IsActive) return;

                if (playing)
                {
                    Vector3 pull = Well.PullDelta(enemy.transform.position, dt);
                    if (pull != Vector3.zero) enemy.ApplyPull(pull);
                }

                // 敵が合わせるのは「自機の基本速度」。ブーストしたぶんだけ置き去りにできる
                Vector3 pace = Flight.Style == FlightStyle.Depth
                    ? Vector3.forward * Tuning.DepthCruiseSpeed
                    : Flight.Forward * Mathf.Min(Flight.ForwardSpeed, Tuning.EnemyMaxSpeed * 0.8f);
                var anchor = new PlayerAnchor(Flight.Position, Flight.Velocity, pace);
                if (!enemy.Step(dt, anchor, Score.Level, out var fire, Flight.Style))
                {
                    DespawnEnemy(enemy);
                    return;
                }

                if (fire.Wants && playing) FireEnemyShot(enemy, fire);

                // 重力球の継続ダメージ
                if (playing && Well.IsInDamageRadius(enemy.transform.position, enemy.Size))
                {
                    if (DamageEnemy(enemy, Tuning.WellDps * dt)) return;
                }

                // 通常弾
                _bullets.ForEachActive(b =>
                {
                    if (!enemy.IsActive || !b.IsActive) return;
                    float r = enemy.HitRadius;
                    if ((b.transform.position - enemy.transform.position).sqrMagnitude < r * r)
                    {
                        _bullets.Release(b);
                        if (Vfx != null) Vfx.Play(VfxDirector.Hit, b.transform.position, 0.6f);
                        DamageEnemy(enemy, b.Damage);
                    }
                });

                // 追尾兵器
                HitByPool(_lasers, enemy);
                HitByPool(_comets, enemy);
                HitByPool(_missiles, enemy);

                // 照射ビーム
                if (enemy.IsActive && Sub.BeamActive && IsInBeam(enemy.transform.position, enemy.Size))
                {
                    if (DamageEnemy(enemy, Tuning.BeamDps * dt)) return;
                }

                if (!enemy.IsActive) return;

                // 接触ダメージは廃止。敵とはすり抜け、被弾は弾によるものだけにしている
                float dist = (enemy.transform.position - Flight.Position).magnitude;

                // グレイズ(敵すれすれ通過)
                if (playing && !enemy.Grazed && dist < enemy.Size + Tuning.PlayerHitRadius + Tuning.GrazePad)
                {
                    enemy.Grazed = true;
                    Score.RegisterGraze();
                    if (Audio != null) Audio.Play(Sfx.LockOn, 0.25f);
                }
            });
        }

        private void HitByPool(ActorPool<Projectile> pool, EnemyActor enemy)
        {
            pool.ForEachActive(p =>
            {
                if (!enemy.IsActive || !p.IsActive) return;
                float r = enemy.ProjectileRadius;
                if ((p.transform.position - enemy.transform.position).sqrMagnitude < r * r)
                {
                    if (Vfx != null) Vfx.Play(VfxDirector.Hit, p.transform.position, 0.8f);
                    pool.Release(p);
                    DamageEnemy(enemy, p.Damage);
                }
            });
        }

        private bool IsInBeam(Vector3 position, float radius)
        {
            Vector3 local = Quaternion.Inverse(Flight.Rotation) * (position - Flight.Position);
            if (local.z < 0f || local.z > Tuning.BeamRange) return false;
            float r = Tuning.BeamRadius + radius;
            return local.x * local.x + local.y * local.y < r * r;
        }

        /// <summary>敵にダメージを与える。倒したら true。</summary>
        public bool DamageEnemy(EnemyActor enemy, float amount)
        {
            if (enemy == null || !enemy.IsActive) return false;
            enemy.Hp -= amount;
            if (enemy.Hp > 0f) return false;
            DestroyEnemy(enemy, true);
            return true;
        }

        private void DestroyEnemy(EnemyActor enemy, bool awardScore)
        {
            Vector3 pos = enemy.transform.position;
            LockOn.Remove(enemy);
            _enemies.Release(enemy);

            if (Vfx != null) Vfx.Play(VfxDirector.Explosion, pos, 1f, enemy.TintColor);
            if (Audio != null) Audio.Play(Sfx.Explosion, 0.5f);

            if (!awardScore) return;

            Score.RegisterKill(enemy.IsLarge);
            if (ItemDrops.ShouldDrop(Rng, Sub.HasWeapon)) SpawnPickup(pos, ItemDrops.PickType(Rng));
        }

        private void DespawnEnemy(EnemyActor enemy)
        {
            LockOn.Remove(enemy);
            _enemies.Release(enemy);
        }

        /// <summary>
        /// 敵の射撃。弾数と広がりは種類ごとに変わる。
        /// 画面上の敵弾が増えすぎたときは見送り、避けられない弾幕にならないようにする。
        /// </summary>
        private void FireEnemyShot(EnemyActor enemy, EnemyFireOrder order)
        {
            int count = Mathf.Max(1, order.Count);
            if (_enemyShots.ActiveCount + count > Tuning.MaxEnemyShots) return;

            Vector3 origin = enemy.transform.position;
            Vector3 dir = (Flight.Position - origin);
            if (dir.sqrMagnitude < 1e-4f) return;
            dir.Normalize();

            Vector3 side = Vector3.Cross(dir, Vector3.up);
            side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right;

            for (int i = 0; i < count; i++)
            {
                var shot = _enemyShots.Get();
                if (shot == null) break;

                // -1..+1 に割り振って左右へ広げる
                float t = count == 1 ? 0f : (i / (float)(count - 1)) * 2f - 1f;
                Vector3 aim = Quaternion.AngleAxis(t * order.SpreadDeg, Vector3.Cross(side, dir)) * dir;

                shot.CruiseSpeed = 0f;
                shot.Launch(origin, aim * Tuning.GunnerShotSpeed, Tuning.EnemyShotDamage, 5f);
            }
            if (Audio != null) Audio.Play(Sfx.Shot, 0.25f);
        }

        // ==================================================================
        // ボス
        // ==================================================================

        private void UpdateBoss(float dt, bool playing)
        {
            if (_boss == null) return;

            if (_boss.Dying)
            {
                if (_boss.StepDying(dt))
                {
                    Vector3 pos = _boss.transform.position;
                    if (Vfx != null) Vfx.Play(VfxDirector.BigExplosion, pos, 2.2f);
                    if (Audio != null) Audio.Play(Sfx.Explosion);
                    if (CameraRig != null) CameraRig.AddShake(1.6f);
                    _boss.Deactivate();
                }
                else if (Random.value < dt * 16f && Vfx != null)
                {
                    Vfx.Play(VfxDirector.Explosion,
                        _boss.transform.position + Random.insideUnitSphere * 60f, 0.9f);
                }
                return;
            }

            if (!_boss.Active) return;

            var action = _boss.Step(dt, Flight.Position, Score.Level, Flight.Style);
            if (playing && action.FireAimed)
            {
                foreach (var v in BossBrain.AimedShotVelocities(_boss.transform.position, Flight.Position))
                {
                    var shot = _enemyShots.Get();
                    if (shot == null) break;
                    shot.CruiseSpeed = 0f;
                    shot.Launch(_boss.transform.position, v, Tuning.BossShotDamage, 6f);
                }
            }
            if (playing && action.FireRadial)
            {
                float baseAngle = Rng.Value01() * Mathf.PI * 2f;
                foreach (var v in BossBrain.RadialShotVelocities(_boss.transform.position, Flight.Position, baseAngle))
                {
                    var shot = _enemyShots.Get();
                    if (shot == null) break;
                    shot.CruiseSpeed = 0f;
                    shot.Launch(_boss.transform.position, v, Tuning.BossShotDamage, 6f);
                }
                if (Audio != null) Audio.Play(Sfx.Volley, 0.5f);
            }

            // 弾との衝突
            _bullets.ForEachActive(b =>
            {
                if (!_boss.Active || !b.IsActive) return;
                float r = _boss.HitRadius;
                if ((b.transform.position - _boss.transform.position).sqrMagnitude < r * r)
                {
                    _bullets.Release(b);
                    if (Vfx != null) Vfx.Play(VfxDirector.Hit, b.transform.position, 0.7f);
                    HitBoss(b.Damage);
                }
            });
            BossHitByPool(_lasers);
            BossHitByPool(_comets);
            BossHitByPool(_missiles);

            if (playing && Sub.BeamActive && _boss.Active && IsInBeam(_boss.transform.position, _boss.Size))
            {
                HitBoss(Tuning.BeamDps * dt);
            }

            // 接触ダメージは廃止(ボスも同じ。被弾は弾によるものだけ)
        }

        private void BossHitByPool(ActorPool<Projectile> pool)
        {
            pool.ForEachActive(p =>
            {
                if (_boss == null || !_boss.Active || !p.IsActive) return;
                float r = _boss.HitRadius + 6f;
                if ((p.transform.position - _boss.transform.position).sqrMagnitude < r * r)
                {
                    if (Vfx != null) Vfx.Play(VfxDirector.Hit, p.transform.position, 0.9f);
                    pool.Release(p);
                    HitBoss(p.Damage);
                }
            });
        }

        /// <summary>ボスにダメージを与える。</summary>
        public void HitBoss(float amount)
        {
            if (_boss == null || !_boss.Active) return;
            if (!_boss.TakeDamage(amount)) return;

            _boss.Active = false;
            _boss.Dying = true;
            _boss.DyingTime = 0f;
            LockOn.Remove(_boss);

            // 残っているボス弾を消す(理不尽な被弾を防ぐ)
            _enemyShots.ForEachActive(s =>
            {
                if (Vfx != null) Vfx.Play(VfxDirector.Hit, s.transform.position, 0.4f);
                _enemyShots.Release(s);
            });

            Score.RegisterBossDefeat();
            BossDirector.OnDefeated(Score.Score);
            SpawnPickup(_boss.transform.position, ItemType.Repair);
            if (Vfx != null) Vfx.Play(VfxDirector.Explosion, _boss.transform.position, 1.6f);
            if (CameraRig != null) CameraRig.AddShake(0.6f);
        }

        // ==================================================================
        // 敵弾・アイテム・隕石
        // ==================================================================

        private void UpdateEnemyShots(float dt, bool playing)
        {
            _enemyShots.ForEachActive(s =>
            {
                if (!s.Step(dt))
                {
                    _enemyShots.Release(s);
                    return;
                }

                // 重力球は敵弾も飲み込む
                if (Well.EatsShotAt(s.transform.position))
                {
                    if (Vfx != null) Vfx.Play(VfxDirector.Hit, s.transform.position, 0.4f);
                    _enemyShots.Release(s);
                    return;
                }

                if (!playing) return;

                float r = Tuning.PlayerHitRadius + 8f;
                if ((s.transform.position - Flight.Position).sqrMagnitude >= r * r) return;

                if (Aerobatics.IsDeflecting)
                {
                    // バレルロール中は弾き飛ばす
                    if (Vfx != null) Vfx.Play(VfxDirector.Hit, s.transform.position, 0.8f);
                    _enemyShots.Release(s);
                    return;
                }

                _enemyShots.Release(s);
                DamagePlayer(s.Damage);
            });
        }

        private void UpdatePickups(float dt, bool playing)
        {
            _pickups.ForEachActive(item =>
            {
                bool taken = item.Step(dt, Flight.Position, out bool expired);
                if (expired)
                {
                    _pickups.Release(item);
                    return;
                }
                if (!taken || !playing) return;

                if (item.Type == ItemType.Repair)
                {
                    Vitals.Heal(Tuning.RepairHeal);
                    Score.AddScore(Tuning.RepairScore);
                }
                else
                {
                    Sub.Equip(SubWeapons.FromItem(item.Type));
                    Score.AddScore(Tuning.ItemScore);
                }
                if (Audio != null) Audio.Play(Sfx.Pickup);
                _pickups.Release(item);
            });
        }

        /// <summary>アイテムを落とす。</summary>
        public PickupActor SpawnPickup(Vector3 position, ItemType type)
        {
            var item = _pickups.Get();
            if (item == null) return null;
            Vector3 vel = Rng.OnUnitSphere() * 30f;
            item.Setup(type, position, vel, _pickupMaterials[(int)type]);
            return item;
        }

        private void UpdateMeteors(float dt)
        {
            for (int i = 0; i < _meteors.Count; i++)
            {
                var m = _meteors[i];
                m.Step(dt);

                // 遠すぎる(奥行型では後ろへ抜けた)隕石は湧き直させ、景観を保つ
                bool passed = Flight.Style == FlightStyle.Depth &&
                              m.transform.position.z < Flight.Position.z - 250f;
                if (passed || (m.transform.position - Flight.Position).sqrMagnitude >
                    Tuning.DespawnDistance * Tuning.DespawnDistance)
                {
                    m.Respawn(Flight.Position, Rng, Flight.Style);
                    continue;
                }

                _bullets.ForEachActive(b =>
                {
                    float r = m.HitRadius;
                    if ((b.transform.position - m.transform.position).sqrMagnitude < r * r)
                    {
                        _bullets.Release(b);
                        DamageMeteor(m, b.Damage);
                    }
                });
                MeteorHitByPool(_comets, m);
                MeteorHitByPool(_missiles, m);

                if (Sub.BeamActive && IsInBeam(m.transform.position, m.Size))
                {
                    DamageMeteor(m, Tuning.BeamDps * dt);
                }
                if (Well.IsInDamageRadius(m.transform.position, m.Size))
                {
                    DamageMeteor(m, Tuning.WellDps * dt);
                }
            }
        }

        private void MeteorHitByPool(ActorPool<Projectile> pool, MeteorActor meteor)
        {
            pool.ForEachActive(p =>
            {
                float r = meteor.ProjectileRadius;
                if ((p.transform.position - meteor.transform.position).sqrMagnitude < r * r)
                {
                    if (Vfx != null) Vfx.Play(VfxDirector.Hit, p.transform.position, 0.7f);
                    pool.Release(p);
                    DamageMeteor(meteor, p.Damage);
                }
            });
        }

        /// <summary>隕石にダメージを与える。壊れたら true。</summary>
        public bool DamageMeteor(MeteorActor meteor, float amount)
        {
            if (meteor == null || !meteor.TakeDamage(amount)) return false;

            if (Vfx != null) Vfx.Play(VfxDirector.Explosion, meteor.transform.position, 1.1f,
                new Color(0.6f, 0.67f, 0.73f));
            if (Audio != null) Audio.Play(Sfx.Explosion, 0.4f);
            if (Rng.Value01() < Tuning.RockDropChance) SpawnPickup(meteor.transform.position, ItemDrops.PickType(Rng));
            meteor.Respawn(Flight.Position, Rng, Flight.Style);
            return true;
        }

        private void UpdateWell(float dt, bool playing)
        {
            Well.Step(dt);
            Sub.WellActive = Well.Active;

            if (_wellVisual != null)
            {
                bool on = Well.Active;
                if (_wellVisual.gameObject.activeSelf != on) _wellVisual.gameObject.SetActive(on);
                if (on)
                {
                    _wellVisual.position = Well.Position;
                    float pulse = Well.Anchored ? 1f + Mathf.Sin(_time * 8f) * 0.12f : 0.7f;
                    _wellVisual.localScale = Vector3.one * pulse;
                }
            }

            if (Well.JustExpired && Vfx != null) Vfx.Play(VfxDirector.Explosion, Well.Position, 1.4f);
        }

        // ==================================================================
        // 被弾とゲームオーバー
        // ==================================================================

        /// <summary>自機にダメージを与える。</summary>
        public DamageResult DamagePlayer(float amount)
        {
            var result = Vitals.TakeDamage(amount, CurrentMode, Mode, Flight.IsInvincible, GodMode);
            if (result.Ignored)
            {
                if (CameraRig != null) CameraRig.AddShake(0.35f);
                return result;
            }

            Flight.TakeHit();
            Score.BreakCombo();
            // 被弾は画面全体を赤く光らせて分かるようにする
            _damageFlash = 1f;
            if (CameraRig != null) CameraRig.AddShake(Mathf.Min(1.5f, 0.6f + result.Dealt / 25f));
            if (Audio != null) Audio.Play(Sfx.Damage);
            if (Vfx != null) Vfx.Play(VfxDirector.Hit, Flight.Position, 1.2f);

            if (result.Fatal) GameOver();
            return result;
        }

        /// <summary>ゲームオーバー(チャレンジは時間切れ)。</summary>
        public void GameOver()
        {
            if (State == GameState.GameOver) return;
            State = GameState.GameOver;

            bool challenge = Mode == GameMode.Challenge;
            Sub.StopBeam();
            LockOn.Reset();
            SetCursorCaptured(false);
            if (Audio != null) Audio.StopBeam();
            if (_beam != null) _beam.gameObject.SetActive(false);

            if (!challenge)
            {
                if (Vfx != null) Vfx.Play(VfxDirector.Explosion, Flight.Position, 1.6f);
                if (_ship != null) _ship.SetVisible(false);
                _playerDeathTimer = 0.9f;
                _resultPending = true;
                if (CameraRig != null) CameraRig.AddShake(1.5f);
            }
            else
            {
                ShowResult();
            }
        }

        private void UpdateDeathSequence(float dt)
        {
            if (_playerDeathTimer <= 0f) return;
            _playerDeathTimer -= dt;

            if (Random.value < dt * 14f && Vfx != null)
            {
                Vfx.Play(VfxDirector.Explosion, Flight.Position + Random.insideUnitSphere * 30f, 0.9f);
            }

            if (_playerDeathTimer > 0f) return;

            if (Vfx != null) Vfx.Play(VfxDirector.BigExplosion, Flight.Position, 2.4f);
            if (CameraRig != null) CameraRig.AddShake(1.6f);
            if (_resultPending) ShowResult();
        }

        private void ShowResult()
        {
            _resultPending = false;
            bool challenge = Mode == GameMode.Challenge;

            bool newRecord = Ranking.TrySetBest(Mode, Score.Score);
            List<int> ranking = null;
            if (!challenge && Mode != GameMode.Free) ranking = Ranking.SubmitScore(Score.Score);

            if (Ui != null)
            {
                Ui.SetResult(challenge, Score.Score, Score.KillCount, Score.MaxCombo, Score.GrazeCount,
                    Ranking.GetBest(Mode), newRecord, ranking);
                Ui.ShowResult(true);
                Ui.SetBoss(false, 0f);
            }
        }

        // ==================================================================
        // HUD とメニュー操作
        // ==================================================================

        private void RefreshHud()
        {
            if (Ui == null) return;

            Ui.SetScore(Score.Score);
            Ui.SetLevel(Score.Level);
            Ui.SetHp(Vitals.Ratio);
            Ui.SetMode(CurrentMode);
            Ui.SetSub(Sub.Equipped, Sub.GaugeRatio);
            Ui.SetGun(Score.ShotLevel);
            Ui.SetWisp(Score.WispCount);
            Ui.SetCombo(Score.Combo);
            Ui.SetLockCount(LockOn.LockedCount);
            Ui.SetChallengeTime(ChallengeTimeLeft, Mode == GameMode.Challenge && State == GameState.Playing);
            Ui.SetBoost(Flight.Boost.Charge, Flight.Boost.IsExhausted);
            Ui.SetDamageFlash(_damageFlash);
            Ui.SetBoss(_boss != null && _boss.Active, _boss != null ? _boss.HpRatio : 0f);
            Ui.SetWarning(Flight.OutOfBounds ? "RETURN TO COMBAT AREA" : "");

            UpdateBossIndicator();
            UpdateLockMarkers();

            if (Ui.Radar != null)
            {
                Ui.Radar.Begin();
                _enemies.ForEachActive(e => Ui.Radar.Plot(e.transform.position, Flight.Position, Flight.Rotation,
                    e.Kind == EnemyKind.Gunner ? new Color(1f, 0.65f, 0.2f) : new Color(1f, 0.35f, 0.45f)));
                _pickups.ForEachActive(p => Ui.Radar.Plot(p.transform.position, Flight.Position, Flight.Rotation,
                    new Color(0.4f, 1f, 0.6f), 6f));
                if (_boss != null && _boss.Active)
                {
                    Ui.Radar.Plot(_boss.transform.position, Flight.Position, Flight.Rotation, Color.red, 14f);
                }
                Ui.Radar.End();
            }
        }

        /// <summary>ロックオン中の敵に枠を出す。捕捉状況が一目で分かるようにする。</summary>
        private void UpdateLockMarkers()
        {
            var markers = Ui != null ? Ui.Markers : null;
            var cam = CameraRig != null ? CameraRig.Camera : null;
            if (markers == null) return;

            markers.Begin();
            if (cam != null)
            {
                // 細い青の円(ZONE OF THE ENDERS のロックオン表示のイメージ)
                var color = new Color(0.45f, 0.85f, 1f, 0.95f);
                var locked = LockOn.Locked;
                for (int i = 0; i < locked.Count; i++)
                {
                    var target = locked[i];
                    if (target == null || !target.IsAlive) continue;
                    float size = target is EnemyActor enemy ? enemy.Size : Tuning.BossSize;
                    markers.Plot(cam, target.TargetPosition, color, size * 2.4f);
                }
            }
            markers.End();
        }

        /// <summary>画面外にいるボスの方向を、画面端の矢印で示す。</summary>
        private void UpdateBossIndicator()
        {
            var cam = CameraRig != null ? CameraRig.Camera : null;
            if (Ui == null) return;
            if (_boss == null || !_boss.Active || cam == null)
            {
                Ui.SetBossDirection(false, Vector2.zero, 0f);
                return;
            }

            Vector3 vp = cam.WorldToViewportPoint(_boss.transform.position);
            bool onScreen = vp.z > 0f && vp.x > 0.06f && vp.x < 0.94f && vp.y > 0.06f && vp.y < 0.94f;
            if (onScreen)
            {
                Ui.SetBossDirection(false, Vector2.zero, 0f);
                return;
            }

            Vector2 dir = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (vp.z < 0f) dir = -dir;
            if (dir.sqrMagnitude < 1e-5f) dir = Vector2.up;
            dir.Normalize();

            Vector2 pos = new Vector2(dir.x * 760f, dir.y * 420f);
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
            Ui.SetBossDirection(true, pos, angle);
        }

        /// <summary>タイトル・リザルト・ポーズのキー操作。</summary>
        private void HandleMenuKeys()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;

            if (State == GameState.Title)
            {
                if (kb.digit1Key.wasPressedThisFrame) StartGame(GameMode.Normal);
                else if (kb.digit2Key.wasPressedThisFrame) StartGame(GameMode.Challenge);
                else if (kb.digit3Key.wasPressedThisFrame) StartGame(GameMode.Free);
                else if (kb.lKey.wasPressedThisFrame) CycleStartLevel();
                else if (Input != null && Input.HelpPressed()) ToggleHelp();
                return;
            }

            if (State == GameState.GameOver)
            {
                if (kb.rKey.wasPressedThisFrame) StartGame(Mode);
                else if (kb.tKey.wasPressedThisFrame) ReturnToTitle();
                return;
            }

            if (Input != null && Input.HelpPressed()) ToggleHelp();
            if (State == GameState.Paused && kb.tKey.wasPressedThisFrame) ReturnToTitle();
        }

        /// <summary>ポーズ(ヘルプ)の切り替え。</summary>
        public void ToggleHelp()
        {
            if (State == GameState.Playing)
            {
                State = GameState.Paused;
                SetCursorCaptured(false);
                if (Ui != null) { Ui.SetHelpText(Keys, CurrentMode, Flight.Style); Ui.ShowHelp(true); }
            }
            else if (State == GameState.Paused)
            {
                State = GameState.Playing;
                SetCursorCaptured(true);
                if (Ui != null) Ui.ShowHelp(false);
            }
            else if (State == GameState.Title && Ui != null)
            {
                bool show = !Ui.IsHelpVisible;
                Ui.SetHelpText(Keys, CurrentMode, Flight.Style);
                Ui.ShowHelp(show);
            }
        }

        /// <summary>開始レベルを 1 → 3 → 5 と切り替える。</summary>
        public void CycleStartLevel()
        {
            StartLevel = RankingBoard.CycleStartLevel(StartLevel);
            Ranking.SetStartLevel(StartLevel);
            if (Ui != null) Ui.SetTitleInfo(Ranking.GetBest(GameMode.Normal), StartLevel);
        }
    }
}
