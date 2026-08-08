using System;
using UnityEditor;
using UnityEngine;

namespace GravityZero.EditorTools
{
    /// <summary>
    /// バッチモード(-executeMethod)から呼ぶ入口。
    /// CI や自動確認から、アセット結線 → シーン生成 → 静止画確認 までを実行できる。
    /// </summary>
    public static class BatchTools
    {
        /// <summary>アセット結線とシーン生成をまとめて行う。</summary>
        public static void SetupAll()
        {
            try
            {
                ProjectScaffold.Restore();
                GameSceneBuilder.RebuildScene();
                Debug.Log("[GravityZero] SetupAll 完了");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[GravityZero] SetupAll 失敗: " + e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        /// <summary>アセット結線だけを行う。</summary>
        public static void RebuildAssetsOnly()
        {
            try
            {
                GameAssetsBuilder.Rebuild();
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[GravityZero] RebuildAssetsOnly 失敗: " + e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Windows向けスタンドアロンをビルドする。出力先は -gzoutput 引数、既定は Build/GravityZero.exe。
        /// </summary>
        public static void BuildWindowsPlayer()
        {
            try
            {
                GameSceneBuilder.RebuildScene();

                string output = ArgValue("-gzoutput") ?? "Build/GravityZero.exe";
                var options = new UnityEditor.BuildPlayerOptions
                {
                    scenes = new[] { GameSceneBuilder.ScenePath },
                    locationPathName = output,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.Development,
                };

                var report = UnityEditor.BuildPipeline.BuildPlayer(options);
                var summary = report.summary;
                Debug.Log($"[GravityZero] ビルド結果: {summary.result} size={summary.totalSize} -> {output}");
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[GravityZero] ビルド失敗: " + e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static string ArgValue(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name) return args[i + 1];
            }
            return null;
        }

        /// <summary>コンパイルが通っているかだけを確認する(バッチの疎通確認用)。</summary>
        public static void CompileCheck()
        {
            Debug.Log("[GravityZero] CompileCheck OK");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}
