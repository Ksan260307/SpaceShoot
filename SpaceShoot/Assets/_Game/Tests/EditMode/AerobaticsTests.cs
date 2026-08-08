using NUnit.Framework;
using UnityEngine;

namespace GravityZero.Tests
{
    /// <summary>スターフォックス風の曲技飛行(宙返り・Uターン・バレルロール)の検証。</summary>
    public class AerobaticsTests
    {
        private AerobaticsController _aero;
        private const float Dt = 1f / 60f;

        [SetUp]
        public void SetUp()
        {
            _aero = new AerobaticsController();
        }

        /// <summary>ダブルタップ(押す→離す→押す)を再現する。</summary>
        private ManeuverOutput DoubleTap(float throttle = 0f, float strafe = 0f)
        {
            _aero.Step(Dt, new FlightInput { Throttle = throttle, Strafe = strafe });
            _aero.Step(Dt, new FlightInput());
            return _aero.Step(Dt, new FlightInput { Throttle = throttle, Strafe = strafe });
        }

        // ---------- ダブルタップ検出 ----------

        [Test]
        public void DoubleTapDetector_DetectsTwoTapsInWindow()
        {
            var d = new DoubleTapDetector();
            Assert.AreEqual(0, d.Feed(1f, Dt), "1回目では成立しない");
            Assert.AreEqual(0, d.Feed(0f, Dt));
            Assert.AreEqual(1, d.Feed(1f, Dt), "2回目で成立する");
        }

        [Test]
        public void DoubleTapDetector_IgnoresHeldInput()
        {
            var d = new DoubleTapDetector();
            for (int i = 0; i < 30; i++)
            {
                Assert.AreEqual(0, d.Feed(1f, Dt), "押しっぱなしでは成立しない");
            }
        }

        [Test]
        public void DoubleTapDetector_ExpiresAfterWindow()
        {
            var d = new DoubleTapDetector();
            d.Feed(1f, Dt);
            d.Feed(0f, Dt);
            d.Feed(0f, Tuning.DoubleTapWindow + 0.1f);
            Assert.AreEqual(0, d.Feed(1f, Dt), "猶予を過ぎたら成立しない");
        }

        [Test]
        public void DoubleTapDetector_DistinguishesDirection()
        {
            var d = new DoubleTapDetector();
            d.Feed(1f, Dt);
            d.Feed(0f, Dt);
            Assert.AreEqual(0, d.Feed(-1f, Dt), "逆方向では成立しない");
        }

        [Test]
        public void DoubleTapDetector_DetectsNegativeDirection()
        {
            var d = new DoubleTapDetector();
            d.Feed(-1f, Dt);
            d.Feed(0f, Dt);
            Assert.AreEqual(-1, d.Feed(-1f, Dt));
        }

        [Test]
        public void DoubleTapDetector_Reset_ClearsPendingTap()
        {
            var d = new DoubleTapDetector();
            d.Feed(1f, Dt);
            d.Feed(0f, Dt);
            d.Reset();
            Assert.AreEqual(0, d.Feed(1f, Dt));
        }

        // ---------- 発動 ----------

        [Test]
        public void DoubleTapForward_StartsLoop()
        {
            DoubleTap(throttle: 1f);
            Assert.AreEqual(ManeuverType.Loop, _aero.Current, "前進の2回押しで宙返り");
            Assert.IsTrue(_aero.IsActive);
        }

        [Test]
        public void DoubleTapBack_StartsUTurn()
        {
            DoubleTap(throttle: -1f);
            Assert.AreEqual(ManeuverType.UTurn, _aero.Current);
        }

        [Test]
        public void DoubleTapRight_StartsRightBarrelRoll()
        {
            DoubleTap(strafe: 1f);
            Assert.AreEqual(ManeuverType.BarrelRollRight, _aero.Current);
        }

        [Test]
        public void DoubleTapLeft_StartsLeftBarrelRoll()
        {
            DoubleTap(strafe: -1f);
            Assert.AreEqual(ManeuverType.BarrelRollLeft, _aero.Current);
        }

