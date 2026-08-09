using System.Collections.Generic;
using UnityEngine;

namespace GravityZero
{
    /// <summary>編隊のうち1機ぶんの出現予約。</summary>
    public struct PatternSpawn
    {
        /// <summary>出現までの待ち時間。</summary>
        public float Delay;
        public EnemySpawnInfo Info;
    }

    /// <summary>
    /// 敵の出現タイミング・編隊・位置を決める。
    ///
    /// 1機ずつ散発的に湧かせるのではなく、10種類の編隊(PatternLibrary)から
    /// 抽選して「ウェーブ」として送り込む。シューティングらしい波を作るため。
    /// </summary>
    public sealed class SpawnDirector
    {
        private readonly IRandomSource _rng;

        public float Timer { get; private set; }
        /// <summary>これまでに出現させた編隊の数。</summary>
        public int WaveCount { get; private set; }
        /// <summary>これまでに出現させた機数。</summary>
        public int SpawnCount { get; private set; }
        /// <summary>直前に選ばれた編隊(デバッグ・テスト用)。</summary>
        public EnemyPattern LastPattern { get; private set; }

        public SpawnDirector(IRandomSource rng = null)
        {
            _rng = rng ?? UnityRandomSource.Shared;
        }

        public void Reset()
        {
            Timer = 0f;
            WaveCount = 0;
            SpawnCount = 0;
            LastPattern = null;
        }

        /// <summary>
        /// タイマーを進め、出現させる編隊を返す(まだなら null)。フリーフライトでは湧かない。
        /// </summary>
        public EnemyPattern Step(float dt, int level, bool bossActive, GameMode gameMode)
        {
            Timer -= dt;
            if (Timer > 0f) return null;

            var pattern = PickPattern(level);
            Timer = DifficultyCurve.SpawnInterval(level, bossActive, _rng) * pattern.IntervalScale;

            if (gameMode == GameMode.Free) return null;

            WaveCount++;
            return pattern;
        }

        /// <summary>
        /// そのレベルで出せる編隊から重み付きで1つ選ぶ。
        /// レベルが上がるほど大きな編隊が出やすくなる。
        /// </summary>
        public EnemyPattern PickPattern(int level)
        {
            float total = 0f;
            foreach (var p in PatternLibrary.All)
            {
                if (PatternLibrary.IsAvailable(p, level)) total += DifficultyCurve.PatternWeight(p, level);
            }
            if (total <= 0f) return PatternLibrary.All[0];

            float pick = _rng.Value01() * total;
            foreach (var p in PatternLibrary.All)
            {
                if (!PatternLibrary.IsAvailable(p, level)) continue;
                pick -= DifficultyCurve.PatternWeight(p, level);
                if (pick <= 0f) return p;
            }
            return PatternLibrary.All[0];
        }

        /// <summary>
        /// 編隊を実際の出現予約へ展開する。
        /// 編隊の形は自機の正面を基準にするので、奥行型でもフィールド型でも同じ隊形になる。
        /// </summary>
        public List<PatternSpawn> BuildWave(EnemyPattern pattern, int level,
            Vector3 playerPosition, Quaternion playerRotation, FlightStyle style)
        {
            var result = new List<PatternSpawn>();
            if (pattern == null || pattern.Slots == null) return result;

            // 同じ編隊でも毎回まったく同じ位置にならないよう、全体を少しずらす
            Vector2 jitter = new Vector2(_rng.Signed() * 30f, _rng.Signed() * 25f);
            float distance = Tuning.SpawnDistance + _rng.Value01() * Tuning.SpawnDistanceJitter;
            // 滞空距離は編隊ごとにずらす(毎回同じ位置に居座らないように)
            float engageJitter = _rng.Signed() * Tuning.EngageDistanceJitter;

            Vector3 right = style == FlightStyle.Depth ? Vector3.right : playerRotation * Vector3.right;
            Vector3 up = style == FlightStyle.Depth ? Vector3.up : playerRotation * Vector3.up;
            Vector3 forward = style == FlightStyle.Depth ? Vector3.forward : playerRotation * Vector3.forward;
            Vector3 origin = style == FlightStyle.Depth
                ? new Vector3(0f, 0f, playerPosition.z)   // 奥行型は移動枠の中心を基準にする
                : playerPosition;

            for (int i = 0; i < pattern.Slots.Length; i++)
            {
                var slot = pattern.Slots[i];
                var info = PickInfo(level, slot);
                info.Position = origin + forward * distance
                                + right * (slot.Offset.x + jitter.x)
                                + up * (slot.Offset.y + jitter.y);
                // 遅れて出る機体は、その間に自機が進むぶんだけ奥へ置く(出現距離を揃える)
                if (style == FlightStyle.Depth)
                {
                    info.Position += forward * (slot.Delay * Tuning.DepthCruiseSpeed);
                }
                // 編隊は同じ向き・同じ滞空距離を共有するので、隊形を保ったまま迫ってくる
                info.StationForward = forward;
                info.EngageDistance = Mathf.Max(120f,
                    EnemyBrain.EngageDistance(info.Kind) + engageJitter);
                // 同時に出る機体の射撃が重ならないよう、初弾までの時間をずらす
                info.FireTimer += i * 0.18f;

                result.Add(new PatternSpawn { Delay = slot.Delay, Info = info });
                SpawnCount++;
            }

            LastPattern = pattern;
            return result;
        }

