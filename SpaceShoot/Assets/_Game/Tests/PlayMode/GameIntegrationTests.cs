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
            gunner.transform.position = _game.Flight.Position + _game.Flight.Forward * 80f;
            gunner.State.Position = gunner.transform.position;
            gunner.State.FireTimer = 0f;

            Step(0.5f);
            Assert.Less(_game.Vitals.Hp, Tuning.PlayerMaxHp, "被弾はする");
            Assert.Greater(_game.Vitals.Hp, Tuning.PlayerMaxHp * 0.8f, "1発で大きくは削られない");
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
            _game.StartGame(GameMode.Normal);
            // バレルロール中にする
            Step(Dt, new FlightInput { Strafe = 1f });
            Step(Dt, new FlightInput());
            Step(Dt, new FlightInput { Strafe = 1f });
            Assert.IsTrue(_game.Aerobatics.IsDeflecting);

            // ロールの持続時間内に弾が届く距離で撃たせる
            var gunner = _game.SpawnEnemy(EnemyKind.Gunner);
            gunner.transform.position = _game.Flight.Position + _game.Flight.Forward * 80f;
            gunner.State.Position = gunner.transform.position;
            gunner.State.FireTimer = 0f;
            Step(Dt);
            Assert.Greater(_game.ActiveEnemyShotCount, 0);

            float hpBefore = _game.Vitals.Hp;
            Step(0.3f, new FlightInput());
            Assert.IsTrue(_game.Aerobatics.IsDeflecting, "まだロール中");
            Assert.AreEqual(hpBefore, _game.Vitals.Hp, "ロール中は弾を弾く");
            Assert.AreEqual(0, _game.ActiveEnemyShotCount, "弾は消える");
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
            Assert.LessOrEqual(_game.Flight.Position.magnitude, Tuning.ArenaHardRadius + 1f);
            Assert.Greater(_game.Spawner.SpawnCount, 5, "敵が湧き続けている");
            Assert.IsFalse(float.IsNaN(_game.Flight.Position.x), "座標が壊れていない");
        }
    }
}
