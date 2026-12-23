#nullable disable
using System.Collections.Generic;
using UnityEngine;

namespace Avalon.Game
{
    /// A dense, New York style night skyline around and behind the city model: hundreds of towers with lit office
    /// windows (setbacks and spires on the tall ones), red aviation lights, glowing ad screens at street level,
    /// street-light pools, busy traffic, a warm sodium glow on the horizon and haze between the rows.
    /// Everything is built in code (one mesh per window style), so it costs a few draw calls.
    public class Skyline : MonoBehaviour
    {
        readonly List<(Material m, float hue, float speed)> _ads = new();
        readonly List<(Transform t, float phase)> _beacons = new();
        readonly List<(Transform t, Vector3 a, Vector3 b, float speed, float u)> _cars = new();

        public void Build(Bounds city, Vector3 eye, float far) {
            var rnd = new System.Random(7);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            // window textures: three styles (warm offices, cool offices, mixed apartments)
            var tex = new[] { Windows(rnd, new Color(1f, 0.78f, 0.48f), new Color(1f, 0.92f, 0.75f), 0.55f),
                              Windows(rnd, new Color(0.62f, 0.8f, 1f), new Color(0.9f, 0.95f, 1f), 0.5f),
                              Windows(rnd, new Color(1f, 0.7f, 0.45f), new Color(0.7f, 0.85f, 1f), 0.38f) };
            var builders = new[] { new MeshBuilder(), new MeshBuilder(), new MeshBuilder() };
            var red = Unlit(new Color(1f, 0.08f, 0.04f) * 5f);

            float baseY = city.min.y, z0 = city.center.z + 6f;
            float zEnd = Mathf.Min(eye.z + far * 0.97f, city.max.z + 140f);
            int count = 0;
            for (float z = z0; z < zEnd; z += R(9f, 13f)) {
                float dist = z - eye.z, half = dist * 0.95f + 20f;   // wide enough to fill the window from every seat
                float depth = Mathf.InverseLerp(z0, zEnd, z);
                for (float x = -half; x < half; x += R(7f, 12f) * (1f + depth)) {
                    // keep the city model's own towers clear in the front rows
                    if (z < city.max.z - 10f && Mathf.Abs(x - city.center.x) < city.extents.x * 0.85f) continue;
                    float w = R(6f, 11f) * (1f + depth * 0.8f), d = R(6f, 11f) * (1f + depth * 0.8f);
                    // we look out from a high floor: most roofs sit near eye level, a few towers rise well above it
                    float ang = Mathf.Lerp(-7f, 9f, Mathf.Pow(R(0f, 1f), 1.6f));
                    if (rnd.NextDouble() < 0.07) ang = R(12f, 19f);  // the odd supertall
                    float h = Mathf.Max(12f, (eye.y - baseY) + dist * Mathf.Tan(ang * Mathf.Deg2Rad));
                    var p = new Vector3(x + R(-2f, 2f), baseY, z + R(-3f, 3f));
                    var mb = builders[rnd.Next(3)];
                    mb.Box(p, w, d, h, rnd);
                    if (ang > 6f) {   // setbacks, like the old Manhattan towers
                        float h2 = h * R(0.18f, 0.35f);
                        mb.Box(p + Vector3.up * h, w * 0.7f, d * 0.7f, h2, rnd);
                        if (rnd.NextDouble() < 0.5) mb.Box(p + Vector3.up * (h + h2), w * 0.4f, d * 0.4f, h2 * 0.6f, rnd);
                        float top = h + h2 * (rnd.NextDouble() < 0.5 ? 1.6f : 1f);
                        if (rnd.NextDouble() < 0.5) mb.Box(p + Vector3.up * top, 0.5f, 0.5f, R(8f, 20f), null);   // spire
                        _beacons.Add((Dot(red, p + Vector3.up * (top + 1f), 1.2f + depth * 2f), R(0f, 1f)));
                    }
                    count++;
                }
            }
            var facade = new Color(0.035f, 0.035f, 0.045f);
            for (int i = 0; i < 3; i++) {
                var m = new Material(Shader.Find("Standard")) { name = "SkylineWindows" + i };
                m.color = facade; m.SetFloat("_Glossiness", 0.35f);
                m.mainTexture = tex[i];
                m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", tex[i]);
                m.SetColor("_EmissionColor", Color.white * (i == 1 ? 1.5f : 1.8f));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                var go = new GameObject("Skyline" + i, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = builders[i].Mesh();
                var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }

            // glow: warm sodium light pooled over the streets on the horizon, fading up into a violet haze
            var sh = Resources.Load<Shader>("Shaders/AvalonGlowAdd");
            if (sh != null) {
                var gm = new Material(sh);
                float gz = zEnd + 5f, gw = (gz - eye.z) * 2.6f;
                Quad(gm, new Vector3(0, baseY, gz), gw, 260f, new Color(1f, 0.5f, 0.22f, 0.55f), new Color(0.45f, 0.25f, 0.6f, 0f));
                for (int k = 0; k < 3; k++) {   // haze between the rows: gives depth, like wet night air
                    float hz = Mathf.Lerp(z0 + 25f, zEnd - 10f, k / 2f), hw = (hz - eye.z) * 2.6f;
                    Quad(gm, new Vector3(0, baseY, hz), hw, 90f, new Color(0.55f, 0.35f, 0.5f, 0.10f), new Color(0.3f, 0.3f, 0.5f, 0f));
                }
                // street light pools along the avenue below the window
                Flat(gm, new Vector3(city.center.x, baseY + 0.3f, z0 - 4f), (z0 - eye.z) * 2.4f, 16f, new Color(1f, 0.6f, 0.28f, 0.35f));
            }

            // ad screens at street level, cycling colours (think Times Square, softer)
            for (int i = 0; i < 16; i++) {
                float z = z0 + R(15f, 60f), half = (z - eye.z) * 0.9f;
                var m = Unlit(Color.white);
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(transform, false);
                q.transform.position = new Vector3(R(-half, half), baseY + R(4f, 14f), z - 6f);
                q.transform.localScale = new Vector3(R(2.5f, 6f), R(1.5f, 4f), 1f);
                q.GetComponent<Renderer>().sharedMaterial = m; q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _ads.Add((m, R(0f, 1f), R(0.02f, 0.08f)));
            }

            // traffic: several avenues, white heads one way, red tails the other
            var head = Unlit(new Color(1f, 0.92f, 0.75f) * 5f); var tail = Unlit(new Color(1f, 0.1f, 0.05f) * 4f);
            for (int lane = 0; lane < 3; lane++) {
                float lz = z0 - 6f + lane * 28f, lx = (lz - eye.z) * 1.2f + 20f;
                for (int i = 0; i < 18; i++) {
                    bool way = i % 2 == 0;
                    var a = new Vector3(-lx, baseY + 0.6f, lz + (way ? 0 : 3f)); var b = new Vector3(lx, a.y, a.z);
                    if (!way) (a, b) = (b, a);
                    var t = Dot(way ? head : tail, a, 0.6f); t.localScale = new Vector3(2.2f, 0.45f, 0.45f);
                    _cars.Add((t, a, b, R(0.012f, 0.03f), R(0f, 1f)));
                }
            }
            Debug.Log($"[Avalon] skyline {count} towers, z {z0:F0}..{zEnd:F0}, base {baseY:F1}, city {city.min} {city.max}");
        }

        void Update() {
            float t = Time.time, dt = Time.deltaTime;
            foreach (var (m, hue, speed) in _ads) m.color = Color.HSVToRGB(Mathf.Repeat(hue + t * speed, 1f), 0.7f, 1f) * 1.3f;
            foreach (var (b, ph) in _beacons) b.gameObject.SetActive(Mathf.Repeat(t * 0.6f + ph, 1f) < 0.2f);
            for (int i = 0; i < _cars.Count; i++) {
                var c = _cars[i]; c.u = Mathf.Repeat(c.u + c.speed * dt, 1f); _cars[i] = c;
                c.t.position = Vector3.Lerp(c.a, c.b, c.u);
            }
        }

        static Texture2D Windows(System.Random rnd, Color warm, Color alt, float lit) {
            const int cols = 16, rows = 32, cell = 8;
            var tx = new Texture2D(cols * cell, rows * cell, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color[tx.width * tx.height];
            for (int r = 0; r < rows; r++) {
                bool floorOn = rnd.NextDouble() < 0.8;          // whole floors go dark together, like real offices
                for (int c = 0; c < cols; c++) {
                    bool on = floorOn && rnd.NextDouble() < lit;
                    var col = rnd.NextDouble() < 0.75 ? warm : alt;
                    float k = on ? (float)(0.55 + rnd.NextDouble() * 0.45) : 0.03f;
                    for (int y = 0; y < cell; y++) for (int x = 0; x < cell; x++) {
                        bool glass = x >= 1 && x <= 6 && y >= 2 && y <= 6;
                        px[(r * cell + y) * tx.width + c * cell + x] = glass ? col * k : new Color(0.02f, 0.02f, 0.025f);
                    }
                }
            }
            tx.SetPixels(px); tx.Apply(true, true);
            return tx;
        }

        static Material Unlit(Color c) { var m = new Material(Shader.Find("Unlit/Color")); m.color = c; return m; }

        Transform Dot(Material m, Vector3 p, float size) {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(transform, false); g.transform.position = p; g.transform.localScale = Vector3.one * size;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        void Quad(Material m, Vector3 bottom, float w, float h, Color lo, Color hi) {
            var mesh = new Mesh { vertices = new[] { bottom + new Vector3(-w / 2, 0, 0), bottom + new Vector3(w / 2, 0, 0), bottom + new Vector3(-w / 2, h, 0), bottom + new Vector3(w / 2, h, 0) },
                                  colors = new[] { lo, lo, hi, hi }, triangles = new[] { 0, 2, 1, 1, 2, 3 } };
            mesh.RecalculateBounds(); Mesh(m, mesh, "Glow");
        }

        void Flat(Material m, Vector3 c, float w, float d, Color col) {
            var clear = new Color(col.r, col.g, col.b, 0);
            var mesh = new Mesh { vertices = new[] { c + new Vector3(-w / 2, 0, -d), c + new Vector3(w / 2, 0, -d), c + new Vector3(-w / 2, 0, 0), c + new Vector3(w / 2, 0, 0), c + new Vector3(-w / 2, 0, d), c + new Vector3(w / 2, 0, d) },
                                  colors = new[] { clear, clear, col, col, clear, clear }, triangles = new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5 } };
            mesh.RecalculateBounds(); Mesh(m, mesh, "StreetGlow");
        }

        void Mesh(Material m, Mesh mesh, string name) {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }

        /// Boxes with UVs in window units (one texture cell = 1.6 m wide, 3.4 m tall), random offsets per tower.
        class MeshBuilder
        {
            readonly List<Vector3> v = new(); readonly List<Vector2> uv = new(); readonly List<int> tri = new(); readonly List<Vector3> n = new();
            public void Box(Vector3 b, float w, float d, float h, System.Random rnd) {
                float ou = rnd == null ? 0 : rnd.Next(16) / 16f, ov = rnd == null ? 0 : rnd.Next(32) / 32f;
                var c = new[] { b + new Vector3(-w / 2, 0, -d / 2), b + new Vector3(w / 2, 0, -d / 2), b + new Vector3(w / 2, 0, d / 2), b + new Vector3(-w / 2, 0, d / 2) };
                float u = 0;
                for (int s = 0; s < 4; s++) {
                    var p0 = c[s]; var p1 = c[(s + 1) % 4]; float len = Vector3.Distance(p0, p1);
                    var nn = Vector3.Cross(Vector3.up, p1 - p0).normalized;
                    int i = v.Count;
                    v.Add(p0); v.Add(p1); v.Add(p0 + Vector3.up * h); v.Add(p1 + Vector3.up * h);
                    float u0 = ou + u / 25.6f, u1 = ou + (u + len) / 25.6f, vt = ov + h / 108.8f;
                    if (rnd == null) { u0 = u1 = 0.03f; vt = ov; }   // spires: a dark strip
                    uv.Add(new Vector2(u0, ov)); uv.Add(new Vector2(u1, ov)); uv.Add(new Vector2(u0, vt)); uv.Add(new Vector2(u1, vt));
                    for (int k = 0; k < 4; k++) n.Add(nn);
                    tri.AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 });
                    u += len;
                }
                int t0 = v.Count;   // dark roof
                foreach (var p in c) { v.Add(p + Vector3.up * h); uv.Add(new Vector2(0.03f, 0.01f)); n.Add(Vector3.up); }
                tri.AddRange(new[] { t0, t0 + 3, t0 + 1, t0 + 1, t0 + 3, t0 + 2 });
            }
            public Mesh Mesh() {
                var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n); m.SetTriangles(tri, 0); m.RecalculateBounds();
                return m;
            }
        }
    }
}
