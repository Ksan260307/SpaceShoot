using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// ボスの出現管理。2000点で初回、以降は撃破ごとに3000点間隔で再来する。
    /// </summary>
    public sealed class BossDirector
    {
        public int NextBossScore { get; private set; } = Tuning.BossFirstScore;
        public int DefeatCount { get; private set; }

        public void Reset()
        {
            NextBossScore = Tuning.BossFirstScore;
            DefeatCount = 0;
        }

        /// <summary>いま出現させるべきか。断末魔の最中とフリーフライトでは出さない。</summary>
        public bool ShouldSpawn(int score, bool bossActive, bool bossDying, GameMode gameMode)
        {
            if (bossActive || bossDying) return false;
            if (gameMode == GameMode.Free) return false;
            return score >= NextBossScore;
        }

        /// <summary>撃破後、次の出現スコアを設定する。</summary>
        public void OnDefeated(int scoreAfterBonus)
        {
            DefeatCount++;
            NextBossScore = scoreAfterBonus + Tuning.BossScoreInterval;
        }
    }

    /// <summary>アイテムのドロップ抽選。</summary>
    public static class ItemDrops
    {
        public static readonly ItemType[] SubWeaponItems =
        {
            ItemType.Halberd, ItemType.Comet, ItemType.Missile, ItemType.Gravity,
        };

        /// <summary>撃破時にアイテムを落とすか。未所持のときは出やすい。</summary>
        public static bool ShouldDrop(IRandomSource rng, bool hasSubWeapon)
            => rng.Value01() < (hasSubWeapon ? Tuning.DropChanceArmed : Tuning.DropChanceUnarmed);

        /// <summary>落とすアイテムの種類。3割が修理アイテム。</summary>
        public static ItemType PickType(IRandomSource rng)
        {
            if (rng.Value01() < Tuning.RepairDropChance) return ItemType.Repair;
            int index = Mathf.Clamp(Mathf.FloorToInt(rng.Value01() * SubWeaponItems.Length), 0, SubWeaponItems.Length - 1);
            return SubWeaponItems[index];
        }
    }
}
