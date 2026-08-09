using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GravityZero
{
    /// <summary>
    /// マテリアルをコードで生成する。URP の Lit / Unlit を使い、
    /// 発光は HDR エミッションで表現する(シーンの Bloom が拾ってネオンらしくなる)。
    /// </summary>
    public static class MaterialFactory
    {
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        private static Shader _lit;
        private static Shader _unlit;

        public static Shader LitShader => _lit != null ? _lit : (_lit = FindShader("Universal Render Pipeline/Lit", "Standard"));
        public static Shader UnlitShader => _unlit != null ? _unlit : (_unlit = FindShader("Universal Render Pipeline/Unlit", "Unlit/Color"));

        private static Shader FindShader(params string[] names)
        {
            foreach (var n in names)
            {
                var s = Shader.Find(n);
                if (s != null) return s;
            }
            return Shader.Find("Sprites/Default");
        }

        public static void ClearCache()
        {
            foreach (var kv in Cache)
            {
                if (kv.Value != null) Object.DestroyImmediate(kv.Value);
            }
            Cache.Clear();
        }

        private static Material Get(string key, System.Func<Material> factory)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = factory();
            m.name = key;
            Cache[key] = m;
            return m;
        }

        /// <summary>金属質の船体。</summary>
        public static Material Hull(Color color) => Get($"hull_{ColorUtility.ToHtmlStringRGBA(color)}", () =>
        {
            var m = new Material(LitShader);
            SetColor(m, color);
            m.SetFloat("_Metallic", 0.65f);
            m.SetFloat("_Smoothness", 0.55f);
            return m;
        });

        /// <summary>
        /// 発光する不透明マテリアル(敵・弾・アイテム)。
        /// Lit のエミッションはビルド時にシェーダバリアントが落ちることがあるため、
        /// Unlit に HDR カラー(1を超える明るさ)を入れて Bloom に拾わせる方式にしている。
        /// </summary>
        public static Material Emissive(Color color, float intensity = 3f)
            => Get($"emi_{ColorUtility.ToHtmlStringRGBA(color)}_{intensity}", () =>
        {
            var m = new Material(UnlitShader);
            SetColor(m, color * Mathf.Max(1f, intensity * 0.6f));
            return m;
        });

        /// <summary>加算合成の発光(グロー・軌跡・ビーム)。</summary>
        public static Material Additive(Color color, float intensity = 2f)
            => Get($"add_{ColorUtility.ToHtmlStringRGBA(color)}_{intensity}", () =>
        {
            var m = new Material(UnlitShader);
            SetColor(m, color * intensity);
            MakeAdditive(m);
            return m;
        });

        /// <summary>
        /// Blender で作った機体メッシュ(雑魚機・ボス機)に割り当てる4枚組。
        ///
        /// サブメッシュの順番は Blender 側のマテリアルスロット順と対応していて、
        ///   [0] 装甲  [1] 差し色  [2] 発光ライン  [3] 高温部(瞳・噴射)
        /// で固定してある。順番を変えるときは .blend 側もあわせて直すこと。
        ///
        /// 敵の種類ごとの色は1色だけ渡し、ここで明度と発光量に振り分ける。
        /// こうすると種類が増えても配色が破綻しない。
        ///
        /// 装甲だけは種類色をほとんど乗せない。全体を種類色で染めると
        /// 「黒い装甲に色が差している」という造形が潰れて、のっぺり見えるため。
        /// 見分けは差し色・発光・ハローが受け持つ。
        /// </summary>
        public static Material[] ShipMaterials(Color color)
        {
            var armor = Color.Lerp(new Color(0.06f, 0.06f, 0.08f), color, 0.16f);
            return new[]
            {
                Hull(armor),
                Hull(color * 0.5f),
                Emissive(color, 3f),
                Emissive(Color.Lerp(color, Color.white, 0.5f), 5f),
            };
        }

        /// <summary>半透明の輪郭表示(ロック範囲・境界警告)。</summary>
        public static Material Transparent(Color color) => Get($"tr_{ColorUtility.ToHtmlStringRGBA(color)}", () =>
        {
            var m = new Material(UnlitShader);
            SetColor(m, color);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        });

        private static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        private static void MakeAdditive(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 1f);
            m.SetInt("_SrcBlend", (int)BlendMode.One);
            m.SetInt("_DstBlend", (int)BlendMode.One);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)RenderQueue.Transparent + 50;
        }
    }
}
