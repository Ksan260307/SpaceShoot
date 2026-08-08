using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// ゲーム全体の調整値。gravity-zero-app (www/js/main.js) の定数をそのまま引き継ぎつつ、
    /// 「フィールド型の3D空間を自由に飛び回る」ための値を追加している。
    ///
    /// 元作はZ方向へ自動スクロールする擬似3Dだったため、
    ///   ・移動限界は XY の矩形
    ///   ・敵は常に -Z から出現
    /// だったが、本移植では球状のアリーナと全方位の出現に置き換えている。
    /// </summary>
    public static class Tuning
    {
        // ---------- アリーナ(フィールド型) ----------
        /// <summary>この半径を超えると引き戻しの力が働く(ソフト境界)。</summary>
        public const float ArenaRadius = 2200f;
        /// <summary>絶対に出られない硬い境界。</summary>
        public const float ArenaHardRadius = 2600f;
        /// <summary>ソフト境界の外で働く引き戻し加速度。</summary>
        public const float ArenaPushAccel = 900f;

        // ---------- 飛行 ----------
        /// <summary>入力が無いときの巡航速度。停止すると飛行機らしくないので「ちょびっとずつ前進」する。</summary>
        public const float IdleCruiseSpeed = 22f;
        /// <summary>巡航速度へ復帰する加速度[u/s^2]。抵抗に打ち勝って必ず巡航速度まで戻る。</summary>
        public const float IdleCruiseAccel = 45f;
        /// <summary>通常時の速度上限。</summary>
        public const float MaxSpeed = 900f;
        /// <summary>ブースト中の速度上限。</summary>
        public const float MaxBoostSpeed = 1750f;
        /// <summary>後退(ブレーキ)入力の推力倍率。前進より弱い。</summary>
        public const float BrakeForceMult = 0.65f;
        /// <summary>横・上下スライド(ストレイフ)の推力倍率。</summary>
        public const float StrafeForceMult = 0.85f;

        // ---------- ブースト(元作より) ----------
        public const float BoostForceMult = 3.6f;
        public const float BoostDragMult = 0.55f;

        // ---------- ゼロシフト(前方への長距離瞬間移動) ----------
        // 短距離だと回避にしか使えず存在感が薄いので、前方へ大きく飛ぶ「詰め」の技にしている。
        public const float BlinkDistance = 520f;
        public const float BlinkCooldown = 1.2f;
        public const float BlinkInvincible = 0.35f;
        public const float BlinkExitSpeed = 520f;

        // ---------- マウス照準(機首=カメラ=照準) ----------
        /// <summary>マウス移動1ピクセルあたりの入力量。</summary>
        public const float MouseSensitivity = 0.055f;
        /// <summary>マウスによる入力の上限(急に振り切らないように)。</summary>
        public const float MouseMaxInput = 1f;

        // ---------- 曲技飛行(スターフォックス風) ----------
        /// <summary>ダブルタップ判定の猶予(秒)。</summary>
        public const float DoubleTapWindow = 0.28f;
        /// <summary>宙返り(前方ループ)の所要時間。</summary>
        public const float LoopDuration = 1.15f;
        /// <summary>Uターン(180度反転)の所要時間。</summary>
        public const float UTurnDuration = 0.8f;
        /// <summary>バレルロールの所要時間。</summary>
        public const float BarrelRollDuration = 0.55f;
        /// <summary>曲技の再使用待ち。</summary>
        public const float ManeuverCooldown = 0.65f;
        /// <summary>宙返り中に前方へ加わる推力倍率(失速しないように)。</summary>
        public const float LoopThrustMult = 1.35f;
        /// <summary>Uターン完了時に速度ベクトルを新しい向きへ引き込む割合。</summary>
        public const float UTurnVelocityCarry = 0.55f;
        /// <summary>バレルロール中の無敵(弾き飛ばし)時間の伸ばし幅。</summary>
        public const float BarrelRollInvincibleExtra = 0.12f;

        // ---------- 弾・追尾兵器(元作より) ----------
        public const float BulletSpeed = 900f;
        public const float LaserSpeed = 800f;
        public const float LaserTurnRate = 8.0f;
        public const int MaxLocks = 18;
        public const float LockConeCos = 0.75f;
        public const float LockRangeGrow = 700f;
        public const float LockRangeMax = 950f;
        public const float VolleyFreeze = 0.12f;
        public const int VolleyCount = 24;
        public const float LaserDamage = 2.0f;
        public const float LaserRingPhi = 0.95f;
        public const float LaserRingDelay = 0.16f;
        public const float LaserInitialSpeed = 520f;

        // ---------- ウィスプ(支援ビット) ----------
        public const int WispKillsPer = 100;
        public const int WispMax = 3;
        public const float WispFireInterval = 1.0f;
        public static readonly Vector3[] WispOffsets =
        {
            new Vector3(-28f, 14f, -6f),
            new Vector3(28f, 14f, -6f),
            new Vector3(0f, 30f, -6f),
        };

        // ---------- グレイズ ----------
        public const int GrazeScore = 15;
        public const float GrazePad = 26f;

        // ---------- ショット進化 ----------
        public const int TwinShotKills = 15;
        public const int TripleShotKills = 40;

        // ---------- コンボ ----------
        public const float ComboWindow = 2.5f;
        public const int ComboMaxSteps = 10;

        // ---------- 難易度スケーリングの上限 ----------
        public const int EnemyHpLevelCap = 4;
        public const float SpawnRateLevelCap = 2.0f;
        public const int BossHpLevelCap = 16;

        // ---------- ゲームルール ----------
        public const float PlayerMaxHp = 100f;
        /// <summary>敵弾1発のダメージ。接触ダメージは廃止したので、被弾はすべて弾によるもの。</summary>
        public const float EnemyShotDamage = 6f;
        public const float HitInvincibleTime = 1.5f;
        public const int ScorePerLevel = 1500;
        public const float PlayerHitRadius = 9f;
        /// <summary>この距離まで近づいた敵は軌道を確定させ、直前の吸い付きをやめる。</summary>
        public const float EnemyCommitDistance = 120f;

        // ---------- サブ武器 ----------
        public const float BeamRadius = 11f;
        public const float BeamRange = 1200f;
        public const float BeamDps = 14f;
        public const float BeamMaxDuration = 5f;
        public const float CometSpeed = 900f;
        public const float MissileSpeed = 650f;
        public const int MissileCount = 10;

        public const float WellTravelSpeed = 380f;
        public const float WellTravelDistance = 430f;
        public const float WellDuration = 3f;
        public const float WellPullRadius = 240f;
        public const float WellPullAccel = 900f;
        public const float WellDamageRadius = 70f;
        public const float WellDps = 8f;
        public const float WellShotEatRadius = 150f;

        // ---------- 敵 ----------
        /// <summary>出現位置の基準距離。</summary>
        public const float SpawnDistance = 950f;
        public const float SpawnDistanceJitter = 220f;
        /// <summary>この距離まで離れた敵は消滅する。</summary>
        public const float DespawnDistance = 2000f;
        /// <summary>正面(視界内)に湧く確率。残りは全方位から。</summary>
        public const float SpawnFrontBias = 0.7f;
        /// <summary>正面バイアス時の円錐半角(度)。</summary>
        public const float SpawnFrontConeDeg = 55f;
        public const float EnemySteerBase = 28f;
        public const float EnemySteerPerLevel = 5f;
        public const float EnemySteerMax = 80f;
        public const float EnemySpeedMin = 150f;
        public const float EnemySpeedRange = 120f;
        public const float EnemySpeedScaleMax = 2.4f;
        public const float EnemySpeedScalePerLevel = 0.10f;
        public const float GunnerSpeedMult = 0.45f;
        public const float GunnerKeepDistance = 520f;
        public const float GunnerShotSpeed = 260f;
        /// <summary>砲撃型の発射間隔。弾幕になりすぎないよう長めに取っている。</summary>
        public const float GunnerFireInterval = 3.2f;
        /// <summary>砲撃型が出現する確率(レベル2以降)。</summary>
        public const float GunnerSpawnChance = 0.12f;
        public const float WeaveAmplitude = 130f;
        public const float WeaveRate = 3f;
        // 弾と見分けがつくよう、元作より一回り大きくしている
        public const float EnemySizeMin = 14f;
        public const float EnemySizeRange = 10f;
        public const float EnemyLargeSize = 20f;

        // ---------- ボス ----------
        public const int BossFirstScore = 2000;
        public const int BossScoreInterval = 3000;
        public const float BossShotSpeed = 300f;
        public const float BossShotDamage = 10f;
        public const int BossBonusScore = 1000;
        public const float BossKeepDistance = 450f;
        public const float BossSize = 55f;
        public const float BossDyingTime = 1.5f;
        /// <summary>放射弾を撒き始めるレベル。</summary>
        public const int BossRadialLevel = 5;
        public const int BossRadialCount = 12;

        // ---------- アイテム ----------
        public const float RepairHeal = 30f;
        public const float ItemPickupRadius = 42f;
        public const float ItemMagnetRange = 170f;
        public const float ItemMagnetAccel = 520f;
        public const float ItemLifetime = 14f;
        public const int ItemScore = 300;
        public const int RepairScore = 100;
        public const float RepairDropChance = 0.3f;
        public const float DropChanceArmed = 0.08f;
        public const float DropChanceUnarmed = 0.25f;
        public const float RockDropChance = 0.1f;

        // ---------- 隕石 ----------
        public const int MeteorCount = 24;
        public const float MeteorFieldRadius = 2000f;
        public const float MeteorSizeMin = 14f;
        public const float MeteorSizeRange = 30f;

        // ---------- チャレンジモード ----------
        public const float ChallengeTime = 120f;

        // ---------- スコア ----------
        public const int ScoreSmallEnemy = 100;
        public const int ScoreLargeEnemy = 200;

        // ---------- 保存キー ----------
        public const string KeyStorageKeys = "gravity-zero-keys";
        public const string KeyStorageBest = "gravity-zero-best";
        public const string KeyStorageRanking = "gravity-zero-ranking";
        public const string KeyStorageChallengeBest = "gravity-zero-best-challenge";
        public const string KeyStorageStartLevel = "gravity-zero-startlevel";
        public const int RankingSize = 5;
    }
}
