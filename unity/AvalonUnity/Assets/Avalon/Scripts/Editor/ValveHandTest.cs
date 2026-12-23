#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Avalon.Editor
{
    /// Close-up test of Valve's SteamVR hand (BSD-3) posed with Valve's own recorded poses, holding a card.
    public static class ValveHandTest
    {
        public static readonly string[] Bones = {
            "Root", "wrist_r",
            "finger_thumb_0_r", "finger_thumb_1_r", "finger_thumb_2_r", "finger_thumb_r_end",
            "finger_index_meta_r", "finger_index_0_r", "finger_index_1_r", "finger_index_2_r", "finger_index_r_end",
            "finger_middle_meta_r", "finger_middle_0_r", "finger_middle_1_r", "finger_middle_2_r", "finger_middle_r_end",
            "finger_ring_meta_r", "finger_ring_0_r", "finger_ring_1_r", "finger_ring_2_r", "finger_ring_r_end",
            "finger_pinky_meta_r", "finger_pinky_0_r", "finger_pinky_1_r", "finger_pinky_2_r", "finger_pinky_r_end",
            "finger_thumb_r_aux", "finger_index_r_aux", "finger_middle_r_aux", "finger_ring_r_aux", "finger_pinky_r_aux" };

        [System.Serializable] class PoseJson { public float[] pos; public float[] rot; }

        public static void Apply(Transform[] b, string pose) {
            var j = JsonUtility.FromJson<PoseJson>(Resources.Load<TextAsset>("HandPoses/valve_" + pose).text);
            for (int i = 2; i < 31; i++) {          // keep root and wrist where they are
                if (b[i] == null) continue;
                b[i].localPosition = new Vector3(j.pos[i * 3], j.pos[i * 3 + 1], j.pos[i * 3 + 2]);
                b[i].localRotation = new Quaternion(j.rot[i * 4], j.rot[i * 4 + 1], j.rot[i * 4 + 2], j.rot[i * 4 + 3]);
            }
        }

        static Transform Find(Transform t, string n) {
            if (t.name == n) return t;
            foreach (Transform c in t) { var r = Find(c, n); if (r != null) return r; }
            return null;
        }

        public static void Run() {
            string dir = System.Environment.GetCommandLineArgs() is var a && System.Array.IndexOf(a, "-shotDir") is int k && k >= 0 ? a[k + 1] : "Shots/valve";
            Directory.CreateDirectory(dir);
            try {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.35f, 0.33f, 0.32f);
                var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.1f;
                sun.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Avalon/ThirdParty/SteamVRHand/valve_glove_R.fbx");
                var hand = Object.Instantiate(prefab);
                var b = new Transform[31];
                for (int i = 0; i < 31; i++) { b[i] = Find(hand.transform, Bones[i]); if (b[i] == null) Debug.Log("VALVE missing " + Bones[i]); }
                var j = JsonUtility.FromJson<PoseJson>(Resources.Load<TextAsset>("HandPoses/valve_open").text);
                Debug.Log($"VALVE import index0 local={b[7].localPosition:F4} pose={new Vector3(j.pos[21], j.pos[22], j.pos[23]):F4} scale={hand.transform.lossyScale}");
                var skin = new Material(Shader.Find("Standard")) { color = new Color(0.86f, 0.66f, 0.55f) };
                skin.SetFloat("_Glossiness", 0.35f);
                foreach (var r in hand.GetComponentsInChildren<Renderer>()) r.sharedMaterial = skin;
                foreach (var smr in hand.GetComponentsInChildren<SkinnedMeshRenderer>()) { smr.updateWhenOffscreen = true; smr.forceMatrixRecalculationPerRender = true; }

                var cam = new GameObject("Cam").AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.18f, 0.16f, 0.15f);
                cam.nearClipPlane = 0.01f; cam.fieldOfView = 35f;
                var card = Avalon.Game.CardFactory.Create(Avalon.Game.CardBehaviour.Kind.Role, "role", Color.white, null, "char_merlin");

                // B: our MPFB hand, HandPosing-style: one authored grip pose, card snapped to the fingertips
                var mp = Avalon.Game.HandRig.Spawn(true, null);
                mp.Place(new Vector3(0.4f, 0f, 0f), Quaternion.LookRotation(Vector3.forward, Vector3.right), new Vector3(0.4f, 0f, -0.25f));
                var cardB = Avalon.Game.CardFactory.Create(Avalon.Game.CardBehaviour.Kind.Role, "role", Color.white, null, "char_merlin");
                foreach (var p in new[] { "cube", "pinch" }) {
                    Apply(b, p);
                    mp.Bend(p == "cube" ? Avalon.Game.HandPoses.Hold : Avalon.Game.HandPoses.Pinch);
                    Snap(card.transform, b[5].position, (b[10].position + b[15].position) * 0.5f, b[1].position);
                    Snap(cardB.transform, mp.ThumbTip, (mp.IndexTip + mp.MiddleTip) * 0.5f, mp.Wrist);
                    int v = 0;
                    foreach (var pair in new[] { (hand.transform, card.transform, "A"), (mp.Root, cardB.transform, "B") }) {
                        var bounds = new Bounds(pair.Item2.position, Vector3.zero);
                        foreach (var r in pair.Item1.GetComponentsInChildren<Renderer>()) if (r.bounds.size.magnitude < 1f) bounds.Encapsulate(r.bounds);
                        foreach (var r in pair.Item2.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                        var n = pair.Item2.up;   // card face normal
                        foreach (var view in new[] { 0, 1 }) {
                            var d = view == 0 ? (n * 1f + Vector3.up * 0.3f - pair.Item2.forward * 0.7f) : (-n * 0.8f + Vector3.up * 0.4f - pair.Item2.forward * 0.4f);
                            cam.transform.position = pair.Item2.position + d.normalized * 0.32f;
                            cam.transform.LookAt((pair.Item2.position + bounds.center) * 0.5f);
                            Shot(cam, Path.Combine(dir, $"cmp_{p}_{pair.Item3}{view}.png"));
                        }
                    }
                }
                EditorApplication.Exit(0);
            } catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// HandPosing idea: the object follows the authored grip, corner pinched between thumb and fingers.
        public static void Snap(Transform card, Vector3 thumb, Vector3 fingers, Vector3 wrist) {
            var grip = (thumb + fingers) * 0.5f;
            var across = (fingers - thumb).normalized;
            var along = Vector3.ProjectOnPlane(grip - wrist, across).normalized;
            var rot = Quaternion.LookRotation(along, -across);
            card.rotation = rot;
            card.position = grip + rot * new Vector3(0.018f, 0f, 0.030f);
        }

        static void Shot(Camera cam, string path) {
            var rt = new RenderTexture(800, 600, 24) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(800, 600, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 800, 600), 0, 0); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt);
        }
    }
}

#endif
