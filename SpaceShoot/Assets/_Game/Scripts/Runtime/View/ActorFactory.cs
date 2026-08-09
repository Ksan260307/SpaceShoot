using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// ゲーム中のオブジェクトをコードから組み立てる工場。
    /// プレハブを資産として持たず、すべてここで生成することで
    /// 「ソース管理は .cs のみ」でもプロジェクトを完全に再現できるようにしている。
    /// 購入アセット(VFX)は GameAssets 経由で子として差し込む。
    /// </summary>
    public static class ActorFactory
    {
        private static readonly Color HullColor = new Color(0.32f, 0.36f, 0.46f);

        public static GameObject MakeMeshObject(string name, Mesh mesh, Material material, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        /// <summary>サブメッシュごとにマテリアルを割り当てる版(Blender 製のメッシュ用)。</summary>
        public static GameObject MakeMeshObject(string name, Mesh mesh, Material[] materials, Transform parent = null)
        {
            var go = MakeMeshObject(name, mesh, materials != null && materials.Length > 0 ? materials[0] : null, parent);
            if (materials != null && materials.Length > 0)
            {
                go.GetComponent<MeshRenderer>().sharedMaterials = materials;
            }
            return go;
        }

        /// <summary>自機を組み立てる。</summary>
        public static PlayerShipView CreatePlayerShip(Transform parent, Color accent)
        {
            var root = new GameObject("PlayerShip");
            if (parent != null) root.transform.SetParent(parent, false);
            var view = root.AddComponent<PlayerShipView>();

            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            view.Body = body.transform;

            Material hull = MaterialFactory.Hull(HullColor);
            Material accentMat = MaterialFactory.Emissive(accent, 4f);
            Material glow = MaterialFactory.Additive(accent, 2.5f);
            Material flameMat = MaterialFactory.Additive(new Color(1f, 0.45f, 0.1f), 3f);

            // 胴体:4角錐で角張った機体らしさを出す(+Zが進行方向)
            var fuselage = MakeMeshObject("Fuselage", ProcMesh.Cone(7f, 30f, 4), hull, body.transform);
            fuselage.transform.localPosition = new Vector3(0f, 0f, -15f);
            fuselage.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            var wing = MakeMeshObject("Wing", ProcMesh.Box(new Vector3(44f, 1.5f, 14f)), hull, body.transform);
            wing.transform.localPosition = new Vector3(0f, -1f, -6f);

            var fin = MakeMeshObject("Fin", ProcMesh.Box(new Vector3(1.5f, 10f, 9f)), hull, body.transform);
            fin.transform.localPosition = new Vector3(0f, 5f, -9f);

            var cockpit = MakeMeshObject("Cockpit", ProcMesh.Sphere(2.6f, 1), accentMat, body.transform);
            cockpit.transform.localPosition = new Vector3(0f, 2.5f, 2f);
            cockpit.transform.localScale = new Vector3(1f, 0.7f, 1.8f);

            var winglets = new Renderer[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var wl = MakeMeshObject("Winglet", ProcMesh.Box(new Vector3(1.5f, 8f, 10f)), accentMat, body.transform);
                wl.transform.localPosition = new Vector3(side * 21.5f, 2.5f, -8f);
                wl.transform.localRotation = Quaternion.Euler(0f, 0f, -side * 20f);
                winglets[i] = wl.GetComponent<Renderer>();
            }

            // エンジン噴射炎(-Z方向へ伸ばす)
            var flame = MakeMeshObject("Flame", ProcMesh.Cone(3.5f, 14f, 10), flameMat, body.transform);
            flame.transform.localPosition = new Vector3(0f, 0f, -20f);
            flame.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            view.Flame = flame.transform;

            // グローはすべて半径1のメッシュを使い、大きさは localScale で表す
            var engineGlow = MakeMeshObject("EngineGlow", ProcMesh.Sphere(1f, 1), glow, body.transform);
            engineGlow.transform.localPosition = new Vector3(0f, 0f, -22f);
            engineGlow.transform.localScale = Vector3.one * 4f;
            view.EngineGlow = engineGlow.transform;

            var noseGlow = MakeMeshObject("NoseGlow", ProcMesh.Sphere(1f, 1), glow, body.transform);
            noseGlow.transform.localPosition = new Vector3(0f, 0f, 16f);
            noseGlow.transform.localScale = Vector3.one * 1.6f;
            view.NoseGlow = noseGlow.transform;

            var tips = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var tip = MakeMeshObject("TipGlow", ProcMesh.Sphere(1f, 1), glow, body.transform);
                tip.transform.localPosition = new Vector3(side * 22f, 6f, -8f);
                tip.transform.localScale = Vector3.one * 1.2f;
                tips[i] = tip.transform;
            }
            view.TipGlows = tips;

            Material vernier = MaterialFactory.Additive(new Color(0.53f, 0.87f, 1f), 2f);
            var vl = MakeMeshObject("VernierL", ProcMesh.Sphere(1f, 1), vernier, body.transform);
            vl.transform.localPosition = new Vector3(-11f, 0f, -13f);
            vl.transform.localScale = Vector3.one * 0.6f;
            view.VernierLeft = vl.transform;
            var vr = MakeMeshObject("VernierR", ProcMesh.Sphere(1f, 1), vernier, body.transform);
            vr.transform.localPosition = new Vector3(11f, 0f, -13f);
            vr.transform.localScale = Vector3.one * 0.6f;
            view.VernierRight = vr.transform;

            view.AccentRenderers = new[]
            {
                cockpit.GetComponent<Renderer>(), winglets[0], winglets[1],
            };

            return view;
        }

        /// <summary>
        /// 敵1機ぶんの入れ物。「機体 + 外周のハロー」の2層で組み立てる。
        /// メッシュ・色・形の比率は出現時に種類ごとへ差し替える。
        /// </summary>
        public static EnemyActor CreateEnemy(Transform parent)
        {
            var root = new GameObject("Enemy");
            if (parent != null) root.transform.SetParent(parent, false);
            var actor = root.AddComponent<EnemyActor>();

            var shell = MakeMeshObject("Shell", ProcMesh.Octahedron(1f),
                MaterialFactory.Hull(new Color(0.3f, 0.32f, 0.4f)), root.transform);

            actor.Shell = shell.transform;
            actor.ShellFilter = shell.GetComponent<MeshFilter>();
            actor.ShellRenderer = shell.GetComponent<MeshRenderer>();
            return actor;
        }

        /// <summary>
        /// ボス機。coreMesh は Blender 製の装甲球(GameAssets 経由)。
        /// 無い場合は正二十面体で代用するので、アセットが揃っていなくても動く。
        /// </summary>
        public static BossActor CreateBoss(Transform parent, Mesh coreMesh = null)
        {
            var root = new GameObject("Boss");
            if (parent != null) root.transform.SetParent(parent, false);
            var actor = root.AddComponent<BossActor>();

            var bossColor = new Color(1f, 0.27f, 0.33f);
            Material neon = MaterialFactory.Emissive(bossColor, 4f);

            GameObject core;
            if (coreMesh != null)
            {
                // 発光(目・継ぎ目・高温部)はメッシュのサブマテリアルが受け持つ。
                // 以前あった CoreGlow(同じメッシュを一回り小さく重ねる層)は、
                // 造形のある装甲球では全体が光ってしまうため廃止した
                core = MakeMeshObject("Core", coreMesh,
                    MaterialFactory.ShipMaterials(bossColor), root.transform);
            }
            else
            {
                core = MakeMeshObject("Core", ProcMesh.Icosahedron(1f),
                    MaterialFactory.Hull(new Color(0.18f, 0.1f, 0.14f)), root.transform);
                var inner = MakeMeshObject("CoreGlow", ProcMesh.Octahedron(1f), neon, core.transform);
                inner.transform.localScale = Vector3.one * 0.75f;
            }
            core.transform.localScale = Vector3.one * Tuning.BossSize;
            actor.Core = core.transform;

            var ring = MakeMeshObject("Ring", ProcMesh.Torus(Tuning.BossSize * 1.5f, 4f, 32, 8), neon, root.transform);
            actor.Ring = ring.transform;

            var ring2 = MakeMeshObject("Ring2", ProcMesh.Torus(Tuning.BossSize * 1.9f, 3f, 32, 8), neon, root.transform);
            ring2.transform.localRotation = Quaternion.Euler(70f, 30f, 0f);
            actor.Ring2 = ring2.transform;

            root.SetActive(false);
            return actor;
        }

        /// <summary>弾・レーザー・ミサイル・敵弾。</summary>
        public static Projectile CreateProjectile(Transform parent, ProjectileKind kind, Color color, float size, GameObject vfx)
        {
            var root = new GameObject("Projectile_" + kind);
            if (parent != null) root.transform.SetParent(parent, false);

            Material mat = MaterialFactory.Additive(color, 3f);
            var model = MakeMeshObject("Model", ProcMesh.Sphere(1f, 1), mat, root.transform);
            model.transform.localScale = new Vector3(size, size, size * (kind == ProjectileKind.PlayerBullet ? 3.5f : 2f));

            if (vfx != null)
            {
                var fx = Object.Instantiate(vfx, root.transform);
                fx.transform.localPosition = Vector3.zero;
                fx.transform.localRotation = Quaternion.identity;
                StripMissingScripts(fx);
                fx.name = "Vfx";
            }
            else
            {
                // VFXが無い場合でも軌跡が出るようにする
                var trailGo = new GameObject("Trail");
                trailGo.transform.SetParent(root.transform, false);
                var trail = trailGo.AddComponent<TrailRenderer>();
                // 敵弾は長めの尾を引かせて、飛んでくる線が見えるようにする
                bool enemyShot = kind == ProjectileKind.EnemyShot;
                trail.time = enemyShot ? 0.4f : 0.22f;
                trail.startWidth = size * (enemyShot ? 1.7f : 1.4f);
                trail.endWidth = 0f;
                trail.material = mat;
                trail.numCapVertices = 2;
            }

            var proj = root.AddComponent<Projectile>();
            proj.Kind = kind;
            root.SetActive(false);
            return proj;
        }

        /// <summary>ドロップアイテム(光る輪)。</summary>
        public static PickupActor CreatePickup(Transform parent)
        {
            var root = new GameObject("Pickup");
            if (parent != null) root.transform.SetParent(parent, false);
            var model = MakeMeshObject("Model", ProcMesh.Torus(9f, 3f, 20, 8),
                MaterialFactory.Emissive(Color.white, 3f), root.transform);
            model.transform.localScale = Vector3.one;
            var actor = root.AddComponent<PickupActor>();
            root.SetActive(false);
            return actor;
        }

        /// <summary>隕石。</summary>
        public static MeteorActor CreateMeteor(Transform parent)
        {
            var root = new GameObject("Meteor");
            if (parent != null) root.transform.SetParent(parent, false);
            // 隕石は敵より目立たない配色にして、色付きの敵が埋もれないようにする
            var model = MakeMeshObject("Model", ProcMesh.Icosahedron(1f),
                MaterialFactory.Hull(new Color(0.2f, 0.22f, 0.27f)), root.transform);
            model.transform.localScale = Vector3.one * 20f;
            return root.AddComponent<MeteorActor>();
        }

        /// <summary>ウィスプ(支援ビット)。</summary>
        public static WispActor CreateWisp(Transform parent, int index)
        {
            var root = new GameObject("Wisp" + index);
            if (parent != null) root.transform.SetParent(parent, false);
            var model = MakeMeshObject("Model", ProcMesh.Octahedron(1f),
                MaterialFactory.Emissive(new Color(0.4f, 1f, 0.93f), 4f), root.transform);
            model.transform.localScale = Vector3.one * 5f;
            var actor = root.AddComponent<WispActor>();
            actor.Index = index;
            root.SetActive(false);
            return actor;
        }

        /// <summary>
        /// 購入アセットのプレハブには、別売パッケージ側の MonoBehaviour が付いていて
        /// 参照が欠けていることがある。インスタンス化したあとに取り除いて警告を防ぐ。
        /// </summary>
        public static void StripMissingScripts(GameObject go)
        {
            if (go == null) return;
#if UNITY_EDITOR
            var all = go.GetComponentsInChildren<Transform>(true);
            foreach (var t in all)
            {
                UnityEditor.GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            }
#endif
        }
    }
}
