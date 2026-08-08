using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GravityZero.EditorTools
{
    /// <summary>
    /// プレイ可能なシーンをコードから生成する。
    /// シーンの中身は GameBootstrap 1つだけで、残りはすべて実行時にコードが組み立てる。
    /// </summary>
    public static class GameSceneBuilder
    {
        public const string SceneDir = "Assets/_Game/Scenes";
        public const string ScenePath = SceneDir + "/GravityZero.unity";
        public const string ProfilePath = "Assets/_Game/Settings/GravityZeroVolume.asset";

        [MenuItem("SpaceShoot/Rebuild Game Scene")]
        public static void RebuildScene()
        {
            Directory.CreateDirectory(SceneDir);
            Directory.CreateDirectory("Assets/_Game/Settings");

            var assets = GameAssetsBuilder.Rebuild();
            var profile = BuildVolumeProfile();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var bootstrap = new GameObject("GameBootstrap");
            bootstrap.AddComponent<GameBootstrap>();

            var volumeGo = new GameObject("GlobalVolume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = profile;

            if (assets != null && assets.Skybox != null)
            {
                RenderSettings.skybox = assets.Skybox;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.12f, 0.14f, 0.22f);
            RenderSettings.ambientEquatorColor = new Color(0.08f, 0.09f, 0.16f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.03f, 0.06f);
            RenderSettings.fog = false;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            RegisterInBuildSettings();
            EnsureShadersIncluded();
            TuneRenderPipeline();

            Debug.Log($"[GravityZero] シーンを生成しました: {ScenePath}");
        }

        /// <summary>ネオンらしい発光のための Bloom を持つボリュームプロファイルを作る。</summary>
        public static VolumeProfile BuildVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            var bloom = profile.Has<Bloom>() ? profile.components.Find(c => c is Bloom) as Bloom : profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 0.85f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 1.15f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.72f;
            // 内蔵GPU向けにぼかしの段数を減らす(見た目はほぼ変わらない)
            bloom.maxIterations.overrideState = true;
            bloom.maxIterations.value = 4;
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = false;

            var tone = profile.Has<Tonemapping>() ? profile.components.Find(c => c is Tonemapping) as Tonemapping : profile.Add<Tonemapping>(true);
            tone.active = true;
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;

            var vignette = profile.Has<Vignette>() ? profile.components.Find(c => c is Vignette) as Vignette : profile.Add<Vignette>(true);
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.28f;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        /// <summary>生成したシーンをビルド対象の先頭に登録する。</summary>
        public static void RegisterInBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == ScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        /// <summary>
        /// 実行時に Shader.Find で materials を作るため、URP のシェーダを常時含める。
        /// </summary>
        public static void EnsureShadersIncluded()
        {
            var graphics = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (graphics == null || graphics.Length == 0) return;

            var so = new SerializedObject(graphics[0]);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            if (list == null) return;

            string[] wanted =
            {
                "Universal Render Pipeline/Lit",
                "Universal Render Pipeline/Unlit",
            };

            foreach (var name in wanted)
            {
                var shader = Shader.Find(name);
                if (shader == null) continue;

                bool found = false;
                for (int i = 0; i < list.arraySize; i++)
                {
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) { found = true; break; }
                }
                if (found) continue;

                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
            }
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// URP アセットをこのゲーム向けに軽くする。
        /// 宇宙空間なので影も不透明コピーも深度テクスチャも使っておらず、
        /// 内蔵GPUでは特に効くため既定で切っておく(Bloom用のHDRは残す)。
        /// </summary>
        public static void TuneRenderPipeline()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (asset == null) continue;

                asset.supportsCameraDepthTexture = false;
                asset.supportsCameraOpaqueTexture = false;
                asset.supportsHDR = true;

                var so = new SerializedObject(asset);
                SetBool(so, "m_MainLightShadowsSupported", false);
                SetBool(so, "m_AdditionalLightShadowsSupported", false);
                SetBool(so, "m_SoftShadowsSupported", false);
                so.ApplyModifiedPropertiesWithoutUndo();

                EditorUtility.SetDirty(asset);
                Debug.Log($"[GravityZero] レンダリング設定を軽量化: {path}");
            }
            AssetDatabase.SaveAssets();
        }

        private static void SetBool(SerializedObject so, string property, bool value)
        {
            var prop = so.FindProperty(property);
            if (prop != null) prop.boolValue = value;
        }

        /// <summary>生成済みのシーンを開く。</summary>
        [MenuItem("SpaceShoot/Open Game Scene")]
        public static void OpenScene()
        {
            if (File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            else RebuildScene();
        }
    }
}
