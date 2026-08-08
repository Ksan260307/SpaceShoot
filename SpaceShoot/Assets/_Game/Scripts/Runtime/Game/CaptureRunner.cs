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

            // タイトル画面
            yield return new WaitForSeconds(1.0f);
            yield return Shot("01_title");

            // 通常プレイ開始:旋回しながら撃つ(アリーナ内を回り続ける)
            _game.StartGame(GameMode.Normal);
            input.Override = new FlightInput { Throttle = 1f, Yaw = 0.35f, Fire = true };
            yield return new WaitForSeconds(2.5f);
            yield return Shot("02_flight");

            // 大きく旋回して敵を追う
            input.Override = new FlightInput { Throttle = 1f, Yaw = 0.9f, Fire = true };
            yield return new WaitForSeconds(2.0f);
            yield return Shot("03_turn");

            // ゼロシフト(前方への長距離ワープ)
            input.Override = new FlightInput { Throttle = 0.5f, Blink = true };
            yield return new WaitForSeconds(0.08f);
            input.Override = new FlightInput { Throttle = 0.5f };
            yield return new WaitForSeconds(0.25f);
            yield return Shot("03b_zeroshift");

            // 宙返り(前進キーのダブルタップ)
            input.Override = new FlightInput { Throttle = 1f };
            yield return new WaitForSeconds(0.05f);
            input.Override = new FlightInput();
            yield return new WaitForSeconds(0.05f);
            input.Override = new FlightInput { Throttle = 1f };
            yield return new WaitForSeconds(0.45f);
            yield return Shot("04_loop");

            // 一斉ロックオン(捕捉した敵にマーカーが付く)
            input.Override = new FlightInput { Throttle = 0.6f, Yaw = 0.3f, Lock = true };
            yield return new WaitForSeconds(2.4f);
            yield return Shot("05_lockon");
            input.Override = new FlightInput { Throttle = 0.6f };
            yield return new WaitForSeconds(0.35f);
            yield return Shot("06_volley");

            // サブ武器(ミサイル)
            _game.Sub.Equip(SubWeaponType.Missile);
            input.Override = new FlightInput { Throttle = 0.6f, Sub = true, Fire = true };
            yield return new WaitForSeconds(0.5f);
            yield return Shot("07_missiles");

            // ボス戦(スクリーンショット用にボスの方を向く)
            _game.SpawnBoss();
            input.Override = new FlightInput { Throttle = 0.4f, Fire = true };
            yield return new WaitForSeconds(2.2f);
            LookAtBoss();
            yield return new WaitForSeconds(0.4f);
            yield return Shot("08_boss");

            // バレルロール
            input.Override = new FlightInput { Strafe = 1f };
            yield return new WaitForSeconds(0.05f);
            input.Override = new FlightInput();
            yield return new WaitForSeconds(0.05f);
            input.Override = new FlightInput { Strafe = 1f };
            yield return new WaitForSeconds(0.25f);
            yield return Shot("09_barrelroll");

            // ヘルプ(ポーズ)画面
            input.Override = new FlightInput();
            _game.ToggleHelp();
            yield return new WaitForSeconds(0.4f);
            yield return Shot("10_help");
            _game.ToggleHelp();

            // リザルト
            _game.DamagePlayer(9999f);
            yield return new WaitForSeconds(1.6f);
            yield return Shot("11_result");

            Debug.Log($"[GravityZero] キャプチャ完了: {_shot} 枚 -> {_outputDir}");
            yield return new WaitForSeconds(0.3f);
            Application.Quit();
        }

        /// <summary>撮影のためにボスの方向へ機首を向ける。</summary>
        private void LookAtBoss()
        {
            var boss = _game.Boss;
            if (boss == null || !boss.Active) return;
            Vector3 dir = boss.transform.position - _game.Flight.Position;
            if (dir.sqrMagnitude < 1f) return;
            _game.Flight.Rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        private IEnumerator Shot(string name)
        {
            _shot++;
            string path = Path.Combine(_outputDir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            // 実際にファイルが書かれるまで数フレーム待つ
            for (int i = 0; i < 4; i++) yield return new WaitForEndOfFrame();
            float fps = Time.smoothDeltaTime > 0f ? 1f / Time.smoothDeltaTime : 0f;
            Debug.Log($"[GravityZero] screenshot: {name} ({fps:0.0} fps) -> {path}");
        }
    }
}
