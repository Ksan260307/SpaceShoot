using System.IO;
using UnityEditor;
using UnityEngine;

namespace GravityZero.EditorTools
{
    /// <summary>
    /// 購入アセットへの参照を GameAssets(ScriptableObject)へ自動で結線する。
    ///
    /// ソース管理の対象を .cs のみに絞っている都合上、
    /// アセット参照は「コードから再生成できる」状態にしておく必要がある。
    /// メニュー SpaceShoot/Rebuild Game Assets、またはバッチから実行できる。
    /// </summary>
    public static class GameAssetsBuilder
    {
        public const string ResourcesDir = "Assets/_Game/Resources";
        public const string AssetPath = ResourcesDir + "/GameAssets.asset";

        private const string ProjectileDir = "Assets/Magic Pig Games (Infinity PBR)/Unique Projectiles Volume 2";
        private const string IconDir = "Assets/FlexUnit/SpaceGameIconSet/Sprites/Icons";
        private const string EnemyMeshDir = "Assets/_Game/Art/Enemies";

        [MenuItem("SpaceShoot/Rebuild Game Assets")]
        public static GameAssets Rebuild()
        {
            Directory.CreateDirectory(ResourcesDir);

            var assets = AssetDatabase.LoadAssetAtPath<GameAssets>(AssetPath);
            if (assets == null)
            {
                assets = ScriptableObject.CreateInstance<GameAssets>();
                AssetDatabase.CreateAsset(assets, AssetPath);
            }

            // ---------- 背景 ----------
            // 4K のキューブマップは内蔵GPUだと帯域を食うだけなので 2K を既定にする
            assets.Skybox = Load<Material>("Assets/SpaceSkies Free/Skybox_3/Purple_2K_Resolution.mat")
                         ?? Load<Material>("Assets/SpaceSkies Free/Skybox_3/Purple_4K_Resolution.mat")
                         ?? FindFirst<Material>("t:Material", "Assets/SpaceSkies Free");

            // ---------- BGM ----------
            assets.Bgm = Load<AudioClip>("Assets/Deep_In_Space/Deep_In_Space.wav")
                      ?? FindFirst<AudioClip>("t:AudioClip", "Assets/Deep_In_Space");

            // ---------- VFX ----------
            // 購入プレハブはマテリアルが別パッケージ側にあり、そのままではマゼンタになるため、
            // URPの加算マテリアルを割り当てた複製を作って使う。
            assets.PlayerShotVfx = Vfx(Projectile("Orb03 Blue"), "PlayerShot", new Color(0.5f, 0.9f, 1f));
            assets.LaserVfx = Vfx(Projectile("Trail02 Blue"), "Laser", new Color(0.55f, 0.8f, 1f));
            assets.CometVfx = Vfx(Projectile("Orb02 Pink"), "Comet", new Color(1f, 0.45f, 1f));
            assets.MissileVfx = Vfx(Projectile("Trail05 Orange"), "Missile", new Color(1f, 0.65f, 0.25f));
            assets.GravityWellVfx = Vfx(Projectile("BlackHole01 Purple"), "GravityWell", new Color(0.75f, 0.5f, 1f));
            assets.EnemyShotVfx = Vfx(Projectile("Orb01 Red"), "EnemyShot", new Color(1f, 0.35f, 0.45f));
            assets.BeamVfx = Vfx(Projectile("Trail03 Blue"), "Beam", new Color(0.45f, 1f, 1f));
            assets.ExplosionVfx = Vfx(Impact("Hit Fireball04 Orange"), "Explosion", new Color(1f, 0.55f, 0.25f));
            assets.BigExplosionVfx = Vfx(Impact("Hit Fireball05 Orange"), "BigExplosion", new Color(1f, 0.8f, 0.45f));
            assets.MuzzleVfx = Vfx(Muzzle("Muzzle Orb03 Blue"), "Muzzle", new Color(0.65f, 0.95f, 1f));

            // ---------- 敵機メッシュ (Blender) ----------
            assets.EnemyMesh = EnemyMesh("mook_fighter");
            assets.BossMesh = EnemyMesh("boss_dreadnought");

            // ---------- HUDアイコン ----------
            assets.IconShip = Icon("SpaceShip");
            assets.IconLock = Icon("Lock");
            assets.IconMissile = Icon("Missile");
            assets.IconWarp = Icon("Warp");
            assets.IconSpiral = Icon("Spiral");
            assets.IconRepair = Icon("Wrench");
            assets.IconItem = Icon("Capsule");
            assets.IconAsteroid = Icon("Asteroid");
            assets.IconBoss = Icon("SpaceStation");
            assets.IconStars = Icon("Stars");
            assets.PanelBackground = LoadSprite(
                "Assets/FlexUnit/SpaceGameIconSet/Sprites/Backgrounds/Honeycomb_Blue.png");

            EditorUtility.SetDirty(assets);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[GravityZero] GameAssets を更新しました: skybox={Name(assets.Skybox)} bgm={Name(assets.Bgm)} " +
                      $"shot={Name(assets.PlayerShotVfx)} explosion={Name(assets.ExplosionVfx)} icon={Name(assets.IconShip)} " +
                      $"enemy={Name(assets.EnemyMesh)}({Sub(assets.EnemyMesh)}) boss={Name(assets.BossMesh)}({Sub(assets.BossMesh)})");
            return assets;
        }

