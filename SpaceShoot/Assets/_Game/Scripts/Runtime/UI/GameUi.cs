using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace GravityZero
{
    /// <summary>
    /// HUD・タイトル・リザルト・ヘルプをまとめて構築する画面まわり。
    /// すべてコードから組み立てる(プレハブ不要)。
    /// </summary>
    public sealed class GameUi : MonoBehaviour
    {
        // HUD
        private Text _score, _level, _modeText, _subText, _gunText, _wispText, _comboText, _timerText, _warnText, _lockText;
        private Text _bestText;
        private Image _hpFill, _subFill, _bossFill, _boostFill, _comboFill;
        private GameObject _comboBar;
        private Image _damageFlash, _subIcon;
        private Text _debugText;
        private GameAssets _assets;
        private ScorePopupLayer _popups;
        private RectTransform _bossWrap, _radarRoot;
        private RadarView _radar;
        private Image _bossDirArrow;
        private ScreenMarkerLayer _markers;

        // タイトル
        private RectTransform _titleRoot;
        private Text _titleBest;
        private Button _startLevelButton;

        // 画面から呼ばれる操作(GameDirector が差し込む)
        public System.Action StartNormalRequested;
        public System.Action StartChallengeRequested;
        public System.Action StartFreeFlightRequested;
        public System.Action CycleStartLevelRequested;
        public System.Action HelpRequested;
        public System.Action RestartRequested;
        public System.Action ReturnToTitleRequested;

        // リザルト
        private RectTransform _resultRoot;
        private Text _resultTitle, _resultScore, _resultKills, _resultStats, _resultBest, _resultRanking, _newRecord;

        // ヘルプ
        private RectTransform _helpRoot;
        private Text _helpBody;
        private Button _helpRestart;

        public RadarView Radar => _radar;
        /// <summary>ロックオン中の敵に付くマーカー。</summary>
        public ScreenMarkerLayer Markers => _markers;
        /// <summary>撃破時に出る得点表示。</summary>
        public ScorePopupLayer Popups => _popups;

        /// <summary>UI一式を構築する。</summary>
        public void Build(GameAssets assets)
        {
            _assets = assets;
            var canvas = UiFactory.CreateCanvas("GameCanvas", transform);
            var root = canvas.GetComponent<RectTransform>();

            BuildHud(root, assets);
            BuildTitle(root);
            BuildResult(root);
            BuildHelp(root);

            ShowTitle(true);
            ShowResult(false);
            ShowHelp(false);
        }

        // ------------------------------------------------------------------ HUD

        private void BuildHud(RectTransform root, GameAssets assets)
        {
            var hud = UiFactory.CreatePanel("HUD", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            hud.offsetMin = Vector2.zero;
            hud.offsetMax = Vector2.zero;

            // 被弾フラッシュ(画面全体を赤く染める。最背面に置く)
            var flashRt = UiFactory.CreatePanel("DamageFlash", hud, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(1f, 0.15f, 0.2f, 0f));
            flashRt.offsetMin = Vector2.zero;
            flashRt.offsetMax = Vector2.zero;
            _damageFlash = flashRt.GetComponent<Image>();
            _damageFlash.enabled = false;

            // ロックオンマーカー(他のHUDより先に作り、文字の下に描かれるようにする)
            var markerRoot = UiFactory.CreatePanel("LockMarkers", hud, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            markerRoot.offsetMin = Vector2.zero;
            markerRoot.offsetMax = Vector2.zero;
            _markers = gameObject.AddComponent<ScreenMarkerLayer>();
            _markers.Build(markerRoot, UiFactory.RingSprite());

            // 得点表示(マーカーと同じく最背面寄り)
            var popupRoot = UiFactory.CreatePanel("ScorePopups", hud, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            popupRoot.offsetMin = Vector2.zero;
            popupRoot.offsetMax = Vector2.zero;
            _popups = gameObject.AddComponent<ScorePopupLayer>();
            _popups.Build(popupRoot);

            var tl = new Vector2(0f, 1f);
            var panel = UiFactory.CreatePanel("StatusPanel", hud, tl, tl, tl, new Vector2(24f, -24f),
                new Vector2(420f, 214f), new Color(0.02f, 0.05f, 0.1f, 0.55f));

            _score = UiFactory.CreateText("Score", panel, "SCORE 0", 30, TextAnchor.UpperLeft, UiFactory.Cyan,
                tl, tl, tl, new Vector2(16f, -12f), new Vector2(300f, 36f));
            _level = UiFactory.CreateText("Level", panel, "LV 1", 22, TextAnchor.UpperRight, UiFactory.Gold,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -14f),
                new Vector2(160f, 30f));
            _modeText = UiFactory.CreateText("Mode", panel, "STANDARD  DEF MID / ROF MID / PWR MID", 17,
                TextAnchor.UpperLeft, UiFactory.Dim, tl, tl, tl, new Vector2(16f, -50f), new Vector2(400f, 24f));
            _gunText = UiFactory.CreateText("Gun", panel, "GUN SINGLE", 17, TextAnchor.UpperLeft, UiFactory.Dim,
                tl, tl, tl, new Vector2(16f, -74f), new Vector2(200f, 24f));
            _wispText = UiFactory.CreateText("Wisp", panel, "WISP NONE", 17, TextAnchor.UpperLeft, UiFactory.Dim,
                tl, tl, tl, new Vector2(190f, -74f), new Vector2(200f, 24f));
            _subIcon = UiFactory.CreateIcon("SubIcon", panel, null, tl, tl, tl,
                new Vector2(16f, -98f), new Vector2(22f, 22f), UiFactory.Dim);
            _subText = UiFactory.CreateText("Sub", panel, "SUB ---", 17, TextAnchor.UpperLeft, UiFactory.Dim,
                tl, tl, tl, new Vector2(44f, -98f), new Vector2(260f, 24f));

            UiFactory.CreateBar("SubGauge", panel, tl, tl, tl, new Vector2(16f, -124f),
                new Vector2(388f, 8f), UiFactory.Cyan, out _subFill);
            UiFactory.CreateBar("HpGauge", panel, tl, tl, tl, new Vector2(16f, -140f),
                new Vector2(388f, 16f), new Color(0.3f, 1f, 0.6f), out _hpFill);
            UiFactory.CreateText("BoostLabel", panel, "BOOST", 13, TextAnchor.UpperLeft, UiFactory.Dim,
                tl, tl, tl, new Vector2(16f, -160f), new Vector2(80f, 18f));
            UiFactory.CreateBar("BoostGauge", panel, tl, tl, tl, new Vector2(76f, -162f),
                new Vector2(328f, 10f), new Color(1f, 0.72f, 0.3f), out _boostFill);

            // 自己ベスト。いま何点足りないのかが分かると、もう1回やる理由になる
            _bestText = UiFactory.CreateText("Best", panel, "BEST ---", 16, TextAnchor.UpperLeft, UiFactory.Dim,
                tl, tl, tl, new Vector2(16f, -180f), new Vector2(388f, 22f));

            _comboText = UiFactory.CreateText("Combo", hud, "", 34, TextAnchor.UpperCenter, UiFactory.Gold,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f),
                new Vector2(400f, 44f));
            // コンボが切れるまでの残り時間。いつ途切れるか見えないと繋ぎようがない
            var comboBar = UiFactory.CreateBar("ComboGauge", hud, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(200f, 10f),
                UiFactory.Gold, out _comboFill);
            _comboBar = comboBar != null ? comboBar.gameObject : null;
            if (_comboBar != null) _comboBar.SetActive(false);
            _timerText = UiFactory.CreateText("Timer", hud, "", 40, TextAnchor.UpperCenter, UiFactory.Cyan,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -80f),
                new Vector2(400f, 48f));
            _warnText = UiFactory.CreateText("Warning", hud, "", 30, TextAnchor.MiddleCenter, UiFactory.Warn,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 190f),
                new Vector2(700f, 44f));
            _lockText = UiFactory.CreateText("LockCount", hud, "", 22, TextAnchor.MiddleCenter, UiFactory.Gold,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -120f),
                new Vector2(400f, 30f));

            // 照準
            var cross = UiFactory.CreateText("Crosshair", hud, "+", 40, TextAnchor.MiddleCenter,
                new Color(0.6f, 0.95f, 1f, 0.65f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f));
            cross.name = "Crosshair";

            // ボスHPバー(右上のコンパクト表示)
            var tr = new Vector2(1f, 1f);
            _bossWrap = UiFactory.CreatePanel("BossBar", hud, tr, tr, tr, new Vector2(-24f, -24f),
                new Vector2(360f, 46f), new Color(0.12f, 0.02f, 0.05f, 0.6f));
            UiFactory.CreateText("BossLabel", _bossWrap, "WARNING — LARGE UNIT", 16, TextAnchor.UpperLeft,
                UiFactory.Warn, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(10f, -4f), new Vector2(340f, 20f));
            UiFactory.CreateBar("BossGauge", _bossWrap, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(10f, -26f), new Vector2(340f, 12f), new Color(1f, 0.32f, 0.35f), out _bossFill);
            _bossWrap.gameObject.SetActive(false);

            _bossDirArrow = UiFactory.CreateIcon("BossDirection", hud, assets != null ? assets.IconBoss : null,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(48f, 48f), new Color(1f, 0.4f, 0.4f, 0.9f));
            _bossDirArrow.gameObject.SetActive(false);

            // 動作状況の表示(F3で切り替え)
            _debugText = UiFactory.CreateText("DebugOverlay", hud, "", 16, TextAnchor.UpperRight,
                new Color(0.6f, 1f, 0.8f, 0.9f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -80f), new Vector2(420f, 120f));
            _debugText.enabled = false;

            // レーダー
            var br = new Vector2(1f, 0f);
            _radarRoot = UiFactory.CreatePanel("Radar", hud, br, br, br, new Vector2(-24f, 24f),
                new Vector2(220f, 220f), new Color(0.02f, 0.06f, 0.12f, 0.5f));
            UiFactory.CreateText("RadarLabel", _radarRoot, "RADAR", 14, TextAnchor.UpperCenter, UiFactory.Dim,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f),
                new Vector2(120f, 20f));
            var self = UiFactory.CreatePanel("RadarSelf", _radarRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f), UiFactory.Cyan);
            self.name = "RadarSelf";

            _radar = gameObject.AddComponent<RadarView>();
            _radar.Build(_radarRoot);
        }

        // ------------------------------------------------------------------ タイトル

        private void BuildTitle(RectTransform root)
        {
            _titleRoot = UiFactory.CreatePanel("Title", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.01f, 0.02f, 0.06f, 0.9f));
            _titleRoot.offsetMin = Vector2.zero;
            _titleRoot.offsetMax = Vector2.zero;

            var c = new Vector2(0.5f, 0.5f);
            UiFactory.CreateText("TitleName", _titleRoot, "GRAVITY ZERO", 88, TextAnchor.MiddleCenter,
                UiFactory.Cyan, c, c, c, new Vector2(0f, 300f), new Vector2(1200f, 110f));
            UiFactory.CreateText("TitleSub", _titleRoot, "3D FLIGHT SHOOTER", 26, TextAnchor.MiddleCenter,
                UiFactory.Dim, c, c, c, new Vector2(0f, 234f), new Vector2(1200f, 40f));

            var buttonSize = new Vector2(460f, 62f);
            UiFactory.CreateButton("BtnStart", _titleRoot, "START", 30,
                new Vector2(0f, 130f), buttonSize, () => StartNormalRequested?.Invoke());
            UiFactory.CreateButton("BtnChallenge", _titleRoot, "CHALLENGE MODE  (2分・無敵)", 24,
                new Vector2(0f, 56f), buttonSize, () => StartChallengeRequested?.Invoke(), UiFactory.Gold);
            UiFactory.CreateButton("BtnFree", _titleRoot, "FREE FLIGHT  (フィールド型・自由飛行)", 24,
                new Vector2(0f, -18f), buttonSize, () => StartFreeFlightRequested?.Invoke(),
                new Color(0.55f, 1f, 0.75f));
            _startLevelButton = UiFactory.CreateButton("BtnStartLevel", _titleRoot, "START LEVEL 1", 24,
                new Vector2(0f, -92f), buttonSize, () => CycleStartLevelRequested?.Invoke(), UiFactory.Dim);
            UiFactory.CreateButton("BtnHelp", _titleRoot, "HELP / 操作説明", 24,
                new Vector2(0f, -166f), buttonSize, () => HelpRequested?.Invoke(), UiFactory.Dim);

            _titleBest = UiFactory.CreateText("TitleBest", _titleRoot, "BEST 0", 24, TextAnchor.MiddleCenter,
                UiFactory.Dim, c, c, c, new Vector2(0f, -226f), new Vector2(600f, 34f));

            UiFactory.CreateText("TitleHint", _titleRoot,
                "通常プレイとチャレンジは奥行型(奥から来る敵を撃つ)、フリーフライトはフィールド型(3D自由飛行)です\n" +
                "マウス 照準   左クリック ショット   右クリック 一斉ロックオン   " +
                "E ブースト   Q ゼロシフト   H ヘルプ",
                20, TextAnchor.MiddleCenter, UiFactory.Dim, c, c, c, new Vector2(0f, -300f), new Vector2(1500f, 70f));
        }

        // ------------------------------------------------------------------ リザルト

        private void BuildResult(RectTransform root)
        {
            _resultRoot = UiFactory.CreatePanel("Result", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.02f, 0.01f, 0.03f, 0.94f));
            _resultRoot.offsetMin = Vector2.zero;
            _resultRoot.offsetMax = Vector2.zero;

            var c = new Vector2(0.5f, 0.5f);
            _resultTitle = UiFactory.CreateText("ResultTitle", _resultRoot, "GAME OVER", 76, TextAnchor.MiddleCenter,
                UiFactory.Warn, c, c, c, new Vector2(0f, 240f), new Vector2(1200f, 100f));
            _newRecord = UiFactory.CreateText("NewRecord", _resultRoot, "NEW RECORD!", 34, TextAnchor.MiddleCenter,
                UiFactory.Gold, c, c, c, new Vector2(0f, 170f), new Vector2(800f, 44f));
            _resultScore = UiFactory.CreateText("ResultScore", _resultRoot, "SCORE 0", 40, TextAnchor.MiddleCenter,
                Color.white, c, c, c, new Vector2(0f, 110f), new Vector2(800f, 50f));
            _resultKills = UiFactory.CreateText("ResultKills", _resultRoot, "KILLS 0", 26, TextAnchor.MiddleCenter,
                UiFactory.Dim, c, c, c, new Vector2(0f, 60f), new Vector2(800f, 36f));
            _resultStats = UiFactory.CreateText("ResultStats", _resultRoot, "", 24, TextAnchor.MiddleCenter,
                UiFactory.Dim, c, c, c, new Vector2(0f, 20f), new Vector2(900f, 36f));
            _resultBest = UiFactory.CreateText("ResultBest", _resultRoot, "BEST 0", 24, TextAnchor.MiddleCenter,
                UiFactory.Cyan, c, c, c, new Vector2(0f, -20f), new Vector2(800f, 36f));
            _resultRanking = UiFactory.CreateText("ResultRanking", _resultRoot, "", 22, TextAnchor.UpperCenter,
                UiFactory.Dim, c, c, c, new Vector2(0f, -160f), new Vector2(800f, 180f));
            UiFactory.CreateButton("BtnRestart", _resultRoot, "RESTART", 26,
                new Vector2(-150f, -290f), new Vector2(270f, 60f), () => RestartRequested?.Invoke());
            UiFactory.CreateButton("BtnResultTitle", _resultRoot, "TITLE", 26,
                new Vector2(150f, -290f), new Vector2(270f, 60f), () => ReturnToTitleRequested?.Invoke(),
                UiFactory.Dim);
        }

        // ------------------------------------------------------------------ ヘルプ

        private void BuildHelp(RectTransform root)
        {
            _helpRoot = UiFactory.CreatePanel("Help", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.01f, 0.02f, 0.05f, 0.92f));
            _helpRoot.offsetMin = Vector2.zero;
            _helpRoot.offsetMax = Vector2.zero;

            var c = new Vector2(0.5f, 0.5f);
            UiFactory.CreateText("HelpTitle", _helpRoot, "PAUSE / HELP", 48, TextAnchor.MiddleCenter,
                UiFactory.Cyan, c, c, c, new Vector2(0f, 400f), new Vector2(900f, 70f));
            _helpBody = UiFactory.CreateText("HelpBody", _helpRoot, "", 21, TextAnchor.UpperLeft, Color.white,
                c, c, c, new Vector2(-430f, -20f), new Vector2(860f, 640f));

            BuildOptions(_helpRoot);
            UiFactory.CreateButton("BtnResume", _helpRoot, "とじる / 再開", 24,
                new Vector2(-300f, -400f), new Vector2(270f, 56f), () => HelpRequested?.Invoke());
            // 事故った直後に死ぬまで待たずやり直せるように(ポーズ中のみ出す)
            _helpRestart = UiFactory.CreateButton("BtnHelpRestart", _helpRoot, "はじめからやり直す", 24,
                new Vector2(0f, -400f), new Vector2(270f, 56f), () => RestartRequested?.Invoke(),
                UiFactory.Gold);
            UiFactory.CreateButton("BtnHelpTitle", _helpRoot, "タイトルへ戻る", 24,
                new Vector2(300f, -400f), new Vector2(270f, 56f), () => ReturnToTitleRequested?.Invoke(),
                UiFactory.Dim);
        }

        /// <summary>
        /// ヘルプ画面をどの状況で出しているか。
        /// タイトルから開いたときは「やり直す」に意味が無いので隠す。
        /// </summary>
        public void SetHelpContext(bool inGame)
        {
            if (_helpRestart != null && _helpRestart.gameObject.activeSelf != inGame)
            {
                _helpRestart.gameObject.SetActive(inGame);
            }
        }

        // ------------------------------------------------------------------ オプション

        /// <summary>設定項目の種類。</summary>
        public enum OptionId
        {
            Sensitivity,
            InvertY,
            SfxVolume,
            BgmVolume,
            ScreenShake,
        }

        /// <summary>設定を1段階変える要求(direction は -1 / +1)。</summary>
        public System.Action<OptionId, int> OptionStepRequested;
        /// <summary>キー割り当ての変更要求。</summary>
        public System.Action<GameAction> RebindRequested;
        /// <summary>設定を既定へ戻す要求。</summary>
        public System.Action OptionsResetRequested;

        private readonly Dictionary<OptionId, Text> _optionValues = new Dictionary<OptionId, Text>();
        private readonly Dictionary<GameAction, Button> _keyButtons = new Dictionary<GameAction, Button>();
        private float _optionRow;

        private void BuildOptions(RectTransform parent)
        {
            var c = new Vector2(0.5f, 0.5f);
            var panel = UiFactory.CreatePanel("Options", parent, c, c, c, new Vector2(460f, -20f),
                new Vector2(880f, 660f), new Color(0.03f, 0.07f, 0.13f, 0.75f));

            UiFactory.CreateText("OptionsTitle", panel, "■ 設定", 24, TextAnchor.UpperLeft, UiFactory.Cyan,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -16f), new Vector2(300f, 30f));

            _optionRow = -60f;
            AddOptionRow(panel, "マウス感度", OptionId.Sensitivity);
            AddOptionRow(panel, "マウスY反転", OptionId.InvertY);
            AddOptionRow(panel, "効果音", OptionId.SfxVolume);
            AddOptionRow(panel, "BGM", OptionId.BgmVolume);
            AddOptionRow(panel, "画面の揺れ・点滅", OptionId.ScreenShake);

            _optionRow -= 14f;
            UiFactory.CreateText("KeysTitle", panel, "■ キー設定(押して変更)", 24, TextAnchor.UpperLeft,
                UiFactory.Cyan, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, _optionRow), new Vector2(420f, 30f));
            _optionRow -= 42f;

            foreach (var action in KeyConfig.AllActions)
            {
                AddKeyRow(panel, action);
            }

            UiFactory.CreateButton("BtnResetOptions", panel, "設定を既定に戻す", 20,
                new Vector2(0f, -288f), new Vector2(300f, 44f), () => OptionsResetRequested?.Invoke(),
                UiFactory.Dim);
        }

        private void AddOptionRow(RectTransform panel, string label, OptionId id)
        {
            var tl = new Vector2(0f, 1f);
            UiFactory.CreateText("Opt_" + id, panel, label, 20, TextAnchor.MiddleLeft, Color.white,
                tl, tl, tl, new Vector2(24f, _optionRow), new Vector2(280f, 32f));

            var minus = UiFactory.CreateButton("Minus_" + id, panel, "−", 22,
                Vector2.zero, new Vector2(44f, 32f), () => OptionStepRequested?.Invoke(id, -1));
            PlaceInRow(minus.GetComponent<RectTransform>(), 330f);

            var value = UiFactory.CreateText("Val_" + id, panel, "-", 20, TextAnchor.MiddleCenter,
                UiFactory.Gold, tl, tl, tl, new Vector2(384f, _optionRow), new Vector2(120f, 32f));
            _optionValues[id] = value;

            var plus = UiFactory.CreateButton("Plus_" + id, panel, "＋", 22,
                Vector2.zero, new Vector2(44f, 32f), () => OptionStepRequested?.Invoke(id, 1));
            PlaceInRow(plus.GetComponent<RectTransform>(), 514f);

            _optionRow -= 40f;
        }

        private void AddKeyRow(RectTransform panel, GameAction action)
        {
            var tl = new Vector2(0f, 1f);
            UiFactory.CreateText("Key_" + action, panel, KeyConfig.Label(action), 19, TextAnchor.MiddleLeft,
                Color.white, tl, tl, tl, new Vector2(24f, _optionRow), new Vector2(300f, 30f));

            var button = UiFactory.CreateButton("KeyBtn_" + action, panel, "---", 19,
                Vector2.zero, new Vector2(160f, 30f), () => RebindRequested?.Invoke(action), UiFactory.Gold);
            PlaceInRow(button.GetComponent<RectTransform>(), 330f);
            _keyButtons[action] = button;

            _optionRow -= 36f;
        }

        /// <summary>行の左端からの位置に部品を置く(ボタンは中央基準で作られるため補正する)。</summary>
        private void PlaceInRow(RectTransform rt, float x)
        {
            var tl = new Vector2(0f, 1f);
            rt.anchorMin = tl;
            rt.anchorMax = tl;
            rt.pivot = tl;
            rt.anchoredPosition = new Vector2(x, _optionRow);
        }

        /// <summary>設定とキー割り当ての表示を更新する。</summary>
        public void RefreshOptions(GameSettings settings, KeyConfig keys, GameAction? waitingFor)
        {
            if (settings != null)
            {
                SetOptionValue(OptionId.Sensitivity, settings.MouseSensitivity.ToString("0.000"));
                SetOptionValue(OptionId.InvertY, settings.InvertMouseY ? "ON" : "OFF");
                SetOptionValue(OptionId.SfxVolume, Mathf.RoundToInt(settings.SfxVolume * 100f) + "%");
                SetOptionValue(OptionId.BgmVolume, Mathf.RoundToInt(settings.BgmVolume * 100f) + "%");
                SetOptionValue(OptionId.ScreenShake,
                    settings.ScreenShake <= 0f ? "OFF" : Mathf.RoundToInt(settings.ScreenShake * 100f) + "%");
            }

            if (keys == null) return;
            foreach (var kv in _keyButtons)
            {
                bool waiting = waitingFor.HasValue && waitingFor.Value == kv.Key;
                UiFactory.SetButtonLabel(kv.Value, waiting ? "キーを押す..." : KeyConfig.DisplayName(keys.Get(kv.Key)));
            }
        }

        private void SetOptionValue(OptionId id, string text)
        {
            if (_optionValues.TryGetValue(id, out var label) && label != null) label.text = text;
        }

        /// <summary>動作状況の表示(F3)。</summary>
        public void SetDebugText(string text)
        {
            if (_debugText == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (_debugText.enabled != show) _debugText.enabled = show;
            if (show) _debugText.text = text;
        }

        // ------------------------------------------------------------------ 更新API

        // HUDは毎フレーム呼ばれる。文字列を毎回組み立てるとゴミが増えて
        // 非力な環境で効いてくるため、値が変わったときだけ更新する。
        private int _lastScore = -1, _lastLevel = -1, _lastGun = -1, _lastWisp = -1;
        private int _lastCombo = -1, _lastLock = -1, _lastTimer = -1, _lastBest = -1;
        private bool _lastAheadOfBest;
        private SubWeaponType _lastSub = (SubWeaponType)(-1);
        private FlightModeDef _lastMode;
        private string _lastWarning = "";

        public void SetScore(int score)
        {
            if (_score == null || score == _lastScore) return;
            _lastScore = score;
            _score.text = "SCORE " + score;
        }

        public void SetLevel(int level)
        {
            if (_level == null || level == _lastLevel) return;
            _lastLevel = level;
            _level.text = "LV " + level;
        }

        public void SetHp(float ratio) => UiFactory.SetBar(_hpFill, ratio);

        public void SetMode(FlightModeDef mode)
        {
            if (_modeText == null || mode == null || mode == _lastMode) return;
            _lastMode = mode;
            _modeText.text = $"{mode.EnName}  DEF {mode.TraitDef} / ROF {mode.TraitFire} / PWR {mode.TraitPower}";
            _modeText.color = mode.Color;
        }

        public void SetSub(SubWeaponType type, float gauge)
        {
            if (type != _lastSub)
            {
                _lastSub = type;
                var def = SubWeapons.Get(type);
                if (_subText != null)
                {
                    _subText.text = "SUB " + (def != null ? def.Name : "---");
                    _subText.color = def != null ? def.Color : UiFactory.Dim;
                }
                if (_subFill != null && def != null) _subFill.color = def.Color;
                if (_subIcon != null)
                {
                    var sprite = SubIcon(type);
                    _subIcon.sprite = sprite;
                    _subIcon.enabled = sprite != null;
                    _subIcon.color = def != null ? def.Color : UiFactory.Dim;
                }
            }
            UiFactory.SetBar(_subFill, gauge);
        }

        private Sprite SubIcon(SubWeaponType type)
        {
            if (_assets == null) return null;
            switch (type)
            {
                case SubWeaponType.Missile: return _assets.IconMissile;
                case SubWeaponType.Gravity: return _assets.IconSpiral;
                case SubWeaponType.Comet: return _assets.IconWarp;
                case SubWeaponType.Halberd: return _assets.IconLock;
                default: return null;
            }
        }

        public void SetGun(int shotLevel)
        {
            if (_gunText == null || shotLevel == _lastGun) return;
            _lastGun = shotLevel;
            _gunText.text = "GUN " + ScoreBoard.ShotLevelName(shotLevel);
            _gunText.color = shotLevel >= 3 ? UiFactory.Gold : shotLevel == 2 ? UiFactory.Cyan : UiFactory.Dim;
        }

        public void SetWisp(int count)
        {
            if (_wispText == null || count == _lastWisp) return;
            _lastWisp = count;
            _wispText.text = count > 0 ? $"WISP x{count}" : "WISP NONE";
            _wispText.color = count > 0 ? new Color(0.4f, 1f, 0.93f) : UiFactory.Dim;
        }

        /// <summary>
        /// コンボ表示。<paramref name="remainRatio"/> は途切れるまでの残り(1→0)で、
        /// 細いバーとして出す。あと何秒繋げられるのかが見えないと狙って伸ばせない。
        /// </summary>
        public void SetCombo(int combo, float remainRatio = 0f)
        {
            bool show = combo >= 2;
            if (_comboText != null && combo != _lastCombo)
            {
                _lastCombo = combo;
                _comboText.text = show ? $"COMBO x{combo}" : "";
            }
            if (_comboBar != null && _comboBar.activeSelf != show) _comboBar.SetActive(show);
            if (show) UiFactory.SetBar(_comboFill, remainRatio);
        }

        /// <summary>
        /// 自己ベスト。超えているあいだは金色にして、記録更新中であることを見せる。
        /// </summary>
        public void SetBest(int best, int score)
        {
            if (_bestText == null) return;
            bool ahead = score > best;
            if (best == _lastBest && ahead == _lastAheadOfBest) return;
            _lastBest = best;
            _lastAheadOfBest = ahead;

            _bestText.text = ahead ? $"BEST {best}  — 記録更新中" : $"BEST {best}";
            _bestText.color = ahead ? UiFactory.Gold : UiFactory.Dim;
        }

        public void SetLockCount(int count)
        {
            if (_lockText == null || count == _lastLock) return;
            _lastLock = count;
            _lockText.text = count > 0 ? $"LOCK {count} / {Tuning.MaxLocks}" : "";
        }

        public void SetChallengeTime(float seconds, bool visible)
        {
            if (_timerText == null) return;
            int s = visible ? Mathf.Max(0, Mathf.CeilToInt(seconds)) : -1;
            if (s == _lastTimer) return;
            _lastTimer = s;

            if (s < 0) { _timerText.text = ""; return; }
            _timerText.text = $"{s / 60:0}:{s % 60:00}";
            _timerText.color = s <= 10 ? UiFactory.Warn : UiFactory.Cyan;
        }

        public void SetWarning(string message)
        {
            if (_warnText == null) return;
            message = message ?? "";
            if (message == _lastWarning) return;
            _lastWarning = message;
            _warnText.text = message;
        }

        /// <summary>ブーストの残量。空に近いほど赤く見せる。</summary>
        public void SetBoost(float ratio, bool exhausted)
        {
            UiFactory.SetBar(_boostFill, ratio);
            if (_boostFill == null) return;
            _boostFill.color = exhausted
                ? new Color(1f, 0.35f, 0.3f, 0.5f + Mathf.PingPong(Time.time * 3f, 0.5f))
                : new Color(1f, 0.72f, 0.3f);
        }

        /// <summary>
        /// 被弾したときの赤いフラッシュ。
        /// 弾が小さくて「いつ当たったか分からない」のを防ぐための一番強い合図。
        /// </summary>
        public void SetDamageFlash(float amount)
        {
            if (_damageFlash == null) return;
            float a = Mathf.Clamp01(amount);
            _damageFlash.color = new Color(1f, 0.15f, 0.2f, a * 0.42f);
            if (_damageFlash.enabled != a > 0.001f) _damageFlash.enabled = a > 0.001f;
        }

        /// <summary>いまの被弾フラッシュの強さ(テスト用)。</summary>
        public float DamageFlash => _damageFlash != null ? _damageFlash.color.a : 0f;

        public void SetBoss(bool active, float ratio)
        {
            if (_bossWrap == null) return;
            if (_bossWrap.gameObject.activeSelf != active) _bossWrap.gameObject.SetActive(active);
            UiFactory.SetBar(_bossFill, ratio);
            if (_bossFill != null)
            {
                // 残りHPが1/4を切ったら明滅させる
                bool critical = active && ratio < 0.25f;
                float pulse = critical ? 0.5f + Mathf.PingPong(Time.time * 3f, 0.5f) : 1f;
                _bossFill.color = new Color(1f, 0.32f, 0.35f, pulse);
            }
        }

        /// <summary>画面外のボスの方向を示す(簡易オフスクリーンインジケータ)。</summary>
        public void SetBossDirection(bool visible, Vector2 screenOffset, float angleDeg)
        {
            if (_bossDirArrow == null) return;
            if (_bossDirArrow.gameObject.activeSelf != visible) _bossDirArrow.gameObject.SetActive(visible);
            if (!visible) return;
            _bossDirArrow.rectTransform.anchoredPosition = screenOffset;
            _bossDirArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
        }

        public void ShowTitle(bool show)
        {
            if (_titleRoot != null) _titleRoot.gameObject.SetActive(show);
        }

        public void ShowHelp(bool show)
        {
            if (_helpRoot != null) _helpRoot.gameObject.SetActive(show);
        }

        public void ShowResult(bool show)
        {
            if (_resultRoot != null) _resultRoot.gameObject.SetActive(show);
        }

        public bool IsTitleVisible => _titleRoot != null && _titleRoot.gameObject.activeSelf;
        public bool IsHelpVisible => _helpRoot != null && _helpRoot.gameObject.activeSelf;
        public bool IsResultVisible => _resultRoot != null && _resultRoot.gameObject.activeSelf;

        /// <summary>コンボの残り時間バーが出ているか(テスト用)。</summary>
        public bool IsComboVisible => _comboBar != null && _comboBar.activeSelf;
        /// <summary>コンボの残り時間バーの量(テスト用)。</summary>
        public float ComboRatio => _comboFill != null ? _comboFill.rectTransform.localScale.x : 0f;
        /// <summary>自己ベストの表示文字列(テスト用)。</summary>
        public string BestLabel => _bestText != null ? _bestText.text : "";

        public void SetTitleInfo(int best, int startLevel)
        {
            if (_titleBest != null) _titleBest.text = "BEST " + best;
            UiFactory.SetButtonLabel(_startLevelButton, "START LEVEL " + startLevel);
        }

        public void SetResult(bool challenge, int score, int kills, int maxCombo, int graze, int best,
            bool newRecord, IReadOnlyList<int> ranking)
        {
            if (_resultTitle != null)
            {
                _resultTitle.text = challenge ? "TIME UP" : "GAME OVER";
                _resultTitle.color = challenge ? UiFactory.Gold : UiFactory.Warn;
            }
            if (_resultScore != null) _resultScore.text = "SCORE " + score;
            if (_resultKills != null) _resultKills.text = "KILLS " + kills;
            if (_resultStats != null) _resultStats.text = $"MAX COMBO x{maxCombo}   GRAZE {graze}";
            if (_resultBest != null) _resultBest.text = "BEST " + best;
            if (_newRecord != null) _newRecord.gameObject.SetActive(newRecord);

            if (_resultRanking != null)
            {
                if (challenge || ranking == null)
                {
                    _resultRanking.text = "";
                }
                else
                {
                    var sb = new StringBuilder("— RANKING —\n");
                    for (int i = 0; i < ranking.Count; i++)
                    {
                        sb.Append(i + 1).Append(".  ").Append(ranking[i]);
                        if (ranking[i] == score) sb.Append("   <<");
                        sb.Append('\n');
                    }
                    _resultRanking.text = sb.ToString();
                }
            }
        }

        public void SetHelpText(KeyConfig keys, FlightModeDef mode, FlightStyle style = FlightStyle.Depth)
        {
            if (_helpBody == null) return;
            var sb = new StringBuilder();
            sb.AppendLine("■ 照準(マウス)");
            sb.AppendLine("  マウス移動   照準(奥行型では自機の上下左右、フィールド型では機首の向き)");
            sb.AppendLine("  左クリック   ショット      右クリック   一斉ロックオン");
            sb.AppendLine();

            if (style == FlightStyle.Depth)
            {
                sb.AppendLine("■ 飛行(奥行型:通常プレイ / チャレンジ)");
                sb.AppendLine("  W / S / ↑ / ↓   上下移動        A / D / ← / →   左右移動");
                sb.AppendLine("  前進は自動。E のブーストで一気に加速します");
                sb.AppendLine("  ※ 宙返り・Uターン・バレルロールは奥行型では使えません");
                sb.AppendLine("  ※ ゼロシフト(Q)は左右への瞬間移動になります");
            }
            else
            {
                sb.AppendLine("■ 飛行(フィールド型:フリーフライト)");
                sb.AppendLine("  W / S        スロットル(前進 / ブレーキ) ※入力が無くてもゆっくり自動前進します");
                sb.AppendLine("  A / D        旋回(横滑りを伴う)");
                sb.AppendLine("  ↑ / ↓       機首の上げ下げ      ← / →   ロール");
                sb.AppendLine("  左ALT + 方向 平行移動(スライド)");
                sb.AppendLine();
                sb.AppendLine("■ 曲技飛行(スターフォックス風・フィールド型のみ)");
                sb.AppendLine("  W を2回        宙返り(前方へ一回転)");
                sb.AppendLine("  S を2回        Uターン(進行方向を反転)");
                sb.AppendLine("  A / D を2回    バレルロール(実行中は敵弾を弾く)");
                sb.AppendLine("  Q             ゼロシフト(前方へ長距離ワープ)");
            }
            sb.AppendLine();
            sb.AppendLine("■ ルール");
            sb.AppendLine("  ・武装のキーは右の「キー設定」から変更できます");
            sb.AppendLine("  ・敵との接触ではダメージを受けません。被弾は敵弾だけです");
            sb.AppendLine("  ・ロックオン中の敵には青い円のマーカーが付きます");
            sb.AppendLine("  ・2.5秒以内に倒し続けるとコンボ、敵すれすれの通過でグレイズボーナス");
            sb.AppendLine();
            sb.AppendLine("■ 機体モード");
            for (int i = 0; i < FlightModes.Count; i++)
            {
                var m = FlightModes.Get(i);
                string mark = m == mode ? "▶" : " ";
                sb.AppendLine($"  {mark} {m.EnName,-9} {m.Description}");
            }
            _helpBody.text = sb.ToString();
        }
    }
}
