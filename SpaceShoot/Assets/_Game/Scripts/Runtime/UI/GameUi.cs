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
        private Image _hpFill, _subFill, _bossFill;
        private RectTransform _bossWrap, _radarRoot;
        private RadarView _radar;
        private Image _bossDirArrow;
        private ScreenMarkerLayer _markers;

        // タイトル
        private RectTransform _titleRoot;
        private Text _titleBest, _titleStartLevel;

        // リザルト
        private RectTransform _resultRoot;
        private Text _resultTitle, _resultScore, _resultKills, _resultStats, _resultBest, _resultRanking, _newRecord;

        // ヘルプ
        private RectTransform _helpRoot;
        private Text _helpBody;

        public RadarView Radar => _radar;
        /// <summary>ロックオン中の敵に付くマーカー。</summary>
        public ScreenMarkerLayer Markers => _markers;

        /// <summary>UI一式を構築する。</summary>
        public void Build(GameAssets assets)
        {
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

            // ロックオンマーカー(他のHUDより先に作り、文字の下に描かれるようにする)
            var markerRoot = UiFactory.CreatePanel("LockMarkers", hud, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            markerRoot.offsetMin = Vector2.zero;
            markerRoot.offsetMax = Vector2.zero;
            _markers = gameObject.AddComponent<ScreenMarkerLayer>();
            _markers.Build(markerRoot, assets != null ? assets.IconLock : null);

            var tl = new Vector2(0f, 1f);
            var panel = UiFactory.CreatePanel("StatusPanel", hud, tl, tl, tl, new Vector2(24f, -24f),
                new Vector2(420f, 168f), new Color(0.02f, 0.05f, 0.1f, 0.55f));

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
            _subText = UiFactory.CreateText("Sub", panel, "SUB ---", 17, TextAnchor.UpperLeft, UiFactory.Dim,
                tl, tl, tl, new Vector2(16f, -98f), new Vector2(260f, 24f));

            UiFactory.CreateBar("SubGauge", panel, tl, tl, tl, new Vector2(16f, -124f),
                new Vector2(388f, 8f), UiFactory.Cyan, out _subFill);
            UiFactory.CreateBar("HpGauge", panel, tl, tl, tl, new Vector2(16f, -140f),
                new Vector2(388f, 16f), new Color(0.3f, 1f, 0.6f), out _hpFill);

            _comboText = UiFactory.CreateText("Combo", hud, "", 34, TextAnchor.UpperCenter, UiFactory.Gold,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f),
                new Vector2(400f, 44f));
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
                UiFactory.Cyan, c, c, c, new Vector2(0f, 230f), new Vector2(1200f, 110f));
            UiFactory.CreateText("TitleSub", _titleRoot, "3D FIELD FLIGHT SHOOTER", 26, TextAnchor.MiddleCenter,
                UiFactory.Dim, c, c, c, new Vector2(0f, 160f), new Vector2(1200f, 40f));

            UiFactory.CreateText("TitleKeys", _titleRoot,
                "[1] START      [2] CHALLENGE MODE      [3] FREE FLIGHT\n" +
                "[L] START LEVEL      [H] HELP / KEY CONFIG",
                26, TextAnchor.MiddleCenter, Color.white, c, c, c, new Vector2(0f, 10f), new Vector2(1400f, 90f));

            _titleStartLevel = UiFactory.CreateText("TitleLevel", _titleRoot, "START LEVEL 1", 24,
                TextAnchor.MiddleCenter, UiFactory.Gold, c, c, c, new Vector2(0f, -70f), new Vector2(600f, 34f));
            _titleBest = UiFactory.CreateText("TitleBest", _titleRoot, "BEST 0", 24, TextAnchor.MiddleCenter,
                UiFactory.Dim, c, c, c, new Vector2(0f, -110f), new Vector2(600f, 34f));

            UiFactory.CreateText("TitleHint", _titleRoot,
                "マウス 照準(機首=カメラ)   左クリック ショット   右クリック 一斉ロックオン\n" +
                "W/S スロットル(2回押しで宙返り / Uターン)   A/D 旋回(2回押しでバレルロール)   " +
                "E ブースト   Q ゼロシフト(前方へ瞬間移動)",
                20, TextAnchor.MiddleCenter, UiFactory.Dim, c, c, c, new Vector2(0f, -200f), new Vector2(1500f, 70f));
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
            UiFactory.CreateText("ResultHint", _resultRoot, "[R] RESTART      [T] TITLE", 26,
                TextAnchor.MiddleCenter, Color.white, c, c, c, new Vector2(0f, -260f), new Vector2(900f, 40f));
        }

        // ------------------------------------------------------------------ ヘルプ

        private void BuildHelp(RectTransform root)
        {
            _helpRoot = UiFactory.CreatePanel("Help", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.01f, 0.02f, 0.05f, 0.9f));
            _helpRoot.offsetMin = Vector2.zero;
            _helpRoot.offsetMax = Vector2.zero;

            var c = new Vector2(0.5f, 0.5f);
            UiFactory.CreateText("HelpTitle", _helpRoot, "PAUSE / HELP", 54, TextAnchor.MiddleCenter,
                UiFactory.Cyan, c, c, c, new Vector2(0f, 330f), new Vector2(900f, 70f));
            _helpBody = UiFactory.CreateText("HelpBody", _helpRoot, "", 22, TextAnchor.UpperLeft, Color.white,
                c, c, c, new Vector2(0f, -30f), new Vector2(1300f, 620f));
            UiFactory.CreateText("HelpHint", _helpRoot, "[H] 再開      [T] タイトルへ戻る", 24,
                TextAnchor.MiddleCenter, UiFactory.Dim, c, c, c, new Vector2(0f, -390f), new Vector2(900f, 40f));
        }

        // ------------------------------------------------------------------ 更新API

        public void SetScore(int score) { if (_score != null) _score.text = "SCORE " + score; }
        public void SetLevel(int level) { if (_level != null) _level.text = "LV " + level; }
        public void SetHp(float ratio) => UiFactory.SetBar(_hpFill, ratio);

        public void SetMode(FlightModeDef mode)
        {
            if (_modeText == null || mode == null) return;
            _modeText.text = $"{mode.EnName}  DEF {mode.TraitDef} / ROF {mode.TraitFire} / PWR {mode.TraitPower}";
            _modeText.color = mode.Color;
        }

        public void SetSub(SubWeaponType type, float gauge)
        {
            if (_subText != null)
            {
                var def = SubWeapons.Get(type);
                _subText.text = "SUB " + (def != null ? def.Name : "---");
                _subText.color = def != null ? def.Color : UiFactory.Dim;
                if (_subFill != null && def != null) _subFill.color = def.Color;
            }
            UiFactory.SetBar(_subFill, gauge);
        }

        public void SetGun(int shotLevel)
        {
            if (_gunText == null) return;
            _gunText.text = "GUN " + ScoreBoard.ShotLevelName(shotLevel);
            _gunText.color = shotLevel >= 3 ? UiFactory.Gold : shotLevel == 2 ? UiFactory.Cyan : UiFactory.Dim;
        }

        public void SetWisp(int count)
        {
            if (_wispText == null) return;
            _wispText.text = count > 0 ? $"WISP x{count}" : "WISP NONE";
            _wispText.color = count > 0 ? new Color(0.4f, 1f, 0.93f) : UiFactory.Dim;
        }

        public void SetCombo(int combo)
        {
            if (_comboText == null) return;
            _comboText.text = combo >= 2 ? $"COMBO x{combo}" : "";
        }

        public void SetLockCount(int count)
        {
            if (_lockText == null) return;
            _lockText.text = count > 0 ? $"LOCK {count} / {Tuning.MaxLocks}" : "";
        }

        public void SetChallengeTime(float seconds, bool visible)
        {
            if (_timerText == null) return;
            if (!visible) { _timerText.text = ""; return; }
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            _timerText.text = $"{s / 60:0}:{s % 60:00}";
            _timerText.color = s <= 10 ? UiFactory.Warn : UiFactory.Cyan;
        }

        public void SetWarning(string message)
        {
            if (_warnText == null) return;
            _warnText.text = message ?? "";
        }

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

        public void SetTitleInfo(int best, int startLevel)
        {
            if (_titleBest != null) _titleBest.text = "BEST " + best;
            if (_titleStartLevel != null) _titleStartLevel.text = "START LEVEL " + startLevel;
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

        public void SetHelpText(KeyConfig keys, FlightModeDef mode)
        {
            if (_helpBody == null) return;
            var sb = new StringBuilder();
            sb.AppendLine("■ 照準(マウス)");
            sb.AppendLine("  マウス移動   機首の向き = カメラの向き = ショットの照準");
            sb.AppendLine("  左クリック   ショット      右クリック   一斉ロックオン");
            sb.AppendLine();
            sb.AppendLine("■ 飛行(フィールド型・3D自由飛行)");
            sb.AppendLine("  W / S        スロットル(前進 / ブレーキ) ※入力が無くてもゆっくり自動前進します");
            sb.AppendLine("  A / D        旋回(横滑りを伴う)");
            sb.AppendLine("  ↑ / ↓       機首の上げ下げ      ← / →   ロール");
            sb.AppendLine("  左ALT + 方向 平行移動(スライド)");
            sb.AppendLine();
            sb.AppendLine("■ 曲技飛行(スターフォックス風)");
            sb.AppendLine("  W を2回        宙返り(前方へ一回転)");
            sb.AppendLine("  S を2回        Uターン(進行方向を反転)");
            sb.AppendLine("  A / D を2回    バレルロール(実行中は敵弾を弾く)");
            sb.AppendLine();
            sb.AppendLine("■ 武装");
            foreach (var action in KeyConfig.AllActions)
            {
                sb.AppendLine($"  {KeyConfig.DisplayName(keys.Get(action)),-10} {KeyConfig.Label(action)}");
            }
            sb.AppendLine();
            sb.AppendLine("■ ルール");
            sb.AppendLine("  ・敵との接触ではダメージを受けません。被弾は敵弾だけです");
            sb.AppendLine("  ・ゼロシフトは機首方向へ長距離ワープします(接近・離脱の両方に使えます)");
            sb.AppendLine("  ・ロックオン中の敵には黄色いマーカーが付きます");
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
