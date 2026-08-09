using NUnit.Framework;
using UnityEngine;

namespace GravityZero.Tests
{
    /// <summary>
    /// ブーストのゲージ。
    /// 無制限だと「押しっぱなしで編隊を素通り」が最適解になってしまうため、
    /// 使い切りにして「回避に一瞬使う / 編隊を意図的に飛ばす」の選択にしている。
    /// </summary>
    public class BoostGaugeTests
    {
        private const float Dt = 1f / 60f;
        private BoostGauge _gauge;

        [SetUp]
        public void SetUp()
        {
            _gauge = new BoostGauge();
            _gauge.Reset();
        }

        private float Hold(float seconds)
        {
            float used = 0f;
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                if (_gauge.Step(Dt, true)) used += Dt;
            }
            return used;
        }

        private void Idle(float seconds)
        {
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++) _gauge.Step(Dt, false);
        }

        [Test]
        public void StartsFull()
        {
            Assert.AreEqual(1f, _gauge.Charge);
            Assert.IsFalse(_gauge.IsBoosting);
            Assert.IsFalse(_gauge.IsExhausted);
        }

        [Test]
        public void BoostingDrainsTheGauge()
        {
            _gauge.Step(Dt, true);
            Assert.IsTrue(_gauge.IsBoosting);
            Assert.Less(_gauge.Charge, 1f);
        }

        [Test]
        public void BoostLastsAboutTwoAndAHalfSeconds()
        {
            float used = Hold(5f);
            float expected = 1f / Tuning.BoostDrainPerSecond;
            Assert.That(used, Is.EqualTo(expected).Within(0.2f), "満タンから約2.5秒使える");
        }

        [Test]
        public void EmptyGaugeStopsTheBoost()
        {
            Hold(5f);
            Assert.AreEqual(0f, _gauge.Charge);
            Assert.IsFalse(_gauge.IsBoosting);
            Assert.IsTrue(_gauge.IsExhausted);
        }

        [Test]
        public void HoldingTheButtonDoesNotRecharge()
        {
            Hold(5f);
            Hold(3f);
            Assert.AreEqual(0f, _gauge.Charge, "押しっぱなしでは回復しない");
        }

        [Test]
        public void EmptyGaugeCannotBeReignitedImmediately()
        {
            Hold(5f);
            Idle(Tuning.BoostRechargeDelay + 0.2f);
            Assert.Less(_gauge.Charge, Tuning.BoostReengageCharge, "まだ少ししか戻っていない");
            Assert.IsFalse(_gauge.Step(Dt, true), "空撃ちできない");
        }

        [Test]
        public void GaugeRefillsAfterAPause()
        {
            Hold(1f);
            float low = _gauge.Charge;
            Idle(Tuning.BoostRechargeDelay + 1f);
            Assert.Greater(_gauge.Charge, low, "少し待てば回復する");
        }

        [Test]
        public void RechargeWaitsForTheDelay()
        {
            Hold(1f);
            float low = _gauge.Charge;
            Idle(Tuning.BoostRechargeDelay * 0.5f);
            Assert.That(_gauge.Charge, Is.EqualTo(low).Within(0.001f), "やめた直後は回復しない");
        }

        [Test]
        public void RefilledGaugeCanBoostAgain()
        {
            Hold(5f);
            Idle(Tuning.BoostRechargeDelay + 6f);
            Assert.IsFalse(_gauge.IsExhausted);
            Assert.IsTrue(_gauge.Step(Dt, true));
        }

        [Test]
        public void ChargeNeverExceedsFull()
        {
            Idle(30f);
            Assert.AreEqual(1f, _gauge.Charge);
        }

        [Test]
        public void ResetRestoresFullGauge()
        {
            Hold(2f);
            _gauge.Reset();
            Assert.AreEqual(1f, _gauge.Charge);
            Assert.IsFalse(_gauge.IsExhausted);
        }

        [Test]
        public void FlightModel_RunsOutOfBoost()
        {
            var model = new FlightModel { Style = FlightStyle.Depth };
            model.Reset(Vector3.zero, Quaternion.identity);
            var mode = FlightModes.Get(1);
            var idle = new ManeuverOutput { Active = false, ThrustMult = 1f };
            var input = new FlightInput { Boost = true };

            for (int i = 0; i < 60 * 5; i++) model.Step(Dt, input, mode, idle);

            Assert.IsFalse(model.IsBoosting, "ゲージが尽きたらブーストは切れる");
            Assert.That(model.Velocity.z, Is.EqualTo(Tuning.DepthCruiseSpeed).Within(30f),
                "巡航速度へ戻る");
        }

        [Test]
        public void BoostSpeedIsModestEnoughToStayInTheFight()
        {
            Assert.Less(Tuning.DepthBoostSpeed / Tuning.DepthCruiseSpeed, 2f);
            Assert.Greater(Tuning.DepthBoostSpeed, Tuning.DepthCruiseSpeed, "それでも明確に速い");
        }

        [Test]
        public void EnemiesCannotOutrunABoostingPlayer()
        {
            Assert.Less(Tuning.EnemyMaxSpeed, Tuning.DepthBoostSpeed,
                "振り切ったのに追いすがってこない");
        }
    }

    /// <summary>
    /// 敵は自機の「基本速度」に追従する。
    /// 巡航しているだけでは置いていけず、ブーストしたときだけ通り抜けられる。
    /// </summary>
    public class PaceKeepingTests
    {
        private const float Dt = 1f / 60f;

        /// <summary>自機が指定の速度で前進する状況で敵を進める。</summary>
        private static float Run(ref EnemyState state, float seconds, float playerSpeed, float startZ = 0f)
        {
            float z = startZ;
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                // 敵が合わせるのは常に「基本速度」
                var player = new PlayerAnchor(new Vector3(0f, 0f, z),
                    Vector3.forward * playerSpeed,
                    Vector3.forward * Tuning.DepthCruiseSpeed);
                EnemyBrain.Step(ref state, player, 1, Dt, out EnemyFireOrder _);
                z += playerSpeed * Dt;
            }
            return z;
        }

        [Test]
        public void CruisingCannotShakeThemOff()
        {
            var state = EnemyBrainTests.Make(EnemyKind.Weave, new Vector3(0f, 0f, Tuning.SpawnDistance));
            float z = Run(ref state, 12f, Tuning.DepthCruiseSpeed);

            float ahead = state.Position.z - z;
            Assert.Greater(ahead, 100f, "巡航しているだけでは振り切れない");
            Assert.AreEqual(0f, state.BehindTimer);
        }

        [Test]
        public void BoostingLeavesThemBehind()
        {
            var state = EnemyBrainTests.Make(EnemyKind.Weave, new Vector3(0f, 0f, Tuning.SpawnDistance));
            Run(ref state, 3f, Tuning.DepthCruiseSpeed);          // まず追いつかせる
            float z = Run(ref state, 4f, Tuning.DepthBoostSpeed,  // ブーストで走り抜ける
                3f * Tuning.DepthCruiseSpeed);

            Assert.Less(state.Position.z, z, "ブーストすれば追い越せる");
            Assert.Greater(state.BehindTimer, 0f);
        }

        [Test]
        public void GunnersAlsoKeepPace()
        {
            var state = EnemyBrainTests.Make(EnemyKind.Gunner, new Vector3(0f, 0f, Tuning.SpawnDistance));
            float z = Run(ref state, 12f, Tuning.DepthCruiseSpeed);
            Assert.Greater(state.Position.z - z, 100f);
        }

        [Test]
        public void OnlyRushBreaksOffOnItsOwn()
        {
            // 蛇行型・砲撃型は倒すまで前方に居座る
            foreach (EnemyKind kind in new[] { EnemyKind.Weave, EnemyKind.Gunner })
            {
                var state = EnemyBrainTests.Make(kind, new Vector3(0f, 0f, Tuning.SpawnDistance));
                Run(ref state, 15f, Tuning.DepthCruiseSpeed);
                Assert.AreEqual(EnemyPhase.Engage, state.Phase, kind + " は勝手に離脱しない");
            }

            var rush = EnemyBrainTests.Make(EnemyKind.Rush, new Vector3(0f, 0f, Tuning.SpawnDistance));
            Run(ref rush, 15f, Tuning.DepthCruiseSpeed);
            Assert.AreEqual(EnemyPhase.Break, rush.Phase, "突撃型だけは最後に突っ込む");
        }

        [Test]
        public void PersistentEnemiesKeepShooting()
        {
            var state = EnemyBrainTests.Make(EnemyKind.Gunner, new Vector3(0f, 0f, Tuning.SpawnDistance));
            state.FireTimer = 0.1f;

            int shots = 0;
            float z = 0f;
            for (int i = 0; i < 60 * 15; i++)
            {
                var player = new PlayerAnchor(new Vector3(0f, 0f, z),
                    Vector3.forward * Tuning.DepthCruiseSpeed,
                    Vector3.forward * Tuning.DepthCruiseSpeed);
                EnemyBrain.Step(ref state, player, 1, Dt, out EnemyFireOrder order);
                if (order.Wants) shots++;
                z += Tuning.DepthCruiseSpeed * Dt;
            }
            Assert.GreaterOrEqual(shots, 3, "居座っている間は撃ち続ける");
        }
    }

    /// <summary>追い越したときの敵のふるまい。</summary>
    public class OvertakeTests
    {
        private const float Dt = 1f / 60f;

        [Test]
        public void OvertakenEnemiesDoNotChaseThePlayer()
        {
            var state = EnemyBrainTests.Make(EnemyKind.Rush, new Vector3(0f, 0f, 400f));
            state.Phase = EnemyPhase.Engage;
            state.PhaseTimer = 5f;

            float playerZ = 600f; // すでに追い越している
            for (int i = 0; i < 60; i++)
            {
                var player = new PlayerAnchor(new Vector3(0f, 0f, playerZ),
                    Vector3.forward * Tuning.DepthBoostSpeed,
                    Vector3.forward * Tuning.DepthCruiseSpeed);
                EnemyBrain.Step(ref state, player, 1, Dt, out EnemyFireOrder _);
                playerZ += Tuning.DepthBoostSpeed * Dt;
            }

            Assert.LessOrEqual(state.Velocity.magnitude, Tuning.EnemyMaxSpeed + 1f);
            Assert.Less(state.Position.z, playerZ, "置いていかれたまま");
        }

        [Test]
        public void OvertakenEnemiesAccumulateTheGraceTimer()
        {
            var state = EnemyBrainTests.Make(EnemyKind.Weave, new Vector3(0f, 0f, 400f));
            var player = new PlayerAnchor(new Vector3(0f, 0f, 600f), Vector3.forward * Tuning.DepthCruiseSpeed);

            for (int i = 0; i < 30; i++) EnemyBrain.Step(ref state, player, 1, Dt, out EnemyFireOrder _);
            Assert.Greater(state.BehindTimer, 0f);
        }

        [Test]
        public void SlowingDownLetsTheFightResume()
        {
            var state = EnemyBrainTests.Make(EnemyKind.Weave, new Vector3(0f, 0f, 500f));
            var passed = new PlayerAnchor(new Vector3(0f, 0f, 520f), Vector3.forward * Tuning.DepthBoostSpeed);
            for (int i = 0; i < 20; i++) EnemyBrain.Step(ref state, passed, 1, Dt, out EnemyFireOrder _);
            Assert.Greater(state.BehindTimer, 0f);

            var slowed = new PlayerAnchor(new Vector3(0f, 0f, 400f), Vector3.forward * Tuning.DepthCruiseSpeed);
            EnemyBrain.Step(ref state, slowed, 1, Dt, out EnemyFireOrder _);
            Assert.AreEqual(0f, state.BehindTimer, "前に出直したら猶予はリセットされる");
        }

        [Test]
        public void OvertakenEnemiesStopShooting()
        {
            var state = EnemyBrainTests.Make(EnemyKind.Gunner, new Vector3(0f, 0f, 400f));
            state.FireTimer = 0f;
            var player = new PlayerAnchor(new Vector3(0f, 0f, 700f), Vector3.forward * Tuning.DepthCruiseSpeed);

            EnemyBrain.Step(ref state, player, 1, Dt, out EnemyFireOrder order);
            Assert.IsFalse(order.Wants, "背後からは撃ってこない");
        }

        [Test]
        public void IsBehind_UsesTheFormationHeading()
        {
            var state = EnemyBrainTests.Make(EnemyKind.Rush, new Vector3(0f, 0f, 500f));
            Assert.IsFalse(EnemyBrain.IsBehind(state, new Vector3(0f, 0f, 300f)), "前方にいる");
            Assert.IsTrue(EnemyBrain.IsBehind(state, new Vector3(0f, 0f, 700f)), "追い越された");
        }
    }
}
