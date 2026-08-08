using System.Collections.Generic;
using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 形状をコードで生成するユーティリティ。
    /// 元作が Three.js のプリミティブ合成で機体や敵のシルエットを作っていたのと同じ考え方で、
    /// 外部モデルを持たずに角張った「ネオン輪郭」の見た目を作る。
    ///
    /// 生成したメッシュはキャッシュして使い回す(プールとの相性を優先)。
    /// </summary>
    public static class ProcMesh
    {
        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        public static void ClearCache()
        {
            foreach (var kv in Cache)
            {
                if (kv.Value != null) Object.DestroyImmediate(kv.Value);
            }
            Cache.Clear();
        }

        private static Mesh Get(string key, System.Func<Mesh> factory)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = factory();
            m.name = key;
            Cache[key] = m;
            return m;
        }

        /// <summary>直方体。</summary>
        public static Mesh Box(Vector3 size) => Get($"box_{size.x}_{size.y}_{size.z}", () => BuildBox(size));

        /// <summary>正八面体。とがったシルエットの敵(突撃型)に使う。</summary>
        public static Mesh Octahedron(float radius = 1f) => Get($"octa_{radius}", () => BuildOctahedron(radius));

        /// <summary>正二十面体。重厚なシルエット(砲撃型・ボスの核)に使う。</summary>
        public static Mesh Icosahedron(float radius = 1f) => Get($"icosa_{radius}", () => BuildIcosahedron(radius));

        /// <summary>錐体。sides=4で角張った機首、sides=12で噴射炎になる。</summary>
        public static Mesh Cone(float radius, float height, int sides)
            => Get($"cone_{radius}_{height}_{sides}", () => BuildCone(radius, height, sides));

        /// <summary>トーラス(ボスのリング)。</summary>
        public static Mesh Torus(float radius, float tube, int segments = 24, int sides = 10)
            => Get($"torus_{radius}_{tube}_{segments}_{sides}", () => BuildTorus(radius, tube, segments, sides));

        /// <summary>球(二十面体を分割した icosphere)。</summary>
        public static Mesh Sphere(float radius = 1f, int subdivisions = 1)
            => Get($"sphere_{radius}_{subdivisions}", () => BuildIcoSphere(radius, subdivisions));

        /// <summary>板(HUDのマーカーやビームの断面に使う)。</summary>
        public static Mesh Quad(float width, float height)
            => Get($"quad_{width}_{height}", () => BuildQuad(width, height));

        // ------------------------------------------------------------------

        private static Mesh BuildBox(Vector3 size)
        {
            Vector3 h = size * 0.5f;
            var verts = new Vector3[]
            {
                new Vector3(-h.x, -h.y, -h.z), new Vector3( h.x, -h.y, -h.z),
                new Vector3( h.x,  h.y, -h.z), new Vector3(-h.x,  h.y, -h.z),
                new Vector3(-h.x, -h.y,  h.z), new Vector3( h.x, -h.y,  h.z),
                new Vector3( h.x,  h.y,  h.z), new Vector3(-h.x,  h.y,  h.z),
            };
            var tris = new[]
            {
                0,2,1, 0,3,2, // -Z
                1,6,5, 1,2,6, // +X
                5,7,4, 5,6,7, // +Z
                4,3,0, 4,7,3, // -X
                3,6,2, 3,7,6, // +Y
                4,1,5, 4,0,1, // -Y
            };
            return Flat(verts, tris);
        }

        private static Mesh BuildOctahedron(float r)
        {
            var verts = new[]
            {
                new Vector3(0, r, 0), new Vector3(0, -r, 0),
                new Vector3(r, 0, 0), new Vector3(-r, 0, 0),
                new Vector3(0, 0, r), new Vector3(0, 0, -r),
            };
            var tris = new[]
            {
                0,4,2, 0,2,5, 0,5,3, 0,3,4,
                1,2,4, 1,5,2, 1,3,5, 1,4,3,
            };
            return Flat(verts, tris);
        }

        private static readonly float Phi = (1f + Mathf.Sqrt(5f)) * 0.5f;

        private static Mesh BuildIcosahedron(float r)
        {
            float a = 1f, b = Phi;
            var raw = new[]
            {
                new Vector3(-a,  b, 0), new Vector3( a,  b, 0), new Vector3(-a, -b, 0), new Vector3( a, -b, 0),
                new Vector3(0, -a,  b), new Vector3(0,  a,  b), new Vector3(0, -a, -b), new Vector3(0,  a, -b),
                new Vector3( b, 0, -a), new Vector3( b, 0,  a), new Vector3(-b, 0, -a), new Vector3(-b, 0,  a),
            };
            var verts = new Vector3[raw.Length];
            for (int i = 0; i < raw.Length; i++) verts[i] = raw[i].normalized * r;

            var tris = new[]
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
                1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
                4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1,
            };
            return Flat(verts, tris);
        }

        private static Mesh BuildIcoSphere(float r, int subdivisions)
        {
            Mesh baseMesh = BuildIcosahedron(r);
            var verts = new List<Vector3>(baseMesh.vertices);
            var tris = new List<int>(baseMesh.triangles);
            Object.DestroyImmediate(baseMesh);

            for (int s = 0; s < subdivisions; s++)
            {
                var next = new List<int>(tris.Count * 4);
                var midCache = new Dictionary<long, int>();

                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Midpoint(verts, midCache, a, b, r);
                    int bc = Midpoint(verts, midCache, b, c, r);
                    int ca = Midpoint(verts, midCache, c, a, r);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = next;
            }
            return Flat(verts.ToArray(), tris.ToArray());
        }

        private static int Midpoint(List<Vector3> verts, Dictionary<long, int> cache, int a, int b, float r)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (cache.TryGetValue(key, out int idx)) return idx;
            Vector3 mid = ((verts[a] + verts[b]) * 0.5f).normalized * r;
            verts.Add(mid);
            idx = verts.Count - 1;
            cache[key] = idx;
            return idx;
        }

        /// <summary>+Z方向へ尖った錐体。</summary>
        private static Mesh BuildCone(float radius, float height, int sides)
        {
            sides = Mathf.Max(3, sides);
            var verts = new List<Vector3>();
            var tris = new List<int>();

            Vector3 tip = new Vector3(0, 0, height);
            verts.Add(tip);            // 0
            verts.Add(Vector3.zero);   // 1 : 底面の中心

            for (int i = 0; i < sides; i++)
            {
                float t = (i / (float)sides) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(t) * radius, Mathf.Sin(t) * radius, 0f));
            }

            for (int i = 0; i < sides; i++)
            {
                int cur = 2 + i;
                int next = 2 + (i + 1) % sides;
                tris.Add(0); tris.Add(cur); tris.Add(next);   // 側面
                tris.Add(1); tris.Add(next); tris.Add(cur);   // 底面
            }
            return Flat(verts.ToArray(), tris.ToArray());
        }

        private static Mesh BuildTorus(float radius, float tube, int segments, int sides)
        {
            segments = Mathf.Max(3, segments);
            sides = Mathf.Max(3, sides);
            var verts = new Vector3[segments * sides];
            var tris = new int[segments * sides * 6];

            for (int i = 0; i < segments; i++)
            {
                float u = (i / (float)segments) * Mathf.PI * 2f;
                Vector3 center = new Vector3(Mathf.Cos(u) * radius, Mathf.Sin(u) * radius, 0f);
                Vector3 outward = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0f);

                for (int j = 0; j < sides; j++)
                {
                    float v = (j / (float)sides) * Mathf.PI * 2f;
                    verts[i * sides + j] = center + outward * (Mathf.Cos(v) * tube) + Vector3.forward * (Mathf.Sin(v) * tube);
                }
            }

            int t = 0;
            for (int i = 0; i < segments; i++)
            {
                int ni = (i + 1) % segments;
                for (int j = 0; j < sides; j++)
                {
                    int nj = (j + 1) % sides;
                    int a = i * sides + j, b = ni * sides + j, c = ni * sides + nj, d = i * sides + nj;
                    tris[t++] = a; tris[t++] = b; tris[t++] = c;
                    tris[t++] = a; tris[t++] = c; tris[t++] = d;
                }
            }

            var mesh = new Mesh { vertices = verts, triangles = tris };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildQuad(float w, float h)
        {
            float x = w * 0.5f, y = h * 0.5f;
            var verts = new[]
            {
                new Vector3(-x, -y, 0), new Vector3(x, -y, 0),
                new Vector3(x, y, 0), new Vector3(-x, y, 0),
            };
            var uvs = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            var tris = new[] { 0, 2, 1, 0, 3, 2 };
            var mesh = new Mesh { vertices = verts, uv = uvs, triangles = tris };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>面ごとに頂点を分けてフラットシェーディングにする(角張った見た目)。</summary>
        private static Mesh Flat(Vector3[] verts, int[] tris)
        {
            var outVerts = new Vector3[tris.Length];
            var outTris = new int[tris.Length];
            var uvs = new Vector2[tris.Length];
            for (int i = 0; i < tris.Length; i++)
            {
                outVerts[i] = verts[tris[i]];
                outTris[i] = i;
                uvs[i] = new Vector2((i % 3) * 0.5f, (i % 3) == 2 ? 1f : 0f);
            }
            var mesh = new Mesh { vertices = outVerts, triangles = outTris, uv = uvs };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
