using System.Collections.Generic;
using UnityEngine;

namespace Avalon.Game {
    /// Procedural meshes for the physical game pieces, all in metres, centred on the origin.
    /// Slab: a rounded-rectangle (or disc) prism with a small bevel. Submesh 0 = top face (UV 0..1 over the
    /// full width/depth), 1 = bottom face (UV mirrored so it reads right after flipping over the X axis),
    /// 2 = edge and bevel.
    /// OpenBox: a box with no top (box tray, or the lid when turned over). Submesh 0 = outer bottom,
    /// 1 = outer sides (U runs round the perimeter: front, right, back, left), 2 = inside and rim.
    public static class ComponentMeshes {
        static readonly Dictionary<string, Mesh> cache = new();

        public static Mesh Card() => Slab(0.063f, 0.088f, 0.0011f, 0.0032f, 0.00035f, 8, 8);   // 1.1 mm linen stock: about twice real card, so the edge reads on screen
        public static Mesh Token(float diameter = 0.028f, float thick = 0.0028f) => Slab(diameter, diameter, thick, diameter * 0.5f, 0.0005f, 48);
        public static Mesh Board() => Slab(0.32f, 0.128f, 0.0028f, 0.004f, 0.0006f, 6);
        public static Mesh Rules() => Slab(0.20f, 0.26f, 0.0003f, 0.0f, 0.0f, 1);

        /// capRings > 1 gives the faces inner vertices so a deformer (CardFlex) has something to bend.
        public static Mesh Slab(float w, float d, float t, float r, float bevel, int seg, int capRings = 1) {
            string key = $"slab{w}_{d}_{t}_{r}_{bevel}_{seg}_{capRings}";
            if (cache.TryGetValue(key, out var m) && m) return m;
            r = Mathf.Clamp(r, 0f, Mathf.Min(w, d) * 0.5f);
            bevel = Mathf.Min(bevel, t * 0.45f, r > 0 ? r : bevel);
            var outline = RoundRect(w, d, r, Mathf.Max(1, seg));   // full-size outline, CCW seen from above
            var inset = RoundRect(w - 2 * bevel, d - 2 * bevel, Mathf.Max(0f, r - bevel), Mathf.Max(1, seg));
            int n = outline.Count;
            var v = new List<Vector3>(); var nr = new List<Vector3>(); var uv = new List<Vector2>();
            var top = new List<int>(); var bot = new List<int>(); var edge = new List<int>();
            float h = t * 0.5f;
            Vector2 UV(Vector2 p) => new(p.x / w + 0.5f, p.y / d + 0.5f);
            Vector2 UVb(Vector2 p) => new(p.x / w + 0.5f, 0.5f - p.y / d);

            // top cap: centre fan over the inset ring
            int R = Mathf.Max(1, capRings);
            void Cap(float y, Vector3 nrm, List<int> tri, bool flip, System.Func<Vector2, Vector2> uvf) {
                int c = v.Count; v.Add(new Vector3(0, y, 0)); nr.Add(nrm); uv.Add(new Vector2(0.5f, 0.5f));
                for (int k = 1; k <= R; k++)
                    for (int i = 0; i < n; i++) { var p = inset[i] * (k / (float)R); v.Add(new Vector3(p.x, y, p.y)); nr.Add(nrm); uv.Add(uvf(p)); }
                int V(int k, int i) => c + 1 + (k - 1) * n + (i % n);
                void T(int a, int b, int e) { tri.Add(a); if (flip) { tri.Add(e); tri.Add(b); } else { tri.Add(b); tri.Add(e); } }
                for (int i = 0; i < n; i++) T(c, V(1, i + 1), V(1, i));
                for (int k = 1; k < R; k++)
                    for (int i = 0; i < n; i++) { T(V(k, i), V(k, i + 1), V(k + 1, i)); T(V(k + 1, i), V(k, i + 1), V(k + 1, i + 1)); }
            }
            Cap(h, Vector3.up, top, false, UV);
            Cap(-h, Vector3.down, bot, true, UVb);

            // edge rings: inset top, outer top-bevel, outer bottom-bevel, inset bottom
            float perim = 0; var acc = new float[n + 1];
            for (int i = 0; i < n; i++) { acc[i] = perim; perim += Vector2.Distance(outline[i], outline[(i + 1) % n]); }
            acc[n] = perim;
            var rings = new (List<Vector2> ring, float y, float ny)[] {
                (inset, h, 1f), (outline, h - bevel, 0.35f), (outline, -h + bevel, -0.35f), (inset, -h, -1f) };
            int ringStart = v.Count;
            for (int k = 0; k < 4; k++) {
                for (int i = 0; i <= n; i++) {
                    int j = i % n; var p = rings[k].ring[j];
                    var o = outline[j]; var prev = outline[(j - 1 + n) % n]; var next = outline[(j + 1) % n];
                    var tang = (next - prev).normalized; var outN = new Vector3(tang.y, 0, -tang.x);
                    if (Vector3.Dot(outN, new Vector3(o.x, 0, o.y)) < 0) outN = -outN;
                    var nn = (outN * (1 - Mathf.Abs(rings[k].ny)) + Vector3.up * rings[k].ny).normalized;
                    if (bevel <= 0f) nn = outN;
                    v.Add(new Vector3(p.x, rings[k].y, p.y)); nr.Add(nn); uv.Add(new Vector2(acc[i] / perim * 8f, (rings[k].y + h) / Mathf.Max(t, 1e-5f)));
                }
            }
            for (int k = 0; k < 3; k++) {
                if (bevel <= 0f && k != 1) continue;
                int a = ringStart + k * (n + 1), b = ringStart + (k + 1) * (n + 1);
                for (int i = 0; i < n; i++) { edge.Add(a + i); edge.Add(a + i + 1); edge.Add(b + i); edge.Add(b + i); edge.Add(a + i + 1); edge.Add(b + i + 1); }
            }
            m = Build(key, v, nr, uv, top, bot, edge);
            cache[key] = m; return m;
        }

