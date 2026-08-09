using NUnit.Framework;
using UnityEngine;

namespace GravityZero.Tests
{
    /// <summary>飛行モデル(慣性・自動前進・旋回・境界・ゼロシフト)の検証。</summary>
    public class FlightModelTests
    {
        private FlightModel _model;
        private FlightModeDef _mode;

        private static readonly ManeuverOutput Idle = new ManeuverOutput { Active = false, ThrustMult = 1f };

        [SetUp]
        public void SetUp()
        {
            _model = new FlightModel();
            _model.Reset(Vector3.zero, Quaternion.identity);
            _mode = FlightModes.Get(1); // STANDARD
        }

        private void Run(FlightInput input, float seconds, float dt = 1f / 60f, ManeuverOutput? maneuver = null)
        {
            int steps = Mathf.RoundToInt(seconds / dt);
            for (int i = 0; i < steps; i++)
            {
                _model.Step(dt, input, _mode, maneuver ?? Idle);
            }
        }

        // ---------- 自動前進 ----------

        [Test]
        public void NoInput_ShipKeepsCruisingForward()
        {
            Run(new FlightInput(), 2f);
            Assert.That(_model.ForwardSpeed, Is.EqualTo(Tuning.IdleCruiseSpeed).Within(0.5f),
                "入力が無くても巡航速度で前進し続ける");
            Assert.Greater(_model.Position.z, 20f, "前へ進んでいる");
        }

        [Test]
        public void NoInput_NeverComesToAFullStop()
        {
            Run(new FlightInput(), 5f);
            Assert.Greater(_model.Speed, 1f, "完全停止しない");
        }

        [Test]
        public void IdleCruise_IsMuchSlowerThanThrottle()
        {
            Run(new FlightInput(), 2f);
            float idle = _model.ForwardSpeed;

            SetUp();
            Run(new FlightInput { Throttle = 1f }, 2f);
            Assert.Greater(_model.ForwardSpeed, idle * 5f, "スロットルを入れれば大幅に速い");
        }

        [Test]
        public void Throttle_AcceleratesForward()
        {
            Run(new FlightInput { Throttle = 1f }, 1f);
            float after1s = _model.ForwardSpeed;
            Run(new FlightInput { Throttle = 1f }, 1f);
            Assert.Greater(_model.ForwardSpeed, after1s, "加速し続ける");
            Assert.Greater(after1s, 100f);
        }

        [Test]
        public void Brake_ReducesForwardSpeed()
        {
            Run(new FlightInput { Throttle = 1f }, 2f);
            float top = _model.ForwardSpeed;
            Run(new FlightInput { Throttle = -1f }, 0.5f);
            Assert.Less(_model.ForwardSpeed, top, "ブレーキで減速する");
        }

        [Test]
        public void ReleasingThrottle_DecaysBackTowardCruise()
        {
            Run(new FlightInput { Throttle = 1f }, 2f);
            Run(new FlightInput(), 6f);
            Assert.That(_model.ForwardSpeed, Is.EqualTo(Tuning.IdleCruiseSpeed).Within(3f));
        }

        // ---------- 3方向の推力 ----------

        [Test]
        public void Strafe_MovesSideways()
        {
            Run(new FlightInput { Strafe = 1f }, 1f);
            Assert.Greater(_model.Position.x, 10f, "右へスライドする");
        }

        [Test]
        public void Lift_MovesVertically()
        {
            Run(new FlightInput { Lift = 1f }, 1f);
            Assert.Greater(_model.Position.y, 10f, "上へスライドする");
        }

        [Test]
        public void Thrust_IsAppliedInShipLocalSpace()
        {
            _model.Rotation = Quaternion.Euler(0f, 90f, 0f); // 右を向く
            Run(new FlightInput { Throttle = 1f }, 1f);
            Assert.Greater(_model.Position.x, 50f, "機体の前方(+X)へ進む");
            Assert.Less(Mathf.Abs(_model.Position.z), 30f);
        }

        // ---------- 旋回 ----------

        [Test]
        public void Yaw_TurnsShip()
        {
            Run(new FlightInput { Yaw = 1f }, 1f);
            float yaw = _model.Rotation.eulerAngles.y;
            Assert.Greater(yaw, 20f, "右へ旋回している");
            Assert.Less(yaw, 180f);
        }

        [Test]
        public void Pitch_RaisesNose()
        {
            Run(new FlightInput { Pitch = 1f }, 0.5f);
            Assert.Greater(_model.Forward.y, 0.1f, "機首が上を向く");
        }

        [Test]
        public void Roll_RotatesAroundForwardAxis()
        {
            Run(new FlightInput { Roll = 1f }, 0.5f);
            Assert.Greater(_model.Up.x, 0.1f, "右ロールで上方向が右へ倒れる");
        }

