using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Avalon.Game;

namespace Avalon.Editor
{
    /// Batchmode screenshots of the built room (no play mode needed):
    /// Unity -batchmode -force-d3d11 -executeMethod Avalon.Editor.ShotTool.RoomShots -shotDir <dir> [-seats 7]
    public static class ShotTool
    {
        public static void RoomShots() {
            string dir = Arg("-shotDir") ?? "Shots";
            int seats = int.TryParse(Arg("-seats"), out var n) ? n : 7;
            Directory.CreateDirectory(dir);
            try {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var sb = new GameObject("Scene").AddComponent<SceneBuilder>();
                sb.SeatsToPlace = seats;
                sb.Build();
                Debug.Log($"[Avalon] table radius {sb.TableRadius:F2} height {sb.TableHeight:F2}");
                foreach (var g in new[] { "Hangar", "Table", "HoloProjector" }) {
                    var go = GameObject.Find(g);
                    if (go != null) { var b = SceneBuilder.WorldBounds(go); Debug.Log($"[Avalon] {g} bounds {b.center} size {b.size}"); }
                }

                var cam = new GameObject("ShotCam").AddComponent<Camera>();
                cam.nearClipPlane = 0.03f; cam.farClipPlane = 200f;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;

                // 1) Your seat, looking at the table.
                var seat = sb.Seats[0];
                cam.fieldOfView = 60f;
                cam.transform.position = seat.position + Vector3.up * 1.18f - seat.forward * 0.05f;
                cam.transform.rotation = Quaternion.LookRotation(seat.forward) * Quaternion.Euler(28f, 0, 0);
                Render(cam, Path.Combine(dir, "seat.png"));

                // 2) Three-quarter overview.
                cam.fieldOfView = 50f;
                cam.transform.position = new Vector3(3.6f, 3.0f, -3.9f);
                cam.transform.LookAt(new Vector3(0, sb.TableHeight * 0.7f, 0));
                Render(cam, Path.Combine(dir, "overview.png"));

                // 3) Wide room view.
                cam.fieldOfView = 70f;
                cam.transform.position = new Vector3(0, 2.4f, -7.5f);
                cam.transform.LookAt(new Vector3(0, 1.0f, 0));
                Render(cam, Path.Combine(dir, "room.png"));
                Debug.Log("[Avalon] shots done");
            } catch (Exception e) {
                Debug.LogError("[Avalon] shot failed: " + e);
                EditorApplication.Exit(1);
                return;
            }
            EditorApplication.Exit(0);
        }

        /// Raw models side by side, no fitting or posing: shows native size/orientation after import.
        public static void Lineup() {
            string dir = Arg("-shotDir") ?? "Shots";
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            string[] ids = { "chair", "ch_cyber", "ch_astro", "ch_supersoldier", "ch_male", "ch_robot", "hands" };
            float x = 0;
            foreach (var id in ids) {
                var p = Resources.Load<GameObject>("SF/" + id);
                if (p == null) { Debug.Log($"[Avalon] {id} missing"); continue; }
                var go = UnityEngine.Object.Instantiate(p);
                var b = SceneBuilder.WorldBounds(go);
                float s = 1.8f / Mathf.Max(b.size.x, b.size.y, b.size.z);
                go.transform.localScale *= s;
                b = SceneBuilder.WorldBounds(go);
                go.transform.position += new Vector3(x - b.center.x, -b.min.y, -b.center.z);
                int bones = 0; foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>()) bones = Mathf.Max(bones, smr.bones.Length);
                Debug.Log($"[Avalon] {id} rawsize {b.size / s} rootRot {p.transform.rotation.eulerAngles} bones {bones} smr {go.GetComponentsInChildren<SkinnedMeshRenderer>().Length}");
                x += 2.2f;
            }
            var cam = new GameObject("ShotCam").AddComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.transform.position = new Vector3(x * 0.5f - 1.1f, 1.4f, -11f);
            cam.transform.LookAt(new Vector3(x * 0.5f - 1.1f, 0.9f, 0));
            Render(cam, Path.Combine(dir, "lineup.png"));
            cam.transform.position = new Vector3(x * 0.5f - 1.1f, 9f, -6f);
            cam.transform.LookAt(new Vector3(x * 0.5f - 1.1f, 0f, 0));
            Render(cam, Path.Combine(dir, "lineup_top.png"));
            EditorApplication.Exit(0);
        }

