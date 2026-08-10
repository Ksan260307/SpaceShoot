using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GravityZero.Tests
{
    /// <summary>
    /// オブジェクトプールと、当たり判定が読む位置の写し。
    /// どちらも毎フレーム数千回まわるところなので、数え間違いは即バグになる。
    /// </summary>
    public class PoolTests
    {
        private sealed class DummyActor : PooledActor
        {
            public int SpawnCount;
            public int DespawnCount;
            public override void OnSpawned() => SpawnCount++;
            public override void OnDespawned() => DespawnCount++;
        }

        private readonly List<GameObject> _created = new List<GameObject>();

        private ActorPool<DummyActor> MakePool(int capacity)
        {
            return new ActorPool<DummyActor>(() =>
            {
                var go = new GameObject("Dummy");
                _created.Add(go);
                return go.AddComponent<DummyActor>();
            }, capacity);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _created)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
            _created.Clear();
        }

        [Test]
        public void ActiveCountFollowsGetAndRelease()
        {
            var pool = MakePool(8);
            Assert.AreEqual(0, pool.ActiveCount);

            var a = pool.Get();
            var b = pool.Get();
            Assert.AreEqual(2, pool.ActiveCount);

            pool.Release(a);
            Assert.AreEqual(1, pool.ActiveCount);

            // 二重返却で数がずれない
            pool.Release(a);
            Assert.AreEqual(1, pool.ActiveCount);

            pool.Release(b);
            Assert.AreEqual(0, pool.ActiveCount);
        }

        [Test]
        public void ReleaseAllClearsEverything()
        {
            var pool = MakePool(8);
            for (int i = 0; i < 5; i++) pool.Get();
            Assert.AreEqual(5, pool.ActiveCount);

            pool.ReleaseAll();
            Assert.AreEqual(0, pool.ActiveCount);
            Assert.AreEqual(5, pool.PoolSize, "実体は使い回される");

            Assert.IsNotNull(pool.Get(), "返却後はまた取り出せる");
        }

        [Test]
        public void CapacityIsRespected()
        {
            var pool = MakePool(3);
            Assert.IsNotNull(pool.Get());
            Assert.IsNotNull(pool.Get());
            Assert.IsNotNull(pool.Get());
            Assert.IsNull(pool.Get(), "上限に達したら null");
            Assert.AreEqual(3, pool.ActiveCount);
        }

        [Test]
        public void ReuseCyclesThroughTheWholePool()
        {
            // 空きを探す位置を持ち回るようにしたので、
            // 「取り出してすぐ返す」を繰り返しても実体が増えないことを確かめる
            var pool = MakePool(16);
            for (int i = 0; i < 100; i++)
            {
                var item = pool.Get();
                Assert.IsNotNull(item);
                pool.Release(item);
            }
            Assert.AreEqual(1, pool.PoolSize, "使い回せているなら実体は1つで足りる");
            Assert.AreEqual(0, pool.ActiveCount);
        }

        [Test]
        public void SpawnAndDespawnCallbacksFire()
        {
            var pool = MakePool(4);
            var item = pool.Get();
            Assert.AreEqual(1, item.SpawnCount);
            Assert.IsTrue(item.gameObject.activeSelf);

            pool.Release(item);
            Assert.AreEqual(1, item.DespawnCount);
            Assert.IsFalse(item.gameObject.activeSelf);
        }

        [Test]
        public void ItemsCanBeWalkedByIndex()
        {
            var pool = MakePool(8);
            var a = pool.Get();
            pool.Get();
            pool.Release(a);

            int active = 0;
            var items = pool.Items;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].IsActive) active++;
            }
            Assert.AreEqual(pool.ActiveCount, active, "添字ループの結果と数え上げが一致する");
        }

        // ---------- 位置の写し ----------

        [Test]
        public void ProjectileKeepsItsPositionInSyncWithTheTransform()
        {
            var go = new GameObject("Shot");
            _created.Add(go);
            var shot = go.AddComponent<Projectile>();

            shot.Launch(new Vector3(10f, 0f, 0f), new Vector3(0f, 0f, 100f), 1f, 5f);
            Assert.AreEqual(new Vector3(10f, 0f, 0f), shot.Position);

            shot.Step(0.5f);
            Assert.AreEqual(new Vector3(10f, 0f, 50f), shot.Position);
            Assert.AreEqual(shot.transform.position, shot.Position, "Transform と食い違わない");
        }

        [Test]
        public void MeteorKeepsItsPositionInSyncWithTheTransform()
        {
            var go = new GameObject("Meteor");
            _created.Add(go);
            var meteor = go.AddComponent<MeteorActor>();

            meteor.Place(new Vector3(0f, 5f, 0f), 20f, new DeterministicRandomSource(7));
            Assert.AreEqual(new Vector3(0f, 5f, 0f), meteor.Position);

            meteor.Drift = new Vector3(10f, 0f, 0f);
            meteor.Step(1f);
            Assert.AreEqual(new Vector3(10f, 5f, 0f), meteor.Position);
            Assert.AreEqual(meteor.transform.position, meteor.Position);
        }
    }
}
