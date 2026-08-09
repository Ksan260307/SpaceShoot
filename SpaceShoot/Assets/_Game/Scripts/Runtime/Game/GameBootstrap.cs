using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GravityZero
{
    /// <summary>
    /// シーンに1つ置くだけでゲームが立ち上がる起動役。
    /// カメラ・ライト・UI・音・ゲーム進行をすべてコードから組み立てるので、
    /// シーンに必要なのはこのコンポーネント1つだけ(= .cs だけで完全に再現できる)。
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        /// <summary>乱数の差し替え(テストで決定的にするため。CreateAll より前に設定する)。</summary>
        [System.NonSerialized] public IRandomSource RandomOverride;
        /// <summary>保存先の差し替え(テストで PlayerPrefs を汚さないため)。</summary>
        [System.NonSerialized] public IKeyValueStore StoreOverride;

        public GameDirector Director { get; private set; }
        public ChaseCamera CameraRig { get; private set; }
        public GameUi Ui { get; private set; }
        public InputReader Input { get; private set; }
        public AudioDirector Audio { get; private set; }
        public VfxDirector Vfx { get; private set; }

        private void Awake()
        {
            if (Director == null) CreateAll();
        }

        /// <summary>ゲーム一式を生成する。テストからも呼べる。</summary>
        public GameDirector CreateAll()
        {
            if (Director != null) return Director;

            var assets = GameAssets.Load();

            // ---------- カメラ ----------
            var camGo = new GameObject("MainCamera");
            camGo.transform.SetParent(transform, false);
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 12000f;
            cam.fieldOfView = 66f;
            camGo.AddComponent<AudioListener>();
            CameraRig = camGo.AddComponent<ChaseCamera>();

            // ポストプロセス(Bloom)を有効にする。ネオンの発光感はここで決まる
            var urp = cam.GetUniversalAdditionalCameraData();
            if (urp != null)
            {
                urp.renderPostProcessing = true;
                urp.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                urp.renderShadows = false;
            }

            // ---------- ライト ----------
            var lightGo = new GameObject("KeyLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.8f, 0.88f, 1f);
            light.intensity = 2.1f;
            light.shadows = LightShadows.None;

            var fillGo = new GameObject("FillLight");
            fillGo.transform.SetParent(transform, false);
            fillGo.transform.rotation = Quaternion.Euler(-20f, 150f, 0f);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(1f, 0.5f, 0.7f);
            fill.intensity = 0.5f;
            fill.shadows = LightShadows.None;

            // ---------- 入力・音・エフェクト・UI ----------
            var inputGo = new GameObject("Input");
            inputGo.transform.SetParent(transform, false);
            Input = inputGo.AddComponent<InputReader>();

            var audioGo = new GameObject("Audio");
            audioGo.transform.SetParent(transform, false);
            Audio = audioGo.AddComponent<AudioDirector>();

            var vfxGo = new GameObject("Vfx");
            vfxGo.transform.SetParent(transform, false);
            Vfx = vfxGo.AddComponent<VfxDirector>();

            var uiGo = new GameObject("Ui");
            uiGo.transform.SetParent(transform, false);
            Ui = uiGo.AddComponent<GameUi>();

            // タイトルなどのボタンを押せるようにする(Input System 用の入力モジュール)
            if (UnityEngine.EventSystems.EventSystem.current == null)
            {
                var eventGo = new GameObject("EventSystem");
                eventGo.transform.SetParent(transform, false);
                eventGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
                var module = eventGo.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                // コードから足した場合は入力アクションが空なので、既定の割り当てを入れる
                module.AssignDefaultActions();
            }

            // ---------- ゲーム進行 ----------
            // Awake が走る前に参照を差し込む必要があるため、いったん無効な状態で作る
            var gameGo = new GameObject("GameDirector");
            gameGo.SetActive(false);
            gameGo.transform.SetParent(transform, false);
            Director = gameGo.AddComponent<GameDirector>();
            Director.Assets = assets;
            Director.Input = Input;
            Director.CameraRig = CameraRig;
            Director.Ui = Ui;
            Director.Audio = Audio;
            Director.Vfx = Vfx;
            if (RandomOverride != null) Director.Rng = RandomOverride;
            if (StoreOverride != null) Director.Store = StoreOverride;
            gameGo.SetActive(true);
            Director.Build(); // Awake で構築済みなら何もしない

            // -gzcapture <dir> 付きで起動されたら自動デモを走らせる(動作確認用)
            string captureDir = CaptureRunner.GetOutputDirectory();
            if (!string.IsNullOrEmpty(captureDir))
            {
                var runner = gameObject.AddComponent<CaptureRunner>();
                runner.Begin(Director, captureDir);
            }

            return Director;
        }
    }
}
