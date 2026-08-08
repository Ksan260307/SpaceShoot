using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 敵の出現タイミングと出現位置を決める。
    /// フィールド型になったため、元作の「奥から一列」ではなく自機を包む球面上に湧かせる。
    /// 7割は正面の円錐内に出して、いきなり背後から刺されないようにしている。
    /// </summary>
    public sealed class SpawnDirector
    {
        private readonly IRandomSource _rng;

        public float Timer { get; private set; }
        /// <summary>これまでに出現させた総数(テスト・デバッグ用)。</summary>
        public int SpawnCount { get; private set; }

        public SpawnDirector(IRandomSource rng = null)
        {
            _rng = rng ?? UnityRandomSource.Shared;
        }

        public void Reset()
        {
            Timer = 0f;
            SpawnCount = 0;
        }

        /// <summary>
        /// タイマーを進め、出現すべきなら true を返す。フリーフライトでは湧かない。
        /// </summary>
        public bool Step(float dt, int level, bool bossActive, GameMode gameMode)
        {
            Timer -= dt;
            if (Timer > 0f) return false;

            Timer = DifficultyCurve.SpawnInterval(level, bossActive, _rng);
            if (gameMode == GameMode.Free) return false;

            SpawnCount++;
            return true;
        }

        /// <summary>出現位置。自機を中心とした球殻上に、正面寄りで湧かせる。</summary>
        public Vector3 PickPosition(Vector3 playerPosition, Vector3 playerForward)
        {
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

        /// <summary>出現する敵の設定を1件つくる。</summary>
        public EnemySpawnInfo PickInfo(int level, Vector3 playerPosition, Vector3 playerForward)
        {
            EnemyKind kind = DifficultyCurve.PickKind(level, _rng);
            float size = Tuning.EnemySizeMin + _rng.Value01() * Tuning.EnemySizeRange;
            float speed = (Tuning.EnemySpeedMin + _rng.Value01() * Tuning.EnemySpeedRange)
                          * DifficultyCurve.SpeedScale(level)
                          * (kind == EnemyKind.Gunner ? Tuning.GunnerSpeedMult : 1f);

            return new EnemySpawnInfo
            {
                Kind = kind,
                Size = size,
                Hp = DifficultyCurve.EnemyHp(size, kind, level),
                CruiseSpeed = speed,
                Position = PickPosition(playerPosition, playerForward),
                WavePhase = _rng.Value01() * Mathf.PI * 2f,
                FireTimer = 1.2f + _rng.Value01() * 0.8f,
            };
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

        public bool IsLarge => Size > Tuning.EnemyLargeSize;
    }
}