        private static string Name(Object o) => o != null ? o.name : "(none)";

        /// <summary>メッシュの寸法とサブメッシュ数。取り込み倍率の取り違えはここで気付ける。</summary>
        private static string Sub(Mesh m)
            => m != null ? $"sub={m.subMeshCount} r={m.bounds.extents.magnitude:0.00}" : "-";

        /// <summary>購入プレハブから、URPで正しく描けるVFX複製を作る。</summary>
        private static GameObject Vfx(GameObject source, string name, Color color)
            => VfxPrefabBuilder.Build(source, name, color);

        private static GameObject Projectile(string name)
            => Load<GameObject>($"{ProjectileDir}/Projectiles/Unique Projectiles Vol 2 - {name}.prefab");

        private static GameObject Impact(string name)
            => Load<GameObject>($"{ProjectileDir}/Particles/Impacts & Explosions/Unique Projectiles Vol 2 - {name}.prefab");

        private static GameObject Muzzle(string name)
            => Load<GameObject>($"{ProjectileDir}/Particles/Muzzles/Unique Projectiles Vol 2 - {name}.prefab");

        private static Sprite Icon(string name) => LoadSprite($"{IconDir}/{name}.png");

        /// <summary>
        /// Blender で書き出した機体メッシュを読む。
        ///
        /// メッシュは「半径ほぼ1」で作ってあり、ゲーム側はそこへ Size を掛ける前提なので、
        /// FBX 側の単位設定に振り回されないようインポート倍率を明示的に 1 に固定する。
        /// マテリアルは MaterialFactory がコードで作るため取り込まない。
        /// </summary>
        private static Mesh EnemyMesh(string name)
        {
            string path = $"{EnemyMeshDir}/{name}.fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[GravityZero] 機体メッシュが見つかりません: {path}(多面体で代用します)");
                return null;
            }

            bool dirty = false;
            if (importer.useFileScale) { importer.useFileScale = false; dirty = true; }
            if (!Mathf.Approximately(importer.globalScale, 1f)) { importer.globalScale = 1f; dirty = true; }
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                dirty = true;
            }
            // アニメーションもリグも持たない静的メッシュなので、読み込む物を絞る
            if (importer.animationType != ModelImporterAnimationType.None)
            {
                importer.animationType = ModelImporterAnimationType.None;
                dirty = true;
            }
            if (importer.importCameras || importer.importLights || importer.importBlendShapes)
            {
                importer.importCameras = false;
                importer.importLights = false;
                importer.importBlendShapes = false;
                dirty = true;
            }
            if (dirty) importer.SaveAndReimport();

            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (obj is Mesh mesh) return mesh;
            }
            Debug.LogWarning($"[GravityZero] {path} にメッシュが入っていません");
            return null;
        }

        private static Sprite LoadSprite(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null) return sprite;

            // Sprite として読めない場合はインポート設定を直してから読み直す
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return null;
            importer.textureType = TextureImporterType.Sprite;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static T Load<T>(string path) where T : Object
            => AssetDatabase.LoadAssetAtPath<T>(path);

        private static T FindFirst<T>(string filter, string folder) where T : Object
        {
            var guids = AssetDatabase.FindAssets(filter, new[] { folder });
            foreach (var guid in guids)
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) return asset;
            }
            return null;
        }
    }
}
