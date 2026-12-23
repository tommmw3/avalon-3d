using System.IO;
using Avalon.Game;
using UnityEditor;
using UnityEngine;

namespace Avalon.Editor
{
    /// Renders every bot's video-call camera, front and flipped, to check the head framing without a full play test.
    public static class StudioTest
    {
        public static void Run() {
            var dir = System.Environment.GetCommandLineArgs()[^1];
            string[] ids = { "ch_male", "ch_cyber", "ch_supersoldier", "ch_astro", "ch_robot" };
            for (int i = 0; i < ids.Length; i++)
                for (int f = 0; f < 2; f++) {
                    var cam = VoiceRoom.MakeStudio(ids[i], new Vector3(i * 6f, -200f, f * 6f), 0.6f, f == 1, out _, out var info);
                    if (cam == null) { Debug.Log("STUDIO missing " + ids[i]); continue; }
                    if (f == 0) Debug.Log("STUDIO " + info);
                    var rt = new RenderTexture(256, 192, 16); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                    var t = new Texture2D(256, 192, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 256, 192), 0, 0); t.Apply(); RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(dir, $"{ids[i]}_{f}.png"), t.EncodeToPNG());
                }
            EditorApplication.Exit(0);
        }
    }
}
