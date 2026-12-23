using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Avalon.Game
{
    /// Started with -perf: once a game is running, measures frame times with each heavy part switched off in turn, and logs the cost of each.
    public class PerfProbe : MonoBehaviour
    {
        public static void FromArgs() {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-perf") >= 0) new GameObject("PerfProbe").AddComponent<PerfProbe>();
        }

        IEnumerator Start() {
            while (GameController.I == null || GameController.I.Game == null) yield return null;
            yield return new WaitForSecondsRealtime(6f);
            var steps = new List<(string name, System.Action off, System.Action on)> {
                ("all on", null, null),
                ("no bloom", () => Toggle<Glow>(false), () => Toggle<Glow>(true)),
                ("no voice tiles", () => Toggle<VoiceRoom>(false), () => Toggle<VoiceRoom>(true)),
                ("no street", () => SetActive<StreetLife>(false), () => SetActive<StreetLife>(true)),
                ("no bots anim", () => Toggle<SeatedBots>(false), () => Toggle<SeatedBots>(true)),
                ("no shadows", () => QualitySettings.shadows = ShadowQuality.Disable, () => QualitySettings.shadows = ShadowQuality.All),
                ("msaa 2", () => QualitySettings.antiAliasing = 2, () => QualitySettings.antiAliasing = 8),
                ("sun shadow only", () => LightShadowsOff(true), () => LightShadowsOff(false)),
                ("no city", () => CityOff(true), () => CityOff(false)),
                ("pixel lights 2", () => { _pl = QualitySettings.pixelLightCount; QualitySettings.pixelLightCount = 2; }, () => QualitySettings.pixelLightCount = _pl),
                ("no cast shadows", () => CastOff(true), () => CastOff(false)),
                ("all on again", null, null),
            };
            Debug.Log($"[Avalon] perf screen {Screen.width}x{Screen.height} cams {Camera.allCamerasCount} renderers {FindObjectsByType<Renderer>(FindObjectsSortMode.None).Length} lights {FindObjectsByType<Light>(FindObjectsSortMode.None).Length}");
            Debug.Log($"[Avalon] perf quality {QualitySettings.names[QualitySettings.GetQualityLevel()]} pixelLights {QualitySettings.pixelLightCount} shadowRes {QualitySettings.shadowResolution} dist {QualitySettings.shadowDistance} vsync {QualitySettings.vSyncCount} target {Application.targetFrameRate}");
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled) Debug.Log($"[Avalon] perf light {Path(l.transform)} {l.type} shadows {l.shadows} range {l.range:F1} int {l.intensity:F2} mode {l.renderMode}");
            var byRoot = new Dictionary<string, int[]>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) {
                var k = r.transform.root.name; if (!byRoot.TryGetValue(k, out var c)) byRoot[k] = c = new int[3];
                c[0]++; if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) c[1]++;
                if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh) c[2] += mf.sharedMesh.vertexCount; else if (r is SkinnedMeshRenderer sm && sm.sharedMesh) c[2] += sm.sharedMesh.vertexCount;
            }
            foreach (var kv in byRoot) Debug.Log($"[Avalon] perf root {kv.Key} renderers {kv.Value[0]} casters {kv.Value[1]} verts {kv.Value[2]}");
            foreach (var s in steps) {
                s.off?.Invoke(); yield return null; yield return null;
                var dts = new List<float>(); int gc0 = System.GC.CollectionCount(0); float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 4f) { yield return null; dts.Add(Time.unscaledDeltaTime); }
                dts.Sort(); float sum = 0; foreach (var d in dts) sum += d;
                float avg = sum / dts.Count, p99 = dts[(int)(dts.Count * 0.99f)], worst = dts[dts.Count - 1];
                Debug.Log($"[Avalon] perf {s.name,-14} {1f / avg,6:F0} fps  avg {avg * 1000:F1} ms  p99 {p99 * 1000:F1} ms  worst {worst * 1000:F1} ms  gc {System.GC.CollectionCount(0) - gc0}");
                s.on?.Invoke();
            }
        }

        int _pl; readonly List<Light> _lsh = new(); readonly List<Renderer> _off = new(); readonly List<Renderer> _cast = new();
        static string Path(Transform t) => t.parent ? Path(t.parent) + "/" + t.name : t.name;
        void LightShadowsOff(bool off) {
            if (off) { _lsh.Clear(); foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled && l.type != LightType.Directional && l.shadows != LightShadows.None) { _lsh.Add(l); l.shadows = LightShadows.None; } }
            else foreach (var l in _lsh) l.shadows = LightShadows.Soft;
        }
        void CityOff(bool off) {
            if (off) { _off.Clear(); foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.enabled && r.bounds.center.magnitude > 6f) { _off.Add(r); r.enabled = false; } }
            else foreach (var r in _off) r.enabled = true;
        }
        void CastOff(bool off) {
            if (off) { _cast.Clear(); foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off && r.bounds.center.magnitude > 3.5f) { _cast.Add(r); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } }
            else foreach (var r in _cast) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        static void Toggle<T>(bool on) where T : Behaviour { foreach (var b in FindObjectsByType<T>(FindObjectsSortMode.None)) b.enabled = on; }
        static void SetActive<T>(bool on) where T : Component { foreach (var b in FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)) b.gameObject.SetActive(on); }
    }
}