        /// Rounded rectangle outline, counter-clockwise from above (x right, y = world z forward).
        static List<Vector2> RoundRect(float w, float d, float r, int seg) {
            var pts = new List<Vector2>();
            float hx = w * 0.5f, hz = d * 0.5f;
            if (r <= 1e-6f) {
                pts.Add(new Vector2(hx, -hz)); pts.Add(new Vector2(hx, hz)); pts.Add(new Vector2(-hx, hz)); pts.Add(new Vector2(-hx, -hz));
                return pts;
            }
            var centres = new[] { new Vector2(hx - r, -hz + r), new Vector2(hx - r, hz - r), new Vector2(-hx + r, hz - r), new Vector2(-hx + r, -hz + r) };
            for (int c = 0; c < 4; c++) {
                float a0 = -90f + 90f * c;
                for (int s = 0; s <= seg; s++) {
                    float a = (a0 + 90f * s / seg) * Mathf.Deg2Rad;
                    var p = centres[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    if (pts.Count > 0 && Vector2.Distance(pts[^1], p) < 1e-6f) continue;
                    pts.Add(p);
                }
            }
            if (Vector2.Distance(pts[0], pts[^1]) < 1e-6f) pts.RemoveAt(pts.Count - 1);
            return pts;
        }

        /// Open-top box: outer w x d x h, wall thickness wall. Origin at the centre of the bottom face.
        public static Mesh OpenBox(float w, float d, float h, float wall) {
            string key = $"box{w}_{d}_{h}_{wall}";
            if (cache.TryGetValue(key, out var m) && m) return m;
            var v = new List<Vector3>(); var nr = new List<Vector3>(); var uv = new List<Vector2>();
            var s0 = new List<int>(); var s1 = new List<int>(); var s2 = new List<int>();
            void Quad(List<int> sub, Vector3 a, Vector3 b, Vector3 c, Vector3 e, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ue) {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(e);
                for (int k = 0; k < 4; k++) nr.Add(n);
                uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ue);
                // a-b-c-e go round the quad; pick winding so it faces n
                var fn = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(fn, n) >= 0) { sub.Add(i); sub.Add(i + 1); sub.Add(i + 2); sub.Add(i); sub.Add(i + 2); sub.Add(i + 3); }
                else { sub.Add(i); sub.Add(i + 2); sub.Add(i + 1); sub.Add(i); sub.Add(i + 3); sub.Add(i + 2); }
            }
            float hx = w / 2, hz = d / 2, ix = hx - wall, iz = hz - wall;
            // outer bottom (UV reads right after flipping over X: used for the lid's top)
            Quad(s0, new(-hx, 0, -hz), new(hx, 0, -hz), new(hx, 0, hz), new(-hx, 0, hz), Vector3.down,
                new(0, 1), new(1, 1), new(1, 0), new(0, 0));
            // outer sides; perimeter U: front (z=-hz, x -hx..hx), right, back, left
            float P = 2 * w + 2 * d; float u0 = 0;
            void Side(Vector3 p0, Vector3 p1, float len, Vector3 n) {
                float ua = u0 / P, ub = (u0 + len) / P; u0 += len;
                Quad(s1, p0, p1, p1 + Vector3.up * h, p0 + Vector3.up * h, n, new(ua, 0), new(ub, 0), new(ub, 1), new(ua, 1));
            }
            Side(new(-hx, 0, -hz), new(hx, 0, -hz), w, Vector3.back);
            Side(new(hx, 0, -hz), new(hx, 0, hz), d, Vector3.right);
            Side(new(hx, 0, hz), new(-hx, 0, hz), w, Vector3.forward);
            Side(new(-hx, 0, hz), new(-hx, 0, -hz), d, Vector3.left);
            // inside floor and walls, rim
            float fy = wall;
            Quad(s2, new(-ix, fy, -iz), new(ix, fy, -iz), new(ix, fy, iz), new(-ix, fy, iz), Vector3.up, new(0, 0), new(1, 0), new(1, 1), new(0, 1));
            Quad(s2, new(-ix, fy, -iz), new(ix, fy, -iz), new(ix, h, -iz), new(-ix, h, -iz), Vector3.forward, new(0, 0), new(1, 0), new(1, 1), new(0, 1));
            Quad(s2, new(ix, fy, -iz), new(ix, fy, iz), new(ix, h, iz), new(ix, h, -iz), Vector3.left, new(0, 0), new(1, 0), new(1, 1), new(0, 1));
            Quad(s2, new(ix, fy, iz), new(-ix, fy, iz), new(-ix, h, iz), new(ix, h, iz), Vector3.back, new(0, 0), new(1, 0), new(1, 1), new(0, 1));
            Quad(s2, new(-ix, fy, iz), new(-ix, fy, -iz), new(-ix, h, -iz), new(-ix, h, iz), Vector3.right, new(0, 0), new(1, 0), new(1, 1), new(0, 1));
            Quad(s2, new(-hx, h, -hz), new(hx, h, -hz), new(ix, h, -iz), new(-ix, h, -iz), Vector3.up, new(0, 0), new(1, 0), new(1, .05f), new(0, .05f));
            Quad(s2, new(hx, h, -hz), new(hx, h, hz), new(ix, h, iz), new(ix, h, -iz), Vector3.up, new(0, 0), new(1, 0), new(1, .05f), new(0, .05f));
            Quad(s2, new(hx, h, hz), new(-hx, h, hz), new(-ix, h, iz), new(ix, h, iz), Vector3.up, new(0, 0), new(1, 0), new(1, .05f), new(0, .05f));
            Quad(s2, new(-hx, h, hz), new(-hx, h, -hz), new(-ix, h, -iz), new(-ix, h, iz), Vector3.up, new(0, 0), new(1, 0), new(1, .05f), new(0, .05f));
            m = Build(key, v, nr, uv, s0, s1, s2);
            cache[key] = m; return m;
        }

        /// Plain box (for insert dividers), single submesh with simple per-face UVs.
        public static Mesh Block(float w, float h, float d) {
            string key = $"blk{w}_{h}_{d}";
            if (cache.TryGetValue(key, out var m) && m) return m;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var src = go.GetComponent<MeshFilter>().sharedMesh;
            var vs = src.vertices; for (int i = 0; i < vs.Length; i++) vs[i] = Vector3.Scale(vs[i], new Vector3(w, h, d));
            m = new Mesh { name = key, vertices = vs, normals = src.normals, uv = src.uv, triangles = src.triangles };
            m.RecalculateBounds(); m.RecalculateTangents();
            Object.DestroyImmediate(go);
            cache[key] = m; return m;
        }

        static Mesh Build(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, params List<int>[] subs) {
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
            m.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) m.SetTriangles(subs[i], i);
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }
    }
}
