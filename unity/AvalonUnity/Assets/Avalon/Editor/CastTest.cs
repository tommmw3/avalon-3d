using System.IO;
using System.Linq;
using Avalon.Game;
using UnityEditor;
using UnityEngine;

namespace Avalon.Editor
{
    /// Seats each of the 12 characters on a chair, mouth shut and open, plus its video-call camera; one PNG each.
    public static class CastTest
    {
        public static void Run() {
            var dir = System.Environment.GetCommandLineArgs()[^1];
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.2f;
            sun.transform.rotation = Quaternion.Euler(40f, 160f, 0f);
            RenderSettings.ambientLight = new Color(0.45f, 0.42f, 0.4f);
            var ids = Cast.Ids.Concat(new string[0]).ToArray();
            for (int i = 0; i < ids.Length; i++) {
                var id = ids[i];
                var root = new GameObject("Seat_" + id).transform;
                root.SetPositionAndRotation(new Vector3(i * 4f, -0.75f, 0f), Quaternion.LookRotation(Vector3.back));
                Transform head; string info; Jaw mouth;
                try { head = SeatedBots.TestSeat(id, root, out info, out mouth); }
                catch (System.Exception e) { Debug.Log($"CAST {id} EXCEPTION {e}"); continue; }
                Debug.Log($"CAST {id} {info}");
                var look = head != null ? head.position : root.position + Vector3.up * 1.2f;
                var cam = new GameObject("Cam").AddComponent<Camera>();
                cam.transform.position = root.position + root.forward * 1.9f + Vector3.up * 1.25f;
                cam.transform.LookAt(look - Vector3.up * 0.25f); cam.fieldOfView = 45f;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.2f, 0.22f, 0.25f);
                for (int k = 0; k < 2; k++) {
                    if (mouth != null) mouth.Set(k);
                    Snap(cam, Path.Combine(dir, $"{id}_seat{k}.png"), 320, 320);
                }
                cam.transform.position = root.position + root.right * 1.6f + root.forward * 0.25f + Vector3.up * 0.75f;   // side view: is it on the cushion, in it, or floating?
                cam.transform.LookAt(root.position + Vector3.up * 0.62f); cam.fieldOfView = 50f;
                Snap(cam, Path.Combine(dir, $"{id}_side.png"), 320, 320);
                Object.DestroyImmediate(cam.gameObject);
                var sc = VoiceRoom.MakeStudio(id, new Vector3(i * 6f, -200f, 0f), 0.6f, false, out _, out var sinfo);
                Debug.Log("CAST studio " + sinfo);
                if (sc != null) Snap(sc, Path.Combine(dir, $"{id}_studio.png"), 256, 192);
            }
            EditorApplication.Exit(0);
        }

        static void Snap(Camera cam, string path, int w, int h) {
            var rt = new RenderTexture(w, h, 16); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            RenderTexture.active = null; cam.targetTexture = null;
            File.WriteAllBytes(path, t.EncodeToPNG());
        }
    }
}
