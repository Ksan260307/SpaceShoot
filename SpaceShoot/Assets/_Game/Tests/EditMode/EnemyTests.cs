using NUnit.Framework;
using UnityEngine;

namespace GravityZero.Tests
{
    /// <summary>敵の思考(3タイプの挙動・軌道確定・消滅)。</summary>
    public class EnemyBrainTests
    {
        private const float Dt = 1f / 60f;

        private static EnemyState Make(EnemyKind kind, Vector3 position, float speed = 200f)
        {
            return new EnemyState
            {
                Position = position,
                Velocity = Vector3.zero,
                Kind = kind,
                CruiseSpeed = speed,
            };
        }

        private static void Run(ref EnemyState state, Vector3 player, float seconds, int level = 1)
        {
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                EnemyBrain.Step(ref state, player, level, Dt, out _);
            }
        }

        [Test]
        public void Rush_ClosesInOnThePlayer()
        {
            var state = Make(EnemyKind.Rush, new Vector3(0f, 0f, 600f));
            float before = state.Position.magnitude;
            Run(ref state, Vector3.zero, 1.5f);
            Assert.Less(state.Position.magnitude, before, "自機へ近づく");
        }

        [Test]
        public void Rush_ApproachesFromAnyDirection()
        {
            var state = Make(EnemyKind.Rush, new Vector3(-400f, 300f, -500f));
            float before = state.Position.magnitude;
            Run(ref state, Vector3.zero, 1.5f);
            Assert.Less(state.Position.magnitude, before, "背後からでも寄ってくる");
        }

        [Test]
        public void Weave_SwingsSidewaysWhileApproaching()
        {
            var state = Make(EnemyKind.Weave, new Vector3(0f, 0f, 800f));
            float maxLateral = 0f;
            for (int i = 0; i < 180; i++)
            {
                EnemyBrain.Step(ref state, Vector3.zero, 1, Dt, out _);
                maxLateral = Mathf.Max(maxLateral, Mathf.Abs(state.Position.x));
            }
            Assert.Greater(maxLateral, 8f, "横へ蛇行する");
            Assert.Less(state.Position.z, 800f, "それでも近づく");
        }

        [Test]
        public void Weave_StopsWeavingWhenPulledByGravityWell()
        {
            var state = Make(EnemyKind.Weave, new Vector3(0f, 0f, 800f));
            state.WellPulled = true;
            EnemyBrain.Step(ref state, Vector3.zero, 1, Dt, out _);
            Assert.IsFalse(state.WellPulled, "吸引フラグは1フレームで消費される");
        }

        [Test]
        public void Gunner_KeepsItsDistance()
        {
            var state = Make(EnemyKind.Gunner, new Vector3(0f, 0f, 200f));
            Run(ref state, Vector3.zero, 4f);
            float dist = state.Position.magnitude;
            Assert.Greater(dist, 220f, "近すぎたら離れる");
        }

        [Test]
        public void Gunner_FiresPeriodically()
        {
            var state = Make(EnemyKind.Gunner, new Vector3(0f, 0f, 500f));
            state.FireTimer = 0.1f;

            int shots = 0;
            for (int i = 0; i < 360; i++)
            {
                EnemyBrain.Step(ref state, Vector3.zero, 1, Dt, out bool fire);
                if (fire) shots++;
            }
            Assert.GreaterOrEqual(shots, 2, "一定間隔で撃ってくる");
        }

        [Test]
        public void Gunner_DoesNotFireFromTooFarAway()
        {
            var state = Make(EnemyKind.Gunner, new Vector3(0f, 0f, EnemyBrain.GunnerFireRange + 500f));
            state.FireTimer = 0f;
            EnemyBrain.Step(ref state, Vector3.zero, 1, Dt, out bool fire);
            Assert.IsFalse(fire);
        }

        [Test]
        public void Enemies_StopSteeringWhenCommitted()
        {
            // 至近距離では軌道を確定させ、吸い付かないようにする
            var state = Make(EnemyKind.Rush, new Vector3(0f, 0f, Tuning.EnemyCommitDistance - 20f));
            state.Velocity = new Vector3(0f, 0f, -100f);
            var before = state.Velocity;
            EnemyBrain.Step(ref state, Vector3.zero, 1, Dt, out _);
            Assert.AreEqual(before, state.Velocity, "進路が変わらない");
        }

