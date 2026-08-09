using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GravityZero.Tests
{
    /// <summary>スコア・コンボ・ショット進化・ウィスプの検証。</summary>
    public class ScoreBoardTests
    {
        private ScoreBoard _score;

        [SetUp]
        public void SetUp()
        {
            _score = new ScoreBoard();
            _score.Reset();
        }

        [Test]
        public void Reset_StartsFromZero()
        {
            Assert.AreEqual(0, _score.Score);
            Assert.AreEqual(1, _score.Level);
            Assert.AreEqual(1, _score.ShotLevel);
            Assert.AreEqual(0, _score.WispCount);
        }

        [Test]
        public void AddScore_Accumulates()
        {
            _score.AddScore(120);
            _score.AddScore(80);
            Assert.AreEqual(200, _score.Score);
        }

        [Test]
        public void Level_RisesEvery1500Points()
        {
            _score.AddScore(Tuning.ScorePerLevel - 1);
            Assert.AreEqual(1, _score.Level);
            _score.AddScore(1);
            Assert.AreEqual(2, _score.Level);
            _score.AddScore(Tuning.ScorePerLevel * 3);
            Assert.AreEqual(5, _score.Level);
        }

        [Test]
        public void StartLevel_OffsetsTheLevel()
        {
            _score.Reset(3);
            Assert.AreEqual(3, _score.Level);
            _score.AddScore(Tuning.ScorePerLevel);
            Assert.AreEqual(4, _score.Level);
        }

        [Test]
        public void LevelUp_RaisesEvent()
        {
            int reported = 0;
            _score.LevelUp += lv => reported = lv;
            _score.AddScore(Tuning.ScorePerLevel);
            Assert.AreEqual(2, reported);
        }

        [Test]
        public void FirstKill_ScoresBaseValue()
        {
            int gained = _score.RegisterKill(false);
            Assert.AreEqual(Tuning.ScoreSmallEnemy, gained);
            Assert.AreEqual(1, _score.KillCount);
        }

        [Test]
        public void LargeEnemy_ScoresMore()
        {
            Assert.AreEqual(Tuning.ScoreLargeEnemy, _score.RegisterKill(true));
        }

        [Test]
        public void Combo_IncreasesScoreUpToDouble()
        {
            for (int i = 0; i < 10; i++) _score.RegisterKill(false);
            Assert.AreEqual(10, _score.Combo, "コンボが継続している");
            int gained = _score.RegisterKill(false);
            Assert.AreEqual(Tuning.ScoreSmallEnemy * 2, gained, "最大でスコア2倍");
        }

        [Test]
        public void ComboMultiplier_IsCappedAtTwo()
        {
            for (int i = 0; i < 40; i++) _score.RegisterKill(false);
            Assert.That(_score.ComboMultiplier, Is.EqualTo(2f).Within(0.001f));
        }

        [Test]
        public void Combo_ExpiresAfterWindow()
        {
            _score.RegisterKill(false);
            _score.RegisterKill(false);
            Assert.AreEqual(2, _score.Combo);
            _score.Tick(Tuning.ComboWindow + 0.1f);
            Assert.AreEqual(0, _score.Combo);
        }

        [Test]
        public void Combo_SurvivesWithinWindow()
        {
            _score.RegisterKill(false);
            _score.Tick(Tuning.ComboWindow - 0.5f);
            Assert.AreEqual(1, _score.Combo);
        }

        [Test]
        public void MaxCombo_RemembersThePeak()
        {
            for (int i = 0; i < 5; i++) _score.RegisterKill(false);
            _score.Tick(Tuning.ComboWindow + 0.1f);
            _score.RegisterKill(false);
            Assert.AreEqual(5, _score.MaxCombo);
        }

        [Test]
        public void BreakCombo_ResetsOnDamage()
        {
            _score.RegisterKill(false);
            _score.RegisterKill(false);
            _score.BreakCombo();
            Assert.AreEqual(0, _score.Combo);
            Assert.AreEqual(0f, _score.ComboTimer);
        }

        [Test]
        public void Graze_AddsScoreAndCount()
        {
            _score.RegisterGraze();
            Assert.AreEqual(Tuning.GrazeScore, _score.Score);
            Assert.AreEqual(1, _score.GrazeCount);
        }

        [Test]
        public void ShotLevel_UpgradesAt15And40Kills()
        {
            for (int i = 0; i < Tuning.TwinShotKills - 1; i++) _score.RegisterKill(false);
            Assert.AreEqual(1, _score.ShotLevel);
            _score.RegisterKill(false);
            Assert.AreEqual(2, _score.ShotLevel);

            while (_score.KillCount < Tuning.TripleShotKills) _score.RegisterKill(false);
            Assert.AreEqual(3, _score.ShotLevel);
        }

        [Test]
        public void ShotLevelUp_RaisesEventOnce()
        {
            int events = 0;
            _score.ShotLevelUp += _ => events++;
            for (int i = 0; i < Tuning.TwinShotKills + 3; i++) _score.RegisterKill(false);
            Assert.AreEqual(1, events);
        }

        [Test]
        public void Wisp_GainedEvery100Kills_MaxThree()
        {
            for (int i = 0; i < Tuning.WispKillsPer; i++) _score.RegisterKill(false);
            Assert.AreEqual(1, _score.WispCount);

            while (_score.KillCount < Tuning.WispKillsPer * Tuning.WispMax) _score.RegisterKill(false);
            Assert.AreEqual(Tuning.WispMax, _score.WispCount);

            while (_score.KillCount < Tuning.WispKillsPer * (Tuning.WispMax + 2)) _score.RegisterKill(false);
            Assert.AreEqual(Tuning.WispMax, _score.WispCount, "上限を超えない");
        }

        [Test]
        public void BossDefeat_AddsBonus()
        {
            _score.RegisterBossDefeat();
            Assert.AreEqual(Tuning.BossBonusScore, _score.Score);
        }

        [Test]
        public void ShotLevelName_MapsToLabels()
        {
            Assert.AreEqual("SINGLE", ScoreBoard.ShotLevelName(1));
            Assert.AreEqual("TWIN", ScoreBoard.ShotLevelName(2));
            Assert.AreEqual("TRIPLE", ScoreBoard.ShotLevelName(3));
        }
    }

    /// <summary>難易度スケーリングの検証(上限があること)。</summary>
    public class DifficultyCurveTests
    {
        [Test]
        public void EnemyHpBonus_RisesEveryThreeLevelsAndCaps()
        {
            Assert.AreEqual(0, DifficultyCurve.EnemyHpBonus(1));
            Assert.AreEqual(1, DifficultyCurve.EnemyHpBonus(4));
            Assert.AreEqual(2, DifficultyCurve.EnemyHpBonus(7));
            Assert.AreEqual(Tuning.EnemyHpLevelCap, DifficultyCurve.EnemyHpBonus(99));
        }

        [Test]
        public void EnemyHp_ScalesWithSizeAndKind()
        {
            float small = Tuning.EnemyLargeSize - 4f;
            float large = Tuning.EnemyLargeSize + 4f;
            Assert.AreEqual(1f, DifficultyCurve.EnemyHp(small, EnemyKind.Rush, 1));
            Assert.AreEqual(2f, DifficultyCurve.EnemyHp(large, EnemyKind.Rush, 1), "大型は硬い");
            Assert.AreEqual(2f, DifficultyCurve.EnemyHp(small, EnemyKind.Gunner, 1), "砲撃型は硬い");
        }

        [Test]
        public void SpeedScale_RisesWithLevelAndCaps()
        {
            Assert.AreEqual(1f, DifficultyCurve.SpeedScale(1));
            Assert.That(DifficultyCurve.SpeedScale(5), Is.EqualTo(1.4f).Within(0.001f));
            Assert.AreEqual(Tuning.EnemySpeedScaleMax, DifficultyCurve.SpeedScale(200));
        }

        [Test]
        public void SpawnRate_RisesWithLevelAndCaps()
        {
            Assert.AreEqual(1f, DifficultyCurve.SpawnRateScale(1));
            Assert.Greater(DifficultyCurve.SpawnRateScale(5), 1f);
            Assert.AreEqual(1f + Tuning.SpawnRateLevelCap, DifficultyCurve.SpawnRateScale(500));
        }

        [Test]
        public void SpawnInterval_ShrinksWithLevel()
        {
            var rng = new ConstantRandomSource(0.5f);
            float low = DifficultyCurve.SpawnInterval(1, false, rng);
            float high = DifficultyCurve.SpawnInterval(10, false, rng);
            Assert.Less(high, low, "レベルが上がると出現間隔が詰まる");
        }

        [Test]
        public void SpawnInterval_IsLongerDuringBossFight()
        {
            var rng = new ConstantRandomSource(0.5f);
            float normal = DifficultyCurve.SpawnInterval(3, false, rng);
            float boss = DifficultyCurve.SpawnInterval(3, true, rng);
            Assert.That(boss, Is.EqualTo(normal * 2.5f).Within(0.0001f));
        }

        [Test]
        public void MaxLiveEnemies_GrowsWithLevelAndCaps()
        {
            Assert.AreEqual(Tuning.MaxLiveEnemiesBase, DifficultyCurve.MaxLiveEnemies(1));
            Assert.Greater(DifficultyCurve.MaxLiveEnemies(6), DifficultyCurve.MaxLiveEnemies(1),
                "レベルが上がると画面上の敵が増える");
            Assert.AreEqual(Tuning.MaxLiveEnemiesCap, DifficultyCurve.MaxLiveEnemies(200));
        }

        [Test]
        public void LargeFormations_BecomeMoreLikelyWithLevel()
        {
            var small = PatternLibrary.Find("SINGLE");
            var large = PatternLibrary.Find("WALL");

            Assert.AreEqual(small.Weight, DifficultyCurve.PatternWeight(small, 20),
                "小さい編隊の重みは変わらない");
            Assert.Greater(DifficultyCurve.PatternWeight(large, 10),
                DifficultyCurve.PatternWeight(large, 1), "大編隊は高レベルほど出やすい");
            Assert.AreEqual(large.Weight * (1f + Tuning.LargeFormationBonusCap),
                DifficultyCurve.PatternWeight(large, 500), "上限がある");
        }

        [Test]
        public void EnemySteer_RisesAndCaps()
        {
            Assert.AreEqual(Tuning.EnemySteerBase, DifficultyCurve.EnemySteer(1));
            Assert.AreEqual(Tuning.EnemySteerMax, DifficultyCurve.EnemySteer(100));
        }

        [Test]
        public void BossHp_RisesWithLevelAndCaps()
        {
            Assert.AreEqual(105f, DifficultyCurve.BossMaxHp(1));
            Assert.AreEqual(80f + Tuning.BossHpLevelCap * 25f, DifficultyCurve.BossMaxHp(999));
        }

        [Test]
        public void BossFireInterval_HasFloor()
        {
            Assert.Greater(DifficultyCurve.BossFireInterval(1), DifficultyCurve.BossFireInterval(6));
            Assert.AreEqual(1.6f, DifficultyCurve.BossFireInterval(100));
            Assert.GreaterOrEqual(DifficultyCurve.BossFireInterval(1), 1.6f, "序盤ほど間隔が空く");
        }

        [Test]
        public void BossRadialInterval_HasFloor()
        {
            Assert.AreEqual(4f, DifficultyCurve.BossRadialInterval(100));
        }

        [Test]
        public void EnemyFirePressure_IsGentleEnoughToSurvive()
        {
            // 弾幕でいきなり落とされないよう、発射間隔と威力に余裕を持たせている
            Assert.GreaterOrEqual(Tuning.GunnerFireInterval, 3f);
            Assert.LessOrEqual(Tuning.GunnerSpawnChance, 0.15f);
            Assert.LessOrEqual(Tuning.EnemyShotDamage, 8f);
            Assert.LessOrEqual(Tuning.BossShotDamage, 12f);
            Assert.GreaterOrEqual(Tuning.BossRadialLevel, 5, "放射弾は十分レベルが上がってから");
        }

        [Test]
        public void PickKind_GunnerOnlyFromLevelTwo()
        {
            var rng = new ConstantRandomSource(0.1f);
            Assert.AreNotEqual(EnemyKind.Gunner, DifficultyCurve.PickKind(1, rng), "レベル1に砲撃型は出ない");
            Assert.AreEqual(EnemyKind.Gunner, DifficultyCurve.PickKind(2, rng));
        }

        [Test]
        public void PickKind_SplitsWeaveAndRush()
        {
            Assert.AreEqual(EnemyKind.Weave, DifficultyCurve.PickKind(1, new ConstantRandomSource(0.4f)));
            Assert.AreEqual(EnemyKind.Rush, DifficultyCurve.PickKind(1, new ConstantRandomSource(0.9f)));
        }
    }

    /// <summary>ランキングとハイスコアの保存。</summary>
    public class RankingBoardTests
    {
        private MemoryStore _store;
        private RankingBoard _board;

        [SetUp]
        public void SetUp()
        {
            _store = new MemoryStore();
            _board = new RankingBoard(_store);
        }

        [Test]
        public void Best_StartsAtZero()
        {
            Assert.AreEqual(0, _board.GetBest(GameMode.Normal));
        }

        [Test]
        public void Best_UpdatesOnlyWhenHigher()
        {
            Assert.IsTrue(_board.TrySetBest(GameMode.Normal, 500));
            Assert.IsFalse(_board.TrySetBest(GameMode.Normal, 400));
            Assert.AreEqual(500, _board.GetBest(GameMode.Normal));
        }

        [Test]
        public void Best_IgnoresZeroScore()
        {
            Assert.IsFalse(_board.TrySetBest(GameMode.Normal, 0));
        }

        [Test]
        public void ChallengeBest_IsStoredSeparately()
        {
            _board.TrySetBest(GameMode.Normal, 900);
            _board.TrySetBest(GameMode.Challenge, 300);
            Assert.AreEqual(900, _board.GetBest(GameMode.Normal));
            Assert.AreEqual(300, _board.GetBest(GameMode.Challenge));
        }

        [Test]
        public void Ranking_KeepsTopFiveSorted()
        {
            foreach (int s in new[] { 100, 700, 300, 900, 200, 50, 800 }) _board.SubmitScore(s);
            var list = _board.GetRanking();
            Assert.AreEqual(Tuning.RankingSize, list.Count);
            CollectionAssert.AreEqual(new List<int> { 900, 800, 700, 300, 200 }, list);
        }

        [Test]
        public void Ranking_SurvivesReload()
        {
            _board.SubmitScore(1234);
            var reopened = new RankingBoard(_store);
            CollectionAssert.Contains(reopened.GetRanking(), 1234);
        }

        [Test]
        public void Ranking_HandlesCorruptData()
        {
            _store.SetString(Tuning.KeyStorageRanking, "abc,,12,xyz");
            var list = _board.GetRanking();
            CollectionAssert.AreEqual(new List<int> { 12 }, list);
        }

        [Test]
        public void StartLevel_DefaultsToOne()
        {
            Assert.AreEqual(1, _board.GetStartLevel());
        }

        [Test]
        public void StartLevel_Persists()
        {
            _board.SetStartLevel(5);
            Assert.AreEqual(5, new RankingBoard(_store).GetStartLevel());
        }

        [Test]
        public void StartLevel_RejectsInvalidValues()
        {
            _board.SetStartLevel(4);
            Assert.AreEqual(1, _board.GetStartLevel());
        }

        [Test]
        public void StartLevel_Cycles()
        {
            Assert.AreEqual(3, RankingBoard.CycleStartLevel(1));
            Assert.AreEqual(5, RankingBoard.CycleStartLevel(3));
            Assert.AreEqual(1, RankingBoard.CycleStartLevel(5));
            Assert.AreEqual(1, RankingBoard.CycleStartLevel(42));
        }

        [Test]
        public void Clear_RemovesEverything()
        {
            _board.TrySetBest(GameMode.Normal, 100);
            _board.SubmitScore(100);
            _board.Clear();
            Assert.AreEqual(0, _board.GetBest(GameMode.Normal));
            Assert.IsEmpty(_board.GetRanking());
        }
    }

    /// <summary>ボスの出現スケジュールとアイテムドロップ。</summary>
    public class BossDirectorTests
    {
        [Test]
        public void FirstBoss_AppearsAtThreshold()
        {
            var d = new BossDirector();
            Assert.IsFalse(d.ShouldSpawn(Tuning.BossFirstScore - 1, false, false, GameMode.Normal));
            Assert.IsTrue(d.ShouldSpawn(Tuning.BossFirstScore, false, false, GameMode.Normal));
        }

        [Test]
        public void Boss_DoesNotStackOrSpawnWhileDying()
        {
            var d = new BossDirector();
            Assert.IsFalse(d.ShouldSpawn(9999, true, false, GameMode.Normal));
            Assert.IsFalse(d.ShouldSpawn(9999, false, true, GameMode.Normal));
        }

        [Test]
        public void Boss_NeverAppearsInFreeFlight()
        {
            var d = new BossDirector();
            Assert.IsFalse(d.ShouldSpawn(9999, false, false, GameMode.Free));
        }

        [Test]
        public void NextBoss_IsScheduledAfterDefeat()
        {
            var d = new BossDirector();
            d.OnDefeated(3000);
            Assert.AreEqual(3000 + Tuning.BossScoreInterval, d.NextBossScore);
            Assert.AreEqual(1, d.DefeatCount);
            Assert.IsFalse(d.ShouldSpawn(3500, false, false, GameMode.Normal));
            Assert.IsTrue(d.ShouldSpawn(6000, false, false, GameMode.Normal));
        }

        [Test]
        public void Reset_RestoresFirstThreshold()
        {
            var d = new BossDirector();
            d.OnDefeated(5000);
            d.Reset();
            Assert.AreEqual(Tuning.BossFirstScore, d.NextBossScore);
        }

        [Test]
        public void DropChance_IsHigherWithoutASubWeapon()
        {
            var rng = new ConstantRandomSource(0.15f);
            Assert.IsTrue(ItemDrops.ShouldDrop(rng, false), "未所持なら落ちやすい");
            Assert.IsFalse(ItemDrops.ShouldDrop(rng, true));
        }

        [Test]
        public void DropType_IsRepairThirtyPercentOfTheTime()
        {
            Assert.AreEqual(ItemType.Repair, ItemDrops.PickType(new ConstantRandomSource(0.1f)));
            Assert.AreNotEqual(ItemType.Repair, ItemDrops.PickType(new SequenceRandomSource(0.9f, 0.1f)));
        }

        [Test]
        public void DropType_CoversAllSubWeapons()
        {
            var seen = new HashSet<ItemType>();
            for (int i = 0; i < ItemDrops.SubWeaponItems.Length; i++)
            {
                float pick = (i + 0.5f) / ItemDrops.SubWeaponItems.Length;
                seen.Add(ItemDrops.PickType(new SequenceRandomSource(0.9f, pick)));
            }
            Assert.AreEqual(ItemDrops.SubWeaponItems.Length, seen.Count, "4種すべてが出うる");
        }
    }
}
