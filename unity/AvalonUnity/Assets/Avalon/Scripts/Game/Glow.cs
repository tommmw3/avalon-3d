#nullable disable
using System.Collections.Generic;
using UnityEngine;

namespace Avalon.Game
{
    /// Camera bloom (Hidden/AvalonBloom): the lit city, lamp and candles glow like in the model's own renders.
    [RequireComponent(typeof(Camera))]
    public class Glow : MonoBehaviour
    {
        public float Threshold = 1.0f, Knee = 0.5f, Intensity = 0.6f, Vignette = 0.55f;
        public Color Tint = new(1f, 0.93f, 0.85f);
        Material _m; readonly RenderTexture[] _rt = new RenderTexture[6];

        void Awake() {
            var sh = Resources.Load<Shader>("Shaders/AvalonBloom");
            if (sh != null && sh.isSupported) _m = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            GetComponent<Camera>().allowHDR = true;
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst) {
            if (_m == null) { Graphics.Blit(src, dst); return; }
            _m.SetVector("_Threshold", new Vector4(Threshold, Knee, Intensity, Vignette)); _m.SetColor("_Tint", Tint);
            int w = src.width / 2, h = src.height / 2, n = 0;
            var fmt = RenderTextureFormat.DefaultHDR;
            var cur = _rt[0] = RenderTexture.GetTemporary(w, h, 0, fmt); Graphics.Blit(src, cur, _m, 0);
            for (n = 1; n < _rt.Length && w > 8 && h > 8; n++) {
                w /= 2; h /= 2; _rt[n] = RenderTexture.GetTemporary(w, h, 0, fmt); Graphics.Blit(cur, _rt[n], _m, 1); cur = _rt[n];
            }
            for (int i = n - 2; i >= 0; i--) { Graphics.Blit(cur, _rt[i], _m, 2); cur = _rt[i]; }
            _m.SetTexture("_Bloom", cur); Graphics.Blit(src, dst, _m, 3);
            for (int i = 0; i < n; i++) { RenderTexture.ReleaseTemporary(_rt[i]); _rt[i] = null; }
        }
    }

    /// Keeps the night city alive: windows breathe and flicker, red beacons blink on the tower tops,
    /// car lights stream along the street far below, and a plane crosses now and then.
    public class CityLife : MonoBehaviour
    {
        class Mat { public Material M; public Color Base; public float Seed; }
        readonly List<Mat> _mats = new();
        readonly List<(Transform t, float phase)> _beacons = new();
        readonly List<(Transform t, Vector3 a, Vector3 b, float speed, float u)> _cars = new();
        Transform _plane; Vector3 _planeA, _planeB; float _planeU = 2f;

        public void Init(GameObject city) {
            int k = 0;
            foreach (var r in city.GetComponentsInChildren<Renderer>())
                foreach (var m in r.materials)
                    if (m.HasProperty("_EmissionColor")) {
                        var c = m.GetColor("_EmissionColor");
                        if (c.maxColorComponent > 0.01f) { m.SetColor("_EmissionColor", c * 1.6f); _mats.Add(new Mat { M = m, Base = c * 1.6f, Seed = k++ * 3.1f }); }
                    }
            // beacons on the four tallest towers
            var rs = new List<Renderer>(city.GetComponentsInChildren<Renderer>());
            rs.Sort((a, b) => b.bounds.max.y.CompareTo(a.bounds.max.y));
            var red = Emissive(new Color(1f, 0.08f, 0.05f) * 6f);
            for (int i = 0; i < Mathf.Min(5, rs.Count); i++) {
                var b = rs[i].bounds; if (b.size.y < 1f) continue;
                var s = Dot(red, new Vector3(b.center.x, b.max.y + 0.3f, b.center.z), Mathf.Max(0.25f, b.size.x * 0.03f));
                _beacons.Add((s, i * 0.37f));
            }
            // street traffic below the window: two lanes, white heads one way, red tails the other
            var cb = rs.Count > 0 ? rs[0].bounds : new Bounds(city.transform.position, Vector3.one * 50);
            foreach (var r in rs) cb.Encapsulate(r.bounds);
            float y = cb.min.y + 0.4f, z0 = Mathf.Lerp(cb.min.z, cb.max.z, 0.08f);
            var head = Emissive(new Color(1f, 0.92f, 0.75f) * 5f); var tail = Emissive(new Color(1f, 0.1f, 0.05f) * 4f);
            for (int i = 0; i < 14; i++) {
                bool way = i % 2 == 0;
                var a = new Vector3(cb.min.x - 10, y, z0 + (way ? 0 : 2.5f)); var b = new Vector3(cb.max.x + 10, y, a.z);
                if (!way) (a, b) = (b, a);
                var t = Dot(way ? head : tail, a, 0.5f); t.localScale = new Vector3(1.6f, 0.35f, 0.35f);
                _cars.Add((t, a, b, Random.Range(0.025f, 0.05f), Random.value));
            }
            // a dense New York style skyline around and behind the model's towers (the huge sky dome is left out of the bounds)
            Bounds? solid = null;
            // the model's own sky dome is dropped: it would hide the far rows, and the sky + horizon glow now come from the skybox and Skyline
            foreach (var r in rs) if (r.bounds.size.x >= 120f && r.bounds.size.y > 5f) { Debug.Log($"[Avalon] city dome hidden: {r.name} {r.bounds.size}"); r.enabled = false; }
            foreach (var r in rs) if (r.enabled && r.bounds.size.x < 120f) { if (solid == null) solid = r.bounds; else { var s = solid.Value; s.Encapsulate(r.bounds); solid = s; } }
            if (solid != null) new GameObject("Skyline").AddComponent<Skyline>().Build(solid.Value, new Vector3(0, 0.4f, -0.8f), 200f);
            _plane = Dot(Emissive(Color.white * 8f), Vector3.zero, 0.5f);
            _planeA = new Vector3(cb.min.x - 40, cb.max.y + 30, cb.center.z + 40); _planeB = new Vector3(cb.max.x + 40, cb.max.y + 45, cb.center.z + 10);
        }

        static Material Emissive(Color c) {
            var m = new Material(Shader.Find("Unlit/Color")); m.color = c; return m;
        }

        Transform Dot(Material m, Vector3 p, float size) {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(transform, false); g.transform.position = p; g.transform.localScale = Vector3.one * size;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        void Update() {
            float t = Time.time, dt = Time.deltaTime;
            foreach (var m in _mats) {
                float f = 0.82f + 0.3f * Mathf.PerlinNoise(t * 0.25f, m.Seed);
                if (Mathf.PerlinNoise(t * 4f, m.Seed + 9f) > 0.82f) f *= 0.8f;   // the odd flicker
                m.M.SetColor("_EmissionColor", m.Base * f);
            }
            foreach (var (b, ph) in _beacons) b.gameObject.SetActive(Mathf.Repeat(t * 0.7f + ph, 1f) < 0.18f);
            for (int i = 0; i < _cars.Count; i++) {
                var c = _cars[i]; c.u = Mathf.Repeat(c.u + c.speed * dt, 1f); _cars[i] = c;
                c.t.position = Vector3.Lerp(c.a, c.b, c.u);
            }
            _planeU += dt / 70f;
            if (_planeU > 1.3f) _planeU = -0.2f;
            _plane.position = Vector3.Lerp(_planeA, _planeB, _planeU);
            _plane.gameObject.SetActive(_planeU is > 0 and < 1 && Mathf.Repeat(t, 1.2f) < 0.15f);
        }
    }
}
