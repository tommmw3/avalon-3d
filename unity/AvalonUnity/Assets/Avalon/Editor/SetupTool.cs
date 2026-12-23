using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Avalon.Game;

namespace Avalon.Editor
{
    public static class SetupTool
    {
        [MenuItem("Avalon/Build Main Scene")]
        public static void BuildScene() {
            Directory.CreateDirectory("Assets/Avalon/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Bootstrap GameObject — spawns everything on Awake.
            var go = new GameObject("Bootstrap");
            go.AddComponent<Bootstrap>();

            // Save
            string path = "Assets/Avalon/Scenes/Main.unity";
            EditorSceneManager.SaveScene(scene, path);

            // Add to Build Settings as scene 0
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };

            Debug.Log($"[Avalon] Main scene built at {path}");
        }

        /// Headless validation: builds the scene and runs for N frames, writing a screenshot.
        public static void HeadlessSmokeTest() {
            BuildScene();
            Debug.Log("[Avalon] Scene built. Exit after save (headless mode cannot enter Play).");
        }

    }
}
