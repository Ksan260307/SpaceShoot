using System.IO;
using UnityEditor;
using UnityEngine;

namespace GravityZero.EditorTools
{
    /// <summary>
    /// アセンブリ定義(.asmdef)をコードから復元する。
    ///
    /// このプロジェクトは「ソース管理は .cs のみ」という方針のため、
    /// クローン直後は .asmdef が存在しない。そのままでもゲームは動くが
    /// テストアセンブリが組み立てられないので、ここで必要な定義を書き出す。
    /// </summary>
    public static class ProjectScaffold
    {
        private const string RuntimeDir = "Assets/_Game/Scripts/Runtime";
        private const string EditorDir = "Assets/_Game/Scripts/Editor";
        private const string EditModeDir = "Assets/_Game/Tests/EditMode";
        private const string PlayModeDir = "Assets/_Game/Tests/PlayMode";

        [MenuItem("SpaceShoot/Restore Assembly Definitions")]
        public static void Restore()
        {
            bool changed = false;
            changed |= Write($"{RuntimeDir}/GravityZero.Runtime.asmdef", RuntimeJson);
            changed |= Write($"{EditorDir}/GravityZero.Editor.asmdef", EditorJson);
            changed |= Write($"{EditModeDir}/GravityZero.Tests.EditMode.asmdef", EditModeJson);
            changed |= Write($"{PlayModeDir}/GravityZero.Tests.PlayMode.asmdef", PlayModeJson);

            if (changed)
            {
                AssetDatabase.Refresh();
                Debug.Log("[GravityZero] アセンブリ定義を復元しました");
            }
            else
            {
                Debug.Log("[GravityZero] アセンブリ定義はすべて揃っています");
            }
        }

        private static bool Write(string path, string json)
        {
            if (File.Exists(path)) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, json);
            return true;
        }

        private const string RuntimeJson = @"{
    ""name"": ""GravityZero.Runtime"",
    ""rootNamespace"": ""GravityZero"",
    ""references"": [
        ""Unity.InputSystem"",
        ""UnityEngine.UI"",
        ""Unity.RenderPipelines.Core.Runtime"",
        ""Unity.RenderPipelines.Universal.Runtime""
    ],
    ""includePlatforms"": [],
    ""excludePlatforms"": [],
    ""allowUnsafeCode"": false,
    ""overrideReferences"": false,
    ""precompiledReferences"": [],
    ""autoReferenced"": true,
    ""defineConstraints"": [],
    ""versionDefines"": [],
    ""noEngineReferences"": false
}
";

        private const string EditorJson = @"{
    ""name"": ""GravityZero.Editor"",
    ""rootNamespace"": ""GravityZero.EditorTools"",
    ""references"": [
        ""GravityZero.Runtime"",
        ""Unity.InputSystem"",
        ""UnityEngine.UI"",
        ""Unity.RenderPipelines.Core.Runtime"",
        ""Unity.RenderPipelines.Universal.Runtime""
    ],
    ""includePlatforms"": [
        ""Editor""
    ],
    ""excludePlatforms"": [],
    ""allowUnsafeCode"": false,
    ""overrideReferences"": false,
    ""precompiledReferences"": [],
    ""autoReferenced"": true,
    ""defineConstraints"": [],
    ""versionDefines"": [],
    ""noEngineReferences"": false
}
";

        private const string EditModeJson = @"{
    ""name"": ""GravityZero.Tests.EditMode"",
    ""rootNamespace"": ""GravityZero.Tests"",
    ""references"": [
        ""GravityZero.Runtime"",
        ""GravityZero.Editor"",
        ""UnityEngine.TestRunner"",
        ""UnityEditor.TestRunner"",
        ""Unity.InputSystem"",
        ""UnityEngine.UI""
    ],
    ""includePlatforms"": [
        ""Editor""
    ],
    ""excludePlatforms"": [],
    ""allowUnsafeCode"": false,
    ""overrideReferences"": true,
    ""precompiledReferences"": [
        ""nunit.framework.dll""
    ],
    ""autoReferenced"": false,
    ""defineConstraints"": [
        ""UNITY_INCLUDE_TESTS""
    ],
    ""versionDefines"": [],
    ""noEngineReferences"": false
}
";

        private const string PlayModeJson = @"{
    ""name"": ""GravityZero.Tests.PlayMode"",
    ""rootNamespace"": ""GravityZero.Tests"",
    ""references"": [
        ""GravityZero.Runtime"",
        ""UnityEngine.TestRunner"",
        ""UnityEditor.TestRunner"",
        ""Unity.InputSystem"",
        ""UnityEngine.UI""
    ],
    ""includePlatforms"": [],
    ""excludePlatforms"": [],
    ""allowUnsafeCode"": false,
    ""overrideReferences"": true,
    ""precompiledReferences"": [
        ""nunit.framework.dll""
    ],
    ""autoReferenced"": false,
    ""defineConstraints"": [
        ""UNITY_INCLUDE_TESTS""
    ],
    ""versionDefines"": [],
    ""noEngineReferences"": false
}
";
    }
}