        // (file, model id, yaw, evil)
        static readonly (string file, string model, float yaw, bool evil)[] PortraitSpecs = {
            ("merlin","md_merlin",8,false), ("percival","md_forgotten",-12,false),
            ("loyal1","md_oldking",0,false), ("loyal2","md_viking",25,false), ("loyal3","md_oldking",-28,false),
            ("loyal4","md_viking",-30,false), ("loyal5","md_oldking",30,false),
            ("assassin","md_assassin",20,true), ("morgana","md_wanderer",18,true), ("mordred","md_armoredking",10,true),
            ("oberon","md_wanderer",-25,true), ("minion1","md_rogue",-25,true), ("minion2","md_rogue",30,true),
            ("minion3","md_rogue",0,true), ("lancelot_good","md_viking",0,false), ("lancelot_evil","md_viking",0,true),
        };

        /// Extra world rotation per model after AutoUpright (fixes upside-down / backwards imports).
        public static readonly System.Collections.Generic.Dictionary<string, Vector3> ModelFix = new() {
            { "ch_male", new Vector3(180, 0, 0) },
            { "ch_cyber", new Vector3(0, 180, 0) },
            { "md_heavyknight", new Vector3(180, 0, 0) }, { "md_percival", new Vector3(180, 0, 0) }, { "md_armoredking", new Vector3(0, 180, 0) }, { "md_assassin", new Vector3(0, 90, 0) },
        };

        static GameObject? LoadModel(string id) {
            var p = Resources.Load<GameObject>("SF/" + id);
            if (p == null) p = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Avalon/ArtOnly/{id}.glb");
            return p;
        }

        /// Stand a model up: pick the extra rotation that makes it tallest, head up when a head bone exists.
        public static void AutoUpright(GameObject go) {
            var baseRot = go.transform.rotation;
            var cands = new[] { Quaternion.identity, Quaternion.Euler(90,0,0), Quaternion.Euler(-90,0,0),
                                Quaternion.Euler(0,0,90), Quaternion.Euler(0,0,-90), Quaternion.Euler(180,0,0) };
            Transform? head = null;
            foreach (var t in go.GetComponentsInChildren<Transform>())
                if (t.name.ToLowerInvariant().Contains("head") && !t.name.ToLowerInvariant().Contains("top")) { head = t; break; }
            float best = float.MinValue; Quaternion bestQ = baseRot;
            foreach (var c in cands) {
                go.transform.rotation = c * baseRot;
                var b = SceneBuilder.WorldBounds(go);
                float score = b.size.y / Mathf.Max(b.size.x, b.size.z);
                if (head != null) score += head.position.y > b.center.y ? 0.5f : -0.5f;
                if (score > best + 1e-3f) { best = score; bestQ = go.transform.rotation; }
            }
            go.transform.rotation = bestQ;
        }

        /// Bounds of the main mesh (most vertices) plus the parts that touch it, so stray props and plinths far away are ignored.
        public static Bounds CoreBounds(GameObject go) {
            var rs = go.GetComponentsInChildren<Renderer>();
            var list = new System.Collections.Generic.List<(Renderer r, Bounds b, int n)>();
            foreach (var r in rs) {
                if (!r.enabled) continue;
                Mesh m; Bounds b;
                if (r is SkinnedMeshRenderer sk) {
                    m = sk.sharedMesh; if (!m) continue;
                    var baked = new Mesh(); sk.BakeMesh(baked, true);
                    var v = baked.vertices; if (v.Length == 0) continue;
                    b = new Bounds(sk.transform.TransformPoint(v[0]), Vector3.zero);
                    for (int k = 0; k < v.Length; k += 7) b.Encapsulate(sk.transform.TransformPoint(v[k]));
                    UnityEngine.Object.DestroyImmediate(baked);
                } else { m = r.GetComponent<MeshFilter>()?.sharedMesh; if (!m) continue; b = r.bounds; }
                if (m.vertexCount < 200) { r.enabled = false; continue; }   // stray cards/planes
                list.Add((r, b, m.vertexCount));
            }
            if (list.Count == 0) return SceneBuilder.WorldBounds(go);
            list.Sort((a, c) => c.n.CompareTo(a.n));
            var core = list[0].b; var grow = core; grow.Expand(core.size.magnitude * 0.25f);
            for (int k = 1; k < list.Count; k++) if (grow.Intersects(list[k].b) && list[k].b.size.magnitude < core.size.magnitude * 1.5f) core.Encapsulate(list[k].b);
            return core;
        }

