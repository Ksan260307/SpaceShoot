using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 購入アセットへの参照をまとめた設定。
    /// Resources から読み込むため、実行時にアセットへ触れるのはここだけになる。
    /// 中身は Editor の「SpaceShoot/Rebuild Game Assets」で自動生成する
    /// (ソース管理は .cs のみのため、アセット参照はコードから再生成できるようにしてある)。
    /// </summary>
    [CreateAssetMenu(fileName = "GameAssets", menuName = "GravityZero/Game Assets")]
    public sealed class GameAssets : ScriptableObject
    {
        public const string ResourcePath = "GameAssets";

        [Header("Skybox (SpaceSkies Free)")]
        public Material Skybox;

        [Header("BGM (Deep_In_Space)")]
        public AudioClip Bgm;

        [Header("VFX (Magic Pig Games / Unique Projectiles Volume 2)")]
        [Tooltip("自機の通常ショット")] public GameObject PlayerShotVfx;
        [Tooltip("ロックオンレーザー")] public GameObject LaserVfx;
        [Tooltip("コメット(誘導弾)")] public GameObject CometVfx;
        [Tooltip("ホーミングミサイル")] public GameObject MissileVfx;
        [Tooltip("グラビティウェル")] public GameObject GravityWellVfx;
        [Tooltip("敵弾")] public GameObject EnemyShotVfx;
        [Tooltip("被弾・撃破の爆発")] public GameObject ExplosionVfx;
        [Tooltip("大爆発(ボス・自機)")] public GameObject BigExplosionVfx;
        [Tooltip("発射炎")] public GameObject MuzzleVfx;
        [Tooltip("ハルバードの照射")] public GameObject BeamVfx;

        [Header("敵機メッシュ (Blender / Assets/_Game/Art/Enemies)")]
        [Tooltip("雑魚機。機首が +Z、半径がほぼ1になるよう作ってある")]
        public Mesh EnemyMesh;
        [Tooltip("ボス機の装甲球。自転前提の放射対称、半径はほぼ1")]
        public Mesh BossMesh;

        [Header("HUD Icons (FlexUnit / Space Game Icon Set)")]
        public Sprite IconShip;
        public Sprite IconLock;
        public Sprite IconMissile;
        public Sprite IconWarp;
        public Sprite IconSpiral;
        public Sprite IconRepair;
        public Sprite IconItem;
        public Sprite IconAsteroid;
        public Sprite IconBoss;
        public Sprite IconStars;
        public Sprite PanelBackground;

        private static GameAssets _instance;

        /// <summary>Resources から読み込む(無ければ null。null でもゲームは動く)。</summary>
        public static GameAssets Load()
        {
            if (_instance != null) return _instance;
            _instance = Resources.Load<GameAssets>(ResourcePath);
            return _instance;
        }

        /// <summary>テストや再生成のためにキャッシュを捨てる。</summary>
        public static void ClearCache() => _instance = null;

        /// <summary>サブ武器に対応する飛翔体のVFX。</summary>
        public GameObject VfxFor(SubWeaponType type)
        {
            switch (type)
            {
                case SubWeaponType.Comet: return CometVfx;
                case SubWeaponType.Missile: return MissileVfx;
                case SubWeaponType.Gravity: return GravityWellVfx;
                case SubWeaponType.Halberd: return BeamVfx;
                default: return null;
            }
        }

        /// <summary>アイテム種別に対応するHUDアイコン。</summary>
        public Sprite IconFor(ItemType type)
        {
            switch (type)
            {
                case ItemType.Repair: return IconRepair;
                case ItemType.Missile: return IconMissile;
                case ItemType.Gravity: return IconSpiral;
                case ItemType.Halberd: return IconLock;
                default: return IconItem;
            }
        }
    }
}
