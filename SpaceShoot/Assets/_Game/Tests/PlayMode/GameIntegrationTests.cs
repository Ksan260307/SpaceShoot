using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GravityZero.Tests
{
    /// <summary>
    /// 組み上がったゲーム(GameBootstrap)を実際に動かす統合テスト。
    /// 進行は AutoTick を切って手動で回し、フレームレートに左右されないようにしている。
    /// </summary>
    public class GameIntegrationTests
    {
        private GameObject _root;
        private GameDirector _game;
        private const float Dt = 1f / 60f;

        [SetUp]
        public void SetUp()
        {
            // Awake より前に乱数と保存先を差し替えるため、いったん無効な状態で組み立てる
            _root = new GameObject("BootstrapTest");
            _root.SetActive(false);
            var boot = _root.AddComponent<GameBootstrap>();
            boot.RandomOverride = new DeterministicRandomSource(1234);
            boot.StoreOverride = new MemoryStore();
            _root.SetActive(true);

            _game = boot.Director;
            _game.AutoTick = false;
            _game.Input.Override = new FlightInput();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }

        private void Step(float seconds, FlightInput? input = null)
        {
            if (input.HasValue) _game.Input.Override = input.Value;
            int steps = Mathf.Max(1, Mathf.RoundToInt(seconds / Dt));
            for (int i = 0; i < steps; i++) _game.Tick(Dt);
        }

        // ---------- 起動 ----------

        [Test]
        public void Bootstrap_BuildsTheWholeGame()
        {
            Assert.IsNotNull(_game);
            Assert.IsTrue(_game.IsBuilt);
            Assert.IsNotNull(_game.Ui);
            Assert.IsNotNull(_game.CameraRig);
            Assert.IsNotNull(_game.Boss);
            Assert.AreEqual(GameState.Title, _game.State);
            Assert.AreEqual(Tuning.MeteorCount, _game.Meteors.Count);
            Assert.AreEqual(Tuning.WispMax, _game.Wisps.Count);
        }

        [Test]
        public void NormalAndChallenge_UseTheDepthStyle()
        {
            _game.StartGame(GameMode.Normal);
            Assert.AreEqual(FlightStyle.Depth, _game.Style);

            _game.StartGame(GameMode.Challenge);
            Assert.AreEqual(FlightStyle.Depth, _game.Style);
        }

        [Test]
        public void FreeFlight_KeepsTheFieldStyle()
        {
            _game.StartGame(GameMode.Free);
            Assert.AreEqual(FlightStyle.Field, _game.Style, "フリーフライトは3D自由飛行のまま");
        }

        [Test]
        public void AerobaticsAreUnavailableInTheDepthStyle()
        {
            _game.StartGame(GameMode.Normal);
            Step(Dt, new FlightInput { Throttle = 1f });
            Step(Dt, new FlightInput());
            Step(Dt, new FlightInput { Throttle = 1f });

            Assert.IsFalse(_game.Aerobatics.IsActive, "奥行型では宙返りが出ない");
            Assert.AreEqual(Quaternion.identity, _game.Flight.Rotation);
        }

        [Test]
        public void DepthStyle_KeepsTheShipInsideTheMovementBounds()
        {
            _game.StartGame(GameMode.Normal);
            Step(6f, new FlightInput { Strafe = 1f, Lift = 1f });

            Assert.LessOrEqual(_game.Flight.Position.x, Tuning.DepthBoundX + 0.01f);
            Assert.LessOrEqual(_game.Flight.Position.y, Tuning.DepthBoundY + 0.01f);
            Assert.Greater(_game.Flight.Position.z, 500f, "奥へは進み続ける");
        }

        [Test]
        public void DepthStyle_ZeroShiftMovesSideways()
        {
            _game.StartGame(GameMode.Normal);
            Vector3 before = _game.Flight.Position;
            Step(Dt, new FlightInput { Blink = true, Strafe = 1f });

            Assert.Greater(_game.Flight.Position.x - before.x, Tuning.DepthBlinkDistance * 0.7f);
        }

        [Test]
        public void WavesArriveAsFormations()
        {
            // 自動出現に混ざらないよう、湧かないモードで編隊だけを出す
            _game.StartGame(GameMode.Free);
            var pattern = PatternLibrary.Find("LINE");
            _game.SpawnPattern(pattern);

            Step(0.6f);
            Assert.AreEqual(pattern.Count, _game.ActiveEnemyCount, "編隊のぶんだけ出そろう");
            Assert.AreEqual(0, _game.PendingSpawnCount);
        }

        [Test]
        public void DelayedFormationMembersArriveLater()
        {
            _game.StartGame(GameMode.Free);
            _game.SpawnPattern(PatternLibrary.Find("COLUMN"));

            Step(Dt);
            int first = _game.ActiveEnemyCount;
            Assert.Greater(_game.PendingSpawnCount, 0, "残りは時間差で出る");

            Step(1.5f);
            Assert.Greater(_game.ActiveEnemyCount, first);
        }

        [Test]
        public void BoostRunsOutAndRecovers()
        {
            _game.StartGame(GameMode.Normal);
            Assert.AreEqual(1f, _game.Flight.Boost.Charge);

            Step(1f, new FlightInput { Boost = true });
            Assert.IsTrue(_game.Flight.IsBoosting);
            Assert.Less(_game.Flight.Boost.Charge, 1f);

            Step(3f, new FlightInput { Boost = true });
            Assert.IsFalse(_game.Flight.IsBoosting, "押しっぱなしでは走り続けられない");

            Step(5f, new FlightInput());
            Assert.Greater(_game.Flight.Boost.Charge, 0.3f, "離せば回復する");
        }

        [Test]
        public void OptionsChangeAndPersist()
        {
            float before = _game.Settings.MouseSensitivity;
            _game.StepOption(GameUi.OptionId.Sensitivity, 1);
            Assert.Greater(_game.Settings.MouseSensitivity, before);
            Assert.AreEqual(_game.Settings.MouseSensitivity, _game.Input.MouseSensitivity,
                "設定が入力へ反映される");

            _game.StepOption(GameUi.OptionId.InvertY, 1);
            Assert.IsTrue(_game.Input.InvertMouseY);

            _game.StepOption(GameUi.OptionId.SfxVolume, -1);
            Assert.AreEqual(_game.Settings.SfxVolume, _game.Audio.SfxVolume);

            // 保存されているので、読み直しても同じ
            var reloaded = new GameSettings();
            reloaded.Load(_game.Store);
            Assert.That(reloaded.MouseSensitivity, Is.EqualTo(_game.Settings.MouseSensitivity).Within(0.0001f));
        }

        [Test]
        public void ScreenShakeSettingCanBeTurnedOff()
        {
            _game.StartGame(GameMode.Normal);
            for (int i = 0; i < 10; i++) _game.StepOption(GameUi.OptionId.ScreenShake, -1);
            Assert.AreEqual(0f, _game.Settings.ScreenShake);
            Assert.AreEqual(0f, _game.CameraRig.ShakeScale);

            _game.CameraRig.ShakeIntensity = 0f;
            _game.CameraRig.AddShake(1.5f);
            Assert.AreEqual(0f, _game.CameraRig.ShakeIntensity, "揺れを切れる");
        }

        [Test]
        public void KeysCanBeRebound()
        {
            Assert.IsFalse(_game.RebindTarget.HasValue);

            _game.BeginRebind(GameAction.Fire);
            Assert.AreEqual(GameAction.Fire, _game.RebindTarget);

            _game.CompleteRebind("Z");
            Assert.AreEqual("Z", _game.Keys.Get(GameAction.Fire));
            Assert.IsFalse(_game.RebindTarget.HasValue);

            var reloaded = new KeyConfig();
            reloaded.Load(_game.Store);
            Assert.AreEqual("Z", reloaded.Get(GameAction.Fire), "保存される");
        }

        [Test]
        public void ResettingOptionsRestoresDefaults()
        {
            _game.BeginRebind(GameAction.Fire);
            _game.CompleteRebind("Z");
            _game.StepOption(GameUi.OptionId.Sensitivity, 1);

            _game.Ui.OptionsResetRequested.Invoke();

            Assert.AreEqual("Space", _game.Keys.Get(GameAction.Fire));
            Assert.AreEqual(Tuning.MouseSensitivity, _game.Settings.MouseSensitivity);
        }

        [Test]
        public void KillingAnEnemyShowsTheScoreGained()
        {
            _game.StartGame(GameMode.Free);
            var enemy = _game.SpawnEnemy(EnemyKind.Rush);
            enemy.transform.position = _game.Flight.Position + _game.Flight.Forward * 300f;
            enemy.State.Position = enemy.transform.position;

            Assert.AreEqual(0, _game.Ui.Popups.ActiveCount);
            _game.DamageEnemy(enemy, 999f);
            Assert.AreEqual(1, _game.Ui.Popups.ActiveCount, "得点がその場に出る");

            Step(1.2f);
            Assert.AreEqual(0, _game.Ui.Popups.ActiveCount, "しばらくすると消える");
        }

        [Test]
        public void ShootingAnEnemyMakesItReact()
        {
            _game.StartGame(GameMode.Free);
            var enemy = _game.SpawnEnemy(EnemyKind.Gunner);
            enemy.transform.position = _game.Flight.Position + _game.Flight.Forward * 200f;
            enemy.State.Position = enemy.transform.position;
            enemy.Hp = 999f;
            Assert.AreEqual(0f, enemy.HitReaction);

            // 敵の目の前に弾を置いて当てる
            Step(Dt, new FlightInput { Fire = true });
            for (int i = 0; i < 40 && enemy.HitReaction <= 0f; i++) Step(Dt);

            Assert.Greater(enemy.HitReaction, 0f, "被弾したことが見た目に出る");
            Assert.Less(enemy.Hp, 999f);

            // 撃ち込みを止めればすぐ収まる
            Step(0.5f);
            Assert.AreEqual(0f, enemy.HitReaction);
        }

        [Test]
        public void ShootingTheBossMakesItReact()
        {
            _game.StartGame(GameMode.Normal);
            _game.SpawnBoss();
            Assert.AreEqual(0f, _game.Boss.HitReaction);

            _game.HitBoss(1f);
            Assert.Greater(_game.Boss.HitReaction, 0f);
        }

        [Test]
        public void ComboBarShowsHowLongTheComboLasts()
        {
            _game.StartGame(GameMode.Free);
            Assert.IsFalse(_game.Ui.IsComboVisible);

            for (int i = 0; i < 2; i++)
            {
                var enemy = _game.SpawnEnemy(EnemyKind.Rush);
                enemy.State.Position = _game.Flight.Position + _game.Flight.Forward * 300f;
                _game.DamageEnemy(enemy, 999f);
            }
            Step(Dt);

            Assert.AreEqual(2, _game.Score.Combo);
            Assert.IsTrue(_game.Ui.IsComboVisible, "コンボ中はゲージが出る");
            Assert.Greater(_game.Ui.ComboRatio, 0.9f, "撃破直後は満タン");

            Step(Tuning.ComboWindow * 0.5f);
            Assert.Less(_game.Ui.ComboRatio, 0.6f, "時間とともに減る");

            Step(Tuning.ComboWindow);
            Assert.AreEqual(0, _game.Score.Combo);
            Assert.IsFalse(_game.Ui.IsComboVisible, "切れたら消える");
        }

        [Test]
        public void BestScoreIsShownWhilePlaying()
        {
            _game.Ranking.TrySetBest(GameMode.Normal, 500);
            _game.StartGame(GameMode.Normal);
            Step(Dt);
            StringAssert.Contains("500", _game.Ui.BestLabel);

            _game.Score.AddScore(1000);
            Step(Dt);
            StringAssert.Contains("記録更新", _game.Ui.BestLabel, "自己ベストを超えている間は分かるようにする");
        }

        [Test]
        public void PauseScreenCanRestartTheRun()
        {
            _game.StartGame(GameMode.Normal);
            _game.Score.AddScore(1000);
            _game.ToggleHelp();
            Assert.AreEqual(GameState.Paused, _game.State);

            _game.Ui.RestartRequested.Invoke();

            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.AreEqual(0, _game.Score.Score, "やり直しでスコアが戻る");
            Assert.IsFalse(_game.Ui.IsHelpVisible);
        }

        [Test]
        public void HelpOpensByItselfOnlyOnTheFirstRun()
        {
            // SetUp では毎回まっさらな保存先を使うので、この時点で1回目
            Assert.IsTrue(_game.Ui.IsHelpVisible, "初回は操作説明を開いておく");

            var store = _game.Store;
            _game.ToggleHelp();
            Assert.IsFalse(_game.Ui.IsHelpVisible);

            // 同じ保存先で組み直すと、もう自動では開かない
            var root = new GameObject("SecondRun");
            root.SetActive(false);
            var boot = root.AddComponent<GameBootstrap>();
            boot.RandomOverride = new DeterministicRandomSource(1);
            boot.StoreOverride = store;
            root.SetActive(true);
            try
            {
                Assert.IsFalse(boot.Director.Ui.IsHelpVisible, "2回目からは邪魔をしない");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DebugOverlayTogglesWithoutBreakingTheGame()
        {
            _game.StartGame(GameMode.Normal);
            _game.ShowDebugInfo = true;
            Step(0.2f);
            Assert.AreEqual(GameState.Playing, _game.State);

            _game.ShowDebugInfo = false;
            Step(0.2f);
            Assert.AreEqual(GameState.Playing, _game.State);
        }

        [Test]
        public void TakingDamageFlashesTheScreen()
        {
            _game.StartGame(GameMode.Normal);
            Assert.AreEqual(0f, _game.Ui.DamageFlash);

            _game.DamagePlayer(10f);
            Step(Dt);
            Assert.Greater(_game.Ui.DamageFlash, 0f, "被弾が画面で分かる");

            Step(1.5f);
            Assert.AreEqual(0f, _game.Ui.DamageFlash, "しばらくすると消える");
        }

        [Test]
        public void EnemiesKeepPaceUnlessThePlayerBoosts()
        {
            _game.StartGame(GameMode.Normal);
            _game.SpawnPattern(PatternLibrary.Find("LINE"));
            Step(4f);
            Assert.Greater(_game.ActiveEnemyCount, 0, "巡航しているだけでは振り切れない");

            int before = _game.ActiveEnemyCount;
            Step(4f, new FlightInput { Boost = true });
            Assert.Less(_game.ActiveEnemyCount, before, "ブーストすれば抜き去れる");
        }

        [Test]
        public void HigherLevelsPutMoreEnemiesOnScreen()
        {
            int early = CountEnemiesAtLevel(1);
            int late = CountEnemiesAtLevel(12);
            Assert.Greater(late, early, "レベルが上がると画面上の敵が増える");
        }

        private int CountEnemiesAtLevel(int level)
        {
            _game.StartGame(GameMode.Normal);
            _game.Score.AddScore(Tuning.ScorePerLevel * (level - 1));
            _game.GodMode = true;

            int peak = 0;
            for (int i = 0; i < 60 * 12; i++)
            {
                _game.Tick(Dt);
                peak = Mathf.Max(peak, _game.ActiveEnemyCount);
            }
            return peak;
        }

        [Test]
        public void EnemiesShootBackAtThePlayer()
        {
            _game.StartGame(GameMode.Normal);
            var enemy = _game.SpawnEnemy(EnemyKind.Rush);
            enemy.transform.position = _game.Flight.Position + _game.Flight.Forward * 420f;
            enemy.State.Position = enemy.transform.position;
            enemy.State.Velocity = -_game.Flight.Forward * 200f;
            enemy.State.FireTimer = 0.05f;

            Step(0.3f);
            Assert.Greater(_game.ActiveEnemyShotCount, 0, "突撃型も撃ってくる");
        }

        [Test]
        public void GunnersFireSpreadShots()
        {
            _game.StartGame(GameMode.Normal);
            var gunner = _game.SpawnEnemy(EnemyKind.Gunner);
            gunner.transform.position = _game.Flight.Position + _game.Flight.Forward * 500f;
            gunner.State.Position = gunner.transform.position;
            gunner.State.FireTimer = 0.05f;

            Step(0.2f);
            Assert.AreEqual(EnemyBrain.FireOrderFor(EnemyKind.Gunner).Count, _game.ActiveEnemyShotCount,
                "砲撃型は散弾を撒く");
        }

        [Test]
        public void EnemyShotsAreCapped()
        {
            _game.StartGame(GameMode.Normal);
            for (int i = 0; i < 20; i++)
            {
                var gunner = _game.SpawnEnemy(EnemyKind.Gunner);
                if (gunner == null) break;
                gunner.transform.position = _game.Flight.Position
                                            + _game.Flight.Forward * 500f
                                            + Vector3.right * (i * 12f);
                gunner.State.Position = gunner.transform.position;
                gunner.State.FireTimer = 0.05f;
            }

            Step(1f);
            Assert.LessOrEqual(_game.ActiveEnemyShotCount, Tuning.MaxEnemyShots,
                "弾幕が増えすぎないよう頭打ちにする");
        }

        [Test]
        public void ZeroShiftLeavesATrail()
        {
            _game.StartGame(GameMode.Normal);
            Assert.IsNotNull(_game.BlinkTrail);
            Assert.IsFalse(_game.BlinkTrail.IsShowing);

            Step(Dt, new FlightInput { Blink = true, Strafe = 1f });
            Assert.IsTrue(_game.BlinkTrail.IsShowing, "飛んだ跡が残る");
        }

        [Test]
        public void DepthEnemiesComeFromAhead()
        {
            _game.StartGame(GameMode.Normal);
            Step(3f);
            Assert.Greater(_game.ActiveEnemyCount, 0);

            bool sawEnemyAhead = false;
            foreach (var enemy in _game.ActiveEnemies)
            {
                Assert.LessOrEqual(Mathf.Abs(enemy.transform.position.x), Tuning.DepthBoundX + 60f);
                if (enemy.transform.position.z > _game.Flight.Position.z) sawEnemyAhead = true;
            }
            Assert.IsTrue(sawEnemyAhead, "敵は奥から来る");
        }

        private UnityEngine.UI.Button FindButton(string name)
        {
            foreach (var b in _root.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            {
                if (b.name == name) return b;
            }
            return null;
        }

        [Test]
        public void TitleButtons_StartEachMode()
        {
            Assert.AreEqual(GameState.Title, _game.State);

            FindButton("BtnStart").onClick.Invoke();
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.AreEqual(GameMode.Normal, _game.Mode);

            _game.ReturnToTitle();
            FindButton("BtnChallenge").onClick.Invoke();
            Assert.AreEqual(GameMode.Challenge, _game.Mode);

            _game.ReturnToTitle();
            FindButton("BtnFree").onClick.Invoke();
            Assert.AreEqual(GameMode.Free, _game.Mode);
            Assert.AreEqual(FlightStyle.Field, _game.Style);
        }

        [Test]
        public void TitleButtons_CycleTheStartLevelAndOpenHelp()
        {
            FindButton("BtnStartLevel").onClick.Invoke();
            Assert.AreEqual(3, _game.StartLevel);

            // 初回起動では操作説明が開いた状態から始まる
            var help = FindButton("BtnHelp");
            help.onClick.Invoke();
            Assert.IsFalse(_game.Ui.IsHelpVisible, "押すと閉じる");

            help.onClick.Invoke();
            Assert.IsTrue(_game.Ui.IsHelpVisible, "もう一度押すと開く");
        }

        [Test]
        public void ResultButtons_RestartAndReturnToTitle()
        {
            _game.StartGame(GameMode.Normal);
            _game.DamagePlayer(9999f);
            Step(1.5f);
            Assert.IsTrue(_game.Ui.IsResultVisible);

            FindButton("BtnRestart").onClick.Invoke();
            Assert.AreEqual(GameState.Playing, _game.State);

            _game.DamagePlayer(9999f);
            Step(1.5f);
            FindButton("BtnResultTitle").onClick.Invoke();
            Assert.AreEqual(GameState.Title, _game.State);
        }

        [Test]
        public void LockMarkerUsesTheRingSprite()
        {
            var sprite = UiFactory.RingSprite();
            Assert.IsNotNull(sprite, "細い円のマーカーがコードから作られる");
            Assert.AreSame(sprite, UiFactory.RingSprite(), "使い回される");
        }

        [Test]
        public void EnemiesHaveNoGlowingHaloLayer()
        {
            _game.StartGame(GameMode.Normal);
            var enemy = _game.SpawnEnemy(EnemyKind.Rush);
            Assert.IsNotNull(enemy);

            foreach (var t in enemy.GetComponentsInChildren<Transform>(true))
            {
                Assert.AreNotEqual("Halo", t.name, "色の玉を被せていない");
            }
        }

        [Test]
        public void StartGame_EntersPlayingState()
        {
            _game.StartGame(GameMode.Normal);
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.AreEqual(0, _game.Score.Score);
            Assert.AreEqual(Tuning.PlayerMaxHp, _game.Vitals.Hp);
            Assert.IsFalse(_game.Ui.IsTitleVisible);
        }

        [Test]
        public void Title_DoesNotSpawnEnemies()
        {
            Step(3f);
            Assert.AreEqual(0, _game.ActiveEnemyCount, "タイトル中は湧かない");
        }

        // ---------- 飛行 ----------

        [Test]
        public void ShipDriftsForwardWithoutInput()
        {
            _game.StartGame(GameMode.Free);
            Step(2f);
            Assert.Greater(_game.Flight.Position.magnitude, 20f, "入力が無くても少しずつ前進する");
            Assert.That(_game.Flight.ForwardSpeed, Is.EqualTo(Tuning.IdleCruiseSpeed).Within(1f));
        }

        [Test]
        public void ThrottleMakesTheShipMuchFaster()
        {
            _game.StartGame(GameMode.Free);
            Step(2f, new FlightInput { Throttle = 1f });
            Assert.Greater(_game.Flight.ForwardSpeed, Tuning.IdleCruiseSpeed * 5f);
        }

        [Test]
        public void ShipCanFlyInEveryDirection()
        {
            _game.StartGame(GameMode.Free);
            Step(1.5f, new FlightInput { Yaw = 1f, Throttle = 1f });
            Step(1.5f, new FlightInput { Pitch = 1f, Throttle = 1f });

            Vector3 p = _game.Flight.Position;
            Assert.Greater(Mathf.Abs(p.x), 20f);
            Assert.Greater(Mathf.Abs(p.y), 20f, "3D空間を自由に飛べる");
        }

        [Test]
        public void ShipStaysInsideTheArena()
        {
            _game.StartGame(GameMode.Free);
            for (int i = 0; i < 30; i++) Step(1f, new FlightInput { Throttle = 1f, Boost = true });
            Assert.LessOrEqual(_game.Flight.Position.magnitude, Tuning.ArenaHardRadius + 1f);
        }

        [Test]
        public void ZeroShiftTeleportsFarForward()
        {
            _game.StartGame(GameMode.Free);
            Vector3 before = _game.Flight.Position;
            Vector3 forward = _game.Flight.Forward;

            Step(Dt, new FlightInput { Blink = true }); // 方向入力なしでも前方へ飛ぶ

            Vector3 moved = _game.Flight.Position - before;
            Assert.Greater(moved.magnitude, Tuning.BlinkDistance * 0.8f, "長距離ワープする");
            Assert.Greater(Vector3.Dot(moved.normalized, forward), 0.9f, "機首方向へ飛ぶ");
        }

        // ---------- 曲技飛行 ----------

        [Test]
        public void DoubleTappingForwardPerformsALoop()
        {
            _game.StartGame(GameMode.Free);
            Step(Dt, new FlightInput { Throttle = 1f });
            Step(Dt, new FlightInput());
            Step(Dt, new FlightInput { Throttle = 1f });

            Assert.AreEqual(ManeuverType.Loop, _game.Aerobatics.Current);

            Vector3 forwardBefore = _game.Flight.Forward;
            Step(Tuning.LoopDuration + 0.2f, new FlightInput());
            Assert.IsFalse(_game.Aerobatics.IsActive);
            Assert.Greater(Vector3.Dot(_game.Flight.Forward, forwardBefore), 0.75f,
                "宙返りのあとは元の進行方向へ戻る");
        }

        [Test]
        public void DoubleTappingBackPerformsAUTurn()
        {
            _game.StartGame(GameMode.Free);
            Vector3 forwardBefore = _game.Flight.Forward;

            Step(Dt, new FlightInput { Throttle = -1f });
            Step(Dt, new FlightInput());
            Step(Dt, new FlightInput { Throttle = -1f });
            Assert.AreEqual(ManeuverType.UTurn, _game.Aerobatics.Current);

            Step(Tuning.UTurnDuration + 0.2f, new FlightInput());
            Assert.Less(Vector3.Dot(_game.Flight.Forward, forwardBefore), -0.5f, "進行方向が反転する");
        }

        [Test]
        public void DoubleTappingSidewaysPerformsABarrelRoll()
        {
            _game.StartGame(GameMode.Free);
            Step(Dt, new FlightInput { Strafe = 1f });
            Step(Dt, new FlightInput());
            Step(Dt, new FlightInput { Strafe = 1f });
            Assert.AreEqual(ManeuverType.BarrelRollRight, _game.Aerobatics.Current);
            Assert.IsTrue(_game.Aerobatics.IsDeflecting);
        }

        // ---------- 射撃 ----------

        [Test]
        public void FiringSpawnsBullets()
        {
            _game.StartGame(GameMode.Normal);
            Step(Dt, new FlightInput { Fire = true });
            Assert.AreEqual(1, _game.ActiveBulletCount);
        }

        [Test]
        public void TripleShotFiresThreeBullets()
        {
            _game.StartGame(GameMode.Normal);
            for (int i = 0; i < Tuning.TripleShotKills; i++) _game.Score.RegisterKill(false);
            Assert.AreEqual(3, _game.Score.ShotLevel);

            Step(Dt, new FlightInput { Fire = true });
            Assert.AreEqual(3, _game.ActiveBulletCount);
        }

        [Test]
        public void BulletsExpireOverTime()
        {
            _game.StartGame(GameMode.Free);
            Step(Dt, new FlightInput { Fire = true });
            Assert.Greater(_game.ActiveBulletCount, 0);
            Step(4f, new FlightInput());
            Assert.AreEqual(0, _game.ActiveBulletCount, "寿命で消える");
        }

        [Test]
        public void LockOnReleaseFiresTheFixedVolley()
        {
            _game.StartGame(GameMode.Normal);
            var enemy = _game.SpawnEnemy(EnemyKind.Rush);
            Assert.IsNotNull(enemy);
            enemy.transform.position = _game.Flight.Position + _game.Flight.Forward * 300f;
            enemy.State.Position = enemy.transform.position;

            Step(0.5f, new FlightInput { Lock = true });
            Assert.Greater(_game.LockOn.LockedCount, 0, "前方の敵を捕捉する");

            Step(Dt, new FlightInput());
            Assert.AreEqual(Tuning.VolleyCount, _game.ActiveLaserCount, "固定24本を撃つ");
            Assert.Greater(_game.Flight.FreezeTimer, 0f, "発射後に短い硬直が入る");
        }

        [Test]
        public void LockedEnemiesGetAMarker()
        {
            _game.StartGame(GameMode.Normal);
            var enemy = _game.SpawnEnemy(EnemyKind.Rush);
            enemy.transform.position = _game.Flight.Position + _game.Flight.Forward * 300f;
            enemy.State.Position = enemy.transform.position;

            Step(0.5f, new FlightInput { Lock = true });
            Assert.Greater(_game.LockOn.LockedCount, 0);
            Assert.IsTrue(enemy.IsLocked, "敵側にもロック状態が付く");
            Assert.AreEqual(_game.LockOn.LockedCount, _game.Ui.Markers.VisibleCount,
                "ロックした数だけマーカーが出る");

            Step(Dt, new FlightInput());
            Assert.AreEqual(0, _game.Ui.Markers.VisibleCount, "離したらマーカーは消える");
        }

        [Test]
        public void LockOnLaserDoesNotCircleBackAfterMissing()
        {
            var go = new GameObject("laser");
            try
            {
                var laser = go.AddComponent<Projectile>();
                laser.Kind = ProjectileKind.HomingLaser;
                laser.CruiseSpeed = Tuning.LaserSpeed;
                laser.TurnRate = Tuning.LaserTurnRate;
                laser.SinglePass = true;

                // 目標のすぐ横を通り抜ける軌道で撃つ
                var target = new StaticTarget(new Vector3(60f, 0f, 300f));
                laser.Target = target;
                laser.Launch(Vector3.zero, Vector3.forward * Tuning.LaserSpeed, Tuning.LaserDamage, 4f);

                for (int i = 0; i < 60; i++) laser.Step(Dt);

                Assert.IsNull(laser.Target, "最接近を過ぎたら追尾を打ち切る");
                float before = (target.TargetPosition - laser.transform.position).magnitude;
                for (int i = 0; i < 60; i++) laser.Step(Dt);
                float after = (target.TargetPosition - laser.transform.position).magnitude;
                Assert.Greater(after, before, "旋回して戻ってこない");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>その場に留まるだけのテスト用ターゲット。</summary>
        private sealed class StaticTarget : ILockTarget
        {
            private readonly Vector3 _position;
            public StaticTarget(Vector3 position) { _position = position; }
            public Vector3 TargetPosition => _position;
            public bool IsAlive => true;
            public bool IsLocked { get; set; }
        }

        // ---------- サブ武器 ----------

        [Test]
        public void PickingUpAnItemEquipsASubWeapon()
        {
            _game.StartGame(GameMode.Normal);
            var item = _game.SpawnPickup(_game.Flight.Position + Vector3.up * 5f, ItemType.Missile);
            Assert.IsNotNull(item);

            Step(0.2f);
            Assert.AreEqual(SubWeaponType.Missile, _game.Sub.Equipped);
            Assert.AreEqual(Tuning.ItemScore, _game.Score.Score);
        }

        [Test]
        public void RepairItemHealsTheShip()
        {
            _game.StartGame(GameMode.Normal);
            _game.DamagePlayer(50f);
            float damaged = _game.Vitals.Hp;

            _game.SpawnPickup(_game.Flight.Position, ItemType.Repair);
            Step(0.2f);
            Assert.Greater(_game.Vitals.Hp, damaged);
            Assert.AreEqual(Tuning.RepairScore, _game.Score.Score);
        }

        [Test]
        public void CometFiresAHomingProjectile()
        {
            _game.StartGame(GameMode.Normal);
            _game.Sub.Equip(SubWeaponType.Comet);
            Step(Dt, new FlightInput { Sub = true });
            Assert.AreEqual(1, _game.ActiveCometCount);
        }

        [Test]
        public void MissilesFireAsASalvo()
        {
            _game.StartGame(GameMode.Normal);
            _game.Sub.Equip(SubWeaponType.Missile);
            Step(Dt, new FlightInput { Sub = true });
            Assert.AreEqual(Tuning.MissileCount, _game.ActiveMissileCount);
        }

        [Test]
        public void GravityWellIsLaunchedAndExpires()
        {
            _game.StartGame(GameMode.Normal);
            _game.Sub.Equip(SubWeaponType.Gravity);
            Step(Dt, new FlightInput { Sub = true });
            Assert.IsTrue(_game.Well.Active);

            Step(Tuning.WellDuration + 3f, new FlightInput());
            Assert.IsFalse(_game.Well.Active);
        }

        [Test]
        public void GravityWellPullsEnemiesIn()
        {
            _game.StartGame(GameMode.Normal);
            _game.Sub.Equip(SubWeaponType.Gravity);
            Step(Dt, new FlightInput { Sub = true });
            Step(1.5f, new FlightInput());
            Assert.IsTrue(_game.Well.Anchored);

            var enemy = _game.SpawnEnemy(EnemyKind.Rush);
            enemy.transform.position = _game.Well.Position + new Vector3(150f, 0f, 0f);
            enemy.State.Position = enemy.transform.position;
            enemy.State.Velocity = Vector3.zero;

            Step(0.4f, new FlightInput());
            Assert.IsTrue(enemy.IsActive);
            Vector3 toWell = (_game.Well.Position - enemy.transform.position).normalized;
            Assert.Greater(Vector3.Dot(enemy.State.Velocity, toWell), 0f, "重力球へ引き寄せられている");
        }

        [Test]
        public void HalberdBeamDamagesEnemiesInFront()
        {
            _game.StartGame(GameMode.Normal);
            _game.Sub.Equip(SubWeaponType.Halberd);

            var enemy = _game.SpawnEnemy(EnemyKind.Rush);
            enemy.Hp = 100f;
            enemy.transform.position = _game.Flight.Position + _game.Flight.Forward * 200f;
            enemy.State.Position = enemy.transform.position;
            float before = enemy.Hp;

            Step(0.5f, new FlightInput { Sub = true });
            Assert.IsTrue(_game.Sub.BeamActive);
            Assert.Less(enemy.Hp, before, "照射が当たっている");
        }

        // ---------- 敵 ----------

        [Test]
        public void EnemiesSpawnWhilePlaying()
        {
            _game.StartGame(GameMode.Normal);
            Step(3f);
            Assert.Greater(_game.ActiveEnemyCount, 0);
        }

        [Test]
        public void FreeFlightNeverSpawnsEnemies()
        {
            _game.StartGame(GameMode.Free);
            Step(8f);
            Assert.AreEqual(0, _game.ActiveEnemyCount);
        }

        [Test]
        public void DestroyingAnEnemyScoresPoints()
        {
            _game.StartGame(GameMode.Normal);
            var enemy = _game.SpawnEnemy(EnemyKind.Rush);
            enemy.Hp = 1f;

            Assert.IsTrue(_game.DamageEnemy(enemy, 5f));
            Assert.AreEqual(1, _game.Score.KillCount);
            Assert.GreaterOrEqual(_game.Score.Score, Tuning.ScoreSmallEnemy);
            Assert.IsFalse(enemy.IsActive);
        }

        [Test]
        public void BulletsDestroyEnemies()
        {
            _game.StartGame(GameMode.Normal);
            var enemy = _game.SpawnEnemy(EnemyKind.Rush);
            enemy.Hp = 1f;
            enemy.Size = 20f; // 弾が1フレームで通り抜けない大きさにする
            enemy.transform.position = _game.Flight.Position + _game.Flight.Forward * 150f;
            enemy.State.Position = enemy.transform.position;

            Step(0.4f, new FlightInput { Fire = true });
            Assert.AreEqual(1, _game.Score.KillCount, "撃った弾が当たって撃破できる");
        }

        [Test]
        public void CollidingWithAnEnemyDoesNotHurtThePlayer()
        {
            _game.StartGame(GameMode.Normal);
            var enemy = _game.SpawnEnemy(EnemyKind.Rush);
            enemy.transform.position = _game.Flight.Position;
            enemy.State.Position = _game.Flight.Position;

            Step(0.5f);
            Assert.AreEqual(Tuning.PlayerMaxHp, _game.Vitals.Hp, "接触ではダメージを受けない");
        }

        [Test]
        public void EnemyShotsStillHurtThePlayer()
        {
            _game.StartGame(GameMode.Normal);
            var gunner = _game.SpawnEnemy(EnemyKind.Gunner);
            gunner.transform.position = _game.Flight.Position + _game.Flight.Forward * 350f;
            gunner.State.Position = gunner.transform.position;
            gunner.State.FireTimer = 0.05f;

            Step(1.8f);
            Assert.Less(_game.Vitals.Hp, Tuning.PlayerMaxHp, "被弾はする");
            Assert.Greater(_game.Vitals.Hp, Tuning.PlayerMaxHp * 0.6f, "1回の斉射で致命傷にはならない");
        }

        [Test]
        public void GrazingAnEnemyScoresBonus()
        {
            _game.StartGame(GameMode.Normal);
            var enemy = _game.SpawnEnemy(EnemyKind.Rush);
            enemy.Size = 10f;
            enemy.State.CruiseSpeed = 0f;
            // 接触半径の外、グレイズ帯の内側に置く
            float distance = enemy.Size + Tuning.PlayerHitRadius + Tuning.GrazePad * 0.5f;
            enemy.transform.position = _game.Flight.Position + Vector3.up * distance;
            enemy.State.Position = enemy.transform.position;

            Step(Dt);
            Assert.AreEqual(1, _game.Score.GrazeCount);
            Assert.AreEqual(Tuning.GrazeScore, _game.Score.Score);
        }

        [Test]
        public void GunnersShootAtThePlayer()
        {
            _game.StartGame(GameMode.Normal);
            var enemy = _game.SpawnEnemy(EnemyKind.Gunner);
            enemy.transform.position = _game.Flight.Position + _game.Flight.Forward * 500f;
            enemy.State.Position = enemy.transform.position;
            enemy.State.FireTimer = 0.05f;

            Step(0.3f);
            Assert.Greater(_game.ActiveEnemyShotCount, 0);
        }

        // ---------- ボス ----------

        [Test]
        public void BossAppearsAtTheScoreThreshold()
        {
            _game.StartGame(GameMode.Normal);
            _game.Score.AddScore(Tuning.BossFirstScore);
            Step(0.2f);
            Assert.IsTrue(_game.Boss.Active);
            Assert.AreEqual(DifficultyCurve.BossMaxHp(_game.Score.Level), _game.Boss.MaxHp);
        }

        [Test]
        public void DefeatingTheBossGivesBonusAndRepair()
        {
            _game.StartGame(GameMode.Normal);
            _game.SpawnBoss();
            int scoreBefore = _game.Score.Score;

            _game.HitBoss(_game.Boss.MaxHp + 10f);

            Assert.IsFalse(_game.Boss.Active);
            Assert.IsTrue(_game.Boss.Dying, "断末魔の演出に入る");
            Assert.AreEqual(scoreBefore + Tuning.BossBonusScore, _game.Score.Score);
            Assert.AreEqual(1, _game.ActivePickupCount, "修理アイテムを確定でドロップ");
        }

        [Test]
        public void BossDeathSequenceFinishes()
        {
            _game.StartGame(GameMode.Normal);
            _game.SpawnBoss();
            _game.HitBoss(9999f);
            Step(Tuning.BossDyingTime + 0.5f);
            Assert.IsFalse(_game.Boss.Dying);
        }

        [Test]
        public void NextBossIsScheduledAfterDefeat()
        {
            _game.StartGame(GameMode.Normal);
            _game.SpawnBoss();
            _game.HitBoss(9999f);
            Assert.AreEqual(_game.Score.Score + Tuning.BossScoreInterval, _game.BossDirector.NextBossScore);
        }

        // ---------- 被弾とゲームオーバー ----------

        [Test]
        public void DamageBreaksTheCombo()
        {
            _game.StartGame(GameMode.Normal);
            _game.Score.RegisterKill(false);
            _game.Score.RegisterKill(false);
            _game.DamagePlayer(10f);
            Assert.AreEqual(0, _game.Score.Combo);
        }

        [Test]
        public void FatalDamageEndsTheGame()
        {
            _game.StartGame(GameMode.Normal);
            _game.DamagePlayer(999f);
            Assert.AreEqual(GameState.GameOver, _game.State);
        }

        [UnityTest]
        public IEnumerator ResultAppearsAfterTheDeathSequence()
        {
            _game.StartGame(GameMode.Normal);
            _game.DamagePlayer(999f);
            Assert.IsFalse(_game.Ui.IsResultVisible, "爆発の演出中はリザルトを出さない");

            Step(1.5f);
            yield return null;
            Assert.IsTrue(_game.Ui.IsResultVisible);

            var ship = _root.GetComponentInChildren<PlayerShipView>(true);
            Assert.IsTrue(ship.Hidden, "撃墜された機体は点滅処理で復活しない");
        }

        [Test]
        public void ChallengeModeMakesThePlayerInvincible()
        {
            _game.StartGame(GameMode.Challenge);
            var result = _game.DamagePlayer(50f);
            Assert.IsTrue(result.Ignored);
            Assert.AreEqual(Tuning.PlayerMaxHp, _game.Vitals.Hp);
        }

        [Test]
        public void ChallengeModeEndsWhenTimeRunsOut()
        {
            _game.StartGame(GameMode.Challenge);
            Assert.That(_game.ChallengeTimeLeft, Is.EqualTo(Tuning.ChallengeTime).Within(0.1f));

            for (int i = 0; i < 130; i++) _game.Tick(1f);
            Assert.AreEqual(GameState.GameOver, _game.State);
            Assert.IsTrue(_game.Ui.IsResultVisible, "時間切れは即リザルト");
        }

        [Test]
        public void FreeFlightIgnoresDamage()
        {
            _game.StartGame(GameMode.Free);
            Assert.IsTrue(_game.DamagePlayer(80f).Ignored);
        }

        [Test]
        public void BarrelRollDeflectsEnemyShots()
        {
            // 曲技はフィールド型でのみ使えるので、被弾のある通常モードをフィールド型に切り替える
            _game.StartGame(GameMode.Normal);
            _game.Flight.Style = FlightStyle.Field;

            // 先に撃たせておき、弾が届く直前にロールへ入る
            var gunner = _game.SpawnEnemy(EnemyKind.Gunner);
            gunner.transform.position = _game.Flight.Position + _game.Flight.Forward * 400f;
            gunner.State.Position = gunner.transform.position;
            gunner.State.FireTimer = 0.05f;
            Step(0.2f);
            Assert.Greater(_game.ActiveEnemyShotCount, 0);

            // 弾が近づくまで待つ
            for (int i = 0; i < 240 && NearestEnemyShotDistance() > 130f; i++) _game.Tick(Dt);
            Assert.Less(NearestEnemyShotDistance(), 130f, "弾が近づいている");

            // ここでバレルロール
            Step(Dt, new FlightInput { Strafe = 1f });
            Step(Dt, new FlightInput());
            Step(Dt, new FlightInput { Strafe = 1f });
            Assert.IsTrue(_game.Aerobatics.IsDeflecting);

            float hpBefore = _game.Vitals.Hp;
            Step(0.35f, new FlightInput());
            Assert.AreEqual(hpBefore, _game.Vitals.Hp, "ロール中は弾を弾く");
        }

        private float NearestEnemyShotDistance()
        {
            float best = float.MaxValue;
            foreach (var shot in _game.ActiveEnemyShots)
            {
                best = Mathf.Min(best, (shot.transform.position - _game.Flight.Position).magnitude);
            }
            return best;
        }

        // ---------- モードと画面 ----------

        [Test]
        public void ModeSwitchCyclesFlightModes()
        {
            _game.StartGame(GameMode.Normal);
            int before = _game.ModeIndex;
            Step(Dt, new FlightInput { ModeSwitch = true });
            Assert.AreNotEqual(before, _game.ModeIndex);
        }

        [Test]
        public void HelpTogglesPause()
        {
            _game.StartGame(GameMode.Normal);
            _game.ToggleHelp();
            Assert.AreEqual(GameState.Paused, _game.State);
            Assert.IsTrue(_game.Ui.IsHelpVisible);

            _game.ToggleHelp();
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.IsFalse(_game.Ui.IsHelpVisible);
        }

        [Test]
        public void PausedGameDoesNotAdvance()
        {
            _game.StartGame(GameMode.Normal);
            _game.ToggleHelp();
            Vector3 before = _game.Flight.Position;
            Step(1f, new FlightInput { Throttle = 1f });
            Assert.AreEqual(before, _game.Flight.Position);
        }

        [Test]
        public void ReturnToTitleResetsTheRun()
        {
            _game.StartGame(GameMode.Normal);
            _game.Score.AddScore(500);
            _game.SpawnEnemy();
            _game.ReturnToTitle();

            Assert.AreEqual(GameState.Title, _game.State);
            Assert.AreEqual(0, _game.Score.Score);
            Assert.AreEqual(0, _game.ActiveEnemyCount);
            Assert.IsTrue(_game.Ui.IsTitleVisible);
        }

        [Test]
        public void StartLevelCyclesAndRaisesTheStartingLevel()
        {
            _game.CycleStartLevel();
            Assert.AreEqual(3, _game.StartLevel);
            _game.StartGame(GameMode.Normal);
            Assert.AreEqual(3, _game.Score.Level);
        }

        // ---------- 隕石とウィスプ ----------

        [Test]
        public void MeteorsCanBeDestroyedAndRespawn()
        {
            _game.StartGame(GameMode.Free);
            var meteor = _game.Meteors[0];
            Vector3 before = meteor.transform.position;

            Assert.IsTrue(_game.DamageMeteor(meteor, 999f));
            Assert.AreNotEqual(before, meteor.transform.position, "壊れたら別の場所へ湧き直す");
            Assert.Greater(meteor.Hp, 0f);
        }

        [Test]
        public void WispsAppearAfterEnoughKills()
        {
            _game.StartGame(GameMode.Normal);
            for (int i = 0; i < Tuning.WispKillsPer; i++) _game.Score.RegisterKill(false);
            Step(0.2f);

            Assert.AreEqual(1, _game.Score.WispCount);
            Assert.IsTrue(_game.Wisps[0].Equipped);
            Assert.IsFalse(_game.Wisps[1].Equipped);
        }

        [Test]
        public void WispsFireOnTheirOwn()
        {
            _game.StartGame(GameMode.Normal);
            for (int i = 0; i < Tuning.WispKillsPer; i++) _game.Score.RegisterKill(false);

            Step(Tuning.WispFireInterval + 0.1f);
            Assert.Greater(_game.ActiveBulletCount, 0, "ウィスプが自動で撃つ");
        }

        // ---------- 描画・音の疎通 ----------

        [UnityTest]
        public IEnumerator CameraFollowsTheShip()
        {
            _game.StartGame(GameMode.Free);
            Step(1f, new FlightInput { Throttle = 1f });
            yield return null;

            float distance = Vector3.Distance(_game.CameraRig.transform.position, _game.Flight.Position);
            Assert.Less(distance, 200f, "カメラが機体を追いかけている");
        }

        [Test]
        public void AudioIsInitialised()
        {
            _game.StartGame(GameMode.Normal);
            Assert.IsNotNull(_game.Audio);
            _game.Audio.Play(Sfx.Shot);
            Assert.DoesNotThrow(() => _game.Audio.StartBeam());
            _game.Audio.StopBeam();
        }

        [Test]
        public void LongPlaySessionStaysStable()
        {
            _game.StartGame(GameMode.Normal);
            _game.GodMode = true;
            Step(20f, new FlightInput { Throttle = 1f, Fire = true, Yaw = 0.4f });

            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.LessOrEqual(Mathf.Abs(_game.Flight.Position.x), Tuning.DepthBoundX + 1f);
            Assert.LessOrEqual(Mathf.Abs(_game.Flight.Position.y), Tuning.DepthBoundY + 1f);
            Assert.Greater(_game.Spawner.SpawnCount, 5, "敵が湧き続けている");
            Assert.IsFalse(float.IsNaN(_game.Flight.Position.x), "座標が壊れていない");
        }
    }
}
