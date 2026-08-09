using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 自機の飛行モデル。MonoBehaviour に依存しない純粋なロジックなので、
    /// EditMode テストからそのまま検証できる。
    ///
    /// 元作(gravity-zero-app)は XY 平面の慣性移動 + Z自動スクロールだったが、
    /// 本移植では姿勢(クォータニオン)を持つ 3D フィールド飛行に拡張している。
    ///
    ///   ・推力は機体ローカル(前後・左右・上下)に加わる
    ///   ・速度は世界座標のベクトルとして残る = 慣性ドリフトする
    ///   ・入力が無くても IdleCruiseSpeed までは自動で前進し続ける
    /// </summary>
    public sealed class FlightModel
    {
        /// <summary>飛び方の型。奥行型では機首が固定され、曲技飛行も使えない。</summary>
        public FlightStyle Style = FlightStyle.Field;

        public Vector3 Position;
        public Vector3 Velocity;
        public Quaternion Rotation = Quaternion.identity;

        /// <summary>機体ローカルの角速度[度/秒]。</summary>
        public Vector3 AngularVelocity;

        /// <summary>見た目だけのバンク角(旋回に合わせて機体を傾ける)。</summary>
        public float VisualBankDeg;
        /// <summary>見た目だけの機首上げ下げ(奥行型で上下移動に合わせて傾ける)。</summary>
        public float VisualPitchDeg;

        public bool IsBoosting;
        /// <summary>ブーストの残量。押しっぱなしで走り抜けられないようにする。</summary>
        public readonly BoostGauge Boost = new BoostGauge();
        public float BlinkCooldown;
        public float BlinkInvincible;
        /// <summary>一斉発射後などの硬直。</summary>
        public float FreezeTimer;
        /// <summary>被弾直後の無敵。</summary>
        public float HitInvincible;

        /// <summary>直前の Step でゼロシフトが発動したか。</summary>
        public bool BlinkedThisStep;
        /// <summary>ゼロシフトの移動前の位置(残像用)。</summary>
        public Vector3 BlinkFrom;
        /// <summary>境界の外に出ているか(HUD警告用)。</summary>
        public bool OutOfBounds;

        public Vector3 Forward => Rotation * Vector3.forward;
        public Vector3 Up => Rotation * Vector3.up;
        public Vector3 Right => Rotation * Vector3.right;

        /// <summary>進行方向の速さ(前方成分)。</summary>
        public float ForwardSpeed => Vector3.Dot(Velocity, Forward);
        public float Speed => Velocity.magnitude;

        /// <summary>ゼロシフト直後・硬直中・被弾直後は無敵。</summary>
        public bool IsInvincible => BlinkInvincible > 0f || FreezeTimer > 0f || HitInvincible > 0f;

        public void Reset(Vector3 position, Quaternion rotation)
        {
            Position = position;
            Rotation = rotation;
            Velocity = Vector3.zero;
            AngularVelocity = Vector3.zero;
            VisualBankDeg = 0f;
            VisualPitchDeg = 0f;
            IsBoosting = false;
            Boost.Reset();
            BlinkCooldown = 0f;
            BlinkInvincible = 0f;
            FreezeTimer = 0f;
            HitInvincible = 0f;
            BlinkedThisStep = false;
            OutOfBounds = false;
        }

        /// <summary>
        /// 1フレーム進める。
        /// </summary>
        /// <param name="dt">経過時間</param>
        /// <param name="input">操縦入力</param>
        /// <param name="mode">機体モード</param>
        /// <param name="maneuver">曲技飛行からの回転指示</param>
        /// <param name="uturnFinished">Uターンが完了したフレームなら true(速度を新しい向きへ引き込む)</param>
        public void Step(float dt, FlightInput input, FlightModeDef mode, ManeuverOutput maneuver, bool uturnFinished = false)
        {
            if (dt <= 0f) return;
            BlinkedThisStep = false;

            // ---------- 硬直:入力を封じるが慣性は残す ----------
            if (FreezeTimer > 0f)
            {
                FreezeTimer -= dt;
                float damp = Mathf.Max(0f, 1f - dt * 10f);
                Velocity *= damp;
                input = input.WithoutMovement();
            }

            if (BlinkCooldown > 0f) BlinkCooldown -= dt;
            if (BlinkInvincible > 0f) BlinkInvincible -= dt;
            if (HitInvincible > 0f) HitInvincible -= dt;

            IsBoosting = Boost.Step(dt, input.Boost && FreezeTimer <= 0f);

            if (Style == FlightStyle.Depth)
            {
                StepDepth(dt, input, mode);
                return;
            }

            // ---------- ゼロシフト(前方への長距離瞬間移動) ----------
            // 方向入力は不要。機首の向きへ一気に詰める「接近」の技として使う。
            if (input.Blink && BlinkCooldown <= 0f)
            {
                Vector3 dir = Forward;
                BlinkFrom = Position;
                Position += dir * Tuning.BlinkDistance;
                Velocity = dir * Tuning.BlinkExitSpeed;
                BlinkCooldown = Tuning.BlinkCooldown;
                BlinkInvincible = Tuning.BlinkInvincible;
                BlinkedThisStep = true;
            }

            // ---------- 姿勢(旋回) ----------
            Vector3 targetAngular = Vector3.zero;
            if (!maneuver.LockRotationInput)
            {
                targetAngular = new Vector3(
                    -input.Pitch * mode.PitchRate,   // +入力で機首上げ = ローカルX軸のマイナス回転
                    input.Yaw * mode.YawRate,        // +入力で右旋回
                    -input.Roll * mode.RollRate);    // +入力で右ロール(Unityの+Zは左回り)
            }

            float k = 1f - Mathf.Exp(-mode.TurnSharpness * dt);
            AngularVelocity = Vector3.Lerp(AngularVelocity, targetAngular, k);

            Vector3 euler = AngularVelocity * dt;
            if (maneuver.Active) euler += maneuver.LocalEulerDelta;
            Rotation = Rotation * Quaternion.Euler(euler);
            Rotation = Normalize(Rotation);

            if (uturnFinished)
            {
                // 反転後、慣性の一部を新しい進行方向へ引き継ぐ(完全に慣性を殺さない)
                float speed = Velocity.magnitude;
                Velocity = Vector3.Lerp(Velocity, Forward * speed, Tuning.UTurnVelocityCarry);
            }

            // ---------- 見た目のバンク(旋回方向へ傾ける。+Zが左回りなので符号は反転) ----------
            float targetBank = -input.Yaw * 32f - input.Strafe * 6f;
            VisualBankDeg = Mathf.Lerp(VisualBankDeg, targetBank, Mathf.Clamp01(dt * 8f));
            // フィールド型では機体が実際にピッチするので、見た目の傾きは使わない
            VisualPitchDeg = Mathf.Lerp(VisualPitchDeg, 0f, Mathf.Clamp01(dt * 8f));

            // ---------- 推力と慣性 ----------
            float force = mode.Force * (IsBoosting ? Tuning.BoostForceMult : 1f) * Mathf.Max(0.01f, maneuver.ThrustMult);
            float drag = mode.Drag * (IsBoosting ? Tuning.BoostDragMult : 1f);

            float throttle = input.Throttle >= 0f ? input.Throttle : input.Throttle * Tuning.BrakeForceMult;
            var localThrust = new Vector3(
                input.Strafe * Tuning.StrafeForceMult,
                input.Lift * Tuning.StrafeForceMult,
                throttle);
            if (maneuver.Active && maneuver.ThrustMult > 1f)
            {
                // 宙返り中は前へ吹かし続ける
                localThrust.z = Mathf.Max(localThrust.z, 1f);
            }

            Vector3 accel = Rotation * localThrust * (force / mode.Mass);

            // 境界:ソフト境界より外では中心へ引き戻される
            float dist = Position.magnitude;
            OutOfBounds = dist > Tuning.ArenaRadius;
            if (OutOfBounds && dist > 1e-4f)
            {
                float over = Mathf.Clamp01((dist - Tuning.ArenaRadius) / (Tuning.ArenaHardRadius - Tuning.ArenaRadius));
                accel += (-Position / dist) * (Tuning.ArenaPushAccel * over);
            }

            Velocity += (accel - Velocity * (drag * 10f)) * dt;

            // ---------- 自動前進(停止しないよう、ちょびっとずつ前へ) ----------
            // 入力が無くても巡航速度までは自然に戻る。ブレーキ入力中は打ち消されるので後退もできる。
            float forwardSpeed = Vector3.Dot(Velocity, Forward);
            if (forwardSpeed < Tuning.IdleCruiseSpeed)
            {
                float add = Mathf.Min(Tuning.IdleCruiseSpeed - forwardSpeed, Tuning.IdleCruiseAccel * dt);
                Velocity += Forward * add;
            }

            // ---------- 速度上限 ----------
            float maxSpeed = IsBoosting ? Tuning.MaxBoostSpeed : Tuning.MaxSpeed;
            if (Velocity.sqrMagnitude > maxSpeed * maxSpeed)
            {
                Velocity = Velocity.normalized * maxSpeed;
            }

            Position += Velocity * dt;

            // ---------- 硬い境界 ----------
            float d2 = Position.magnitude;
            if (d2 > Tuning.ArenaHardRadius && d2 > 1e-4f)
            {
                Vector3 n = Position / d2;
                Position = n * Tuning.ArenaHardRadius;
                float radial = Vector3.Dot(Velocity, n);
                if (radial > 0f) Velocity -= n * (radial * 1.25f); // 弱めに跳ね返す
            }
        }

        /// <summary>
        /// 奥行型の1フレーム。機首は常に +Z を向いたままで、上下左右の移動と
        /// 自動的な前進だけを行う(元作 gravity-zero-app と同じ操作感)。
        ///
        /// 入力は「上下」「左右」に畳んで受け取る。キーボード・マウス・パッドの
        /// どの軸で入力しても素直に動くようにするため。
        /// </summary>
        private void StepDepth(float dt, FlightInput input, FlightModeDef mode)
        {
            Rotation = Quaternion.identity;
            AngularVelocity = Vector3.zero;
            OutOfBounds = false;

            float horizontal = Mathf.Clamp(input.Strafe + input.Yaw + input.Roll, -1f, 1f);
            float vertical = Mathf.Clamp(input.Lift + input.Pitch + input.Throttle, -1f, 1f);

            // ---------- ゼロシフト(横方向のみ) ----------
            if (input.Blink && BlinkCooldown <= 0f && Mathf.Abs(horizontal) > 0.01f)
            {
                float dir = Mathf.Sign(horizontal);
                BlinkFrom = Position;
                Position.x += dir * Tuning.DepthBlinkDistance;
                Velocity.x = dir * Tuning.BlinkExitSpeed;
                BlinkCooldown = Tuning.BlinkCooldown;
                BlinkInvincible = Tuning.BlinkInvincible;
                BlinkedThisStep = true;
            }

            // ---------- 慣性(推力と速度依存の抵抗) ----------
            float force = mode.Force * (IsBoosting ? Tuning.BoostForceMult : 1f);
            float drag = mode.Drag * (IsBoosting ? Tuning.BoostDragMult : 1f);

            float accelX = horizontal * force / mode.Mass;
            float accelY = vertical * force / mode.Mass;

            Velocity.x += (accelX - Velocity.x * (drag * 10f)) * dt;
            Velocity.y += (accelY - Velocity.y * (drag * 10f)) * dt;

            // 奥へは一定速度で進み続ける(ブーストで加速)
            float targetForward = IsBoosting ? Tuning.DepthBoostSpeed : Tuning.DepthCruiseSpeed;
            Velocity.z = Mathf.Lerp(Velocity.z, targetForward, Mathf.Clamp01(dt * Tuning.DepthSpeedGain));

            Position += Velocity * dt;

            // ---------- 移動限界(弱く跳ね返す) ----------
            if (Position.x < -Tuning.DepthBoundX)
            {
                Position.x = -Tuning.DepthBoundX;
                Velocity.x *= Tuning.DepthWallBounce;
            }
            else if (Position.x > Tuning.DepthBoundX)
            {
                Position.x = Tuning.DepthBoundX;
                Velocity.x *= Tuning.DepthWallBounce;
            }
            if (Position.y < -Tuning.DepthBoundY)
            {
                Position.y = -Tuning.DepthBoundY;
                Velocity.y *= Tuning.DepthWallBounce;
            }
            else if (Position.y > Tuning.DepthBoundY)
            {
                Position.y = Tuning.DepthBoundY;
                Velocity.y *= Tuning.DepthWallBounce;
            }

            // ---------- 見た目の傾き ----------
            float targetBank = Mathf.Clamp(-Velocity.x / 240f, -1f, 1f) * 45f;
            VisualBankDeg = Mathf.Lerp(VisualBankDeg, targetBank, Mathf.Clamp01(dt * 10f));
            float targetPitch = Mathf.Clamp(-Velocity.y / 300f, -1f, 1f) * 26f;
            VisualPitchDeg = Mathf.Lerp(VisualPitchDeg, targetPitch, Mathf.Clamp01(dt * 8f));
        }

        /// <summary>被弾。無敵中は無視される。</summary>
        public void TakeHit()
        {
            HitInvincible = Tuning.HitInvincibleTime;
        }

        private static Quaternion Normalize(Quaternion q)
        {
            float mag = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (mag < 1e-6f) return Quaternion.identity;
            return new Quaternion(q.x / mag, q.y / mag, q.z / mag, q.w / mag);
        }
    }
}