        public static void Portraits() {
            string dir = Arg("-shotDir") ?? "Shots";
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.17f, 0.2f);
            var cam = new GameObject("PortraitCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.fieldOfView = 24f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 50f;
            string? only = Arg("-only");
            foreach (var spec in PortraitSpecs) {
                if (only != null && !only.Split(',').Contains(spec.file)) continue;
                var prefab = LoadModel(spec.model);
                if (prefab == null) { Debug.Log($"[Avalon] portrait {spec.file}: {spec.model} missing"); continue; }
                var go = UnityEngine.Object.Instantiate(prefab);
                AutoUpright(go);
                if (ModelFix.TryGetValue(spec.model, out var fx)) go.transform.rotation = Quaternion.Euler(fx) * go.transform.rotation;
                bool core = spec.model == "md_viking" || spec.model == "md_merlin" || spec.model == "md_assassin";
                System.Func<GameObject, Bounds> B = core ? CoreBounds : SceneBuilder.WorldBounds;
                var b = B(go);
                go.transform.localScale *= 1.8f / b.size.y;
                b = B(go);
                go.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
                go.transform.rotation = Quaternion.Euler(0, 180 + spec.yaw, 0) * go.transform.rotation;
                b = B(go);
                bool bust = spec.model == "md_merlin";

                var lights = new System.Collections.Generic.List<GameObject>();
                Light L(Color c, float i, Vector3 euler) {
                    var l = new GameObject("L").AddComponent<Light>(); l.type = LightType.Directional;
                    l.color = c; l.intensity = i; l.transform.rotation = Quaternion.Euler(euler); lights.Add(l.gameObject); return l;
                }
                var rim = spec.evil ? new Color(1f, 0.22f, 0.16f) : new Color(0.25f, 0.8f, 1f);
                L(new Color(1f, 0.96f, 0.9f), 1.05f, new Vector3(20, 28, 0));      // key, from camera-left
                L(new Color(0.75f, 0.8f, 0.95f), 0.25f, new Vector3(5, -35, 0));   // soft fill, camera-right
                L(rim, 1.6f, new Vector3(12, 205, 0));                              // rim, behind left
                L(rim, 1.2f, new Vector3(12, 150, 0));                              // rim, behind right

                float top = b.max.y, h = b.size.y;
                var aim = new Vector3(b.center.x, top - h * 0.2f, b.center.z);
                float span = Arg("-full") != null ? h * 1.1f : h * 0.48f;
                if (bust) { aim = b.center + Vector3.up * h * 0.08f; span = h * 1.15f; }
                if (spec.model == "md_assassin") { aim = new Vector3(b.center.x, top - h * 0.35f, b.center.z); span = h * 0.95f; }
                if (Arg("-full") != null) aim = new Vector3(0, h * 0.5f, 0);
                float dist = span * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                cam.transform.position = aim + new Vector3(0, h * 0.02f, -dist);
                cam.transform.LookAt(aim);
                RenderSize(cam, Path.Combine(dir, spec.file + ".png"), 768, 1024, true);
                Debug.Log($"[Avalon] portrait {spec.file} ok size {b.size}");
                UnityEngine.Object.DestroyImmediate(go);
                foreach (var l in lights) UnityEngine.Object.DestroyImmediate(l);
            }
            EditorApplication.Exit(0);
        }

        static void RenderSize(Camera cam, string path, int w, int h, bool alpha) {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
        }

        static void Render(Camera cam, string path) {
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
        }

        static string? Arg(string name) {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
