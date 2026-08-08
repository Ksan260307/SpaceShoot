using System.Collections.Generic;
using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 爆発・着弾・発射炎のエフェクト。購入アセット(Unique Projectiles Volume 2)の
    /// パーティクルをプールして使い、参照が無い場合はコード生成の簡易パーティクルで代替する。
    /// </summary>
    public sealed class VfxDirector : MonoBehaviour
    {
        private sealed class Entry
        {
            public GameObject Prefab;
            public readonly List<ParticleSystem> Pool = new List<ParticleSystem>();
            public int Cursor;
        }

        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();
        private const int PoolSize = 8;

        public const string Explosion = "explosion";
        public const string BigExplosion = "bigExplosion";
        public const string Muzzle = "muzzle";
        public const string Hit = "hit";

        public void Initialize(GameAssets assets)
        {
            Register(Explosion, assets != null ? assets.ExplosionVfx : null, new Color(1f, 0.45f, 0.25f), 24, 4f);
            Register(BigExplosion, assets != null ? assets.BigExplosionVfx : null, new Color(1f, 0.85f, 0.6f), 60, 9f);
            Register(Muzzle, assets != null ? assets.MuzzleVfx : null, new Color(0.5f, 0.9f, 1f), 8, 1.2f);
            Register(Hit, assets != null ? assets.ExplosionVfx : null, new Color(0.7f, 0.95f, 1f), 10, 2f);
        }

        private void Register(string key, GameObject prefab, Color color, int count, float size)
        {
            var entry = new Entry { Prefab = prefab };
            for (int i = 0; i < PoolSize; i++)
            {
                GameObject go;
                if (prefab != null)
                {
                    go = Instantiate(prefab, transform);
                    ActorFactory.StripMissingScripts(go);
                }
                else
                {
                    go = CreateFallback(key + i, color, count, size);
                    go.transform.SetParent(transform, false);
                }

                var ps = go.GetComponentInChildren<ParticleSystem>();
                if (ps == null)
                {
                    // パーティクルが無いプレハブだった場合も代替を用意する
                    Destroy(go);
                    go = CreateFallback(key + i, color, count, size);
                    go.transform.SetParent(transform, false);
                    ps = go.GetComponent<ParticleSystem>();
                }

                var main = ps.main;
                main.playOnAwake = false;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                go.SetActive(true);
                entry.Pool.Add(ps);
            }
            _entries[key] = entry;
        }

        private static GameObject CreateFallback(string name, Color color, int count, float size)
        {
            var go = new GameObject("Vfx_" + name);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.duration = 0.6f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(40f, 130f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.white);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(32, count * 2);

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = size * 0.35f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = MaterialFactory.Additive(color, 2.5f);
            renderer.renderMode = ParticleSystemRenderMode.Billboard;

            return go;
        }

        /// <summary>指定位置でエフェクトを再生する。</summary>
        public void Play(string key, Vector3 position, float scale = 1f, Color? tint = null)
        {
            if (!_entries.TryGetValue(key, out var entry) || entry.Pool.Count == 0) return;

            var ps = entry.Pool[entry.Cursor];
            entry.Cursor = (entry.Cursor + 1) % entry.Pool.Count;
            if (ps == null) return;

            ps.transform.position = position;
            ps.transform.localScale = Vector3.one * scale;
            if (tint.HasValue)
            {
                var main = ps.main;
                main.startColor = new ParticleSystem.MinMaxGradient(tint.Value, Color.white);
            }
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play(true);
        }
    }
}