        [Test]
        public void JustStarted_IsRaisedOnce()
        {
            DoubleTap(throttle: 1f);
            Assert.IsTrue(_aero.JustStarted);
            _aero.Step(Dt, new FlightInput());
            Assert.IsFalse(_aero.JustStarted);
        }

        [Test]
        public void Maneuver_CannotStartWhileAnotherIsRunning()
        {
            DoubleTap(throttle: 1f);
            DoubleTap(strafe: 1f);
            Assert.AreEqual(ManeuverType.Loop, _aero.Current, "実行中は別の曲技に切り替わらない");
        }

        [Test]
        public void Maneuver_DoesNotStartWhenDisallowed()
        {
            _aero.Step(Dt, new FlightInput { Throttle = 1f }, allowStart: false);
            _aero.Step(Dt, new FlightInput(), allowStart: false);
            _aero.Step(Dt, new FlightInput { Throttle = 1f }, allowStart: false);
            Assert.IsFalse(_aero.IsActive);
        }

        // ---------- 実行 ----------

        [Test]
        public void Loop_CompletesFullRotationOverDuration()
        {
            DoubleTap(throttle: 1f);
            float total = 0f;
            for (int i = 0; i < 200 && _aero.IsActive; i++)
            {
                total += _aero.Step(Dt, new FlightInput()).LocalEulerDelta.x;
            }
            Assert.That(total, Is.EqualTo(360f).Within(6f), "宙返りは合計360度回る");
        }

        [Test]
        public void UTurn_TurnsHalfCircle()
        {
            DoubleTap(throttle: -1f);
            float total = 0f;
            for (int i = 0; i < 200 && _aero.IsActive; i++)
            {
                total += _aero.Step(Dt, new FlightInput()).LocalEulerDelta.x;
            }
            Assert.That(total, Is.EqualTo(180f).Within(6f), "Uターンは180度反転する");
        }

        [Test]
        public void BarrelRoll_RollsFullCircle()
        {
            DoubleTap(strafe: 1f);
            float total = 0f;
            for (int i = 0; i < 200 && _aero.IsActive; i++)
            {
                total += _aero.Step(Dt, new FlightInput()).LocalEulerDelta.z;
            }
            Assert.That(total, Is.EqualTo(-360f).Within(6f), "右ロールはローカルZの負方向");
        }

        [Test]
        public void BarrelRollLeft_RollsOppositeDirection()
        {
            DoubleTap(strafe: -1f);
            var output = _aero.Step(Dt, new FlightInput());
            Assert.Greater(output.LocalEulerDelta.z, 0f);
        }

        [Test]
        public void Maneuver_EndsAfterItsDuration()
        {
            DoubleTap(throttle: 1f);
            int steps = Mathf.CeilToInt(Tuning.LoopDuration / Dt) + 4;
            for (int i = 0; i < steps; i++) _aero.Step(Dt, new FlightInput());
            Assert.IsFalse(_aero.IsActive, "所定時間で終了する");
        }

        [Test]
        public void Maneuver_LocksSteeringInputWhileActive()
        {
            var output = DoubleTap(throttle: 1f);
            Assert.IsTrue(output.LockRotationInput);
            Assert.IsTrue(output.Active);
        }

        [Test]
        public void Loop_KeepsThrustUpSoItDoesNotStall()
        {
            var output = DoubleTap(throttle: 1f);
            Assert.Greater(output.ThrustMult, 1f, "宙返り中は前へ吹かして失速を防ぐ");
        }

        [Test]
        public void BarrelRoll_DeflectsShots()
        {
            var output = DoubleTap(strafe: 1f);
            Assert.IsTrue(output.Deflecting);
            Assert.IsTrue(_aero.IsDeflecting);
        }

        [Test]
        public void Loop_DoesNotDeflectShots()
        {
            var output = DoubleTap(throttle: 1f);
            Assert.IsFalse(output.Deflecting, "宙返りは無敵ではない");
        }

        [Test]
        public void Cooldown_BlocksImmediateRepeat()
        {
            DoubleTap(throttle: 1f);
            int steps = Mathf.CeilToInt(Tuning.LoopDuration / Dt) + 2;
            for (int i = 0; i < steps; i++) _aero.Step(Dt, new FlightInput());

            Assert.Greater(_aero.Cooldown, 0f);
            DoubleTap(throttle: 1f);
            Assert.IsFalse(_aero.IsActive, "クールダウン中は再発動しない");
        }

