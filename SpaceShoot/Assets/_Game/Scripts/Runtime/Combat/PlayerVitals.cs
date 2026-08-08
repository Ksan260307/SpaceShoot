using UnityEngine;

namespace GravityZero
{
    /// <summary>被弾処理の結果。</summary>
    public struct DamageResult
    {
        /// <summary>実際に与えられたダメージ(無効化された場合は0)。</summary>
        public float Dealt;
        /// <summary>ダメージが無効化されたか(無敵・チャレンジ・フリーフライト)。</summary>
        public bool Ignored;
        /// <summary>この一撃で耐久が尽きたか。</summary>
        public bool Fatal;
    }

    /// <summary>
    /// 自機の耐久。モードごとの装甲(damageMult)で被弾ダメージが増減する。
    /// チャレンジ・フリーフライトは無敵、デバッグのGODモードも無効化する。
    /// </summary>
    public sealed class PlayerVitals
    {
        public float Hp { get; private set; } = Tuning.PlayerMaxHp;
        public float MaxHp => Tuning.PlayerMaxHp;
        public bool IsDead => Hp <= 0f;
        public float Ratio => Mathf.Clamp01(Hp / MaxHp);

        public void Reset()
        {
            Hp = Tuning.PlayerMaxHp;
        }

        public void Heal(float amount)
        {
            Hp = Mathf.Min(MaxHp, Hp + amount);
        }

        /// <summary>
        /// 被弾を適用する。
        /// </summary>
        /// <param name="amount">素のダメージ量</param>
        /// <param name="mode">機体モード(装甲)</param>
        /// <param name="gameMode">プレイモード</param>
        /// <param name="invincible">無敵時間中か</param>
        /// <param name="god">デバッグの無敵</param>
        public DamageResult TakeDamage(float amount, FlightModeDef mode, GameMode gameMode,
            bool invincible = false, bool god = false)
        {
            if (god || invincible || gameMode == GameMode.Challenge || gameMode == GameMode.Free)
            {
                return new DamageResult { Dealt = 0f, Ignored = true, Fatal = false };
            }

            float dealt = amount * (mode != null ? mode.DamageMult : 1f);
            Hp = Mathf.Max(0f, Hp - dealt);
            return new DamageResult { Dealt = dealt, Ignored = false, Fatal = Hp <= 0f };
        }
    }
}
