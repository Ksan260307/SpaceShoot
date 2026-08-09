using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// ブーストの残量。
    ///
    /// 無制限だと「押しっぱなしで編隊を素通りする」のが最適解になってしまうため、
    /// 使い切りのゲージにしている。これで
    ///   ・弾幕を一瞬でかわす
    ///   ・面倒なウェーブを意図的に飛ばす(＝スコアを捨てる)
    /// の選択になる。
    ///
    /// 空になったら一定量まで戻るまで再点火できない(0付近での連打を防ぐ)。
    /// </summary>
    public sealed class BoostGauge
    {
        /// <summary>残量(0〜1)。</summary>
        public float Charge { get; private set; } = 1f;
        /// <summary>いまブーストが効いているか。</summary>
        public bool IsBoosting { get; private set; }
        /// <summary>空になって再点火待ちか(HUDの明滅などに使う)。</summary>
        public bool IsExhausted { get; private set; }

        private float _idleTimer;

        public void Reset()
        {
            Charge = 1f;
            IsBoosting = false;
            IsExhausted = false;
            _idleTimer = 0f;
        }

        /// <summary>
        /// 1フレーム進め、ブーストが有効かを返す。
        /// </summary>
        /// <param name="dt">経過時間</param>
        /// <param name="wantBoost">ブースト入力があるか</param>
        public bool Step(float dt, bool wantBoost)
        {
            if (dt <= 0f) return IsBoosting;

            // 空になったら、ある程度戻るまでは点火させない
            if (IsExhausted && Charge >= Tuning.BoostReengageCharge) IsExhausted = false;

            bool canBoost = wantBoost && !IsExhausted && Charge > 0f;
            IsBoosting = canBoost;

            if (canBoost)
            {
                Charge = Mathf.Max(0f, Charge - Tuning.BoostDrainPerSecond * dt);
                _idleTimer = 0f;
                if (Charge <= 0f)
                {
                    IsExhausted = true;
                    IsBoosting = false;
                }
                return IsBoosting;
            }

            // ボタンを離さないと回復しない。
            // (押しっぱなしのまま空↔再点火を繰り返して走り続けられないようにする)
            if (wantBoost)
            {
                _idleTimer = 0f;
                return false;
            }

            // 少し待ってから回復する(連続使用を抑える)
            _idleTimer += dt;
            if (_idleTimer >= Tuning.BoostRechargeDelay)
            {
                Charge = Mathf.Min(1f, Charge + Tuning.BoostRechargePerSecond * dt);
            }
            return false;
        }
    }
}
