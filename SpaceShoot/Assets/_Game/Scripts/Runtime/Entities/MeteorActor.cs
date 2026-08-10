using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 漂う隕石。ショットやサブ武器で破壊でき、まれにアイテムが埋まっている。
    /// 壊れても景観が途切れないよう、別の場所へ再配置される。
    /// </summary>
    public sealed class MeteorActor : MonoBehaviour
    {
        public float Hp;
        public float Size = 20f;
        public Vector3 Drift;
        public Vector3 Spin;

        public float HitRadius => Size + 8f;
        public float ProjectileRadius => Size + 12f;

        /// <summary>いまの位置の写し(当たり判定から何度も読むため)。</summary>
        public Vector3 Position { get; private set; }

        private Transform _model;

        private void Awake()
        {
            var r = GetComponentInChildren<MeshRenderer>();
            _model = r != null ? r.transform : transform;
        }

        public void Place(Vector3 position, float size, IRandomSource rng)
        {
            Size = size;
            Hp = 1f + Mathf.Floor(size / 12f);
            Position = position;
            transform.position = position;
            transform.rotation = Quaternion.Euler(rng.Value01() * 360f, rng.Value01() * 360f, rng.Value01() * 360f);
            Drift = rng.OnUnitSphere() * (rng.Value01() * 18f + 4f);
            Spin = new Vector3(rng.Signed(), rng.Signed(), rng.Signed()) * 12f;
            if (_model == null)
            {
                var r = GetComponentInChildren<MeshRenderer>();
                _model = r != null ? r.transform : transform;
            }
            if (_model != null) _model.localScale = Vector3.one * size;
        }

        public void Step(float dt)
        {
            Position += Drift * dt;
            transform.position = Position;
            transform.Rotate(Spin * dt, Space.Self);
        }

        /// <summary>ダメージを与える。壊れたら true。</summary>
        public bool TakeDamage(float amount)
        {
            Hp -= amount;
            return Hp <= 0f;
        }

        /// <summary>自機から離れた位置へ再配置する。奥行型では奥から流れ直す。</summary>
        public void Respawn(Vector3 playerPosition, IRandomSource rng, FlightStyle style = FlightStyle.Field)
        {
            Vector3 pos;
            if (style == FlightStyle.Depth)
            {
                pos = new Vector3(
                    rng.Signed() * 900f,
                    rng.Signed() * 550f,
                    playerPosition.z + 1400f + rng.Value01() * 300f);
            }
            else
            {
                Vector3 dir = rng.OnUnitSphere();
                float dist = Tuning.SpawnDistance + rng.Value01() * 600f;
                pos = playerPosition + dir * dist;
                float r = pos.magnitude;
                if (r > Tuning.MeteorFieldRadius && r > 1e-4f) pos = pos / r * Tuning.MeteorFieldRadius;
            }
            Place(pos, Tuning.MeteorSizeMin + rng.Value01() * Tuning.MeteorSizeRange, rng);
        }
    }
}
