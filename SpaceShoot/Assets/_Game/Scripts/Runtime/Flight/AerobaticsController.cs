using UnityEngine;

namespace GravityZero
{
    /// <summary>曲技飛行が1フレームに生み出す回転と、飛行モデルへの指示。</summary>
    public struct ManeuverOutput
    {
        public bool Active;
        /// <summary>このフレームで機体ローカルに加える回転(度)。x=ピッチ, y=ヨー, z=ロール。</summary>
        public Vector3 LocalEulerDelta;
        /// <summary>推力倍率(宙返り中に失速しないよう前方へ吹かす)。</summary>
        public float ThrustMult;
        /// <summary>操縦入力(旋回)を受け付けないか。</summary>
        public bool LockRotationInput;
        /// <summary>被弾を弾く(バレルロール中)。</summary>
        public bool Deflecting;
    }

    /// <summary>
    /// スターフォックス風の曲技飛行。
    ///
    ///   ・前進キーのダブルタップ  … 宙返り(前方へ一回転して元の進行方向へ戻る)
    ///   ・後退キーのダブルタップ  … Uターン(縦half loopで進行方向を反転)
    ///   ・左右スライドのダブルタップ … バレルロール(横回転。実行中は弾を弾く)
    ///
    /// 回転量はイージング曲線で配分し、開始と終了をなめらかにしている。
    /// </summary>
    public sealed class AerobaticsController
    {
        private readonly DoubleTapDetector _forwardTap = new DoubleTapDetector();
        private readonly DoubleTapDetector _lateralTap = new DoubleTapDetector();

        public ManeuverType Current { get; private set; } = ManeuverType.None;
        /// <summary>実行中の経過時間。</summary>
        public float Elapsed { get; private set; }
        /// <summary>実行中の総時間。</summary>
        public float Duration { get; private set; }
        /// <summary>再使用までの待ち時間。</summary>
        public float Cooldown { get; private set; }
        /// <summary>直前の Step で曲技が始まったか(効果音・演出のトリガ)。</summary>
        public bool JustStarted { get; private set; }
        /// <summary>直前の Step で曲技が完了したか。</summary>
        public bool JustFinished { get; private set; }

        public bool IsActive => Current != ManeuverType.None;
        /// <summary>0〜1の進行度。</summary>
        public float Progress => Duration > 0f ? Mathf.Clamp01(Elapsed / Duration) : 0f;
        /// <summary>バレルロール中は敵弾を弾く。</summary>
        public bool IsDeflecting => Current == ManeuverType.BarrelRollLeft || Current == ManeuverType.BarrelRollRight;

        public void Reset()
        {
            Current = ManeuverType.None;
            Elapsed = 0f;
            Duration = 0f;
            Cooldown = 0f;
            JustStarted = false;
            JustFinished = false;
            _forwardTap.Reset();
            _lateralTap.Reset();
        }

        /// <summary>外部(デバッグやテスト)から直接発動させる。成功したら true。</summary>
        public bool TryStart(ManeuverType type)
        {
            if (type == ManeuverType.None) return false;
            if (IsActive || Cooldown > 0f) return false;

            Current = type;
            Elapsed = 0f;
            Duration = DurationOf(type);
            JustStarted = true;
            return true;
        }

        public static float DurationOf(ManeuverType type)
        {
            switch (type)
            {
                case ManeuverType.Loop: return Tuning.LoopDuration;
                case ManeuverType.UTurn: return Tuning.UTurnDuration;
                case ManeuverType.BarrelRollLeft:
                case ManeuverType.BarrelRollRight: return Tuning.BarrelRollDuration;
                default: return 0f;
            }
        }

        /// <summary>その曲技で回る合計角度(度)。x=ピッチ, y=ヨー, z=ロール。</summary>
        public static Vector3 TotalRotationOf(ManeuverType type)
        {
            switch (type)
            {
                case ManeuverType.Loop: return new Vector3(360f, 0f, 0f);
                case ManeuverType.UTurn: return new Vector3(180f, 0f, 0f);
                // UnityのローカルZ回転は左回りなので、右ロールが負になる
                case ManeuverType.BarrelRollLeft: return new Vector3(0f, 0f, 360f);
                case ManeuverType.BarrelRollRight: return new Vector3(0f, 0f, -360f);
                default: return Vector3.zero;
            }
        }

        /// <summary>
        /// 入力を受け取り、このフレームの回転を返す。
        /// </summary>
        /// <param name="dt">経過時間</param>
        /// <param name="input">操縦入力</param>
        /// <param name="allowStart">新規発動を許可するか(硬直中・ゲームオーバー中は false)</param>
        public ManeuverOutput Step(float dt, FlightInput input, bool allowStart = true)
        {
            JustStarted = false;
            JustFinished = false;

            if (Cooldown > 0f) Cooldown = Mathf.Max(0f, Cooldown - dt);

            // ダブルタップの検出は実行中も回しておく(押しっぱなしの誤爆を防ぐため状態を進める)
            int forward = _forwardTap.Feed(input.Throttle, dt);
            int lateral = _lateralTap.Feed(input.Strafe, dt);

            if (!IsActive && allowStart && Cooldown <= 0f)
            {
                if (forward > 0) TryStart(ManeuverType.Loop);
                else if (forward < 0) TryStart(ManeuverType.UTurn);
                else if (lateral > 0) TryStart(ManeuverType.BarrelRollRight);
                else if (lateral < 0) TryStart(ManeuverType.BarrelRollLeft);
            }

            if (!IsActive)
            {
                return new ManeuverOutput { Active = false, ThrustMult = 1f };
            }

            float prev = Progress;
            Elapsed += dt;
            float next = Progress;

            // イージング(smoothstep)で配分すると、始点と終点で角速度が0になり滑らかに見える
            float delta = Smoothstep(next) - Smoothstep(prev);
            Vector3 total = TotalRotationOf(Current);

            var output = new ManeuverOutput
            {
                Active = true,
                LocalEulerDelta = total * delta,
                ThrustMult = Current == ManeuverType.Loop ? Tuning.LoopThrustMult : 1f,
                LockRotationInput = true,
                Deflecting = IsDeflecting,
            };

            if (Elapsed >= Duration)
            {
                JustFinished = true;
                Current = ManeuverType.None;
                Elapsed = 0f;
                Duration = 0f;
                Cooldown = Tuning.ManeuverCooldown;
            }

            return output;
        }

        /// <summary>0→1をなめらかに補間する(3t^2 - 2t^3)。</summary>
        public static float Smoothstep(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
