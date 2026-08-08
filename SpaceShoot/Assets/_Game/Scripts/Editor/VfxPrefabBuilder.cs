using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GravityZero.EditorTools
{
    /// <summary>
    /// 購入した VFX プレハブ(Unique Projectiles Volume 2)を、この URP プロジェクトで
    /// そのまま使える形に整えて複製する。
    ///
    /// 元のプレハブは
    ///   ・別売パッケージ側のマテリアル(プロジェクトに無いGUID)を参照している → マゼンタになる
    ///   ・別売スクリプトが欠けている                                        → 警告が出る
    /// ため、パーティクルの動きはそのまま活かしつつ、
    /// URP の加算マテリアルを割り当てた複製を _Game 配下に作る。
    /// </summary>
    public static class VfxPrefabBuilder
    {
        public const string PrefabDir = "Assets/_Game/Prefabs/Vfx";
        public const string MaterialDir = "Assets/_Game/Materials";
        private const string GlowTexPath = MaterialDir + "/VfxGlow.asset";

        /// <summary>
        /// VFXプレハブを複製し、URPの加算マテリアルを割り当てて返す。
        /// </summary>
        public static GameObject Build(GameObject source, string name, Color color)
        {
            if (source == null) return null;

            Directory.CreateDirectory(PrefabDir);
            string path = $"{PrefabDir}/{name}.prefab";

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            if (instance == null) return null;

            try
            {
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

                foreach (var t in instance.GetComponentsInChildren<Transform>(true))
                {
                    GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                }

                var material = AdditiveMaterial(name, color);
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = new Material[Mathf.Max(1, renderer.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = material;
                    renderer.sharedMaterials = mats;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }

                instance.name = name;
                var saved = PrefabUtility.SaveAsPrefabAsset(instance, path);
                return saved;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        /// <summary>加算合成のパーティクル用マテリアル(色ごとに1つ作る)。</summary>
        public static Material AdditiveMaterial(string name, Color color)
        {
            Directory.CreateDirectory(MaterialDir);
            string path = $"{MaterialDir}/Vfx_{name}.mat";

            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            var tex = GlowTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);

            // 加算合成に設定する
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 1f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.SetFloat("_ColorMode", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_ALPHAMODULATE_ON");
            mat.renderQueue = (int)RenderQueue.Transparent + 50;

            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>中心が明るい円形のテクスチャ(パーティクルの粒)。</summary>
        public static Texture2D GlowTexture()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(GlowTexPath);
            if (existing != null) return existing;

            Directory.CreateDirectory(MaterialDir);
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "VfxGlow",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };

            var pixels = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);              // なめらかな減衰
                    float core = Mathf.Clamp01(1f - d * 2.2f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a * 0.85f + core * 0.6f));
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();

            AssetDatabase.CreateAsset(tex, GlowTexPath);
            return tex;
        }
    }
}
