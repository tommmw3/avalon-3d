using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Avalon.Editor
{
    /// Batch build of the Windows player: Unity.exe -batchmode -executeMethod Avalon.Editor.BuildTool.Windows
    public static class BuildTool
    {
        public static void Windows() {
            var dir_ = System.Environment.GetEnvironmentVariable("AVALON_BUILD_DIR"); if (string.IsNullOrEmpty(dir_)) dir_ = "build";   // another folder while the game in build/ is running
            var out_ = System.IO.Path.GetFullPath(System.IO.Path.IsPathRooted(dir_) ? System.IO.Path.Combine(dir_, "Avalon.exe") : System.IO.Path.Combine(Application.dataPath, "../../../" + dir_ + "/Avalon.exe"));
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);   // D3D12 stalls on first use of each shader here; D3D11 runs smooth
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
            PlayerSettings.resizableWindow = true; PlayerSettings.runInBackground = true;
            IncludeShaders("Standard", "Unlit/Color", "Sprites/Default", "Skybox/Procedural", "glTF/PbrMetallicRoughness", "glTF/Unlit");
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { "Assets/Avalon/Scenes/Main.unity" }, locationPathName = out_,
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
            Debug.Log($"BUILD {r.summary.result} {r.summary.totalSize / 1048576} MB {r.summary.totalTime} -> {out_}");
            EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        /// the code makes materials with Shader.Find, so those shaders must ship even though no asset references them
        static void IncludeShaders(params string[] names) {
            var gs = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("ProjectSettings/GraphicsSettings.asset");
            var so = new SerializedObject(gs); var arr = so.FindProperty("m_AlwaysIncludedShaders");
            foreach (var n in names) {
                var sh = Shader.Find(n); if (sh == null) { Debug.LogWarning("BUILD no shader " + n); continue; }
                bool has = false; for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) has = true;
                if (has) continue;
                arr.InsertArrayElementAtIndex(arr.arraySize); arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
            }
            so.ApplyModifiedProperties(); AssetDatabase.SaveAssets();
        }
    }
}
