using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// レベルに応じた難易度スケーリング。
    /// 青天井にすると固定火力では手も足も出なくなるため、元作と同じく各項目に上限を設けている。
    /// </summary>
    public static class DifficultyCurve
    {
        /// <summary>レベルによる敵耐久の加算(上限あり)。</summary>
        public static int EnemyHpBonus(int level)
            => Mathf.Min(Tuning.EnemyHpLevelCap, Mathf.FloorToInt((level - 1) / 3f));

        /// <summary>敵1機の耐久。大型は+1、砲撃型はさらに+1。</summary>
        public static float EnemyHp(float size, EnemyKind kind, int level)
        {
            float baseHp = size > Tuning.EnemyLargeSize ? 2f : 1f;
            return baseHp + EnemyHpBonus(level) + (kind == EnemyKind.Gunner ? 1f : 0f);
        }

        /// <summary>突入速度の倍率(上限あり)。</summary>
        public static float SpeedScale(int level)
            => Mathf.Min(Tuning.EnemySpeedScaleMax, 1f + (level - 1) * Tuning.EnemySpeedScalePerLevel);

        /// <summary>出現頻度のスケール(大きいほど間隔が詰まる。上限あり)。</summary>
        public static float SpawnRateScale(int level)
            => 1f + Mathf.Min(Tuning.SpawnRateLevelCap, (level - 1) * 0.18f);

        /// <summary>次の出現までの秒数。ボス戦中は雑魚を減らす。</summary>
        public static float SpawnInterval(int level, bool bossActive, IRandomSource rng)
            => (rng.Value01() * 0.5f + 0.25f) / SpawnRateScale(level) * (bossActive ? 2.5f : 1f);

        /// <summary>
        /// 同時に画面上へ出す雑魚敵の上限。レベルが上がるほど増える。
        /// 敵は倒すまで居座るので、この数が「画面の濃さ」を決める。
        /// </summary>
        public static int MaxLiveEnemies(int level)
            => Mathf.Min(Tuning.MaxLiveEnemiesCap,
                Tuning.MaxLiveEnemiesBase + (level - 1) * Tuning.MaxLiveEnemiesPerLevel);

        /// <summary>
        /// 編隊の重み。レベルが上がるほど大きな編隊が出やすくなる。
        /// </summary>
        public static float PatternWeight(EnemyPattern pattern, int level)
        {
            if (pattern == null) return 0f;
            if (pattern.Count < Tuning.LargeFormationSize) return pattern.Weight;

            float bonus = 1f + Mathf.Min(Tuning.LargeFormationBonusCap,
                (level - 1) * Tuning.LargeFormationBonusPerLevel);
            return pattern.Weight * bonus;
        }

        /// <summary>敵の誘導の強さ。</summary>
        public static float EnemySteer(int level)
            => Mathf.Min(Tuning.EnemySteerMax, Tuning.EnemySteerBase + (level - 1) * Tuning.EnemySteerPerLevel);

        /// <summary>ボスの耐久(上限レベルで頭打ち)。</summary>
        public static float BossMaxHp(int level)
            => 80f + Mathf.Min(level, Tuning.BossHpLevelCap) * 25f;

        /// <summary>ボスの3方向弾の間隔。避ける余裕を残すため、元作より長めに取っている。</summary>
        public static float BossFireInterval(int level) => Mathf.Max(1.6f, 2.8f - level * 0.06f);

        /// <summary>ボスの放射弾の間隔(BossRadialLevel 以降のみ使用)。</summary>
        public static float BossRadialInterval(int level) => Mathf.Max(4f, 6.5f - level * 0.12f);

        /// <summary>出現する敵の種類を抽選する。砲撃型はレベル2以降、かつ少なめ。</summary>
        public static EnemyKind PickKind(int level, IRandomSource rng)
        {
            float r = rng.Value01();
            if (level >= 2 && r < Tuning.GunnerSpawnChance) return EnemyKind.Gunner;
            return r < 0.55f ? EnemyKind.Weave : EnemyKind.Rush;
        }
    }
}
