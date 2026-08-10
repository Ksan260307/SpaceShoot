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
        private int _activeCount;
        /// <summary>次に空きを探し始める位置。毎回先頭から走査しないための目印。</summary>
        private int _cursor;

        public ActorPool(Func<T> factory, int capacity)
        {
            _factory = factory;
            _capacity = Mathf.Max(1, capacity);
        }

        public int Capacity => _capacity;

        /// <summary>
        /// 生成済みの全要素(使用中とは限らない)。
        /// 当たり判定など毎フレーム回るところは、ラムダを渡す <see cref="ForEachActive"/> ではなく
        /// これを添字で回してゴミを出さないようにする。
        /// </summary>
        public IReadOnlyList<T> Items => _items;

        /// <summary>生成済みの数(= Items.Count)。</summary>
        public int PoolSize => _items.Count;

        /// <summary>使用中の数。毎フレーム参照するので数え直さず持ち回る。</summary>
        public int ActiveCount => _activeCount;

        /// <summary>空きを1つ取り出す。空きが無ければ null。</summary>
        public T Get()
        {
            int count = _items.Count;
            for (int n = 0; n < count; n++)
            {
                int i = _cursor + n;
                if (i >= count) i -= count;
                if (_items[i].IsActive) continue;

                _cursor = i + 1;
                var reused = _items[i];
                reused.IsActive = true;
                _activeCount++;
                reused.gameObject.SetActive(true);
                reused.OnSpawned();
                return reused;
            }

            if (count >= _capacity) return null;

            var created = _factory();
            if (created == null) return null;
            _items.Add(created);
            created.IsActive = true;
            _activeCount++;
            created.gameObject.SetActive(true);
            created.OnSpawned();
            return created;
        }

        public void Release(T item)
        {
            if (item == null || !item.IsActive) return;
            item.IsActive = false;
            _activeCount--;
            item.OnDespawned();
            if (item != null && item.gameObject != null) item.gameObject.SetActive(false);
        }

        public void ReleaseAll()
        {
            for (int i = 0; i < _items.Count; i++) Release(_items[i]);
            _activeCount = 0;
            _cursor = 0;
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
