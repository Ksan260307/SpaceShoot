using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GravityZero.Tests
{
    /// <summary>敵の思考(3タイプの挙動・軌道確定・射撃・消滅)。</summary>
    public class EnemyBrainTests
    {
        private const float Dt = 1f / 60f;

        internal static EnemyState Make(EnemyKind kind, Vector3 position, float speed = 200f)
        {
            return new EnemyState
            {
                Position = position,
                Velocity = Vector3.zero,
                Kind = kind,
                CruiseSpeed = speed,
                FireTimer = 999f, // 明示しない限り撃たない

                Phase = EnemyPhase.Approach,
                PhaseTimer = Tuning.EnemyApproachTimeout,
                StationForward = Vector3.forward,
                StationLateral = new Vector3(position.x, position.y, 0f),
                EngageDistance = EnemyBrain.EngageDistance(kind),
            };
        }

        private static void Run(ref EnemyState state, Vector3 player, float seconds, int level = 1)
        {
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                EnemyBrain.Step(ref state, player, level, Dt, out EnemyFireOrder _);
            }
        }

        // ---------- 移動 ----------

        [Test]
        public void Rush_ClosesInOnThePlayer()
        {
            var state = Make(EnemyKind.Rush, new Vector3(0f, 0f, 600f));
            float before = state.Position.magnitude;
            Run(ref state, Vector3.zero, 1.5f);
            Assert.Less(state.Position.magnitude, before, "自機へ近づく");
        }

        [Test]
        public void Rush_ClosesInFromOffCentrePositions()
        {
            var state = Make(EnemyKind.Rush, new Vector3(-400f, 300f, 700f));
            float before = state.Position.magnitude;
            Run(ref state, Vector3.zero, 1.5f);
            Assert.Less(state.Position.magnitude, before, "画面の端から出てきても寄ってくる");
        }

        [Test]
        public void Weave_SwingsSidewaysWhileApproaching()
        {
            var state = Make(EnemyKind.Weave, new Vector3(0f, 0f, 800f));
            float maxLateral = 0f;
            for (int i = 0; i < 180; i++)
            {
                EnemyBrain.Step(ref state, Vector3.zero, 1, Dt, out EnemyFireOrder _);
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
            EnemyBrain.Step(ref state, Vector3.zero, 1, Dt, out EnemyFireOrder _);
            Assert.IsFalse(state.WellPulled, "吸引フラグは1フレームで消費される");
        }

        [Test]
        public void Gunner_KeepsItsDistance()
        {
            var state = Make(EnemyKind.Gunner, new Vector3(0f, 0f, 200f));
            Run(ref state, Vector3.zero, 4f);
            Assert.Greater(state.Position.magnitude, 220f, "近すぎたら離れる");
        }

        [Test]
        public void Enemies_StopSteeringWhenCommitted()
        {
            // 至近距離では軌道を確定させ、吸い付かないようにする
            var state = Make(EnemyKind.Rush, new Vector3(0f, 0f, Tuning.EnemyCommitDistance - 20f));
            state.Velocity = new Vector3(0f, 0f, -100f);
            var before = state.Velocity;
            EnemyBrain.Step(ref state, Vector3.zero, 1, Dt, out EnemyFireOrder _);
            Assert.AreEqual(before, state.Velocity, "進路が変わらない");
        }

        [Test]
        public void HigherLevel_SteersHarder()
        {
            // 進入中の詰めの速さを比べる(持ち場に着く前の区間)
            var slow = Make(EnemyKind.Rush, new Vector3(400f, 0f, 1200f));
            var fast = Make(EnemyKind.Rush, new Vector3(400f, 0f, 1200f));
            Run(ref slow, Vector3.zero, 0.5f, level: 1);
            Run(ref fast, Vector3.zero, 0.5f, level: 12);
            Assert.Less(fast.Position.magnitude, slow.Position.magnitude, "高レベルほど食いついてくる");
        }

        // ---------- 射撃 ----------

        [Test]
        public void EveryKind_ShootsBack()
        {
            foreach (EnemyKind kind in new[] { EnemyKind.Rush, EnemyKind.Weave, EnemyKind.Gunner })
            {
                var state = Make(kind, new Vector3(0f, 0f, 600f));
                state.FireTimer = 0.05f;

                bool fired = false;
                for (int i = 0; i < 60 && !fired; i++)
                {
                    EnemyBrain.Step(ref state, Vector3.zero, 1, Dt, out EnemyFireOrder order);
                    fired = order.Wants;
                }
                Assert.IsTrue(fired, kind + " も撃ち返してくる");
            }
        }

        [Test]
        public void FireOrders_DifferByKind()
        {
            Assert.AreEqual(1, EnemyBrain.FireOrderFor(EnemyKind.Rush).Count, "突撃型は単発");
            Assert.AreEqual(2, EnemyBrain.FireOrderFor(EnemyKind.Weave).Count, "蛇行型は2発");
            Assert.AreEqual(3, EnemyBrain.FireOrderFor(EnemyKind.Gunner).Count, "砲撃型は3発");
            Assert.AreEqual(0f, EnemyBrain.FireOrderFor(EnemyKind.Rush).SpreadDeg);
            Assert.Greater(EnemyBrain.FireOrderFor(EnemyKind.Gunner).SpreadDeg, 0f, "散弾は広がる");
        }

        [Test]
        public void FireIntervals_AreGenerous()
        {
            foreach (EnemyKind kind in new[] { EnemyKind.Rush, EnemyKind.Weave, EnemyKind.Gunner })
            {
                Assert.GreaterOrEqual(EnemyBrain.FireInterval(kind), 2.5f, kind + " の発射間隔は詰めすぎない");
            }
        }

        [Test]
        public void Enemies_FirePeriodically()
        {
            var state = Make(EnemyKind.Gunner, new Vector3(0f, 0f, 500f));
            state.FireTimer = 0.1f;

            int shots = 0;
            for (int i = 0; i < 600; i++)
            {
                EnemyBrain.Step(ref state, Vector3.zero, 1, Dt, out EnemyFireOrder order);
                if (order.Wants) shots++;
            }
            Assert.GreaterOrEqual(shots, 2, "一定間隔で撃ってくる");
        }

        [Test]
        public void Enemies_DoNotFireFromTooFarAway()
        {
            var state = Make(EnemyKind.Gunner, new Vector3(0f, 0f, EnemyBrain.GunnerFireRange + 500f));
            state.FireTimer = 0f;
            EnemyBrain.Step(ref state, Vector3.zero, 1, Dt, out EnemyFireOrder order);
            Assert.IsFalse(order.Wants);
        }

        [Test]
        public void Enemies_DoNotFireAtPointBlankRange()
        {
            var state = Make(EnemyKind.Rush, new Vector3(0f, 0f, Tuning.EnemyFireMinDistance - 40f));
            state.FireTimer = 0f;
            EnemyBrain.Step(ref state, Vector3.zero, 1, Dt, out EnemyFireOrder order);
            Assert.IsFalse(order.Wants, "至近距離では撃たない");
        }

        [Test]
        public void Enemies_DoNotShootAfterPassingThePlayer()
        {
            // 自機を追い越して離れていく突撃型は撃たない(背後からの不意打ちを防ぐ)
            var state = Make(EnemyKind.Rush, new Vector3(0f, 0f, -400f));
            state.Velocity = new Vector3(0f, 0f, -300f);
            state.FireTimer = 0f;
            EnemyBrain.Step(ref state, Vector3.zero, 1, Dt, out EnemyFireOrder order);
            Assert.IsFalse(order.Wants);
        }

        [Test]
        public void FailedShot_RetriesSoon()
        {
            var state = Make(EnemyKind.Rush, new Vector3(0f, 0f, 60f));
            state.FireTimer = 0f;
            EnemyBrain.Step(ref state, Vector3.zero, 1, Dt, out EnemyFireOrder _);
            Assert.That(state.FireTimer, Is.EqualTo(Tuning.EnemyFireRetry).Within(0.05f));
        }

        // ---------- 消滅 ----------

        [Test]
        public void Despawn_WhenTooFarFromPlayer()
        {
            var far = Make(EnemyKind.Rush, new Vector3(0f, 0f, Tuning.DespawnDistance + 100f));
            Assert.IsTrue(EnemyBrain.ShouldDespawn(far, Vector3.zero));

            var near = Make(EnemyKind.Rush, new Vector3(0f, 0f, 500f));
            Assert.IsFalse(EnemyBrain.ShouldDespawn(near, Vector3.zero));
        }
    }

    /// <summary>
    /// 行動フェーズ(進入 → 滞空 → 離脱)。
    /// 「湧いてすぐ流れて消える」のを避け、画面内で撃ち合う時間を作るための仕組み。
    /// </summary>
    public class EnemyPhaseTests
    {
        private const float Dt = 1f / 60f;
        /// <summary>奥行型と同じく、自機が前進し続ける状況を再現する。</summary>
        private const float PlayerSpeed = Tuning.DepthCruiseSpeed;

        private static PlayerAnchor MovingPlayer(float time)
            => new PlayerAnchor(new Vector3(0f, 0f, time * PlayerSpeed), Vector3.forward * PlayerSpeed);

        /// <summary>自機が前進する状況で敵を進める。</summary>
        private static float Run(ref EnemyState state, float seconds, float startTime = 0f)
        {
            float t = startTime;
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                EnemyBrain.Step(ref state, MovingPlayer(t), 1, Dt, out EnemyFireOrder _);
                t += Dt;
            }
            return t;
        }

        private static EnemyState Spawn(EnemyKind kind, float lateralX = 0f)
        {
            // 自機の 680 先に出現する(実際の出現距離と同じ)
            var state = EnemyBrainTests.Make(kind, new Vector3(lateralX, 0f, Tuning.SpawnDistance));
            return state;
        }

        [Test]
        public void EnemiesStartInTheApproachPhase()
        {
            var state = Spawn(EnemyKind.Rush);
            Assert.AreEqual(EnemyPhase.Approach, state.Phase);
        }

        [Test]
        public void ApproachLeadsIntoEngage()
        {
            var state = Spawn(EnemyKind.Weave);
            Run(ref state, 2f);
            Assert.AreEqual(EnemyPhase.Engage, state.Phase, "持ち場に着いたら滞空へ移る");
        }

        [Test]
        public void EngagingEnemiesStayInFrontOfThePlayer()
        {
            var state = Spawn(EnemyKind.Weave);
            float t = Run(ref state, 2f);

            // 滞空中は自機が進んでも前方に居続ける
            for (int i = 0; i < 120; i++)
            {
                t = Run(ref state, Dt, t);
                float ahead = state.Position.z - MovingPlayer(t).Position.z;
                Assert.Greater(ahead, 100f, "自機の前方から流れて消えない");
                Assert.Less(ahead, 900f, "遠ざかりもしない");
            }
        }

        [Test]
        public void EngagingEnemiesMatchThePlayerSpeed()
        {
            var state = Spawn(EnemyKind.Gunner);
            Run(ref state, 2.5f);
            Assert.AreEqual(EnemyPhase.Engage, state.Phase);
            Assert.That(state.Velocity.z, Is.EqualTo(PlayerSpeed).Within(90f), "自機と並走する");
        }

        [Test]
        public void EnemiesStayOnScreenMuchLongerThanAFlyby()
        {
            // 出現から「自機の後方へ抜ける」までの時間を測る
            var state = Spawn(EnemyKind.Weave);
            float t = 0f;
            int frames = 0;
            while (frames < 60 * 20)
            {
                t = Run(ref state, Dt, t);
                frames++;
                if (state.Position.z < MovingPlayer(t).Position.z) break;
            }
            Assert.Greater(frames * Dt, 5f, "5秒以上は前方に留まって撃ち合える");
        }

        [Test]
        public void FormationKeepsItsShapeWhileClosingIn()
        {
            // 横一列の2機。滞空中も間隔が保たれる
            var left = Spawn(EnemyKind.Weave, -160f);
            var right = Spawn(EnemyKind.Weave, 160f);
            float before = right.Position.x - left.Position.x;

            float t = 0f;
            for (int i = 0; i < 180; i++)
            {
                var player = MovingPlayer(t);
                EnemyBrain.Step(ref left, player, 1, Dt, out EnemyFireOrder _);
                EnemyBrain.Step(ref right, player, 1, Dt, out EnemyFireOrder _);
                t += Dt;
            }

            float after = right.Position.x - left.Position.x;
            Assert.That(after, Is.EqualTo(before).Within(120f), "隊形が崩れない");
            Assert.Greater(after, 0f, "左右が入れ替わらない");
        }

        [Test]
        public void FormationDoesNotChaseThePlayerSideways()
        {
            // 自機が左右に動いても編隊は自分のレーンを保つ(避ける判断が残る)
            var state = Spawn(EnemyKind.Weave, 150f);
            for (int i = 0; i < 240; i++)
            {
                var player = new PlayerAnchor(new Vector3(-180f, 0f, i * Dt * PlayerSpeed),
                    Vector3.forward * PlayerSpeed);
                EnemyBrain.Step(ref state, player, 1, Dt, out EnemyFireOrder _);
            }
            Assert.Greater(state.Position.x, 0f, "自機の横位置には追従しない");
        }

        [Test]
        public void RushEndsItsRunInBreak()
        {
            var state = Spawn(EnemyKind.Rush);
            Run(ref state, 2f + EnemyBrain.EngageDuration(EnemyKind.Rush) + 0.5f);
            Assert.AreEqual(EnemyPhase.Break, state.Phase, "突撃型は滞空を終えたら突っ込む");
        }

        [Test]
        public void OtherKindsStayUntilDestroyed()
        {
            // 蛇行型・砲撃型は時間では去らない(勝手に流れて消えると戦いにならない)
            foreach (EnemyKind kind in new[] { EnemyKind.Weave, EnemyKind.Gunner })
            {
                var state = Spawn(kind);
                Run(ref state, 15f);
                Assert.AreEqual(EnemyPhase.Engage, state.Phase, kind + " は居座り続ける");
            }
        }

        [Test]
        public void RushBreaksByDivingAtThePlayer()
        {
            // 滞空を終えた突撃型は自機のすぐ脇を通り抜ける
            var state = Spawn(EnemyKind.Rush);
            float t = 0f;
            float closest = float.MaxValue;

            for (int i = 0; i < 60 * 10; i++)
            {
                t = Run(ref state, Dt, t);
                closest = Mathf.Min(closest, (state.Position - MovingPlayer(t).Position).magnitude);
                if (state.Position.z < MovingPlayer(t).Position.z) break;
            }

            Assert.Less(closest, 120f, "突撃型は最後に自機へ突っ込む");
        }

        [Test]
        public void BreakingEnemiesStopShooting()
        {
            var state = Spawn(EnemyKind.Rush);
            float t = Run(ref state, 2f + EnemyBrain.EngageDuration(EnemyKind.Rush) + 0.2f);
            Assert.AreEqual(EnemyPhase.Break, state.Phase);

            state.FireTimer = 0f;
            EnemyBrain.Step(ref state, MovingPlayer(t), 1, Dt, out EnemyFireOrder order);
            Assert.IsFalse(order.Wants, "離脱中は撃たない");
        }

        [Test]
        public void CloseRangeForcesTheBreak()
        {
            var state = Spawn(EnemyKind.Weave);
            state.Position = new Vector3(0f, 0f, Tuning.EnemyCommitDistance - 20f);
            EnemyBrain.Step(ref state, PlayerAnchor.At(Vector3.zero), 1, Dt, out EnemyFireOrder _);
            Assert.AreEqual(EnemyPhase.Break, state.Phase, "至近距離では軌道を確定させる");
        }

        [Test]
        public void FinishingTheAttackRunCountsAsCompleted()
        {
            var state = Spawn(EnemyKind.Rush);
            Assert.IsFalse(state.CompletedEngage);

            Run(ref state, 2f + EnemyBrain.EngageDuration(EnemyKind.Rush) + 0.5f);
            Assert.IsTrue(state.CompletedEngage, "攻撃をやり遂げてから突っ込んだ");
        }

        [Test]
        public void EngageDistances_DifferByKind()
        {
            Assert.Less(EnemyBrain.EngageDistance(EnemyKind.Rush),
                EnemyBrain.EngageDistance(EnemyKind.Weave), "突撃型はより近くまで踏み込む");
            Assert.Less(EnemyBrain.EngageDistance(EnemyKind.Weave),
                EnemyBrain.EngageDistance(EnemyKind.Gunner), "砲撃型は最も遠い");
        }

        [Test]
        public void RushCommitsSoonest()
        {
            Assert.Less(EnemyBrain.EngageDuration(EnemyKind.Rush),
                EnemyBrain.EngageDuration(EnemyKind.Weave), "突撃型はすぐ突っ込む");
        }

        [Test]
        public void StationPoint_SitsAheadOfThePlayer()
        {
            var state = Spawn(EnemyKind.Weave, 100f);
            Vector3 station = EnemyBrain.StationPoint(state, new Vector3(0f, 0f, 1000f));

            Assert.That(station.z, Is.EqualTo(1000f + state.EngageDistance).Within(0.01f));
            Assert.That(station.x, Is.EqualTo(100f).Within(0.01f), "編隊内の横位置は保たれる");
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
            Assert.That(pos.magnitude, Is.EqualTo(Tuning.BossKeepDistance).Within(120f), "一定距離でうろつく");
        }

        [Test]
        public void Boss_FiresAimedShots()
        {
            var brain = new BossBrain();
            brain.Reset();
            Vector3 pos = new Vector3(0f, 0f, 500f);

            int shots = 0;
            for (int i = 0; i < 900; i++)
            {
                if (brain.Step(Dt, ref pos, Vector3.zero, 1).FireAimed) shots++;
            }
            Assert.GreaterOrEqual(shots, 4);
        }

        [Test]
        public void RadialAttack_OnlyFromItsLevel()
        {
            Assert.IsFalse(HasRadial(Tuning.BossRadialLevel - 1));
            Assert.IsTrue(HasRadial(Tuning.BossRadialLevel));
        }

        private static bool HasRadial(int level)
        {
            var brain = new BossBrain();
            brain.Reset();
            Vector3 pos = new Vector3(0f, 0f, 500f);
            for (int i = 0; i < 900; i++)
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

    /// <summary>出現パターン(編隊)の型紙。</summary>
    public class PatternLibraryTests
    {
        [Test]
        public void TenPatternsExist()
        {
            Assert.AreEqual(10, PatternLibrary.All.Length, "編隊は10種類");
        }

        [Test]
        public void EveryPattern_IsUsable()
        {
            var names = new HashSet<string>();
            foreach (var p in PatternLibrary.All)
            {
                Assert.IsNotEmpty(p.Name);
                Assert.IsTrue(names.Add(p.Name), "名前が重複していない: " + p.Name);
                Assert.Greater(p.Count, 0, p.Name + " に機体がある");
                Assert.Greater(p.Weight, 0f);
                Assert.GreaterOrEqual(p.MinLevel, 1);
            }
        }

        [Test]
        public void Formations_FitInsideThePlayfield()
        {
            foreach (var p in PatternLibrary.All)
            {
                foreach (var slot in p.Slots)
                {
                    Assert.LessOrEqual(Mathf.Abs(slot.Offset.x), Tuning.DepthBoundX + 20f,
                        p.Name + " は横幅に収まる");
                    Assert.LessOrEqual(Mathf.Abs(slot.Offset.y), Tuning.DepthBoundY + 20f,
                        p.Name + " は高さに収まる");
                    Assert.GreaterOrEqual(slot.Delay, 0f);
                    Assert.Greater(slot.SizeScale, 0f);
                }
            }
        }

        [Test]
        public void BiggerFormations_WaitLonger()
        {
            var single = PatternLibrary.Find("SINGLE");
            var wall = PatternLibrary.Find("WALL");
            Assert.IsNotNull(single);
            Assert.IsNotNull(wall);
            Assert.Greater(wall.IntervalScale, single.IntervalScale, "大編隊のあとは間が空く");
        }

        [Test]
        public void SomePatterns_AreLevelGated()
        {
            Assert.IsTrue(PatternLibrary.IsAvailable(PatternLibrary.Find("SINGLE"), 1));
            Assert.IsFalse(PatternLibrary.IsAvailable(PatternLibrary.Find("ACE"), 1),
                "隊長機編隊は序盤には出ない");
            Assert.IsTrue(PatternLibrary.IsAvailable(PatternLibrary.Find("ACE"), 9));
        }

        [Test]
        public void GunNest_IsAllGunners()
        {
            foreach (var slot in PatternLibrary.Find("GUN NEST").Slots)
            {
                Assert.AreEqual(EnemyKind.Gunner, slot.Kind);
            }
        }

        [Test]
        public void Ace_HasABiggerLeader()
        {
            var ace = PatternLibrary.Find("ACE");
            Assert.Greater(ace.Slots[0].SizeScale, 1.2f, "隊長機は大きい");
        }
    }

    /// <summary>出現(タイミング・編隊・位置・種類)。</summary>
    public class SpawnDirectorTests
    {
        private const float Dt = 1f / 60f;

        [Test]
        public void Wave_ArrivesOnTheFirstStep()
        {
            var d = new SpawnDirector(new ConstantRandomSource(0.5f));
            Assert.IsNotNull(d.Step(Dt, 1, false, GameMode.Normal), "最初の編隊はすぐ出る");
        }

        [Test]
        public void Wave_WaitsForTheInterval()
        {
            var d = new SpawnDirector(new ConstantRandomSource(0.5f));
            d.Step(Dt, 1, false, GameMode.Normal);
            Assert.IsNull(d.Step(Dt, 1, false, GameMode.Normal), "間隔を空ける");
        }

        [Test]
        public void HigherLevel_SendsMoreWaves()
        {
            Assert.Greater(CountWaves(level: 10), CountWaves(level: 1));
        }

        private static int CountWaves(int level)
        {
            var d = new SpawnDirector(new ConstantRandomSource(0.5f));
            int n = 0;
            for (float t = 0f; t < 20f; t += Dt)
            {
                if (d.Step(Dt, level, false, GameMode.Normal) != null) n++;
            }
            return n;
        }

        [Test]
        public void FreeFlight_NeverSpawns()
        {
            var d = new SpawnDirector(new ConstantRandomSource(0.5f));
            for (float t = 0f; t < 10f; t += Dt)
            {
                Assert.IsNull(d.Step(Dt, 5, false, GameMode.Free));
            }
        }

        [Test]
        public void WaveCount_IsTracked()
        {
            var d = new SpawnDirector(new ConstantRandomSource(0.5f));
            for (float t = 0f; t < 10f; t += Dt) d.Step(Dt, 1, false, GameMode.Normal);
            Assert.Greater(d.WaveCount, 0);
            d.Reset();
            Assert.AreEqual(0, d.WaveCount);
        }

        [Test]
        public void PickPattern_RespectsTheLevel()
        {
            var d = new SpawnDirector(new DeterministicRandomSource(17));
            for (int i = 0; i < 200; i++)
            {
                var p = d.PickPattern(1);
                Assert.LessOrEqual(p.MinLevel, 1, p.Name + " はレベル1で出ない編隊");
            }
        }

        [Test]
        public void PickPattern_UsesTheWholeLibraryAtHighLevel()
        {
            var d = new SpawnDirector(new DeterministicRandomSource(23));
            var seen = new HashSet<string>();
            for (int i = 0; i < 600; i++) seen.Add(d.PickPattern(9).Name);
            Assert.AreEqual(PatternLibrary.All.Length, seen.Count, "高レベルでは全編隊が出うる");
        }

        [Test]
        public void BuildWave_CreatesOneEnemyPerSlot()
        {
            var d = new SpawnDirector(new DeterministicRandomSource(5));
            var pattern = PatternLibrary.Find("VEE");
            var wave = d.BuildWave(pattern, 3, Vector3.zero, Quaternion.identity, FlightStyle.Depth);

            Assert.AreEqual(pattern.Count, wave.Count);
            Assert.AreEqual(pattern.Count, d.SpawnCount);
        }

        [Test]
        public void BuildWave_KeepsTheFormationShape()
        {
            var d = new SpawnDirector(new ConstantRandomSource(0.5f));
            var pattern = PatternLibrary.Find("LINE");
            var wave = d.BuildWave(pattern, 1, Vector3.zero, Quaternion.identity, FlightStyle.Depth);

            // 横一列なので、x が広がっていて y はほぼ揃っている
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var s in wave)
            {
                minX = Mathf.Min(minX, s.Info.Position.x);
                maxX = Mathf.Max(maxX, s.Info.Position.x);
                minY = Mathf.Min(minY, s.Info.Position.y);
                maxY = Mathf.Max(maxY, s.Info.Position.y);
            }
            Assert.Greater(maxX - minX, 200f, "横に広がっている");
            Assert.Less(maxY - minY, 20f, "高さは揃っている");
        }

        [Test]
        public void BuildWave_SpawnsAheadOfThePlayer()
        {
            var d = new SpawnDirector(new DeterministicRandomSource(11));
            Vector3 player = new Vector3(0f, 0f, 4000f);
            var wave = d.BuildWave(PatternLibrary.Find("WALL"), 3, player, Quaternion.identity, FlightStyle.Depth);

            foreach (var s in wave)
            {
                Assert.Greater(s.Info.Position.z, player.z + 500f, "十分に奥から出てくる");
            }
        }

        [Test]
        public void BuildWave_FollowsTheShipInFieldStyle()
        {
            var d = new SpawnDirector(new ConstantRandomSource(0.5f));
            // 右を向いている自機の「正面」に編隊が並ぶ
            var wave = d.BuildWave(PatternLibrary.Find("SINGLE"), 1, Vector3.zero,
                Quaternion.Euler(0f, 90f, 0f), FlightStyle.Field);

            Assert.AreEqual(1, wave.Count);
            Assert.Greater(wave[0].Info.Position.x, 500f, "機首の向き(+X)側に出る");
        }

        [Test]
        public void BuildWave_StaggersDelayedSlots()
        {
            var d = new SpawnDirector(new ConstantRandomSource(0.5f));
            var wave = d.BuildWave(PatternLibrary.Find("COLUMN"), 1, Vector3.zero,
                Quaternion.identity, FlightStyle.Depth);

            bool sawDelay = false;
            foreach (var s in wave)
            {
                if (s.Delay > 0f) sawDelay = true;
            }
            Assert.IsTrue(sawDelay, "時間差で出てくる機体がある");
        }

        [Test]
        public void DelayedSlots_KeepTheSpawnDistance()
        {
            var d = new SpawnDirector(new ConstantRandomSource(0.5f));
            var wave = d.BuildWave(PatternLibrary.Find("COLUMN"), 1, Vector3.zero,
                Quaternion.identity, FlightStyle.Depth);

            // 遅れて出る機体ほど奥に置かれる(その間に自機が前進するため)
            Assert.Greater(wave[wave.Count - 1].Info.Position.z, wave[0].Info.Position.z);
        }

        [Test]
        public void SpawnInfo_MatchesTheDifficulty()
        {
            var d = new SpawnDirector(new DeterministicRandomSource(5));
            var info = d.PickInfo(7, Vector3.zero, Vector3.forward);

            Assert.That(info.Size, Is.InRange(Tuning.EnemySizeMin, Tuning.EnemySizeMin + Tuning.EnemySizeRange));
            Assert.AreEqual(DifficultyCurve.EnemyHp(info.Size, info.Kind, 7), info.Hp);
            Assert.Greater(info.CruiseSpeed, 0f);
            Assert.GreaterOrEqual(info.FireTimer, Tuning.EnemyFirstShotDelay, "湧いた直後は撃たない");
        }

        [Test]
        public void SpawnPosition_IsAtSpawnDistance()
        {
            var d = new SpawnDirector(new DeterministicRandomSource(7));
            for (int i = 0; i < 20; i++)
            {
                Vector3 p = d.PickPosition(Vector3.zero, Vector3.forward);
                Assert.That(p.magnitude, Is.InRange(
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
                Assert.LessOrEqual(d.PickPosition(edge, Vector3.forward).magnitude, Tuning.ArenaRadius + 0.01f);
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
        public void LargeFlag_MatchesSize()
        {
            var info = new EnemySpawnInfo { Size = Tuning.EnemyLargeSize + 1f };
            Assert.IsTrue(info.IsLarge);
            info.Size = Tuning.EnemyLargeSize - 1f;
            Assert.IsFalse(info.IsLarge);
        }
    }
}
