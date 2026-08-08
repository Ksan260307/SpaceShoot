using System;
using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// スコア・レベル・コンボ・撃破数まわりの状態。元作のルールをそのまま移植している。
    ///   ・1500点ごとにレベルアップ(タイトルで選んだ開始レベルが下駄になる)
    ///   ・2.5秒以内の連続撃破でスコアが最大2倍
    ///   ・15機でツイン、40機でトリプルショット
    ///   ・100機ごとにウィスプ(最大3機)
    /// </summary>
    public sealed class ScoreBoard
    {
        public int Score { get; private set; }
        public int StartLevel { get; private set; } = 1;
        public int Level { get; private set; } = 1;
        public int KillCount { get; private set; }
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public float ComboTimer { get; private set; }
        public int GrazeCount { get; private set; }
        public int ShotLevel { get; private set; } = 1;
        public int WispCount { get; private set; }

        /// <summary>ショットが進化したときに呼ばれる(新しいレベル)。</summary>
        public event Action<int> ShotLevelUp;
        /// <summary>ウィスプが増えたときに呼ばれる(新しい機数)。</summary>
        public event Action<int> WispGained;
        /// <summary>レベルが上がったときに呼ばれる。</summary>
        public event Action<int> LevelUp;

        public void Reset(int startLevel = 1)
        {
            StartLevel = Mathf.Max(1, startLevel);
            Score = 0;
            Level = StartLevel;
            KillCount = 0;
            Combo = 0;
            MaxCombo = 0;
            ComboTimer = 0f;
            GrazeCount = 0;
            ShotLevel = 1;
            WispCount = 0;
        }

        public void AddScore(int points)
        {
            Score += points;
            int newLevel = StartLevel + Score / Tuning.ScorePerLevel;
            if (newLevel != Level)
            {
                Level = newLevel;
                LevelUp?.Invoke(Level);
            }
        }

        /// <summary>コンボ継続時間の管理。</summary>
        public void Tick(float dt)
        {
            if (ComboTimer <= 0f) return;
            ComboTimer -= dt;
            if (ComboTimer <= 0f)
            {
                ComboTimer = 0f;
                Combo = 0;
            }
        }

        /// <summary>いまのコンボ倍率(1.0〜2.0)。</summary>
        public float ComboMultiplier => 1f + Mathf.Min(Mathf.Max(0, Combo - 1), Tuning.ComboMaxSteps) * 0.1f;

        /// <summary>敵の撃破を記録し、加算されたスコアを返す。</summary>
        public int RegisterKill(bool isLarge)
        {
            Combo++;
            ComboTimer = Tuning.ComboWindow;
            if (Combo > MaxCombo) MaxCombo = Combo;

            int basePoints = isLarge ? Tuning.ScoreLargeEnemy : Tuning.ScoreSmallEnemy;
            int gained = Mathf.RoundToInt(basePoints * ComboMultiplier);
            AddScore(gained);

            KillCount++;
            UpdateShotLevel();
            UpdateWispCount();
            return gained;
        }

        /// <summary>グレイズ(敵すれすれ通過)のボーナス。</summary>
        public void RegisterGraze()
        {
            GrazeCount++;
            AddScore(Tuning.GrazeScore);
        }

        /// <summary>被弾するとコンボは途切れる。</summary>
        public void BreakCombo()
        {
            Combo = 0;
            ComboTimer = 0f;
        }

        /// <summary>ボス撃破ボーナス。</summary>
        public void RegisterBossDefeat() => AddScore(Tuning.BossBonusScore);

        private void UpdateShotLevel()
        {
            int newLevel = KillCount >= Tuning.TripleShotKills ? 3
                : KillCount >= Tuning.TwinShotKills ? 2 : 1;
            if (newLevel > ShotLevel)
            {
                ShotLevel = newLevel;
                ShotLevelUp?.Invoke(ShotLevel);
            }
        }

        private void UpdateWispCount()
        {
            int target = Mathf.Min(Tuning.WispMax, KillCount / Tuning.WispKillsPer);
            if (target > WispCount)
            {
                WispCount = target;
                WispGained?.Invoke(WispCount);
            }
        }

        /// <summary>ショットレベルの表示名。</summary>
        public static string ShotLevelName(int level)
            => level >= 3 ? "TRIPLE" : level == 2 ? "TWIN" : "SINGLE";
    }
}
