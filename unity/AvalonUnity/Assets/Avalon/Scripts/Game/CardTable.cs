using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Avalon.Game
{
    /// Shared kit for the card games: a real deck (English pattern faces, public domain, by Dmitry Fomin), thin 3D cards with
    /// rounded corners, a shuffled shoe, dealing and flipping, and casino chip stacks.
    /// Card code c = suit*13 + rank index; suits clubs, diamonds, hearts, spades; rank index 0..12 = 2..ace.
    public abstract class CardTable : MiniTable
    {
        public class Cd { public int C; public Transform T; public bool Up; }
        public const float CW = 0.1008f, CH = 0.1512f, CT = 0.0011f;
        protected float _top;
        /// padded black rail + wooden racetrack around the oval printed felt
        protected void Rail()
        {
            float hx = AreaW * 0.96f * 0.5f, hz = AreaD * 0.94f * 0.5f, rw = 0.085f;
            MeshObj("Rail", OvalTube(hx - rw * 0.5f + 0.004f, hz - rw * 0.5f + 0.004f, rw, 0.05f, true), Lit(new Color(0.035f, 0.03f, 0.03f), 0.5f), new Vector3(C.x, C.y + _top, C.z));
            MeshObj("Racetrack", OvalTube(hx - rw - 0.024f, hz - rw - 0.024f, 0.05f, 0.007f, false), Lit(new Color(0.40f, 0.22f, 0.10f), 0.75f), new Vector3(C.x, C.y + _top, C.z));
        }
        /// a stadium-shaped ring (straight sides, round ends): the padded rail or the wooden racetrack
        static Mesh OvalTube(float hx, float hz, float w, float h, bool round)
        {
            float r = hz, a = Mathf.Max(0f, hx - hz); int seg = 40, ps = round ? 14 : 4;
            var path = new List<(Vector3 p, Vector3 n)>();
            for (int i = 0; i <= seg; i++) { float t = -90f + 180f * i / seg, rad = t * Mathf.Deg2Rad; var n = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)); path.Add((new Vector3(a, 0f, 0f) + n * r, n)); }
            for (int i = 0; i <= seg; i++) { float t = 90f + 180f * i / seg, rad = t * Mathf.Deg2Rad; var n = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)); path.Add((new Vector3(-a, 0f, 0f) + n * r, n)); }
            path.Add(path[0]);
            var prof = new List<(float o, float y, float no, float ny)>();
            if (round) for (int k = 0; k <= ps; k++) { float ang = Mathf.PI * k / ps; float c = -Mathf.Cos(ang), sn = Mathf.Sin(ang); prof.Add((c * w * 0.5f, h * 0.30f + sn * h * 0.70f, c, sn)); }
            else { prof.Add((-w * 0.5f, 0f, -1f, 0f)); prof.Add((-w * 0.5f, h, 0f, 1f)); prof.Add((w * 0.5f, h, 0f, 1f)); prof.Add((w * 0.5f, 0f, 1f, 0f)); }
            if (round) { prof.Insert(0, (-w * 0.5f, 0f, -1f, 0f)); prof.Add((w * 0.5f, 0f, 1f, 0f)); }
            var v = new List<Vector3>(); var nm = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>(); int P = prof.Count;
            for (int i = 0; i < path.Count; i++) foreach (var q in prof) { v.Add(path[i].p + path[i].n * q.o + Vector3.up * q.y); nm.Add((path[i].n * q.no + Vector3.up * q.ny).normalized); uv.Add(new Vector2(i * 0.05f, q.o)); }
            for (int i = 0; i < path.Count - 1; i++) for (int k = 0; k < P - 1; k++) { int a0 = i * P + k, b0 = (i + 1) * P + k; tr.AddRange(new[] { a0, a0 + 1, b0, b0, a0 + 1, b0 + 1, a0, b0, a0 + 1, b0, b0 + 1, a0 + 1 }); }
            var m = new Mesh { name = "oval" }; m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; m.SetVertices(v); m.SetNormals(nm); m.SetUVs(0, uv); m.SetTriangles(tr, 0); m.RecalculateBounds(); return m;
        }
        public static int Rank(int c) => c % 13 + 2;
        public static int Suit(int c) => c / 13;
        static readonly string[] RankName = { "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A" };
        public static readonly string Suits = "♣♦♥♠";
        public static string Nm(int c) => RankName[c % 13] + Suits[c / 13];
        public static bool Red(int c) => c / 13 == 1 || c / 13 == 2;

        // ---------- cards ----------
        static Mesh _cardMesh; static Material[] _face; static Material _back, _edge;
        static Mesh CardMesh()
        {
            if (_cardMesh != null) return _cardMesh;
            float w = CW * 0.5f, h = CH * 0.5f, r = CW * 0.075f, y = CT * 0.5f; var ring = new List<Vector2>();
            Vector2[] cs = { new(w - r, h - r), new(-w + r, h - r), new(-w + r, -h + r), new(w - r, -h + r) };
            for (int k = 0; k < 4; k++) for (int j = 0; j <= 5; j++) { float a = (k * 90f + j * 18f) * Mathf.Deg2Rad; ring.Add(cs[k] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
            int n = ring.Count; var v = new List<Vector3>(); var uv = new List<Vector2>(); var nm = new List<Vector3>();
            var top = new List<int>(); var bot = new List<int>(); var side = new List<int>();
            v.Add(new Vector3(0, y, 0)); uv.Add(new Vector2(0.5f, 0.5f)); nm.Add(Vector3.up);
            foreach (var p in ring) { v.Add(new Vector3(p.x, y, p.y)); uv.Add(new Vector2(p.x / CW + 0.5f, p.y / CH + 0.5f)); nm.Add(Vector3.up); }
            for (int i = 0; i < n; i++) { top.Add(0); top.Add(1 + (i + 1) % n); top.Add(1 + i); }
            int b0 = v.Count; v.Add(new Vector3(0, -y, 0)); uv.Add(new Vector2(0.5f, 0.5f)); nm.Add(Vector3.down);
            foreach (var p in ring) { v.Add(new Vector3(p.x, -y, p.y)); uv.Add(new Vector2(0.5f - p.x / CW, p.y / CH + 0.5f)); nm.Add(Vector3.down); }
            for (int i = 0; i < n; i++) { bot.Add(b0); bot.Add(b0 + 1 + i); bot.Add(b0 + 1 + (i + 1) % n); }
            for (int i = 0; i < n; i++) {
                var p = ring[i]; var q = ring[(i + 1) % n]; var o = new Vector3((p.x + q.x) * 0.5f, 0, (p.y + q.y) * 0.5f).normalized; int s0 = v.Count;
                v.Add(new Vector3(p.x, y, p.y)); v.Add(new Vector3(q.x, y, q.y)); v.Add(new Vector3(q.x, -y, q.y)); v.Add(new Vector3(p.x, -y, p.y));
                for (int k = 0; k < 4; k++) { nm.Add(o); uv.Add(Vector2.zero); }
                side.AddRange(new[] { s0, s0 + 2, s0 + 1, s0, s0 + 3, s0 + 2 });
            }
            _cardMesh = new Mesh { name = "card" }; _cardMesh.SetVertices(v); _cardMesh.SetNormals(nm); _cardMesh.SetUVs(0, uv);
            _cardMesh.subMeshCount = 3; _cardMesh.SetTriangles(top, 0); _cardMesh.SetTriangles(bot, 1); _cardMesh.SetTriangles(side, 2); _cardMesh.RecalculateBounds();
            return _cardMesh;
        }
        /// a squared-up deck lying face down (real card meshes, slightly uneven)
        protected void DeckStack(Vector3 at, float yaw, int n = 16)
        {
            FaceMat(0);
            for (int i = 0; i < n; i++) {
                var go = new GameObject("Deck"); go.transform.SetParent(Board, false);
                go.transform.position = new Vector3(at.x, C.y + _top + CT * (i + 0.5f) * 1.6f, at.z) + new Vector3(Mathf.Sin(i * 2.3f), 0f, Mathf.Cos(i * 1.9f)) * 0.0006f;
                go.transform.rotation = Quaternion.Euler(0f, yaw + Mathf.Sin(i * 1.3f) * 0.8f, 0f);
                go.AddComponent<MeshFilter>().sharedMesh = CardMesh(); go.AddComponent<MeshRenderer>().sharedMaterials = new[] { _back, _back, _edge };
            }
        }
        static Material FaceMat(int c)
        {
            if (_face == null) {
                _face = new Material[52];
                _back = Lit(new Color(0.80f, 0.80f, 0.80f), 0.22f, Resources.Load<Texture2D>("Cards/back")); _edge = Lit(new Color(0.80f, 0.80f, 0.77f), 0.15f);
            }
            if (_face[c] == null) _face[c] = Lit(new Color(0.86f, 0.86f, 0.84f), 0.32f, Resources.Load<Texture2D>("Cards/c_" + c));
            return _face[c];
        }
        protected Cd MakeCard(int c, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("Card " + c); go.transform.SetParent(Board, false); go.transform.SetPositionAndRotation(pos, rot);
            go.AddComponent<MeshFilter>().sharedMesh = CardMesh();
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { FaceMat(c), _back, _edge };
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            go.AddComponent<BoxCollider>().size = new Vector3(CW, CT * 6f, CH);
            return new Cd { C = c, T = go.transform, Up = Vector3.Dot(rot * Vector3.up, Vector3.up) > 0f };
        }
        /// card lying flat, its top edge pointing along top, face up or down
        protected static Quaternion Face(Vector3 top, bool up)
        {
            top.y = 0f; if (top.sqrMagnitude < 1e-6f) top = Vector3.forward;
            return Quaternion.LookRotation(top.normalized, Vector3.up) * (up ? Quaternion.identity : Quaternion.Euler(0f, 0f, 180f));
        }
        protected Vector3 OnTable(Vector3 p, int layer = 0) => new Vector3(p.x, C.y + _top + CT * (0.5f + layer * 1.15f), p.z);
        protected IEnumerator Send(Cd cd, Vector3 to, Quaternion rot, float dur = 0.28f, float height = 0.04f)
        {
            cd.Up = Vector3.Dot(rot * Vector3.up, Vector3.up) > 0f;
            yield return Glide(cd.T, to, dur, height, rot);
        }
        protected static List<int> Shuffled(System.Random rng, int decks = 1)
        {
            var l = new List<int>(52 * decks); for (int d = 0; d < decks; d++) for (int c = 0; c < 52; c++) l.Add(c);
            for (int i = l.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); }
            return l;
        }
        protected static void Kill(Cd cd) { if (cd != null && cd.T != null) Destroy(cd.T.gameObject); }

        // ---------- chips ----------
        public static readonly int[] Denom = { 500, 100, 25, 5, 1 };
        static readonly Color[] ChipCol = { new(0.42f, 0.20f, 0.58f), new(0.11f, 0.11f, 0.12f), new(0.10f, 0.50f, 0.26f), new(0.78f, 0.10f, 0.10f), new(0.93f, 0.92f, 0.88f) };
        const float ChipR = 0.022f, ChipH = 0.0042f;
        static Mesh _chipMesh; static Material[] _chipMat;
        static Mesh ChipMesh()
        {
            if (_chipMesh != null) return _chipMesh;
            int seg = 30; float r = ChipR, h = ChipH * 0.5f; var v = new List<Vector3>(); var uv = new List<Vector2>(); var nm = new List<Vector3>(); var t = new List<int>();
            for (int f = 0; f < 2; f++) {
                float y = f == 0 ? h : -h; int c0 = v.Count; v.Add(new Vector3(0, y, 0)); uv.Add(new Vector2(0.5f, 0.5f)); nm.Add(f == 0 ? Vector3.up : Vector3.down);
                for (int i = 0; i < seg; i++) { float a = i * Mathf.PI * 2f / seg; v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f)); nm.Add(f == 0 ? Vector3.up : Vector3.down); }
                for (int i = 0; i < seg; i++) { int a = c0 + 1 + i, b = c0 + 1 + (i + 1) % seg; if (f == 0) { t.Add(c0); t.Add(b); t.Add(a); } else { t.Add(c0); t.Add(a); t.Add(b); } }
            }
            int s0 = v.Count;
            for (int i = 0; i <= seg; i++) {
                float a = i * Mathf.PI * 2f / seg; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var u = new Vector2(0.5f + Mathf.Cos(a) * 0.485f, 0.5f + Mathf.Sin(a) * 0.485f);
                v.Add(o * r + Vector3.up * h); v.Add(o * r - Vector3.up * h); uv.Add(u); uv.Add(u); nm.Add(o); nm.Add(o);
            }
            for (int i = 0; i < seg; i++) { int a = s0 + i * 2; t.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
            _chipMesh = new Mesh { name = "chip" }; _chipMesh.SetVertices(v); _chipMesh.SetUVs(0, uv); _chipMesh.SetNormals(nm); _chipMesh.SetTriangles(t, 0); _chipMesh.RecalculateBounds();
            return _chipMesh;
        }
        static Material ChipMat(int d)
        {
            if (_chipMat == null) _chipMat = new Material[Denom.Length];
            if (_chipMat[d] != null) return _chipMat[d];
            var printed = Resources.Load<Texture2D>("Cards/chip_" + Denom[d]);
            if (printed != null) return _chipMat[d] = Lit(Color.white, 0.42f, printed);
            int S = 128; var tx = new Texture2D(S, S, TextureFormat.RGB24, true) { name = "chip" + Denom[d], wrapMode = TextureWrapMode.Clamp }; var px = new Color[S * S];
            Color baseC = ChipCol[d], mark = d == 4 ? new Color(0.20f, 0.35f, 0.75f) : new Color(0.97f, 0.96f, 0.92f);
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) {
                float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f, rr = Mathf.Sqrt(dx * dx + dy * dy), ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg + 180f;
                var c = baseC;
                if (rr > 0.78f && (ang % 60f) < 22f) c = mark;
                else if (rr > 0.60f && rr < 0.65f) c = mark;
                else if (rr < 0.60f) c = Color.Lerp(baseC, Color.white, 0.10f);
                px[y * S + x] = c;
            }
            tx.SetPixels(px); tx.Apply(true);
            return _chipMat[d] = Lit(Color.white, 0.45f, tx);
        }
        /// rebuild a pile of chip stacks worth amount, centred on at, stacks in a row along across
        protected void Chips(List<GameObject> pile, int amount, Vector3 at, Vector3 across)
        {
            foreach (var g in pile) if (g) Destroy(g); pile.Clear();
            if (amount <= 0) return;
            var stacks = new List<(int d, int n)>(); int left = amount;
            for (int d = 0; d < Denom.Length; d++) { int k = left / Denom[d]; left -= k * Denom[d]; while (k > 0) { int take = Mathf.Min(k, 12); stacks.Add((d, take)); k -= take; } }
            if (stacks.Count > 7) stacks = stacks.GetRange(0, 7);
            across.y = 0f; across.Normalize();
            for (int i = 0; i < stacks.Count; i++) {
                var basePos = at + across * ((i - (stacks.Count - 1) * 0.5f) * ChipR * 2.25f); basePos.y = C.y + _top;
                for (int j = 0; j < stacks[i].n; j++) {
                    var go = new GameObject("Chip"); go.transform.SetParent(Board, false);
                    go.transform.position = basePos + Vector3.up * (ChipH * (j + 0.5f)) + new Vector3(Mathf.Sin(j * 2.1f + i), 0, Mathf.Cos(j * 1.7f + i)) * 0.0007f;
                    go.transform.rotation = Quaternion.Euler(0f, j * 37f + i * 11f, 0f);
                    go.AddComponent<MeshFilter>().sharedMesh = ChipMesh(); var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = ChipMat(stacks[i].d);
                    mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                    pile.Add(go);
                }
            }
        }
        /// a dealer button / marker disc
        protected GameObject Puck(string label, Color c, Vector3 at, float r = 0.02f)
        {
            var tex = label == "Dealer" ? Resources.Load<Texture2D>("Cards/dealer") : null;
            if (tex == null) return MeshObj(label, Disc(r, 0.006f), Lit(c, 0.5f), new Vector3(at.x, C.y + _top + 0.003f, at.z), Board);
            var go = new GameObject(label); go.transform.SetParent(Board, false); go.transform.position = new Vector3(at.x, C.y + _top + 0.004f, at.z);
            go.transform.localScale = new Vector3(r * 1.3f / ChipR, 2.0f, r * 1.3f / ChipR);
            go.AddComponent<MeshFilter>().sharedMesh = ChipMesh(); go.AddComponent<MeshRenderer>().sharedMaterial = Lit(Color.white, 0.55f, tex);
            return go;
        }
        protected static string Money(int n) => n.ToString("#,0");
    }
}
