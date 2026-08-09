using NUnit.Framework;
using UnityEngine;

namespace GravityZero.Tests
{
    /// <summary>
    /// 奥行型(通常プレイ・チャレンジ)の飛行の検証。
    /// 機首は常に前を向いたままで、上下左右の移動と自動前進だけを行う。
    /// </summary>
    public class DepthFlightTests
    {
        private FlightModel _model;
        private FlightModeDef _mode;

        private static readonly ManeuverOutput Idle = new ManeuverOutput { Active = false, ThrustMult = 1f };

        [SetUp]
        public void SetUp()
        {
            _model = new FlightModel { Style = FlightStyle.Depth };
            _model.Reset(Vector3.zero, Quaternion.identity);
            _mode = FlightModes.Get(1);
        }

        private void Run(FlightInput input, float seconds, float dt = 1f / 60f)
        {
            int steps = Mathf.RoundToInt(seconds / dt);
            for (int i = 0; i < steps; i++) _model.Step(dt, input, _mode, Idle);
        }

        // ---------- 姿勢 ----------

        [Test]
        public void NoseStaysForward_WhateverTheInput()
        {
            Run(new FlightInput { Yaw = 1f, Pitch = 1f, Roll = 1f }, 2f);
            Assert.AreEqual(Quaternion.identity, _model.Rotation, "機首は常に前を向いたまま");
            Assert.That(Vector3.Dot(_model.Forward, Vector3.forward), Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void ManeuverRotation_IsIgnored()
        {
            var maneuver = new ManeuverOutput
            {
                Active = true,
                LocalEulerDelta = new Vector3(180f, 0f, 0f),
                ThrustMult = 1f,
                LockRotationInput = true,
            };
            for (int i = 0; i < 30; i++) _model.Step(1f / 60f, new FlightInput(), _mode, maneuver);
            Assert.AreEqual(Quaternion.identity, _model.Rotation, "曲技の回転も効かない");
        }

        [Test]
        public void VisualTilt_ReactsToMovement()
        {
            Run(new FlightInput { Strafe = 1f }, 0.6f);
            Assert.Less(_model.VisualBankDeg, -3f, "右へ動くと機体が傾く");

            SetUp();
            Run(new FlightInput { Lift = 1f }, 0.6f);
            Assert.Less(_model.VisualPitchDeg, -3f, "上へ動くと機首が上がる");
        }

        // ---------- 移動 ----------

        [Test]
        public void ShipAlwaysAdvancesForward()
        {
            Run(new FlightInput(), 2f);
            Assert.That(_model.Velocity.z, Is.EqualTo(Tuning.DepthCruiseSpeed).Within(5f));
            Assert.Greater(_model.Position.z, 200f);
        }

        [Test]
        public void Boost_SpeedsUpTheAdvance()
        {
            Run(new FlightInput { Boost = true }, 2f);
            Assert.That(_model.Velocity.z, Is.EqualTo(Tuning.DepthBoostSpeed).Within(10f));
        }

        [Test]
        public void SideInputs_MoveTheShipSideways()
        {
            Run(new FlightInput { Strafe = 1f }, 0.6f);
            Assert.Greater(_model.Position.x, 20f);

            SetUp();
            Run(new FlightInput { Strafe = -1f }, 0.6f);
            Assert.Less(_model.Position.x, -20f);
        }

        [Test]
        public void VerticalInputs_MoveTheShipUpAndDown()
        {
            Run(new FlightInput { Lift = 1f }, 0.6f);
            Assert.Greater(_model.Position.y, 20f);

            SetUp();
            Run(new FlightInput { Throttle = -1f }, 0.6f);
            Assert.Less(_model.Position.y, -20f, "W/S も上下移動に使える");
        }

        [Test]
        public void EveryHorizontalAxis_MovesTheShip()
        {
            // A/D(Strafe+Yaw)、←/→(Roll)、マウス(Yaw)のどれでも横へ動く
            foreach (var input in new[]
            {
                new FlightInput { Strafe = 1f },
                new FlightInput { Yaw = 1f },
                new FlightInput { Roll = 1f },
            })
            {
                SetUp();
                Run(input, 0.5f);
                Assert.Greater(_model.Position.x, 10f, "横入力が効く");
            }
        }

        [Test]
        public void EveryVerticalAxis_MovesTheShip()
        {
            foreach (var input in new[]
            {
                new FlightInput { Lift = 1f },
                new FlightInput { Pitch = 1f },
                new FlightInput { Throttle = 1f },
            })
            {
                SetUp();
                Run(input, 0.5f);
                Assert.Greater(_model.Position.y, 10f, "上下入力が効く");
            }
        }

        // ---------- 移動限界 ----------

        [Test]
        public void MovementIsBoundedHorizontally()
        {
            Run(new FlightInput { Strafe = 1f }, 6f);
            Assert.LessOrEqual(_model.Position.x, Tuning.DepthBoundX + 0.01f);
        }

        [Test]
        public void MovementIsBoundedVertically()
        {
            Run(new FlightInput { Lift = -1f }, 6f);
            Assert.GreaterOrEqual(_model.Position.y, -Tuning.DepthBoundY - 0.01f);
        }

        [Test]
        public void WallBounce_IsGentle()
        {
            Run(new FlightInput { Strafe = 1f }, 6f);
            float speedAtWall = Mathf.Abs(_model.Velocity.x);
            Assert.Less(speedAtWall, 300f, "壁で大きく弾き返されない");
        }

        [Test]
        public void ArenaBoundary_DoesNotApply()
        {
            // 奥へは無制限に進める(アリーナの球境界は奥行型では使わない)
            Run(new FlightInput(), 20f);
            Assert.Greater(_model.Position.z, Tuning.ArenaHardRadius);
            Assert.IsFalse(_model.OutOfBounds);
        }

        // ---------- ゼロシフト ----------

        [Test]
        public void ZeroShift_MovesSidewaysOnly()
        {
            Vector3 before = _model.Position;
            _model.Step(1f / 60f, new FlightInput { Blink = true, Strafe = 1f }, _mode, Idle);

            Assert.IsTrue(_model.BlinkedThisStep);
            Assert.That(_model.Position.x - before.x, Is.EqualTo(Tuning.DepthBlinkDistance).Within(12f));
            Assert.That(_model.Position.y, Is.EqualTo(before.y).Within(1f), "上下には飛ばない");
        }

        [Test]
        public void ZeroShift_FollowsTheSideInput()
        {
            _model.Step(1f / 60f, new FlightInput { Blink = true, Strafe = -1f }, _mode, Idle);
            Assert.Less(_model.Position.x, -50f, "左入力なら左へ跳ぶ");
        }

        [Test]
        public void ZeroShift_NeedsASideInput()
        {
            _model.Step(1f / 60f, new FlightInput { Blink = true, Lift = 1f }, _mode, Idle);
            Assert.IsFalse(_model.BlinkedThisStep, "上下入力だけでは発動しない");
        }

        [Test]
        public void ZeroShift_HasACooldown()
        {
            var input = new FlightInput { Blink = true, Strafe = 1f };
            _model.Step(1f / 60f, input, _mode, Idle);
            _model.Step(1f / 60f, input, _mode, Idle);
            Assert.IsFalse(_model.BlinkedThisStep);
        }

        [Test]
        public void ZeroShift_StaysInsideTheBounds()
        {
            _model.Position = new Vector3(Tuning.DepthBoundX - 10f, 0f, 0f);
            _model.Step(1f / 60f, new FlightInput { Blink = true, Strafe = 1f }, _mode, Idle);
            Assert.LessOrEqual(_model.Position.x, Tuning.DepthBoundX + 0.01f);
        }

        // ---------- 共通の仕組み ----------

        [Test]
        public void Freeze_StillBlocksInput()
        {
            _model.FreezeTimer = 0.2f;
            _model.Step(1f / 60f, new FlightInput { Strafe = 1f }, _mode, Idle);
            Assert.Less(Mathf.Abs(_model.Position.x), 1f);
        }

        [Test]
        public void Invincibility_StillCountsDown()
        {
            _model.TakeHit();
            Assert.IsTrue(_model.IsInvincible);
            Run(new FlightInput(), Tuning.HitInvincibleTime + 0.2f);
            Assert.IsFalse(_model.IsInvincible);
        }

        [Test]
        public void ModesFor_MapsGameModesToStyles()
        {
            Assert.AreEqual(FlightStyle.Depth, GameDirector.StyleFor(GameMode.Normal));
            Assert.AreEqual(FlightStyle.Depth, GameDirector.StyleFor(GameMode.Challenge));
            Assert.AreEqual(FlightStyle.Field, GameDirector.StyleFor(GameMode.Free),
                "フリーフライトだけがフィールド型");
        }
    }

    /// <summary>飛び方に応じた出現・消滅の切り替え。</summary>
    public class DepthSpawnTests
    {
        [Test]
        public void DepthSpawns_ComeFromStraightAhead()
        {
            var d = new SpawnDirector(new DeterministicRandomSource(9));
            Vector3 player = new Vector3(0f, 0f, 5000f);

            for (int i = 0; i < 30; i++)
            {
                Vector3 p = d.PickPosition(player, Vector3.forward, FlightStyle.Depth);
                Assert.Greater(p.z, player.z, "必ず奥から出てくる");
                Assert.LessOrEqual(Mathf.Abs(p.x), Tuning.DepthBoundX + 41f, "移動範囲の少し外まで");
                Assert.LessOrEqual(Mathf.Abs(p.y), Tuning.DepthBoundY + 31f);
            }
        }

        [Test]
        public void DepthSpawns_IgnoreTheArenaRadius()
        {
            var d = new SpawnDirector(new DeterministicRandomSource(3));
            Vector3 far = new Vector3(0f, 0f, Tuning.ArenaRadius * 4f);
            Vector3 p = d.PickPosition(far, Vector3.forward, FlightStyle.Depth);
            Assert.Greater(p.z, far.z, "アリーナ半径で丸められない");
        }

        [Test]
        public void FieldSpawns_StillUseTheSphere()
        {
            var d = new SpawnDirector(new DeterministicRandomSource(3));
            Vector3 p = d.PickPosition(Vector3.zero, Vector3.forward, FlightStyle.Field);
            Assert.LessOrEqual(p.magnitude, Tuning.ArenaRadius + 0.01f);
        }

        [Test]
        public void DepthEnemies_SurviveJustAfterBeingOvertaken()
        {
            var state = EnemyBrainTests.Make(EnemyKind.Rush, new Vector3(0f, 0f, 900f));
            Assert.IsFalse(EnemyBrain.ShouldDespawn(state, new Vector3(0f, 0f, 1000f), FlightStyle.Depth),
                "追い越された直後はまだ残る(減速すれば撃ち合いを再開できる)");
        }

        [Test]
        public void DepthEnemies_DespawnAfterTheGracePeriod()
        {
            var state = EnemyBrainTests.Make(EnemyKind.Rush, new Vector3(0f, 0f, 900f));
            state.BehindTimer = Tuning.EnemyBehindGrace + 0.1f;
            Assert.IsTrue(EnemyBrain.ShouldDespawn(state, new Vector3(0f, 0f, 1000f), FlightStyle.Depth),
                "猶予を過ぎたら片付ける");
        }

        [Test]
        public void FieldEnemies_SurviveBehindThePlayer()
        {
            var state = EnemyBrainTests.Make(EnemyKind.Rush, new Vector3(0f, 0f, 100f));
            state.BehindTimer = 5f;
            Assert.IsFalse(EnemyBrain.ShouldDespawn(state, new Vector3(0f, 0f, 200f), FlightStyle.Field),
                "フィールド型では背後の敵も残る");
        }

        [Test]
        public void DepthBoss_StaysAheadOfThePlayer()
        {
            var brain = new BossBrain();
            brain.Reset();
            Vector3 player = new Vector3(0f, 0f, 3000f);
            Vector3 pos = player + Vector3.forward * 1200f;

            for (int i = 0; i < 600; i++)
            {
                brain.Step(1f / 60f, ref pos, player, 1, FlightStyle.Depth);
            }
            Assert.Greater(pos.z, player.z + 200f, "自機の前方に居座る");
            Assert.LessOrEqual(Mathf.Abs(pos.x), 400f);
        }
    }
}