        [Test]
        public void HigherLevel_SteersHarder()
        {
            var slow = Make(EnemyKind.Rush, new Vector3(400f, 0f, 400f));
            var fast = Make(EnemyKind.Rush, new Vector3(400f, 0f, 400f));
            Run(ref slow, Vector3.zero, 0.5f, level: 1);
            Run(ref fast, Vector3.zero, 0.5f, level: 12);
            Assert.Less(fast.Position.magnitude, slow.Position.magnitude, "高レベルほど食いついてくる");
        }

        [Test]
        public void Despawn_WhenTooFarFromPlayer()
        {
            Vector3 far = new Vector3(0f, 0f, Tuning.DespawnDistance + 100f);
            Assert.IsTrue(EnemyBrain.ShouldDespawn(far, Vector3.zero));
            Assert.IsFalse(EnemyBrain.ShouldDespawn(new Vector3(0f, 0f, 500f), Vector3.zero));
        }
    }

    /// <summary>ボスの行動。</summary>
    public class BossBrainTests
    {
        private const float Dt = 1f / 60f;

        [Test]
        public void Boss_ApproachesAndHoldsItsDistance()
        {
            var brain = new BossBrain();
            brain.Reset();
            Vector3 pos = new Vector3(0f, 0f, 2000f);

            for (int i = 0; i < 600; i++) brain.Step(Dt, ref pos, Vector3.zero, 1);
            float dist = pos.magnitude;
            Assert.That(dist, Is.EqualTo(Tuning.BossKeepDistance).Within(120f), "一定距離でうろつく");
        }

        [Test]
        public void Boss_FiresAimedShots()
        {
            var brain = new BossBrain();
            brain.Reset();
            Vector3 pos = new Vector3(0f, 0f, 500f);

            int shots = 0;
            for (int i = 0; i < 600; i++)
            {
                if (brain.Step(Dt, ref pos, Vector3.zero, 1).FireAimed) shots++;
            }
            Assert.GreaterOrEqual(shots, 4);
        }

        [Test]
        public void RadialAttack_OnlyFromLevelFour()
        {
            Assert.IsFalse(HasRadial(level: 3));
            Assert.IsTrue(HasRadial(level: Tuning.BossRadialLevel));
        }

        private static bool HasRadial(int level)
        {
            var brain = new BossBrain();
            brain.Reset();
            Vector3 pos = new Vector3(0f, 0f, 500f);
            for (int i = 0; i < 600; i++)
            {
                if (brain.Step(Dt, ref pos, Vector3.zero, level).FireRadial) return true;
            }
            return false;
        }

        [Test]
        public void AimedShots_SpreadIntoThreeDirections()
        {
            var v = BossBrain.AimedShotVelocities(new Vector3(0f, 0f, 500f), Vector3.zero);
            Assert.AreEqual(3, v.Length);
            foreach (var shot in v) Assert.Less(shot.z, 0f, "自機の方向へ飛ぶ");
            Assert.AreNotEqual(v[0], v[2], "左右にばらける");
        }

        [Test]
        public void RadialShots_CoverTheFullCircle()
        {
            var v = BossBrain.RadialShotVelocities(new Vector3(0f, 0f, 500f), Vector3.zero, 0f);
            Assert.AreEqual(Tuning.BossRadialCount, v.Length);

            Vector3 sum = Vector3.zero;
            foreach (var shot in v) sum += shot;
            // 円周方向の成分は打ち消し合い、自機方向の成分だけが残る
            Assert.That(sum.magnitude / v.Length, Is.EqualTo(Tuning.BossShotSpeed * 0.7f).Within(5f));
        }

        [Test]
        public void Reset_RestoresTimers()
        {
            var brain = new BossBrain();
            Vector3 pos = Vector3.zero;
            brain.Reset();
            for (int i = 0; i < 100; i++) brain.Step(Dt, ref pos, Vector3.zero, 1);
            brain.Reset();
            Assert.AreEqual(0f, brain.Time);
            Assert.Greater(brain.FireTimer, 0f);
        }
    }

    /// <summary>出現(タイミング・位置・種類)。</summary>
    public class SpawnDirectorTests
    {
        private const float Dt = 1f / 60f;

        [Test]
        public void Spawn_HappensOnTheFirstStep()
        {
            var d = new SpawnDirector(new ConstantRandomSource(0.5f));
            Assert.IsTrue(d.Step(Dt, 1, false, GameMode.Normal), "最初の1機はすぐ出る");
        }

        [Test]
        public void Spawn_WaitsForTheInterval()
        {
            var d = new SpawnDirector(new ConstantRandomSource(0.5f));
            d.Step(Dt, 1, false, GameMode.Normal);
            Assert.IsFalse(d.Step(Dt, 1, false, GameMode.Normal), "間隔を空ける");
        }

        [Test]
        public void HigherLevel_SpawnsMoreEnemies()
        {
            Assert.Greater(CountSpawns(level: 10), CountSpawns(level: 1));
        }

        private static int CountSpawns(int level)
        {
            var d = new SpawnDirector(new ConstantRandomSource(0.5f));
            int n = 0;
            for (float t = 0f; t < 10f; t += Dt)
            {
                if (d.Step(Dt, level, false, GameMode.Normal)) n++;
            }
            return n;
        }

        [Test]
        public void FreeFlight_NeverSpawns()
        {
            var d = new SpawnDirector(new ConstantRandomSource(0.5f));
            for (float t = 0f; t < 10f; t += Dt)
            {
                Assert.IsFalse(d.Step(Dt, 5, false, GameMode.Free));
            }
        }

        [Test]
        public void SpawnCount_IsTracked()
        {
            var d = new SpawnDirector(new ConstantRandomSource(0.5f));
            for (float t = 0f; t < 5f; t += Dt) d.Step(Dt, 1, false, GameMode.Normal);
            Assert.Greater(d.SpawnCount, 0);
            d.Reset();
            Assert.AreEqual(0, d.SpawnCount);
        }

        [Test]
        public void SpawnPosition_IsAtSpawnDistance()
        {
            var d = new SpawnDirector(new DeterministicRandomSource(7));
            for (int i = 0; i < 20; i++)
            {
                Vector3 p = d.PickPosition(Vector3.zero, Vector3.forward);
                float dist = p.magnitude;
                Assert.That(dist, Is.InRange(
                    Tuning.SpawnDistance - Tuning.SpawnDistanceJitter - 1f,
                    Tuning.SpawnDistance + Tuning.SpawnDistanceJitter + 1f));
            }
        }

        [Test]
        public void SpawnPosition_StaysInsideTheArena()
        {
            var d = new SpawnDirector(new DeterministicRandomSource(3));
            Vector3 edge = Vector3.forward * (Tuning.ArenaRadius - 50f);
            for (int i = 0; i < 30; i++)
            {
                Vector3 p = d.PickPosition(edge, Vector3.forward);
                Assert.LessOrEqual(p.magnitude, Tuning.ArenaRadius + 0.01f);
            }
        }

        [Test]
        public void SpawnPosition_FavoursTheFrontHemisphere()
        {
            var d = new SpawnDirector(new DeterministicRandomSource(11));
            int front = 0;
            const int samples = 200;
            for (int i = 0; i < samples; i++)
            {
                Vector3 p = d.PickPosition(Vector3.zero, Vector3.forward);
                if (Vector3.Dot(p.normalized, Vector3.forward) > 0.5f) front++;
            }
            Assert.Greater(front, samples / 2, "多くは正面側に湧く");
        }

        [Test]
        public void SpawnInfo_MatchesTheDifficulty()
        {
            var d = new SpawnDirector(new DeterministicRandomSource(5));
            var info = d.PickInfo(7, Vector3.zero, Vector3.forward);

            Assert.That(info.Size, Is.InRange(Tuning.EnemySizeMin, Tuning.EnemySizeMin + Tuning.EnemySizeRange));
            Assert.AreEqual(DifficultyCurve.EnemyHp(info.Size, info.Kind, 7), info.Hp);
            Assert.Greater(info.CruiseSpeed, 0f);
            Assert.That(info.FireTimer, Is.InRange(1.2f, 2.0f));
        }

        [Test]
        public void LargeFlag_MatchesSize()
        {
            var info = new EnemySpawnInfo { Size = Tuning.EnemyLargeSize + 1f };
            Assert.IsTrue(info.IsLarge);
            info.Size = Tuning.EnemyLargeSize - 1f;
            Assert.IsFalse(info.IsLarge);
        }
    }
}