        /// <summary>編隊の1枠から敵1機の設定を作る。</summary>
        public EnemySpawnInfo PickInfo(int level, PatternSlot slot)
        {
            EnemyKind kind = slot.RandomKind ? DifficultyCurve.PickKind(level, _rng) : slot.Kind;
            float size = (Tuning.EnemySizeMin + _rng.Value01() * Tuning.EnemySizeRange)
                         * Mathf.Max(0.2f, slot.SizeScale);
            float speed = (Tuning.EnemySpeedMin + _rng.Value01() * Tuning.EnemySpeedRange)
                          * DifficultyCurve.SpeedScale(level)
                          * (kind == EnemyKind.Gunner ? Tuning.GunnerSpeedMult : 1f);

            return new EnemySpawnInfo
            {
                Kind = kind,
                Size = size,
                Hp = DifficultyCurve.EnemyHp(size, kind, level),
                CruiseSpeed = speed,
                WavePhase = _rng.Value01() * Mathf.PI * 2f,
                FireTimer = Tuning.EnemyFirstShotDelay + _rng.Value01() * 1.2f,
                StationForward = Vector3.forward,
                EngageDistance = EnemyBrain.EngageDistance(kind),
            };
        }

        /// <summary>単機ぶんの設定(デバッグ・テストから使う)。</summary>
        public EnemySpawnInfo PickInfo(int level, Vector3 playerPosition, Vector3 playerForward,
            FlightStyle style = FlightStyle.Field)
        {
            var info = PickInfo(level, new PatternSlot(0f, 0f, EnemyKind.Rush) { RandomKind = true });
            info.Position = PickPosition(playerPosition, playerForward, style);
            info.StationForward = style == FlightStyle.Depth ? Vector3.forward : playerForward;
            return info;
        }

        /// <summary>
        /// 単機の出現位置。
        /// フィールド型では自機を包む球殻上(正面寄り)、
        /// 奥行型では移動範囲より少し広い枠で、まっすぐ奥から湧かせる。
        /// </summary>
        public Vector3 PickPosition(Vector3 playerPosition, Vector3 playerForward,
            FlightStyle style = FlightStyle.Field)
        {
            if (style == FlightStyle.Depth)
            {
                return new Vector3(
                    _rng.Signed() * (Tuning.DepthBoundX + 40f),
                    _rng.Signed() * (Tuning.DepthBoundY + 30f),
                    playerPosition.z + Tuning.SpawnDistance + _rng.Value01() * Tuning.SpawnDistanceJitter);
            }

            Vector3 dir = _rng.Value01() < Tuning.SpawnFrontBias
                ? _rng.InCone(playerForward, Tuning.SpawnFrontConeDeg)
                : _rng.OnUnitSphere();

            float dist = Tuning.SpawnDistance + _rng.Signed() * Tuning.SpawnDistanceJitter;
            Vector3 pos = playerPosition + dir * dist;

            // アリーナの外には湧かせない
            float r = pos.magnitude;
            if (r > Tuning.ArenaRadius && r > 1e-4f) pos = pos / r * Tuning.ArenaRadius;
            return pos;
        }
    }

    /// <summary>出現させる敵1機ぶんの設定。</summary>
    public struct EnemySpawnInfo
    {
        public EnemyKind Kind;
        public float Size;
        public float Hp;
        public float CruiseSpeed;
        public Vector3 Position;
        public float WavePhase;
        public float FireTimer;
        /// <summary>編隊の進行方向。滞空中の持ち場を決める基準になる。</summary>
        public Vector3 StationForward;
        /// <summary>自機の前方どれだけの距離に張り付くか。</summary>
        public float EngageDistance;

        public bool IsLarge => Size > Tuning.EnemyLargeSize;
    }
}
