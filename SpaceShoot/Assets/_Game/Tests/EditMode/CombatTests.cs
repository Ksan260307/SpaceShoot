using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GravityZero.Tests
{
    /// <summary>テスト用のロックオン対象。</summary>
    internal sealed class FakeTarget : ILockTarget
    {
        public Vector3 Position;
        public bool Alive = true;
        public Vector3 TargetPosition => Position;
        public bool IsAlive => Alive;
        public bool IsLocked { get; set; }

        public FakeTarget(Vector3 position) { Position = position; }
    }

    /// <summary>主砲(連射間隔とショット進化)。</summary>
    public class MainGunTests
    {
        private const float Dt = 1f / 120f;

        [Test]
        public void FirstShot_FiresImmediately()
        {
            var gun = new MainGun();
            Assert.IsTrue(gun.TryFire(Dt, true, true, FlightModes.Get(1)));
        }

        [Test]
        public void Shots_RespectFireInterval()
        {
            var gun = new MainGun();
            var mode = FlightModes.Get(1);
            Assert.IsTrue(gun.TryFire(Dt, true, true, mode));

            int shots = 0;
            for (float t = 0f; t < 1f; t += Dt)
            {
                if (gun.TryFire(Dt, true, true, mode)) shots++;
            }
            // 1秒 / 0.095秒 ≒ 10発
            Assert.That(shots, Is.InRange(8, 12));
        }

        [Test]
        public void LightMode_FiresFasterThanHeavy()
        {
            int light = CountShots(FlightModes.Get(0));
            int heavy = CountShots(FlightModes.Get(2));
            Assert.Greater(light, heavy, "軽量は連射が速い");
        }

        private static int CountShots(FlightModeDef mode)
        {
            var gun = new MainGun();
            int shots = 0;
            for (float t = 0f; t < 1f; t += Dt)
            {
                if (gun.TryFire(Dt, true, true, mode)) shots++;
            }
            return shots;
        }

        [Test]
        public void NotPressed_DoesNotFire()
        {
            var gun = new MainGun();
            Assert.IsFalse(gun.TryFire(Dt, false, true, FlightModes.Get(1)));
        }

        [Test]
        public void Disallowed_DoesNotFire()
        {
            var gun = new MainGun();
            Assert.IsFalse(gun.TryFire(Dt, true, false, FlightModes.Get(1)), "硬直中は撃てない");
        }

        [Test]
        public void Offsets_GrowWithShotLevel()
        {
            Assert.AreEqual(1, MainGun.Offsets(1).Length);
            Assert.AreEqual(2, MainGun.Offsets(2).Length);
            Assert.AreEqual(3, MainGun.Offsets(3).Length);
            Assert.AreEqual(0f, MainGun.Offsets(1)[0]);
        }

        [Test]
        public void TripleOffsets_AreSymmetric()
        {
            var o = MainGun.Offsets(3);
            Assert.AreEqual(-o[2], o[0]);
            Assert.AreEqual(0f, o[1]);
        }
    }

    /// <summary>一斉ロックオンと固定24本の追尾レーザー。</summary>
    public class LockOnTests
    {
        private LockOnController _lock;
        private const float Dt = 1f / 60f;

        [SetUp]
        public void SetUp()
        {
            _lock = new LockOnController();
        }

        private List<ILockTarget> Targets(params Vector3[] positions)
        {
            var list = new List<ILockTarget>();
            foreach (var p in positions) list.Add(new FakeTarget(p));
            return list;
        }

        [Test]
        public void LockRange_GrowsWhileHeld()
        {
            var targets = Targets();
            _lock.Step(Dt, true, Vector3.zero, Vector3.forward, targets);
            float first = _lock.LockRange;
            _lock.Step(Dt, true, Vector3.zero, Vector3.forward, targets);
            Assert.Greater(_lock.LockRange, first);
        }

        [Test]
        public void LockRange_IsCapped()
        {
            var targets = Targets();
            for (int i = 0; i < 300; i++) _lock.Step(Dt, true, Vector3.zero, Vector3.forward, targets);
            Assert.AreEqual(Tuning.LockRangeMax, _lock.LockRange);
        }

        [Test]
        public void TargetsInFrontCone_GetLocked()
        {
            var targets = Targets(new Vector3(0f, 0f, 300f));
            for (int i = 0; i < 60; i++) _lock.Step(Dt, true, Vector3.zero, Vector3.forward, targets);
            Assert.AreEqual(1, _lock.LockedCount);
            Assert.IsTrue(targets[0].IsLocked);
        }

        [Test]
        public void TargetsBehind_AreNotLocked()
        {
            var targets = Targets(new Vector3(0f, 0f, -300f));
            for (int i = 0; i < 60; i++) _lock.Step(Dt, true, Vector3.zero, Vector3.forward, targets);
            Assert.AreEqual(0, _lock.LockedCount);
        }

        [Test]
        public void TargetsOutsideCone_AreNotLocked()
        {
            // 前方45度より外(cos < 0.75)
            var targets = Targets(new Vector3(300f, 0f, 200f));
            for (int i = 0; i < 60; i++) _lock.Step(Dt, true, Vector3.zero, Vector3.forward, targets);
            Assert.AreEqual(0, _lock.LockedCount);
        }

        [Test]
        public void TargetsBeyondRange_AreNotLockedYet()
        {
            var targets = Targets(new Vector3(0f, 0f, 900f));
            _lock.Step(Dt, true, Vector3.zero, Vector3.forward, targets);
            Assert.AreEqual(0, _lock.LockedCount, "射程が伸びきる前は捕捉できない");
        }

        [Test]
        public void LockCount_IsCappedAtMaxLocks()
        {
            var list = new List<ILockTarget>();
            for (int i = 0; i < Tuning.MaxLocks + 10; i++)
            {
                list.Add(new FakeTarget(new Vector3(i * 2f, 0f, 400f)));
            }
            for (int i = 0; i < 60; i++) _lock.Step(Dt, true, Vector3.zero, Vector3.forward, list);
            Assert.AreEqual(Tuning.MaxLocks, _lock.LockedCount);
        }

        [Test]
        public void Release_FiresFixedVolleyCount()
        {
            var targets = Targets(new Vector3(0f, 0f, 300f));
            for (int i = 0; i < 60; i++) _lock.Step(Dt, true, Vector3.zero, Vector3.forward, targets);
            var volley = _lock.Step(Dt, false, Vector3.zero, Vector3.forward, targets);
            Assert.AreEqual(Tuning.VolleyCount, volley.Length, "ロック数に関わらず固定24本");
        }

        [Test]
        public void Release_DistributesShotsAcrossTargets()
        {
            var targets = Targets(
                new Vector3(0f, 0f, 300f), new Vector3(30f, 0f, 300f), new Vector3(-30f, 0f, 300f));
            for (int i = 0; i < 60; i++) _lock.Step(Dt, true, Vector3.zero, Vector3.forward, targets);
            var volley = _lock.Step(Dt, false, Vector3.zero, Vector3.forward, targets);

            var counts = new Dictionary<ILockTarget, int>();
            foreach (var s in volley)
            {
                counts.TryGetValue(s.Target, out int c);
                counts[s.Target] = c + 1;
            }
            Assert.AreEqual(3, counts.Count);
            foreach (var kv in counts) Assert.AreEqual(Tuning.VolleyCount / 3, kv.Value);
        }

        [Test]
        public void Release_SpreadsShotsAroundACircle()
        {
            var targets = Targets(new Vector3(0f, 0f, 300f));
            for (int i = 0; i < 60; i++) _lock.Step(Dt, true, Vector3.zero, Vector3.forward, targets);
            var volley = _lock.Step(Dt, false, Vector3.zero, Vector3.forward, targets);

            Assert.AreEqual(0f, volley[0].Angle);
            Assert.That(volley[Tuning.VolleyCount / 2].Angle, Is.EqualTo(Mathf.PI).Within(0.01f));
        }

        [Test]
        public void Release_WithoutLocks_FiresNothing()
        {
            var targets = Targets();
            _lock.Step(Dt, true, Vector3.zero, Vector3.forward, targets);
            var volley = _lock.Step(Dt, false, Vector3.zero, Vector3.forward, targets);
            Assert.AreEqual(0, volley.Length);
        }

        [Test]
        public void Release_ClearsLockState()
        {
            var targets = Targets(new Vector3(0f, 0f, 300f));
            for (int i = 0; i < 60; i++) _lock.Step(Dt, true, Vector3.zero, Vector3.forward, targets);
            _lock.Step(Dt, false, Vector3.zero, Vector3.forward, targets);
            Assert.AreEqual(0, _lock.LockedCount);
            Assert.AreEqual(0f, _lock.LockRange);
            Assert.IsFalse(targets[0].IsLocked);
        }

        [Test]
        public void DeadTargets_AreDroppedFromTheVolley()
        {
            var targets = Targets(new Vector3(0f, 0f, 300f), new Vector3(20f, 0f, 300f));
            for (int i = 0; i < 60; i++) _lock.Step(Dt, true, Vector3.zero, Vector3.forward, targets);
            ((FakeTarget)targets[0]).Alive = false;

            var volley = _lock.Step(Dt, false, Vector3.zero, Vector3.forward, targets);
            foreach (var s in volley) Assert.AreSame(targets[1], s.Target);
        }

        [Test]
        public void Remove_UnlocksTarget()
        {
            var targets = Targets(new Vector3(0f, 0f, 300f));
            for (int i = 0; i < 60; i++) _lock.Step(Dt, true, Vector3.zero, Vector3.forward, targets);
            _lock.Remove(targets[0]);
            Assert.AreEqual(0, _lock.LockedCount);
            Assert.IsFalse(targets[0].IsLocked);
        }

        [Test]
        public void VolleyVelocity_LeavesInARing()
        {
            Vector3 a = LockOnController.VolleyLaunchVelocity(Quaternion.identity, Vector3.zero, 0f);
            Vector3 b = LockOnController.VolleyLaunchVelocity(Quaternion.identity, Vector3.zero, Mathf.PI);
            Assert.Greater(a.x, 0f);
            Assert.Less(b.x, 0f);
            Assert.Greater(a.z, 0f, "前方へも進む");
            Assert.That(a.magnitude, Is.EqualTo(b.magnitude).Within(0.01f));
        }

        [Test]
        public void VolleyVelocity_FollowsShipRotation()
        {
            var rot = Quaternion.Euler(0f, 90f, 0f);
            Vector3 v = LockOnController.VolleyLaunchVelocity(rot, Vector3.zero, 0f);
            Assert.Greater(v.x, 0f, "機体の前方(+X)側へ出る");
        }
    }

    /// <summary>サブ武器の状態遷移。</summary>
    public class SubWeaponTests
    {
        private SubWeaponController _sub;
        private const float Dt = 1f / 60f;

        [SetUp]
        public void SetUp()
        {
            _sub = new SubWeaponController();
            _sub.Reset();
        }

        [Test]
        public void StartsWithNoWeapon()
        {
            Assert.IsFalse(_sub.HasWeapon);
            Assert.IsFalse(_sub.Step(Dt, true, false).AnyFired);
        }

        [Test]
        public void Equip_ReplacesWeaponAndClearsCooldown()
        {
            _sub.Equip(SubWeaponType.Comet);
            _sub.Step(Dt, true, false);
            Assert.Greater(_sub.Cooldown, 0f);

            _sub.Equip(SubWeaponType.Missile);
            Assert.AreEqual(SubWeaponType.Missile, _sub.Equipped);
            Assert.AreEqual(0f, _sub.Cooldown);
        }

        [Test]
        public void Comet_FiresAndEntersCooldown()
        {
            _sub.Equip(SubWeaponType.Comet);
            Assert.IsTrue(_sub.Step(Dt, true, false).FiredComet);
            Assert.IsFalse(_sub.Step(Dt, true, false).FiredComet, "クールタイム中は撃てない");
        }

        [Test]
        public void Comet_CanFireAgainAfterCooldown()
        {
            _sub.Equip(SubWeaponType.Comet);
            _sub.Step(Dt, true, false);
            for (float t = 0f; t < 1.1f; t += Dt) _sub.Step(Dt, false, false);
            Assert.IsTrue(_sub.Step(Dt, true, false).FiredComet);
        }

        [Test]
        public void Missile_HasLongCooldown()
        {
            _sub.Equip(SubWeaponType.Missile);
            Assert.IsTrue(_sub.Step(Dt, true, false).FiredMissiles);
            Assert.That(_sub.Cooldown, Is.EqualTo(10f).Within(0.1f));
        }

        [Test]
        public void GravityWell_OnlyOneAtATime()
        {
            _sub.Equip(SubWeaponType.Gravity);
            Assert.IsTrue(_sub.Step(Dt, true, false).FiredWell);

            _sub.Reset();
            _sub.Equip(SubWeaponType.Gravity);
            _sub.WellActive = true;
            Assert.IsFalse(_sub.Step(Dt, true, false).FiredWell, "既に出ていれば射出できない");
        }

        [Test]
        public void Frozen_BlocksFiring()
        {
            _sub.Equip(SubWeaponType.Comet);
            Assert.IsFalse(_sub.Step(Dt, true, true).FiredComet);
        }

        [Test]
        public void Halberd_StartsAndStopsBeam()
        {
            _sub.Equip(SubWeaponType.Halberd);
            Assert.IsTrue(_sub.Step(Dt, true, false).BeamStarted);
            Assert.IsTrue(_sub.BeamActive);

            Assert.IsTrue(_sub.Step(Dt, false, false).BeamStopped);
            Assert.IsFalse(_sub.BeamActive);
        }

        [Test]
        public void Halberd_StopsAutomaticallyAfterMaxDuration()
        {
            _sub.Equip(SubWeaponType.Halberd);
            _sub.Step(Dt, true, false);
            for (float t = 0f; t < Tuning.BeamMaxDuration + 0.2f; t += Dt) _sub.Step(Dt, true, false);
            Assert.IsFalse(_sub.BeamActive, "5秒で自動停止する");
        }

        [Test]
        public void Halberd_CooldownIsProportionalToUsage()
        {
            _sub.Equip(SubWeaponType.Halberd);
            _sub.Step(Dt, true, false);
            for (float t = 0f; t < 0.3f; t += Dt) _sub.Step(Dt, true, false);
            _sub.Step(Dt, false, false);
            float shortUse = _sub.Cooldown;
            Assert.That(shortUse, Is.EqualTo(1f).Within(0.05f), "短く使えば最短1秒");

            _sub.Reset();
            _sub.Equip(SubWeaponType.Halberd);
            _sub.Step(Dt, true, false);
            for (float t = 0f; t < Tuning.BeamMaxDuration + 0.2f; t += Dt) _sub.Step(Dt, true, false);
            Assert.Greater(_sub.Cooldown, shortUse, "長く使うほどクールタイムが伸びる");
            Assert.LessOrEqual(_sub.Cooldown, SubWeapons.Get(SubWeaponType.Halberd).Cooldown + 0.001f);
        }

        [Test]
        public void Gauge_ShowsCooldownRecovery()
        {
            _sub.Equip(SubWeaponType.Comet);
            Assert.AreEqual(1f, _sub.GaugeRatio);
            _sub.Step(Dt, true, false);
            Assert.Less(_sub.GaugeRatio, 0.2f);
        }

        [Test]
        public void Gauge_ShowsBeamTimeRemaining()
        {
            _sub.Equip(SubWeaponType.Halberd);
            _sub.Step(Dt, true, false);
            for (float t = 0f; t < 2.5f; t += Dt) _sub.Step(Dt, true, false);
            Assert.That(_sub.GaugeRatio, Is.EqualTo(0.5f).Within(0.1f));
        }

        [Test]
        public void Gauge_IsZeroWithoutWeapon()
        {
            Assert.AreEqual(0f, _sub.GaugeRatio);
        }

        [Test]
        public void StopBeam_ForcesCooldown()
        {
            _sub.Equip(SubWeaponType.Halberd);
            _sub.Step(Dt, true, false);
            _sub.StopBeam();
            Assert.IsFalse(_sub.BeamActive);
            Assert.GreaterOrEqual(_sub.Cooldown, 1f);
        }

        [Test]
        public void SubWeaponDefinitions_AreComplete()
        {
            foreach (SubWeaponType t in new[]
            {
                SubWeaponType.Halberd, SubWeaponType.Comet, SubWeaponType.Missile, SubWeaponType.Gravity,
            })
            {
                var def = SubWeapons.Get(t);
                Assert.IsNotNull(def, t + " の定義がある");
                Assert.IsNotEmpty(def.Name);
                Assert.Greater(def.Cooldown, 0f);
            }
            Assert.IsNull(SubWeapons.Get(SubWeaponType.None));
        }

        [Test]
        public void ItemsMapToSubWeapons()
        {
            Assert.AreEqual(SubWeaponType.Halberd, SubWeapons.FromItem(ItemType.Halberd));
            Assert.AreEqual(SubWeaponType.Comet, SubWeapons.FromItem(ItemType.Comet));
            Assert.AreEqual(SubWeaponType.Missile, SubWeapons.FromItem(ItemType.Missile));
            Assert.AreEqual(SubWeaponType.Gravity, SubWeapons.FromItem(ItemType.Gravity));
            Assert.AreEqual(SubWeaponType.None, SubWeapons.FromItem(ItemType.Repair));
        }
    }

    /// <summary>グラビティウェル。</summary>
    public class GravityWellTests
    {
        private GravityWellModel _well;
        private const float Dt = 1f / 60f;

        [SetUp]
        public void SetUp()
        {
            _well = new GravityWellModel();
            _well.Reset();
        }

        [Test]
        public void Fire_TravelsForwardThenAnchors()
        {
            _well.Fire(Vector3.zero, Vector3.forward);
            Assert.IsTrue(_well.Active);
            Assert.IsFalse(_well.Anchored);

            for (float t = 0f; t < 3f && !_well.Anchored; t += Dt) _well.Step(Dt);
            Assert.IsTrue(_well.Anchored);
            Assert.That(_well.Position.z, Is.EqualTo(Tuning.WellTravelDistance).Within(0.01f));
        }

        [Test]
        public void Anchored_ExpiresAfterDuration()
        {
            _well.Fire(Vector3.zero, Vector3.forward);
            for (float t = 0f; t < 10f && _well.Active; t += Dt) _well.Step(Dt);
            Assert.IsFalse(_well.Active);
        }

        [Test]
        public void Expiry_IsReportedOnce()
        {
            _well.Fire(Vector3.zero, Vector3.forward);
            bool sawExpiry = false;
            for (float t = 0f; t < 10f; t += Dt)
            {
                _well.Step(Dt);
                if (_well.JustExpired) { sawExpiry = true; break; }
            }
            Assert.IsTrue(sawExpiry);
            _well.Step(Dt);
            Assert.IsFalse(_well.JustExpired);
        }

        [Test]
        public void Pull_OnlyWorksWhenAnchored()
        {
            _well.Fire(Vector3.zero, Vector3.forward);
            Assert.AreEqual(Vector3.zero, _well.PullDelta(new Vector3(10f, 0f, 0f), Dt));
        }

        [Test]
        public void Pull_DragsTargetsTowardTheCenter()
        {
            AnchorWell();
            Vector3 delta = _well.PullDelta(_well.Position + new Vector3(100f, 0f, 0f), Dt);
            Assert.Less(delta.x, 0f, "中心へ引き寄せる");
        }

        [Test]
        public void Pull_IsStrongerNearTheCenter()
        {
            AnchorWell();
            float near = _well.PullDelta(_well.Position + new Vector3(50f, 0f, 0f), Dt).magnitude;
            float far = _well.PullDelta(_well.Position + new Vector3(200f, 0f, 0f), Dt).magnitude;
            Assert.Greater(near, far);
        }

        [Test]
        public void Pull_DoesNothingBeyondRadius()
        {
            AnchorWell();
            Vector3 far = _well.Position + new Vector3(Tuning.WellPullRadius + 10f, 0f, 0f);
            Assert.AreEqual(Vector3.zero, _well.PullDelta(far, Dt));
        }

        [Test]
        public void DamageRadius_IsSmallerThanPullRadius()
        {
            AnchorWell();
            Assert.IsTrue(_well.IsInDamageRadius(_well.Position + new Vector3(30f, 0f, 0f)));
            Assert.IsFalse(_well.IsInDamageRadius(_well.Position + new Vector3(200f, 0f, 0f)));
        }

        [Test]
        public void EnemyShots_AreSwallowedNearTheWell()
        {
            AnchorWell();
            Assert.IsTrue(_well.EatsShotAt(_well.Position + new Vector3(100f, 0f, 0f)));
            Assert.IsFalse(_well.EatsShotAt(_well.Position + new Vector3(300f, 0f, 0f)));
        }

        [Test]
        public void Inactive_DoesNothing()
        {
            Assert.IsFalse(_well.IsInDamageRadius(Vector3.zero));
            Assert.IsFalse(_well.EatsShotAt(Vector3.zero));
            _well.Step(Dt);
            Assert.IsFalse(_well.Active);
        }

        [Test]
        public void Fire_UsesShipFacing()
        {
            _well.Fire(Vector3.zero, Vector3.right);
            for (float t = 0f; t < 3f && !_well.Anchored; t += Dt) _well.Step(Dt);
            Assert.That(_well.Position.x, Is.EqualTo(Tuning.WellTravelDistance).Within(0.01f));
        }

        private void AnchorWell()
        {
            _well.Fire(Vector3.zero, Vector3.forward);
            for (float t = 0f; t < 3f && !_well.Anchored; t += Dt) _well.Step(Dt);
        }
    }

    /// <summary>追尾の計算。</summary>
    public class HomingSolverTests
    {
        private const float Dt = 1f / 60f;

        [Test]
        public void Steering_KeepsSpeedConstant()
        {
            Vector3 v = new Vector3(0f, 0f, 500f);
            v = HomingSolver.Steer(v, Vector3.zero, new Vector3(300f, 0f, 300f), true, 500f, 8f, Dt);
            Assert.That(v.magnitude, Is.EqualTo(500f).Within(0.01f), "曲がっても失速しない");
        }

        [Test]
        public void Steering_TurnsTowardTheTarget()
        {
            Vector3 v = new Vector3(0f, 0f, 500f);
            for (int i = 0; i < 60; i++)
            {
                v = HomingSolver.Steer(v, Vector3.zero, new Vector3(500f, 0f, 0f), true, 500f, 8f, Dt);
            }
            Assert.Greater(v.x, v.z, "目標方向へ向き直る");
        }

        [Test]
        public void WithoutTarget_FliesStraight()
        {
            Vector3 v = new Vector3(0f, 0f, 500f);
            Vector3 after = HomingSolver.Steer(v, Vector3.zero, new Vector3(500f, 0f, 0f), false, 500f, 8f, Dt);
            Assert.That(after.z, Is.EqualTo(500f).Within(0.01f));
            Assert.That(after.x, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void FindNearest_PicksClosestLivingTarget()
        {
            var far = new FakeTarget(new Vector3(0f, 0f, 900f));
            var near = new FakeTarget(new Vector3(0f, 0f, 100f));
            var dead = new FakeTarget(new Vector3(0f, 0f, 10f)) { Alive = false };
            var list = new List<FakeTarget> { far, near, dead };

            Assert.AreSame(near, HomingSolver.FindNearest(Vector3.zero, list));
        }

        [Test]
        public void FindNearest_ReturnsNullWhenEmpty()
        {
            Assert.IsNull(HomingSolver.FindNearest(Vector3.zero, new List<FakeTarget>()));
            Assert.IsNull(HomingSolver.FindNearest<FakeTarget>(Vector3.zero, null));
        }

        [Test]
        public void FindNearestInFront_IgnoresTargetsBehind()
        {
            var behind = new FakeTarget(new Vector3(0f, 0f, -50f));
            var front = new FakeTarget(new Vector3(0f, 0f, 400f));
            var list = new List<FakeTarget> { behind, front };

            Assert.AreSame(front, HomingSolver.FindNearestInFront(Vector3.zero, Vector3.forward, list, 0.2f));
        }
    }

    /// <summary>自機の耐久とモードごとの装甲。</summary>
    public class PlayerVitalsTests
    {
        private PlayerVitals _vitals;
        private static readonly FlightModeDef Light = FlightModes.Get(0);
        private static readonly FlightModeDef Standard = FlightModes.Get(1);
        private static readonly FlightModeDef Heavy = FlightModes.Get(2);

        [SetUp]
        public void SetUp()
        {
            _vitals = new PlayerVitals();
            _vitals.Reset();
        }

        [Test]
        public void StartsAtFullHp()
        {
            Assert.AreEqual(Tuning.PlayerMaxHp, _vitals.Hp);
            Assert.AreEqual(1f, _vitals.Ratio);
            Assert.IsFalse(_vitals.IsDead);
        }

        [Test]
        public void Damage_UsesModeArmour()
        {
            _vitals.TakeDamage(10f, Standard, GameMode.Normal);
            Assert.That(_vitals.Hp, Is.EqualTo(90f).Within(0.01f));

            _vitals.Reset();
            _vitals.TakeDamage(10f, Light, GameMode.Normal);
            Assert.That(_vitals.Hp, Is.EqualTo(84f).Within(0.01f), "軽量は1.6倍のダメージ");

            _vitals.Reset();
            _vitals.TakeDamage(10f, Heavy, GameMode.Normal);
            Assert.That(_vitals.Hp, Is.EqualTo(95f).Within(0.01f), "重装は0.5倍のダメージ");
        }

        [Test]
        public void Damage_IsIgnoredWhileInvincible()
        {
            var r = _vitals.TakeDamage(25f, Standard, GameMode.Normal, invincible: true);
            Assert.IsTrue(r.Ignored);
            Assert.AreEqual(Tuning.PlayerMaxHp, _vitals.Hp);
        }

        [Test]
        public void Damage_IsIgnoredInChallengeAndFreeFlight()
        {
            Assert.IsTrue(_vitals.TakeDamage(25f, Standard, GameMode.Challenge).Ignored);
            Assert.IsTrue(_vitals.TakeDamage(25f, Standard, GameMode.Free).Ignored);
            Assert.AreEqual(Tuning.PlayerMaxHp, _vitals.Hp);
        }

        [Test]
        public void GodMode_BlocksDamage()
        {
            Assert.IsTrue(_vitals.TakeDamage(999f, Standard, GameMode.Normal, god: true).Ignored);
        }

        [Test]
        public void FatalDamage_IsReported()
        {
            var r = _vitals.TakeDamage(500f, Standard, GameMode.Normal);
            Assert.IsTrue(r.Fatal);
            Assert.IsTrue(_vitals.IsDead);
            Assert.AreEqual(0f, _vitals.Hp, "耐久は0未満にならない");
        }

        [Test]
        public void Heal_IsCappedAtMax()
        {
            _vitals.TakeDamage(10f, Standard, GameMode.Normal);
            _vitals.Heal(Tuning.RepairHeal);
            Assert.AreEqual(Tuning.PlayerMaxHp, _vitals.Hp);
        }

        [Test]
        public void Heal_RestoresPartialHp()
        {
            _vitals.TakeDamage(50f, Standard, GameMode.Normal);
            _vitals.Heal(Tuning.RepairHeal);
            Assert.AreEqual(80f, _vitals.Hp);
        }
    }
}
