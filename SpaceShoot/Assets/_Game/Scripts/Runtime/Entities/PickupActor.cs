using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// ドロップアイテム。近づくと自機へ吸い寄せられるので取り逃しにくい。
    /// </summary>
    public sealed class PickupActor : PooledActor
    {
        public ItemType Type;
        public Vector3 Velocity;
        public float Life;

        private MeshRenderer _renderer;

        private void Awake()
        {
            _renderer = GetComponentInChildren<MeshRenderer>();
        }

        public void Setup(ItemType type, Vector3 position, Vector3 velocity, Material material)
        {
            Type = type;
            Velocity = velocity;
            Life = Tuning.ItemLifetime;
            transform.position = position;
            if (_renderer == null) _renderer = GetComponentInChildren<MeshRenderer>();
            if (_renderer != null && material != null) _renderer.sharedMaterial = material;
        }

        /// <summary>1フレーム進める。取得されたら true を返す。</summary>
        public bool Step(float dt, Vector3 playerPosition, out bool expired)
        {
            Vector3 delta = playerPosition - transform.position;
            float dist = delta.magnitude;

            if (dist < Tuning.ItemMagnetRange && dist > 1e-3f)
            {
                // 近いほど強く吸い寄せる
                float pull = (1f - dist / Tuning.ItemMagnetRange) * Tuning.ItemMagnetAccel;
                Velocity += delta / dist * (pull * dt);
            }

            Velocity *= Mathf.Max(0f, 1f - dt * 0.8f);
            transform.position += Velocity * dt;
            transform.Rotate(new Vector3(0f, 120f, 40f) * dt, Space.Self);

            Life -= dt;
            expired = Life <= 0f;
            return dist < Tuning.ItemPickupRadius;
        }
    }
}
