using System;
using System.Collections.Generic;
using UnityEngine;

namespace GravityZero
{
    /// <summary>プールで管理されるオブジェクトの共通処理。</summary>
    public abstract class PooledActor : MonoBehaviour
    {
        /// <summary>使用中か。</summary>
        public bool IsActive { get; internal set; }

        /// <summary>取り出された直後に呼ばれる。</summary>
        public virtual void OnSpawned() { }

        /// <summary>返却された直後に呼ばれる。</summary>
        public virtual void OnDespawned() { }
    }

    /// <summary>
    /// 固定長のオブジェクトプール。毎フレームの生成/破棄によるGC負荷を避ける
    /// (元作の ObjectPool と同じ役割)。上限に達したら null を返す。
    /// </summary>
    public sealed class ActorPool<T> where T : PooledActor
    {
        private readonly List<T> _items = new List<T>();
        private readonly Func<T> _factory;
        private readonly int _capacity;

        public ActorPool(Func<T> factory, int capacity)
        {
            _factory = factory;
            _capacity = Mathf.Max(1, capacity);
        }

        public int Capacity => _capacity;
        public IReadOnlyList<T> Items => _items;

        public int ActiveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _items.Count; i++) if (_items[i].IsActive) n++;
                return n;
            }
        }

        /// <summary>空きを1つ取り出す。空きが無ければ null。</summary>
        public T Get()
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (!_items[i].IsActive)
                {
                    var reused = _items[i];
                    reused.IsActive = true;
                    reused.gameObject.SetActive(true);
                    reused.OnSpawned();
                    return reused;
                }
            }

            if (_items.Count >= _capacity) return null;

            var created = _factory();
            if (created == null) return null;
            _items.Add(created);
            created.IsActive = true;
            created.gameObject.SetActive(true);
            created.OnSpawned();
            return created;
        }

        public void Release(T item)
        {
            if (item == null || !item.IsActive) return;
            item.IsActive = false;
            item.OnDespawned();
            if (item != null && item.gameObject != null) item.gameObject.SetActive(false);
        }

        public void ReleaseAll()
        {
            for (int i = 0; i < _items.Count; i++) Release(_items[i]);
        }

        /// <summary>使用中のものだけを列挙する(列挙中の返却に耐える)。</summary>
        public void ForEachActive(Action<T> action)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                var item = _items[i];
                if (item != null && item.IsActive) action(item);
            }
        }
    }
}
