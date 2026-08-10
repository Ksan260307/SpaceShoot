using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 動作確認用の自動デモ。実行時引数 <c>-gzcapture &lt;出力先&gt;</c> を付けて起動すると、
    /// 台本どおりに操作しながらスクリーンショットを撮って終了する。
    /// (人が触らなくても「本当に動いているか」を目で確認できるようにするための仕掛け)
    /// </summary>
    public sealed class CaptureRunner : MonoBehaviour
    {
        public const string Flag = "-gzcapture";

        private GameDirector _game;
        private string _outputDir;
        private int _shot;

        /// <summary>コマンドライン引数から出力先を取り出す。指定が無ければ null。</summary>
        public static string GetOutputDirectory()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == Flag) return args[i + 1];
            }
            return null;
        }

        public void Begin(GameDirector game, string outputDir)
        {
            _game = game;
            _outputDir = outputDir;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            Directory.CreateDirectory(_outputDir);
            var input = _game.Input;

            // ---------- タイトル ----------
            yield return new WaitForSeconds(1.0f);
            yield return Shot("01_title");

            // ---------- 通常プレイ(奥行型) ----------
            _game.StartGame(GameMode.Normal);
            input.Override = new FlightInput { Strafe = 0.6f, Fire = true };
            yield return new WaitForSeconds(2.5f);
            yield return Shot("02_depth");

            input.Override = new FlightInput { Strafe = -0.8f, Lift = 0.5f, Fire = true };
            yield return new WaitForSeconds(1.5f);
            yield return Shot("03_depth_move");

            // 編隊(壁)が正面から迫ってくるところ
            _game.SpawnPattern(PatternLibrary.Find("WALL"));
            input.Override = new FlightInput { Fire = true };
            yield return new WaitForSeconds(2.3f);
            yield return Shot("03b_formation");

            // ブーストで編隊を抜き去る(ゲージが減り、取り逃がすと WAVE MISSED)
            input.Override = new FlightInput { Boost = true, Fire = true };
            yield return new WaitForSeconds(2.2f);
            yield return Shot("03c_boost");

            // ゼロシフト(奥行型では左右へ跳ぶ)
            input.Override = new FlightInput { Strafe = 1f, Blink = true };
            yield return new WaitForSeconds(0.06f);
            input.Override = new FlightInput { Fire = true };
            yield return new WaitForSeconds(0.1f);
            yield return Shot("04_zeroshift");

            // 一斉ロックオン(捕捉した敵に青い円のマーカーが付く)
            input.Override = new FlightInput { Lock = true };
            yield return new WaitForSeconds(2.4f);
            yield return Shot("05_lockon");
            input.Override = new FlightInput();
            yield return new WaitForSeconds(0.35f);
            yield return Shot("06_volley");

            // サブ武器(ミサイル)
            _game.Sub.Equip(SubWeaponType.Missile);
            input.Override = new FlightInput { Sub = true, Fire = true };
            yield return new WaitForSeconds(0.5f);
            yield return Shot("07_missiles");

            // ボス戦
            _game.SpawnBoss();
            input.Override = new FlightInput { Fire = true };
            yield return new WaitForSeconds(2.6f);
            yield return Shot("08_boss");

            // リザルト
            input.Override = new FlightInput();
            _game.DamagePlayer(9999f);
            yield return new WaitForSeconds(1.6f);
            yield return Shot("09_result");

            // ---------- フリーフライト(フィールド型) ----------
            _game.ReturnToTitle();
            _game.StartGame(GameMode.Free);
            input.Override = new FlightInput { Throttle = 1f, Yaw = 0.5f, Fire = true };
            yield return new WaitForSeconds(2.0f);
            yield return Shot("10_freeflight");

            // 宙返り(前進キーのダブルタップ。フィールド型でのみ使える)
            input.Override = new FlightInput { Throttle = 1f };
            yield return new WaitForSeconds(0.05f);
            input.Override = new FlightInput();
            yield return new WaitForSeconds(0.05f);
            input.Override = new FlightInput { Throttle = 1f };
            yield return new WaitForSeconds(0.45f);
            yield return Shot("11_loop");

            // バレルロール
            input.Override = new FlightInput { Strafe = 1f };
            yield return new WaitForSeconds(0.05f);
            input.Override = new FlightInput();
            yield return new WaitForSeconds(0.05f);
            input.Override = new FlightInput { Strafe = 1f };
            yield return new WaitForSeconds(0.25f);
            yield return Shot("12_barrelroll");

            // ヘルプ(一時停止)
            input.Override = new FlightInput();
            _game.ToggleHelp();
            yield return new WaitForSeconds(0.4f);
            yield return Shot("13_help");
            _game.ToggleHelp();

            Debug.Log($"[GravityZero] キャプチャ完了: {_shot} 枚 -> {_outputDir}");
            yield return new WaitForSeconds(0.3f);
            Application.Quit();
        }

        // ---------- フレーム時間の計測 ----------
        // スクリーンショットの書き出しは1フレームだけ極端に重く、その直後の smoothDeltaTime を
        // 読んでも本来の速さは分からない。撮影の前の区間を実測して平均と最悪値を出す。
        private readonly System.Collections.Generic.List<float> _frames =
            new System.Collections.Generic.List<float>(4096);

        private void Update()
        {
            if (_outputDir != null) _frames.Add(Time.unscaledDeltaTime);
        }

        private string MeasureAndReset()
        {
            if (_frames.Count == 0) return "計測なし";

            float total = 0f;
            float worst = 0f;
            for (int i = 0; i < _frames.Count; i++)
            {
                total += _frames[i];
                if (_frames[i] > worst) worst = _frames[i];
            }
            float avg = total / _frames.Count;
            int count = _frames.Count;
            _frames.Clear();

            return $"平均 {(avg > 0f ? 1f / avg : 0f):0.0} fps / 最悪 {(worst > 0f ? 1f / worst : 0f):0.0} fps" +
                   $" / {count} フレーム";
        }

        private IEnumerator Shot(string name)
        {
            _shot++;
            string path = Path.Combine(_outputDir, name + ".png");
            string perf = MeasureAndReset();

            ScreenCapture.CaptureScreenshot(path);
            // 実際にファイルが書かれるまで数フレーム待つ
            for (int i = 0; i < 4; i++) yield return new WaitForEndOfFrame();
            _frames.Clear(); // 撮影中の重いフレームは次の区間に混ぜない

            Debug.Log($"[GravityZero] screenshot: {name} ({perf}) -> {path}");
        }
    }
}