        [Test]
        public void LighterMode_TurnsFasterThanHeavy()
        {
            _mode = FlightModes.Get(0); // LIGHT
            Run(new FlightInput { Yaw = 1f }, 1f);
            float light = _model.Rotation.eulerAngles.y;

            SetUp();
            _mode = FlightModes.Get(2); // HEAVY
            Run(new FlightInput { Yaw = 1f }, 1f);
            float heavy = _model.Rotation.eulerAngles.y;

            Assert.Greater(light, heavy, "軽量モードのほうが旋回が速い");
        }

        [Test]
        public void VisualBank_LeansIntoTurn()
        {
            Run(new FlightInput { Yaw = 1f }, 0.5f);
            Assert.Less(_model.VisualBankDeg, -5f, "右旋回では右翼を下げて傾く");
        }

        // ---------- ブースト ----------

        [Test]
        public void Boost_ReachesHigherSpeedThanNormal()
        {
            // アリーナの端で跳ね返って減速するため、道中の最高速で比べる。
            // ブーストはゲージ制なので、燃料が続く2秒ぶんで見る
            float normal = PeakSpeed(new FlightInput { Throttle = 1f });
            float boosted = PeakSpeed(new FlightInput { Throttle = 1f, Boost = true });

            Assert.Greater(boosted, normal * 1.5f, "ブーストで大幅に速くなる");
        }

        [Test]
        public void Boost_IsLimitedByItsGauge()
        {
            var input = new FlightInput { Throttle = 1f, Boost = true };
            for (int i = 0; i < 60; i++) _model.Step(1f / 60f, input, _mode, Idle);
            Assert.IsTrue(_model.IsBoosting, "序盤は効いている");

            for (int i = 0; i < 60 * 4; i++) _model.Step(1f / 60f, input, _mode, Idle);
            Assert.IsFalse(_model.IsBoosting, "ゲージが尽きたら切れる");
            Assert.AreEqual(0f, _model.Boost.Charge);
        }

        private float PeakSpeed(FlightInput input)
        {
            SetUp();
            float peak = 0f;
            for (int i = 0; i < 120; i++)
            {
                _model.Step(1f / 60f, input, _mode, Idle);
                peak = Mathf.Max(peak, _model.Speed);
            }
            return peak;
        }

        [Test]
        public void Speed_IsCappedAtMaxSpeed()
        {
            Run(new FlightInput { Throttle = 1f }, 20f);
            Assert.LessOrEqual(_model.Speed, Tuning.MaxSpeed + 0.01f);
        }

        [Test]
        public void BoostSpeed_IsCappedAtBoostMax()
        {
            Run(new FlightInput { Throttle = 1f, Boost = true }, 30f);
            Assert.LessOrEqual(_model.Speed, Tuning.MaxBoostSpeed + 0.01f);
        }

        // ---------- ゼロシフト ----------

        [Test]
        public void Blink_TeleportsFarForward()
        {
            _model.Step(1f / 60f, new FlightInput { Blink = true }, _mode, Idle);
            Assert.IsTrue(_model.BlinkedThisStep);
            Assert.That(_model.Position.z, Is.EqualTo(Tuning.BlinkDistance).Within(12f),
                "機首方向へ長距離ワープする");
            Assert.Greater(_model.BlinkCooldown, 0f);
            Assert.Greater(_model.BlinkInvincible, 0f);
        }

        [Test]
        public void Blink_FollowsShipHeadingNotInput()
        {
            _model.Rotation = Quaternion.Euler(0f, 90f, 0f); // 右を向く
            _model.Step(1f / 60f, new FlightInput { Blink = true, Strafe = -1f }, _mode, Idle);
            Assert.That(_model.Position.x, Is.EqualTo(Tuning.BlinkDistance).Within(12f),
                "方向入力ではなく機首の向きへ飛ぶ");
        }

        [Test]
        public void Blink_IsLongEnoughToCloseDistance()
        {
            Assert.Greater(Tuning.BlinkDistance, 300f, "間合いを一気に詰められる距離であること");
        }

        [Test]
        public void Blink_CannotBeSpammed()
        {
            var input = new FlightInput { Blink = true, Strafe = 1f };
            _model.Step(1f / 60f, input, _mode, Idle);
            Vector3 first = _model.Position;
            _model.Step(1f / 60f, input, _mode, Idle);
            Assert.IsFalse(_model.BlinkedThisStep, "クールダウン中は再発動しない");
            Assert.Less((_model.Position - first).magnitude, Tuning.BlinkDistance * 0.2f);
        }

        [Test]
        public void BlinkInvincible_IsShorterThanCooldown()
        {
            Assert.Less(Tuning.BlinkInvincible, Tuning.BlinkCooldown,
                "連打で常時無敵にならないよう、無敵時間はクールダウンより短い");
        }