        [Test]
        public void Cooldown_ExpiresAndAllowsRepeat()
        {
            DoubleTap(throttle: 1f);
            int steps = Mathf.CeilToInt((Tuning.LoopDuration + Tuning.ManeuverCooldown) / Dt) + 6;
            for (int i = 0; i < steps; i++) _aero.Step(Dt, new FlightInput());

            Assert.AreEqual(0f, _aero.Cooldown);
            DoubleTap(throttle: 1f);
            Assert.IsTrue(_aero.IsActive);
        }

        [Test]
        public void JustFinished_IsRaisedOnCompletion()
        {
            DoubleTap(throttle: -1f);
            bool sawFinish = false;
            for (int i = 0; i < 200; i++)
            {
                _aero.Step(Dt, new FlightInput());
                if (_aero.JustFinished) { sawFinish = true; break; }
            }
            Assert.IsTrue(sawFinish);
        }

        [Test]
        public void Progress_GoesFromZeroToOne()
        {
            DoubleTap(throttle: 1f);
            Assert.Less(_aero.Progress, 0.2f);
            for (int i = 0; i < 30; i++) _aero.Step(Dt, new FlightInput());
            Assert.Greater(_aero.Progress, 0.3f);
        }

        [Test]
        public void Reset_StopsEverything()
        {
            DoubleTap(throttle: 1f);
            _aero.Reset();
            Assert.IsFalse(_aero.IsActive);
            Assert.AreEqual(0f, _aero.Cooldown);
        }

        [Test]
        public void TryStart_ReturnsFalseForNone()
        {
            Assert.IsFalse(_aero.TryStart(ManeuverType.None));
        }

        [Test]
        public void TryStart_StartsDirectly()
        {
            Assert.IsTrue(_aero.TryStart(ManeuverType.BarrelRollLeft));
            Assert.AreEqual(ManeuverType.BarrelRollLeft, _aero.Current);
        }

        // ---------- 定義 ----------

        [Test]
        public void Durations_AreOrderedByManeuverWeight()
        {
            Assert.Greater(AerobaticsController.DurationOf(ManeuverType.Loop),
                AerobaticsController.DurationOf(ManeuverType.UTurn));
            Assert.Greater(AerobaticsController.DurationOf(ManeuverType.UTurn),
                AerobaticsController.DurationOf(ManeuverType.BarrelRollRight));
            Assert.AreEqual(0f, AerobaticsController.DurationOf(ManeuverType.None));
        }

        [Test]
        public void TotalRotations_MatchTheManeuverNames()
        {
            Assert.AreEqual(360f, AerobaticsController.TotalRotationOf(ManeuverType.Loop).x);
            Assert.AreEqual(180f, AerobaticsController.TotalRotationOf(ManeuverType.UTurn).x);
            Assert.AreEqual(-360f, AerobaticsController.TotalRotationOf(ManeuverType.BarrelRollRight).z,
                "右ロール(UnityのZは左回りなので負)");
            Assert.AreEqual(360f, AerobaticsController.TotalRotationOf(ManeuverType.BarrelRollLeft).z);
            Assert.AreEqual(Vector3.zero, AerobaticsController.TotalRotationOf(ManeuverType.None));
        }

        [Test]
        public void Smoothstep_IsMonotonicAndBounded()
        {
            Assert.AreEqual(0f, AerobaticsController.Smoothstep(0f));
            Assert.AreEqual(1f, AerobaticsController.Smoothstep(1f));
            Assert.That(AerobaticsController.Smoothstep(0.5f), Is.EqualTo(0.5f).Within(0.001f));
            Assert.Greater(AerobaticsController.Smoothstep(0.7f), AerobaticsController.Smoothstep(0.6f));
            Assert.AreEqual(0f, AerobaticsController.Smoothstep(-1f), "範囲外は丸められる");
            Assert.AreEqual(1f, AerobaticsController.Smoothstep(2f));
        }
    }
}