        // ---------- 硬直 ----------

        [Test]
        public void Freeze_BlocksInputButKeepsInertia()
        {
            Run(new FlightInput { Throttle = 1f }, 1f);
            float speedBefore = _model.Speed;

            _model.FreezeTimer = 0.2f;
            _model.Step(1f / 60f, new FlightInput { Strafe = 1f }, _mode, Idle);

            Assert.Less(Mathf.Abs(_model.Position.x), 1f, "硬直中は横入力を受け付けない");
            Assert.Greater(_model.Speed, speedBefore * 0.5f, "慣性は残る");
        }

        [Test]
        public void Freeze_CountsDown()
        {
            _model.FreezeTimer = 0.1f;
            Run(new FlightInput(), 0.3f);
            Assert.LessOrEqual(_model.FreezeTimer, 0f);
        }

        // ---------- 無敵 ----------

        [Test]
        public void TakeHit_StartsInvincibility()
        {
            _model.TakeHit();
            Assert.IsTrue(_model.IsInvincible);
            Assert.That(_model.HitInvincible, Is.EqualTo(Tuning.HitInvincibleTime).Within(0.001f));
        }

        [Test]
        public void Invincibility_Expires()
        {
            _model.TakeHit();
            Run(new FlightInput(), Tuning.HitInvincibleTime + 0.2f);
            Assert.IsFalse(_model.IsInvincible);
        }

        // ---------- アリーナ境界 ----------

        [Test]
        public void SoftBoundary_PushesShipBack()
        {
            _model.Position = new Vector3(0f, 0f, Tuning.ArenaRadius + 150f);
            _model.Velocity = Vector3.forward * 200f;
            Run(new FlightInput(), 2f);

            Assert.IsTrue(_model.OutOfBounds || _model.Position.magnitude <= Tuning.ArenaRadius + 150f);
            Assert.Less(_model.Velocity.z, 200f, "外向きの速度が削がれる");
        }

        [Test]
        public void HardBoundary_ClampsPosition()
        {
            _model.Position = Vector3.forward * (Tuning.ArenaHardRadius + 500f);
            _model.Step(1f / 60f, new FlightInput(), _mode, Idle);
            Assert.LessOrEqual(_model.Position.magnitude, Tuning.ArenaHardRadius + 0.01f);
        }

        [Test]
        public void InsideArena_IsNotFlaggedOutOfBounds()
        {
            Run(new FlightInput { Throttle = 1f }, 1f);
            Assert.IsFalse(_model.OutOfBounds);
        }

        // ---------- 曲技との連携 ----------

        [Test]
        public void ManeuverRotation_IsAppliedToShip()
        {
            var maneuver = new ManeuverOutput
            {
                Active = true,
                LocalEulerDelta = new Vector3(90f, 0f, 0f),
                ThrustMult = 1f,
                LockRotationInput = true,
            };
            _model.Step(1f / 60f, new FlightInput(), _mode, maneuver);
            Assert.Less(_model.Forward.z, 0.3f, "ピッチ回転が反映されている");
        }

        [Test]
        public void ManeuverLock_IgnoresSteeringInput()
        {
            var maneuver = new ManeuverOutput { Active = true, ThrustMult = 1f, LockRotationInput = true };
            for (int i = 0; i < 60; i++) _model.Step(1f / 60f, new FlightInput { Yaw = 1f }, _mode, maneuver);
            Assert.That(_model.Rotation.eulerAngles.y, Is.EqualTo(0f).Within(1f), "曲技中は旋回入力を受け付けない");
        }

        [Test]
        public void UTurnFinish_CarriesVelocityIntoNewHeading()
        {
            _model.Velocity = Vector3.forward * 300f;
            _model.Rotation = Quaternion.Euler(0f, 180f, 0f); // 反転済み
            _model.Step(1f / 60f, new FlightInput(), _mode, Idle, uturnFinished: true);
            Assert.Less(_model.Velocity.z, 300f, "速度が新しい進行方向へ引き込まれる");
        }

        [Test]
        public void ZeroDeltaTime_IsIgnored()
        {
            var before = _model.Position;
            _model.Step(0f, new FlightInput { Throttle = 1f }, _mode, Idle);
            Assert.AreEqual(before, _model.Position);
        }

        [Test]
        public void Reset_ClearsState()
        {
            Run(new FlightInput { Throttle = 1f, Yaw = 1f }, 1f);
            _model.Reset(Vector3.one, Quaternion.identity);
            Assert.AreEqual(Vector3.one, _model.Position);
            Assert.AreEqual(Vector3.zero, _model.Velocity);
            Assert.AreEqual(0f, _model.VisualBankDeg);
        }
    }
}
