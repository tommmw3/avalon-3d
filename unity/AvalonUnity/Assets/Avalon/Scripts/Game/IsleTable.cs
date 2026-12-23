using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Avalon.Core;
using UnityEngine;
using Terrain = Avalon.Core.Terrain;

namespace Avalon.Game
{
    /// Harbor Isle on the same table, room and characters: the hex island built on the table top
    /// (own tiles dressed with Sketchfab props, see ThirdPartyNotices), the pieces, the dice, the bots' turns
    /// and the clickable spots for your own moves. Rules live in Core/Isle.cs.
    public class IsleTable : MonoBehaviour
    {
        public static IsleTable I;
        public static bool AutoHuman;          // tests: the bot logic plays your seat too
        public Isle G;
        public int Me;
        public bool Beginner;
        public float BotDelay = 0.95f;
        public float Speed = 1f;
        public event System.Action<string> Log;
        public readonly Dictionary<int, (string text, float until)> Shouts = new();

        public static readonly Color[] PColor = { new(0.78f, 0.16f, 0.14f), new(0.16f, 0.36f, 0.78f), new(0.93f, 0.90f, 0.82f), new(0.92f, 0.52f, 0.10f) };
        public static readonly string[] ResName = { "wood", "brick", "wool", "grain", "ore" };
        public static readonly Color[] ResColor = { new(0.24f, 0.45f, 0.20f), new(0.70f, 0.33f, 0.20f), new(0.62f, 0.78f, 0.42f), new(0.88f, 0.70f, 0.24f), new(0.46f, 0.48f, 0.54f) };
        public static readonly string[] DevName = { "Ranger", "Landmark", "Road crew", "Good harvest", "Market day" };
        public static readonly string[] DevText = {
            "Move the robber and take a card from a player there.",
            "One hidden victory point.",
            "Build two roads for free.",
            "Take any two resources from the bank.",
            "Every player gives you all their cards of one resource." };
        static readonly Color[] TerrainColor = {
            new(0.22f, 0.38f, 0.17f), new(0.66f, 0.40f, 0.24f), new(0.50f, 0.68f, 0.31f),
            new(0.86f, 0.72f, 0.36f), new(0.52f, 0.52f, 0.53f), new(0.88f, 0.78f, 0.55f) };

        readonly System.Random _rng = new();
        Transform _root;
        float H; Vector3 C;
        int _evSeen;
        float _next, _busyUntil;
        public int LastSum;
        public float LastRollT = -10f, RollLandT = -10f; public int RollA = 1, RollB = 1;
        public Vector3 DicePos => _dice != null && _dice[0] && _dice[1] ? (_dice[0].position + _dice[1].position) * 0.5f : (_board ? _board.position : Vector3.zero);

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; if (_board) Destroy(_board.gameObject); if (SeatedBots.I) SeatedBots.I.Rebuild(); }

        public void Begin(int players, bool beginner, int seed, Transform root)
        {
            _root = root; Beginner = beginner; Me = 0;
            G = new Isle(Mathf.Clamp(players, 3, 4), seed, beginner);
            float depth = SeatedBots.TopZ1 - SeatedBots.NearZ;
            H = Mathf.Min(depth * 0.86f / 11.7f, SeatedBots.TopX * 2f * 0.80f / 13.5f);
            C = new Vector3(0f, 0f, (SeatedBots.NearZ + SeatedBots.TopZ1) * 0.5f + 0.02f);
            BuildBoard();
            MakeArt(); BuildPiles(); BuildAwards(); NoProbes(_board);
            var gl = Camera.main != null ? Camera.main.GetComponent<Glow>() : null;   /* the lamp-lit pale tokens and sails must not bloom into white blobs */
            if (gl != null) { gl.Threshold = 1.7f; gl.Intensity = 0.3f; }
            _next = Time.time + 1.2f;
        }

        /// engine coordinates (hex circumradius units, y toward you) to table-local metres
        public Vector3 P(float x, float y, float up = 0f) => C + new Vector3(x * H, up, -y * H);
        Vector3 P((float x, float y) p, float up = 0f) => P(p.x, p.y, up);
        const float SeaTop = 0.012f, TileTop = 0.030f, RimTop = 0.025f, RimIn = 6.35f;

        public string Who(int seat) => seat == Me ? "You" : GameController.NameOf(seat);
        string WhoL(int seat) => seat == Me ? "you" : Who(seat);
        void Say(string s) => Log?.Invoke(s);
        void Shout(int seat, string s, float secs = 2.4f) { if (seat != Me) Shouts[seat] = (s, Time.time + secs / Mathf.Max(1f, Speed * 0.6f)); }
        public static string Cards(int[] c) {
            var parts = new List<string>();
            for (int r = 0; r < 5; r++) if (c[r] != 0) parts.Add($"{Mathf.Abs(c[r])} {ResName[r]}");
            return parts.Count == 0 ? "nothing" : string.Join(", ", parts);
        }

        // ------------------------------------------------------------ meshes and materials
        static Texture2D _noise;
        static Texture2D Noise() {
            if (_noise != null) return _noise;
            const int n = 128; _noise = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) {
                float v = 0.80f + 0.12f * Mathf.PerlinNoise(x * 0.09f, y * 0.09f) + 0.08f * Mathf.PerlinNoise(x * 0.37f + 9f, y * 0.37f + 4f);
                byte b = (byte)(255 * Mathf.Clamp01(v)); px[y * n + x] = new Color32(b, b, b, 255);
            }
            _noise.SetPixels32(px); _noise.Apply(); return _noise;
        }
        readonly Dictionary<Material, Material> _pierMats = new();
        /* the Sketchfab models come in huge units, so a piece ends up at a world scale near 0.00003: at that scale the GPU's
           normal maths breaks (NaN on Standard, black on legacy). Move the scale into a copy of the vertices instead. */
        static readonly Dictionary<(Mesh, int), Mesh> _baked = new();
        internal static void BakeTinyScale(Renderer r) {
            if (!(r is MeshRenderer) || r.transform.childCount > 0 || !r.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return;
            var ls = r.transform.lossyScale; float k = Mathf.Max(Mathf.Abs(ls.x), Mathf.Max(Mathf.Abs(ls.y), Mathf.Abs(ls.z)));
            if (k > 0.05f || k < 1e-12f) return;
            int key = Mathf.RoundToInt(Mathf.Log(k) * 100f); k = Mathf.Exp(key / 100f);   /* pieces of nearly the same size share one copy */
            if (!_baked.TryGetValue((mf.sharedMesh, key), out var m)) {
                m = Instantiate(mf.sharedMesh); m.name = mf.sharedMesh.name + " (baked)";
                var v = m.vertices; for (int i = 0; i < v.Length; i++) v[i] *= k;
                m.vertices = v; m.RecalculateBounds(); _baked[(mf.sharedMesh, key)] = m;
            }
            mf.sharedMesh = m; r.transform.localScale /= k;
        }
        static Shader _isleSh;
        /* Standard writes NaN pixels on some faces here (black piers, road ends, cottage walls); the legacy lit path is clean */
        internal static Shader IsleShader => _isleSh != null ? _isleSh : (_isleSh = Shader.Find("Avalon/IsleLit") ?? Shader.Find("Standard"));
        internal static Material Lit(Color c, float gloss, Texture tex = null) {
            var m = new Material(IsleShader) { color = c };
            m.SetFloat("_Glossiness", gloss); m.SetFloat("_Metallic", 0f);
            if (tex != null) m.mainTexture = tex;
            return m;
        }

        /// a flat-shaded hexagonal ring (the board's raised rim) with chamfered top edges
        static Mesh HexRing(float rIn, float rOut, float h, float startDeg, float b, float uvScale)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            var prof = new[] { new Vector2(rOut, 0f), new Vector2(rOut, h - b), new Vector2(rOut - b, h), new Vector2(rIn + b, h), new Vector2(rIn, h - b), new Vector2(rIn, 0f) };
            float pv = 0f;
            for (int s = 0; s < prof.Length - 1; s++) {
                Vector2 p0 = prof[s], p1 = prof[s + 1]; float seg = (p1 - p0).magnitude;
                for (int i = 0; i < 6; i++) {
                    float a0 = (startDeg + 60f * i) * Mathf.Deg2Rad, a1 = (startDeg + 60f * (i + 1)) * Mathf.Deg2Rad, am = (a0 + a1) * 0.5f;
                    var c0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)); var c1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    Vector3 A = c0 * p0.x + Vector3.up * p0.y, B = c1 * p0.x + Vector3.up * p0.y, Cc = c1 * p1.x + Vector3.up * p1.y, D = c0 * p1.x + Vector3.up * p1.y;
                    var want = new Vector3(Mathf.Cos(am), 0f, Mathf.Sin(am)) * (p1.y - p0.y) - Vector3.up * (p1.x - p0.x);
                    int k = v.Count; v.Add(A); v.Add(B); v.Add(Cc); v.Add(D);
                    float u0 = i * rOut / uvScale, u1 = (i + 1) * rOut / uvScale, w0 = pv / uvScale, w1 = (pv + seg) / uvScale;
                    uv.Add(new Vector2(u0, w0)); uv.Add(new Vector2(u1, w0)); uv.Add(new Vector2(u1, w1)); uv.Add(new Vector2(u0, w1));
                    if (Vector3.Dot(Vector3.Cross(B - A, Cc - A), want) > 0f) t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                    else t.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
                }
                pv += seg;
            }
            var m = new Mesh { name = "HexRing" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// a flat-shaded prism: sides, a small bevel and a top cap whose UVs map a picture onto the top
        internal static Mesh Prism(int sides, float r, float h, float startDeg, float bevel)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Vector3 Ring(int i, float rad, float y) { float a = (startDeg + 360f * i / sides) * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad); }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) {
                int k = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k); t.Add(k + 3); t.Add(k + 2);
            }
            float rt = r - bevel, yb = h - bevel * 0.7f;
            for (int i = 0; i < sides; i++) {
                int j = (i + 1) % sides;
                Quad(Ring(i, r, 0), Ring(j, r, 0), Ring(j, r, yb), Ring(i, r, yb));
                if (bevel > 0) Quad(Ring(i, r, yb), Ring(j, r, yb), Ring(j, rt, h), Ring(i, rt, h));
            }
            int c0 = v.Count; v.Add(new Vector3(0, h, 0)); uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= sides; i++) { var p = Ring(i % sides, rt, h); v.Add(p); uv.Add(new Vector2(0.5f + 0.5f * p.x / rt, 0.5f + 0.5f * p.z / rt)); }
            for (int i = 0; i < sides; i++) { t.Add(c0); t.Add(c0 + i + 2); t.Add(c0 + i + 1); }
            var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
        GameObject MeshObj(string name, Mesh mesh, Material mat, Transform parent, Vector3 at, float yaw = 0f, bool shadows = true)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.transform.localPosition = at; go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = true;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }

        // ------------------------------------------------------------ Sketchfab props (CC BY, see ThirdPartyNotices)
        readonly Dictionary<(Material, int), Material> _mats = new();
        readonly Dictionary<string, GameObject> _prefabs = new();
        /// loads Resources/Isle/<id>, scales its longest side to size metres; the model sits bottom-centred
        /// (or fully centred) on the returned holder. tint >= 0 colours it in that player's colour.
        Transform Model(string id, float size, Transform parent, bool center = false, int tint = -1, params string[] hide)
        {
            if (!_prefabs.TryGetValue(id, out var pf)) _prefabs[id] = pf = Resources.Load<GameObject>("Isle/" + id);
            var holder = new GameObject(id).transform; holder.SetParent(parent, false);
            if (pf == null) { Debug.LogWarning("[Avalon] missing Resources/Isle/" + id); return holder; }
            var inner = new GameObject("m").transform; inner.SetParent(holder, false);
            var go = Instantiate(pf, inner, false);   /* keep glTFast's own root rotation: it flips X */
            if (hide.Length > 0) foreach (var tr in go.GetComponentsInChildren<Transform>(true)) if (hide.Any(h => tr.name.StartsWith(h))) tr.gameObject.SetActive(false);
            var rs = go.GetComponentsInChildren<Renderer>(false); if (rs.Length == 0) return holder;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float ls = Mathf.Max(1e-5f, holder.lossyScale.x);
            float big = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) / ls; if (big < 1e-6f) return holder;
            inner.localScale = Vector3.one * (size / big);
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var off = holder.InverseTransformPoint(center ? b.center : new Vector3(b.center.x, b.min.y, b.center.z));
            inner.localPosition -= off;
            foreach (var r in rs) {
                BakeTinyScale(r);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                var sm = r.sharedMaterials;
                for (int i = 0; i < sm.Length; i++) if (sm[i] != null) sm[i] = Matte(sm[i], tint);
                r.sharedMaterials = sm;
            }
            return holder;
        }
        /// the table lamp glares off glTF defaults (metallic 1, glossy): one matte copy per source material (and player tint)
        /// a primitive that ignores the scene's light probes (they hold NaN and paint pieces black)
        static GameObject Prim(PrimitiveType t) {
            var go = GameObject.CreatePrimitive(t);
            if (go.TryGetComponent<MeshRenderer>(out var r)) { r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; }
            return go;
        }

        static bool _roofTint;
        Material Matte(Material src, int tint)
        {
            bool roof = false;
            if (_roofTint && tint >= 0) { if (src.name.StartsWith("Main")) roof = true; else tint = -2; }
            if (_mats.TryGetValue((src, tint), out var m)) return m;
            /* glTFast's PBR shader and Unity's Standard both write NaN pixels on some faces here (black pieces, black streaks
               through the bloom): rebuild every opaque model material on Avalon/IsleLit with the same picture and colour */
            if (src.shader != null && (src.shader.name.StartsWith("glTF") || src.shader.name.StartsWith("Standard")) && src.renderQueue < 3000) {
                var sm = new Material(IsleShader) { name = src.name + " (isle)" };
                Texture tx = src.HasProperty("baseColorTexture") ? src.GetTexture("baseColorTexture") : (src.HasProperty("_MainTex") ? src.mainTexture : null);
                if (tx) { var tn = src.HasProperty("baseColorTexture") ? "baseColorTexture" : "_MainTex"; sm.mainTexture = tx; sm.mainTextureScale = src.GetTextureScale(tn); sm.mainTextureOffset = src.GetTextureOffset(tn); }
                var bc = src.HasProperty("baseColorFactor") ? src.GetColor("baseColorFactor") : (src.HasProperty("_Color") ? src.color : Color.white);
                var kk = tint >= 0 ? Color.Lerp(Color.white, PColor[tint], 0.75f) * 1.05f : new Color(0.82f, 0.82f, 0.82f);
                var cc = bc * kk; if (tint == -2) cc = bc * 1.25f; if (roof) cc = PColor[tint] * 0.92f; cc.a = 1f; sm.color = cc;
                sm.SetFloat("_Metallic", 0f); sm.SetFloat("_Glossiness", tint >= 0 ? 0.32f : 0.18f);
                if (src.renderQueue >= 2400 || src.IsKeywordEnabled("_ALPHATEST_ON")) {
                    sm.SetFloat("_Mode", 1f); sm.SetFloat("_Cutoff", src.HasProperty("alphaCutoff") ? src.GetFloat("alphaCutoff") : 0.5f);
                    sm.EnableKeyword("_ALPHATEST_ON"); sm.SetOverrideTag("RenderType", "TransparentCutout"); sm.renderQueue = 2450;
                }
                Texture em = src.HasProperty("emissiveTexture") ? src.GetTexture("emissiveTexture") : null;
                var ec = src.HasProperty("emissiveFactor") ? src.GetColor("emissiveFactor") : Color.black;
                if (ec.maxColorComponent > 0.01f) { sm.EnableKeyword("_EMISSION"); sm.SetColor("_EmissionColor", ec * 0.6f); if (em) sm.SetTexture("_EmissionMap", em); }
                return _mats[(src, tint)] = sm;
            }
            m = new Material(src);
            if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", 0f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", Mathf.Max(m.GetFloat("roughnessFactor"), 0.6f));
            foreach (var q in new[] { "_Glossiness", "_Smoothness" }) if (m.HasProperty(q)) m.SetFloat(q, Mathf.Min(m.GetFloat(q), 0.4f));
            var k = tint >= 0 ? Color.Lerp(Color.white, PColor[tint], 0.75f) * 1.05f : new Color(0.82f, 0.82f, 0.82f);
            k.a = 1f;
            foreach (var q in new[] { "baseColorFactor", "_BaseColor", "_Color" }) if (m.HasProperty(q)) m.SetColor(q, m.GetColor(q) * k);
            return _mats[(src, tint)] = m;
        }

        // ------------------------------------------------------------ the board
        Transform _board, _robber;
        Transform[] _dice = new Transform[2];
        Vector3[] _diceRest = new Vector3[2];
        readonly Material[] _glowMat = new Material[19];
        readonly Transform[] _tokens = new Transform[19];
        readonly Dictionary<int, Transform> _vertPiece = new(), _edgePiece = new();
        static Texture2D _ringTex;

        void BuildBoard()
        {
            _board = new GameObject("IsleBoard").transform; _board.SetParent(_root, false);
            var noise = Noise();
            // wooden frame and the sea
            var woodTex = Resources.Load<Texture2D>("Box/wood_diff");
            MeshObj("Frame", Prism(6, 6.95f * H, SeaTop - 0.002f, 0f, 0.004f), Lit(new Color(0.30f, 0.19f, 0.11f), 0.25f, noise), _board, C);
            /* a raised wooden rim: the sea sits inside the box instead of spilling over its edge */
            var rim = Lit(new Color(0.78f, 0.55f, 0.36f), 0.42f, woodTex);
            MeshObj("Rim", HexRing(RimIn * H, 6.95f * H, RimTop, 0f, 0.0035f, 1.6f * H), rim, _board, C);
            MakeSea(6.45f * H - 0.002f);
            // land tiles
            var tileMesh = Prism(6, 0.965f * H, TileTop - SeaTop, 30f, 0.006f);
            var tokenMesh = Prism(28, 0.27f * H, 0.005f, 0f, 0.0012f);
            for (int t = 0; t < Isle.TileCount; t++) {
                var at = P(Isle.TileCenter(t), SeaTop);
                var col = TerrainColor[(int)G.Tiles[t]] * (0.94f + 0.12f * (float)_rng.NextDouble()); col.a = 1;
                var tm = Lit(col, 0.12f, noise); tm.mainTextureScale = new Vector2(1.6f, 1.6f); tm.mainTextureOffset = new Vector2((float)_rng.NextDouble(), (float)_rng.NextDouble());
                var tile = MeshObj("Tile " + t + " " + G.Tiles[t], tileMesh, tm, _board, at);
                Dress(t, tile.transform);
                if (G.Numbers[t] > 0) {
                    var tok = MeshObj("Token " + G.Numbers[t], tokenMesh, Lit(new Color(0.80f, 0.76f, 0.66f), 0.05f, Resources.Load<Texture2D>("Isle/Tex/num_" + G.Numbers[t])), _board, P(TokenSpot(t), TileTop), 90f);
                    _tokens[t] = tok.transform; _tokRest[t] = tok.transform.localPosition; _tokRot[t] = tok.transform.localRotation;
                }
                _glowMat[t] = GlowQuad("Glow " + t, P(Isle.TileCenter(t), TileTop + 0.002f), 2.05f * H);
            }
            // harbors: a pier from the coast, a boat and the rate disc on the water
            foreach (var hb in Isle.Harbors) {
                var mid = Isle.EdgeMid(hb.Edge);
                float yaw = hb.AngleDeg;
                var pier = Model("pier", 0.62f * H, _board);
                foreach (var pr in pier.GetComponentsInChildren<Renderer>()) {   /* dark baked wood: lift it a little */
                    var pm = pr.sharedMaterials; for (int i = 0; i < pm.Length; i++) if (pm[i] != null) { if (!_pierMats.TryGetValue(pm[i], out var lm)) { lm = new Material(pm[i]); lm.color = pm[i].color * 1.3f; _pierMats[pm[i]] = lm; } pm[i] = lm; }
                    pr.sharedMaterials = pm;
                }
                pier.localPosition = P(mid.x + (hb.Pos.x - mid.x) * 0.55f, mid.y + (hb.Pos.y - mid.y) * 0.55f, SeaTop - 0.004f);
                pier.localRotation = Quaternion.Euler(0, yaw + 90f, 0);
                var boat = Model("boat", 0.55f * H, _board);
                var bp = (x: hb.Pos.x + (hb.Pos.x - mid.x) * 0.75f, y: hb.Pos.y + (hb.Pos.y - mid.y) * 0.75f);
                var side = (x: -(hb.Pos.y - mid.y), y: hb.Pos.x - mid.x);
                boat.localPosition = P(bp.x + side.x * 0.55f, bp.y + side.y * 0.55f, SeaTop - 0.002f);
                boat.localRotation = Quaternion.Euler(0, yaw + 90f, 0); Alive(boat, 3);
                string key = hb.Kind.HasValue ? ResName[(int)hb.Kind.Value] : "any";
                MeshObj("Harbor " + key, Prism(28, 0.24f * H, 0.004f, 0f, 0.001f), Lit(new Color(0.80f, 0.76f, 0.66f), 0.05f, Resources.Load<Texture2D>("Isle/Tex/harbor_" + key)),
                    _board, P(bp.x - side.x * 0.45f, bp.y - side.y * 0.45f, SeaTop), 90f);
            }
            // a lighthouse on the far corner of the sea, rocks in the shallows
            var lh = Model("lighthouse", 1.25f * H, _board); lh.localPosition = P(5.55f, -0.35f, SeaTop - 0.01f); lh.localRotation = Quaternion.Euler(0, -40f, 0);
            MakeBeam(lh); MakeHawks();
            var rk = Model("rocks", 0.45f * H, _board); rk.localPosition = P(-5.2f, 1.6f, SeaTop - 0.004f);
            var rk2 = Model("volcanic", 0.40f * H, _board); rk2.localPosition = P(-1.75f, -5.05f, SeaTop - 0.004f); rk2.localRotation = Quaternion.Euler(0, 70f, 0);
            // the robber, on the desert
            _robber = Model("robber", 0.62f * H, _board, false, -1, "pPlane");
            _robber.localPosition = RobberSpot(G.Robber);
            // dice rest beside the board on your right
            for (int i = 0; i < 2; i++) {
                _dice[i] = Model("dice", 0.042f, _root, true);
                _diceRest[i] = new Vector3(Mathf.Min(0.70f, SeatedBots.TopX - 0.28f) + i * 0.07f, 0.021f, SeatedBots.NearZ + 0.24f + i * 0.02f);
                _dice[i].localPosition = _diceRest[i]; _dice[i].localRotation = DieFace(i == 0 ? 5 : 2, 20f + i * 50f);
            }
            _dice[0].parent = _board; _dice[1].parent = _board;
            // a mug and a notebook from the old card table, out of the way
            Side("tea_cup", 0.15f, new Vector3(-Mathf.Min(0.85f, SeatedBots.TopX - 0.25f), 0f, SeatedBots.NearZ + 0.35f), -30f);
            Side("notebook", 0.20f, new Vector3(-Mathf.Min(0.62f, SeatedBots.TopX - 0.45f), 0f, SeatedBots.NearZ + 0.18f), 12f);
        }
        void Side(string id, float size, Vector3 at, float yaw)
        {
            var pf = Resources.Load<GameObject>("Clash/" + id); if (pf == null) return;
            if (!_prefabs.ContainsKey("c_" + id)) _prefabs["c_" + id] = pf;
            var holder = new GameObject(id).transform; holder.SetParent(_board, false);
            var inner = new GameObject("m").transform; inner.SetParent(holder, false);
            var go = Instantiate(pf, inner, false);
            var rs = go.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            inner.localScale = Vector3.one * size / Mathf.Max(1e-5f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)));
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            inner.localPosition -= holder.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            holder.localPosition = at; holder.localRotation = Quaternion.Euler(0, yaw, 0);
            foreach (var r in rs) { var sm = r.sharedMaterials; for (int i = 0; i < sm.Length; i++) if (sm[i] != null) sm[i] = Matte(sm[i], -1); r.sharedMaterials = sm; }
        }

        (float x, float y) TokenSpot(int t) { var c = Isle.TileCenter(t); return (c.x, c.y + 0.36f); }
        Vector3 RobberSpot(int t) { var c = Isle.TileCenter(t); return P(c.x + 0.36f, c.y + 0.05f, TileTop); }

        /// props on each tile, kept off the near side where the number disc lies
        void Dress(int t, Transform tile)
        {
            var c = Isle.TileCenter(t);
            var rnd = new System.Random(t * 7919 + (int)G.Tiles[t]);
            float J() => (float)(rnd.NextDouble() - 0.5);
            void Put(string id, float size, float x, float y, float yaw = float.NaN) {
                var m = Model(id, size * H * (1f + J() * 0.18f), _board);
                m.localPosition = P(c.x + x + J() * 0.06f, c.y + y + J() * 0.06f, TileTop - 0.001f);
                m.localRotation = Quaternion.Euler(0, float.IsNaN(yaw) ? (float)rnd.NextDouble() * 360f : yaw, 0);
                if (id == "bricks") foreach (var br in m.GetComponentsInChildren<Renderer>()) { var bm = br.sharedMaterial; if (bm && bm.name.EndsWith("(isle)") && !bm.name.Contains("clay")) { bm.color = new Color(0.86f, 0.44f, 0.30f); bm.name += " clay"; } }
                if (id == "lamb" || id == "cow" || id == "horse" || id == "stag" || id == "deer" || id == "hen") AddLamb(m, c, TokenSpot(t), id); else Alive(m, id == "pine" ? 0 : id == "wheat" ? 1 : id == "sheep" ? 2 : -1);
            }
            switch (G.Tiles[t]) {
                case Terrain.Forest:
                    Put("pine", 0.62f, -0.40f, -0.30f); Put("pine", 0.70f, 0.05f, -0.52f); Put("pine", 0.58f, 0.44f, -0.22f);
                    Put("pine", 0.50f, -0.58f, 0.18f); Put("pine", 0.52f, 0.58f, 0.22f); Put("pine", 0.45f, -0.05f, -0.10f);
                    Put(t % 2 == 0 ? "stag" : "deer", 0.36f, 0.22f, 0.08f); break;
                case Terrain.Pasture:
                    Put("lamb", 0.26f, -0.36f, -0.22f); Put("lamb", 0.24f, 0.28f, -0.38f); Put("lamb", 0.26f, 0.42f, 0.06f);
                    Put(t % 2 == 0 ? "cow" : "horse", t % 2 == 0 ? 0.32f : 0.38f, -0.46f, 0.16f); Put("pine", 0.36f, 0.02f, -0.62f); break;
                case Terrain.Fields:
                    Put("wheat", 0.92f, 0f, -0.24f, 30f * rnd.Next(0, 6)); Put("hen", 0.12f, -0.46f, 0.18f); Put("hen", 0.11f, 0.44f, 0.22f); break;
                case Terrain.Hills:
                    Put("bricks", 0.50f, -0.24f, -0.22f); Put("bricks", 0.36f, 0.36f, -0.12f); Put("rocks", 0.20f, 0.50f, 0.28f); break;
                case Terrain.Mountains:
                    Put("mountain", 1.05f, 0f, -0.22f); Put("volcanic", 0.30f, 0.52f, 0.22f); break;
                default:
                    Put("rocks", 0.48f, -0.24f, -0.26f); Put("rocks", 0.24f, 0.30f, -0.34f); break;
            }
        }

        static Texture2D RingTex() {
            if (_ringTex != null) return _ringTex;
            _ringTex = new Texture2D(256, 256, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[256 * 256];
            for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++) {
                float dx = (x - 127.5f) / 127.5f, dy = (y - 127.5f) / 127.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.80f) / 0.12f); a = a * a * (3 - 2 * a);
                float glow = Mathf.Clamp01(1f - Mathf.Abs(r - 0.72f) / 0.34f) * 0.40f;
                px[y * 256 + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Max(a, glow)));
            }
            _ringTex.SetPixels32(px); _ringTex.Apply(); return _ringTex;
        }
        Material GlowQuad(string name, Vector3 at, float size)
        {
            var go = Prim(PrimitiveType.Quad); Destroy(go.GetComponent<Collider>());
            go.name = name; go.transform.SetParent(_board, false);
            go.transform.localPosition = at; go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); go.transform.localScale = Vector3.one * size;
            var m = new Material(Shader.Find("Sprites/Default")) { mainTexture = RingTex(), color = new Color(1f, 0.85f, 0.4f, 0f) };
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return m;
        }

        // ------------------------------------------------------------ pieces
        void PlaceSettlement(int seat, int v, bool city)
        {
            if (_vertPiece.TryGetValue(v, out var old) && old) Destroy(old.gameObject);
            var piece = new GameObject((city ? "City " : "Settlement ") + seat).transform; piece.SetParent(_board, false);
            var basis = MeshObj("Base", Prism(6, (city ? 0.25f : 0.19f) * H, 0.004f, 30f, 0.0012f), Lit(PColor[seat] * 0.9f, 0.25f), piece, Vector3.zero);
            _roofTint = true; var m = Model(city ? "townhall" : "house", (city ? 0.56f : 0.36f) * H, piece, false, seat); _roofTint = false;
            m.localPosition = Vector3.up * 0.004f;
            float yaw = (v * 47) % 360;
            m.localRotation = Quaternion.Euler(0, yaw, 0);
            var to = P(Isle.VertexPos(v), TileTop);
            piece.localPosition = to + Vector3.up * 0.18f;
            _vertPiece[v] = piece;
            StartCoroutine(Drop(piece, to, 0.45f, city ? new Color(1f, 0.84f, 0.35f, 0.9f) : new Color(PColor[seat].r, PColor[seat].g, PColor[seat].b, 0.85f)));
        }
        void PlaceRoad(int seat, int e)
        {
            if (_edgePiece.ContainsKey(e)) return;
            var go = Prim(PrimitiveType.Cube); Destroy(go.GetComponent<Collider>());
            go.name = "Road " + seat; go.transform.SetParent(_board, false);
            go.transform.localScale = new Vector3(0.66f * H, 0.022f, 0.075f * H);
            go.transform.localRotation = Quaternion.Euler(0, Isle.EdgeAngleDeg(e), 0);
            go.GetComponent<MeshRenderer>().sharedMaterial = RoadMat(seat);
            var to = P(Isle.EdgeMid(e), TileTop + 0.011f);
            go.transform.localPosition = to + Vector3.up * 0.15f;
            _edgePiece[e] = go.transform;
            StartCoroutine(Drop(go.transform, to, 0.4f, new Color(PColor[seat].r, PColor[seat].g, PColor[seat].b, 0.6f)));
        }
        readonly Dictionary<int, Material> _roadMats = new();
        Material RoadMat(int seat) {
            if (_roadMats.TryGetValue(seat, out var m)) return m;
            return _roadMats[seat] = Lit(PColor[seat] * 0.95f, 0.22f, Noise());
        }
        IEnumerator Drop(Transform t, Vector3 to, float dur, Color ring = default)
        {
            Vector3 a = t.localPosition; dur /= Speed;
            Quaternion r1 = t.localRotation, r0 = Quaternion.Euler(Random.Range(-14f, 14f), Random.Range(-25f, 25f), Random.Range(-14f, 14f)) * r1;
            for (float x = 0; x < 1; x += Time.deltaTime / dur) {
                if (!t) yield break;
                t.localPosition = Vector3.Lerp(a, to, x * x); t.localRotation = Quaternion.Slerp(r0, r1, 1f - (1f - x) * (1f - x)); yield return null;
            }
            if (!t) yield break;
            t.localPosition = to; t.localRotation = r1; Sfx.At("place", t.position, 0.8f);
            NoProbes(t); StartCoroutine(Punch(t, 0.24f)); StartCoroutine(Puff(to, 0.95f * H, new Color(0.95f, 0.88f, 0.72f, 0.8f)));
            if (ring.a > 0f) StartCoroutine(Puff(to, 1.9f * H, ring, 0.06f));
        }
        IEnumerator Arc(Transform t, Vector3 to, float dur, float lift)
        {
            Vector3 a = t.localPosition; dur /= Speed;
            Sfx.At("slide", t.position, 0.4f);
            for (float x = 0; x < 1; x += Time.deltaTime / dur) {
                if (!t) yield break;
                float e = x * x * (3 - 2 * x);
                t.localPosition = Vector3.Lerp(a, to, e) + Vector3.up * (lift * 4 * e * (1 - e)); yield return null;
            }
            if (t) { t.localPosition = to; Sfx.At("place", t.position, 0.7f); }
        }

        /// orientation that puts face n up on the dice model (checked against a forced roll in the play test)
        public static Vector3[] DieRot = { Vector3.zero, new(0, 0, 0), new(-90, 0, 0), new(0, 0, 90), new(0, 0, -90), new(90, 0, 0), new(180, 0, 0) };
        static Quaternion DieFace(int n, float yaw) => Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(DieRot[n]);
        /// a real throw: the dice rise and rattle in the hand, fly, bounce three times, roll out and rock onto the face
        IEnumerator RollDice(int a, int b)
        {
            RollA = a; RollB = b;
            float S = Mathf.Max(0.3f, Speed), g = 9.8f * S * S, y0 = _diceRest[0].y;
            var from = new[] { _dice[0].localPosition, _dice[1].localPosition };
            var mid = (from[0] + from[1]) * 0.5f;
            var land = new Vector3[2];
            land[0] = _diceRest[0] + new Vector3(-0.10f + Random.Range(-0.03f, 0.03f), 0f, 0.06f + Random.Range(-0.02f, 0.03f));
            float ang = Random.Range(-35f, 35f) * Mathf.Deg2Rad;
            land[1] = land[0] + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 0.078f; land[0].y = land[1].y = y0;
            for (int i = 0; i < 2; i++) { land[i].x = Mathf.Clamp(land[i].x, Mathf.Min(0.45f, SeatedBots.TopX - 0.5f), SeatedBots.TopX - 0.2f); land[i].z = Mathf.Clamp(land[i].z, SeatedBots.NearZ + 0.12f, SeatedBots.NearZ + 0.45f); }
            if ((land[1] - land[0]).sqrMagnitude < 0.05f * 0.05f) land[1] = land[0] + (land[1].x >= land[0].x ? Vector3.left : Vector3.right) * 0.06f;
            var hand = new[] { mid + new Vector3(0.015f, 0.13f, -0.035f), mid + new Vector3(0.068f, 0.137f, -0.025f) };
            int[] face = { a, b }; float[] bh = { 0.038f, 0.013f, 0.004f };
            var endRot = new Quaternion[2]; var axis = new Vector3[2]; var spin = new Vector3[2];
            float[] turns = new float[2], yawT = new float[2], tAir = new float[2], h0 = new float[2]; int[] seen = new int[2];
            float tShake = 0.32f / S, tRoll = 0.30f / S, tSettle = 0.24f / S, lag = 0.045f / S, end = 0f;
            for (int i = 0; i < 2; i++) {
                var d = land[i] - hand[i]; d.y = 0f; d = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.left;
                endRot[i] = DieFace(face[i], Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + Random.Range(-8f, 8f) + 90f * Random.Range(0, 4));
                var want = Vector3.Cross(Vector3.up, d); float best = -1f; axis[i] = want;
                foreach (var ax0 in new[] { Vector3.right, Vector3.up, Vector3.forward }) {
                    var ax = endRot[i] * ax0; if (Mathf.Abs(ax.y) > 0.5f) continue;
                    ax.y = 0f; ax.Normalize(); float dt = Vector3.Dot(ax, want);
                    if (Mathf.Abs(dt) > best) { best = Mathf.Abs(dt); axis[i] = dt >= 0f ? ax : -ax; }
                }
                turns[i] = 90f * Random.Range(7, 12); yawT[i] = Random.Range(-140f, 140f); spin[i] = Random.onUnitSphere * Random.Range(900f, 1300f);
                h0[i] = hand[i].y - y0; tAir[i] = Mathf.Sqrt(2f * h0[i] / g); foreach (var hk in bh) tAir[i] += 2f * Mathf.Sqrt(2f * hk / g);
                end = Mathf.Max(end, i * lag + tShake + tAir[i] + tRoll + tSettle);
            }
            Quaternion Roll(int i, float f) => Quaternion.AngleAxis(-yawT[i] * (1f - f), Vector3.up) * Quaternion.AngleAxis(-turns[i] * (1f - f), axis[i]) * endRot[i];
            float Bob(float deg) { float m = Mathf.Repeat(Mathf.Abs(deg), 90f); return 0.021f * (1.41421f * Mathf.Cos((m - 45f) * Mathf.Deg2Rad) - 1f); }
            float Height(int i, float tt, out int seg) {
                seg = 0; float t0 = Mathf.Sqrt(2f * h0[i] / g); if (tt < t0) return h0[i] - 0.5f * g * tt * tt;
                tt -= t0;
                for (int k = 0; k < 3; k++) { seg = k + 1; float dk = 2f * Mathf.Sqrt(2f * bh[k] / g); if (tt < dk) return Mathf.Sqrt(2f * g * bh[k]) * tt - 0.5f * g * tt * tt; tt -= dk; }
                seg = 4; return 0f;
            }
            Sfx.At("chip", _dice[0].position, 0.45f);
            bool told = false;
            for (float T = 0f; T < end; T += Time.deltaTime) {
                for (int i = 0; i < 2; i++) {
                    if (!_dice[i]) yield break;
                    float t = T - i * lag; if (t < 0f) continue;
                    if (t < tShake) {
                        float sx = t / tShake, r2 = Mathf.Clamp01(t / (tShake * 0.45f)); r2 = r2 * r2 * (3f - 2f * r2);
                        var jig = new Vector3(Mathf.Sin(t * S * 55f + i * 2f), 0.6f * Mathf.Sin(t * S * 71f + i), Mathf.Cos(t * S * 63f + i * 3f)) * (0.007f * Mathf.Sin(sx * Mathf.PI));
                        _dice[i].localPosition = Vector3.Lerp(from[i], hand[i], r2) + jig;
                        var free = Quaternion.Euler(spin[i] * Time.deltaTime) * _dice[i].localRotation;
                        _dice[i].localRotation = Quaternion.Slerp(free, Roll(i, 0f), Mathf.Clamp01((sx - 0.6f) / 0.4f));
                        continue;
                    }
                    float tt = t - tShake;
                    if (tt < tAir[i] + tRoll) {
                        float u = tt / (tAir[i] + tRoll), f = 1f - Mathf.Pow(1f - u, 2.2f), hy = Height(i, tt, out int seg);
                        var pp = Vector3.Lerp(hand[i], land[i], f); pp.y = y0 + hy + Bob(turns[i] * (1f - f));
                        _dice[i].localPosition = pp; _dice[i].localRotation = Roll(i, f);
                        if (seg > seen[i]) {
                            int k = seen[i]; seen[i] = seg; float vol = (i == 0 ? 1f : 0.8f) * (k == 0 ? 0.95f : k == 1 ? 0.55f : k == 2 ? 0.32f : 0.16f);
                            Sfx.At(k == 0 ? "place" : "chip", _dice[i].position, vol, 0.12f);
                            if (k == 0) StartCoroutine(Puff(new Vector3(pp.x, y0 - 0.021f, pp.z), 0.07f, new Color(0.9f, 0.85f, 0.75f, 0.5f)));
                        }
                        continue;
                    }
                    if (i == 1 && !told) { told = true; RollLandT = Time.time; }
                    float ts = Mathf.Clamp01((tt - tAir[i] - tRoll) / tSettle), th = 6f * (1f - ts) * (1f - ts) * Mathf.Sin(ts * Mathf.PI * 2.5f);
                    _dice[i].localPosition = land[i] + Vector3.up * Bob(th); _dice[i].localRotation = Quaternion.AngleAxis(th, axis[i]) * endRot[i];
                }
                yield return null;
            }
            if (!told) RollLandT = Time.time;
            for (int i = 0; i < 2; i++) { _dice[i].localPosition = land[i]; _dice[i].localRotation = endRot[i]; }
            _diceRest[0] = land[0]; _diceRest[1] = land[1];
            for (int i = 0; i < 2; i++) { _diceRest[i].x = Mathf.Clamp(_diceRest[i].x, Mathf.Min(0.45f, SeatedBots.TopX - 0.5f), SeatedBots.TopX - 0.2f); _diceRest[i].z = Mathf.Clamp(_diceRest[i].z, SeatedBots.NearZ + 0.12f, SeatedBots.NearZ + 0.45f); }
        }

        // ------------------------------------------------------------ card art, flying cards and little effects
        /// card pictures rendered once from the same board models, so the hand and the flying cards match the island
        public static Texture2D[] ResArt, ResCard; public static Texture2D CardBack;
        static readonly string[][] ArtModels = { new[] { "pine", "pine", "pine" }, new[] { "bricks", "bricks" }, new[] { "sheep", "sheep", "sheep" }, new[] { "wheat" }, new[] { "mountain" }, new[] { "pier" }, new[] { "lighthouse" }, new[] { "robber", "pine" }, new[] { "church" }, new[] { "bricks", "cottage" }, new[] { "wheat", "sheep" }, new[] { "boat" } };
        public static Texture2D[] AwardCard;
        // ------------------------------------------------------------ a living board: trees and wheat in the wind, grazing sheep, rocking boats, small waves
        struct Life { public Transform T; public Vector3 P0; public Quaternion R0; public int Kind; public float Ph; }
        readonly List<Life> _life = new List<Life>();
        void Alive(Transform t, int kind) { if (kind >= 0 && t) _life.Add(new Life { T = t, P0 = t.localPosition, R0 = t.localRotation, Kind = kind, Ph = (float)_rng.NextDouble() * 6.283f }); }
        /// the sea: a fine hex grid with the reflective IsleWater shader (swells move in the shader, no CPU work)
        void MakeSea(float R)
        {
            const int K = 40, S = 120;
            var v0 = new Vector3[(K + 1) * (S + 1)]; var uv = new Vector2[v0.Length]; var tri = new int[K * S * 6];
            for (int k = 0; k <= K; k++)
                for (int s = 0; s <= S; s++) {
                    float a = 360f * s / S, f = Mathf.Repeat(a - 30f, 60f) - 30f;
                    float r = R * Mathf.Cos(30f * Mathf.Deg2Rad) / Mathf.Cos(f * Mathf.Deg2Rad) * k / K;
                    var v = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * r, 0f, Mathf.Sin(a * Mathf.Deg2Rad) * r);
                    int i = k * (S + 1) + s; v0[i] = v; uv[i] = new Vector2(v.x / (2f * R) + 0.5f, v.z / (2f * R) + 0.5f);
                }
            int n = 0;
            for (int k = 0; k < K; k++)
                for (int s = 0; s < S; s++) {
                    int a = k * (S + 1) + s, b = a + S + 1, c = b + 1, d = a + 1;
                    tri[n++] = a; tri[n++] = c; tri[n++] = b; tri[n++] = a; tri[n++] = d; tri[n++] = c;
                }
            var mesh = new Mesh { name = "Sea" }; mesh.vertices = v0; mesh.uv = uv; mesh.triangles = tri; mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(2f * R, 0.02f, 2f * R));
            var sh = Shader.Find("Avalon/IsleWater");
            Material mat;
            if (sh != null) {
                mat = new Material(sh) { name = "Isle sea" };
                mat.SetTexture("_BumpMap", Resources.Load<Texture2D>("Isle/Tex/water_bump"));
                mat.SetTexture("_FoamMask", ShoreMask(R));
                mat.SetFloat("_RippleScale", 1f / (2.6f * H));
                mat.SetFloat("_WaveK", 6.283f / (0.85f * H));
                mat.SetFloat("_Amp", 0.0009f);
            } else mat = Lit(new Color(0.20f, 0.46f, 0.60f), 0.78f);
            var go = MeshObj("Sea", mesh, mat, _board, C + Vector3.up * (SeaTop + 0.0005f), 0f, false);
            if (sh != null) go.AddComponent<IsleWater>();
        }
        /// distance to the nearest coast (land tiles and the rim) baked into a small texture: 1 at the shore, 0 out at sea
        Texture2D ShoreMask(float R)
        {
            const int N = 256; var px = new Color32[N * N];
            float ap = 0.965f * Mathf.Cos(30f * Mathf.Deg2Rad), rimAp = RimIn * Mathf.Cos(30f * Mathf.Deg2Rad);
            var tc = new Vector2[19]; for (int t = 0; t < 19; t++) { var c = Isle.TileCenter(t); tc[t] = new Vector2(c.x, c.y); }
            var tn = new Vector2[3]; var rn = new Vector2[3];
            for (int i = 0; i < 3; i++) { float a = 60f * i * Mathf.Deg2Rad, b = (30f + 60f * i) * Mathf.Deg2Rad; tn[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); rn[i] = new Vector2(Mathf.Cos(b), Mathf.Sin(b)); }
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++) {
                    var q = new Vector2(((x + 0.5f) / N - 0.5f) * 2f * R / H, -((y + 0.5f) / N - 0.5f) * 2f * R / H);   /* board units; mesh z = -board y */
                    float d = 99f;
                    for (int t = 0; t < 19; t++) {
                        var e = q - tc[t]; float m = 0f;
                        for (int i = 0; i < 3; i++) m = Mathf.Max(m, Mathf.Abs(Vector2.Dot(e, tn[i])));
                        d = Mathf.Min(d, m - ap);
                    }
                    float mr = 0f; for (int i = 0; i < 3; i++) mr = Mathf.Max(mr, Mathf.Abs(Vector2.Dot(q, rn[i])));
                    d = Mathf.Min(d, (rimAp - mr) * 1.6f);   /* foam hugs the rim less than the beaches */
                    float f = d <= 0f ? 1f : Mathf.Exp(-d / 0.30f);
                    px[y * N + x] = new Color32((byte)Mathf.RoundToInt(255f * f), 0, 0, 255);
                }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false, true) { name = "IsleShore", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px); tex.Apply(false, true);
            return tex;
        }
        // ------------------------------------------------------------ more life: the lighthouse lamp turns, chimneys smoke, gulls circle, number tokens hop on a roll
        public static Texture2D[] DevCard;
        public float DevShowT = -10f, SevenT = -10f; public int DevShowKind, DevShowSeat; public bool DevShowBuy;
        readonly Vector3[] _tokRest = new Vector3[19]; readonly Quaternion[] _tokRot = new Quaternion[19];
        Transform _beam, _lamp; Material _lampMat; bool _sevenDone = true;
        class SmokeP { public Transform T; public Material M; public Vector3 P0, Drift; public float T0, Life, Size; }
        readonly List<SmokeP> _smoke = new(), _smokePool = new(); float _smokeNext;
        static Texture2D _softTex, _beamTex;
        public static Texture2D SoftTex() {
            if (_softTex) return _softTex;
            const int N = 64; _softTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f, a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                a = a * a * (3f - 2f * a); px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            _softTex.SetPixels32(px); _softTex.Apply(); return _softTex;
        }
        static Texture2D BeamTex() {
            if (_beamTex) return _beamTex;
            const int W = 128, Hh = 32; _beamTex = new Texture2D(W, Hh, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[W * Hh];
            for (int y = 0; y < Hh; y++) for (int x = 0; x < W; x++) {
                float u = (x + 0.5f) / W, v = Mathf.Abs((y + 0.5f) / Hh * 2f - 1f), w = Mathf.Lerp(0.22f, 1f, u);
                float across = Mathf.Clamp01(1f - v / w); across *= across;
                float along = Mathf.Pow(1f - u, 1.4f) * Mathf.Clamp01(u * 12f);
                px[y * W + x] = new Color32(255, 255, 255, (byte)(255f * across * along));
            }
            _beamTex.SetPixels32(px); _beamTex.Apply(); return _beamTex;
        }
        GameObject FxQuad(string name, Transform parent, Material m) {
            var go = Prim(PrimitiveType.Quad); Destroy(go.GetComponent<Collider>()); go.name = name; go.transform.SetParent(parent, false);
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            return go;
        }
        void MakeBeam(Transform lh) {
            var rs = lh.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds);
            var top = _board.InverseTransformPoint(new Vector3(b.center.x, b.min.y + b.size.y * 0.84f, b.center.z));
            _beam = new GameObject("Beam").transform; _beam.SetParent(_board, false); _beam.localPosition = top;
            var bm = new Material(Shader.Find("Sprites/Default")) { mainTexture = BeamTex(), color = new Color(1f, 0.93f, 0.70f, 0.42f) };
            float L = 3.0f * H, w = 0.5f * H;
            for (int k = 0; k < 2; k++) {
                var arm = new GameObject("Arm").transform; arm.SetParent(_beam, false); arm.localRotation = Quaternion.Euler(0f, k * 180f, -5f);
                for (int j = 0; j < 2; j++) {
                    var q = FxQuad("Ray", arm, bm).transform;
                    q.localPosition = new Vector3(L * 0.5f, 0f, 0f); q.localScale = new Vector3(L, w, 1f); q.localRotation = Quaternion.Euler(j * 90f, 0f, 0f);
                }
            }
            _lampMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = SoftTex(), color = new Color(1f, 0.90f, 0.62f, 0.8f) };
            _lamp = FxQuad("Lamp", _board, _lampMat).transform; _lamp.localPosition = top;
        }
        // sheep that wander their pasture: walk somewhere, graze, look around, now and then a happy jump
        class Lamb { public Transform T; public Animation A; public Vector2 Home, Tok, Pos, Tgt; public float Yaw, Until, Spd; public int St; public bool Fast; public string Walk, Eat, Idle, Jump, Run; }
        readonly List<Lamb> _lambs = new();
        internal static void Clips(Animation a, System.Action<string> each) {
            if (!a) return; a.playAutomatically = false; a.cullingType = AnimationCullingType.AlwaysAnimate;
            var names = new List<string>(); foreach (AnimationState st in a) { st.wrapMode = WrapMode.Loop; names.Add(st.name); }
            foreach (var n in names) each(n);
        }
        void AddLamb(Transform m, (float x, float y) c, (float x, float y) tok, string id)
        {
            var l = new Lamb { Spd = id == "hen" ? 0.07f : id == "cow" ? 0.09f : id == "stag" || id == "deer" || id == "horse" ? 0.13f : 0.12f, T = m, Home = new Vector2(c.x, c.y), Tok = new Vector2(tok.x - c.x, tok.y - c.y), Yaw = m.localEulerAngles.y };
            var lp = m.localPosition; l.Pos = new Vector2((lp.x - C.x) / H - c.x, -(lp.z - C.z) / H - c.y);
            l.A = m.GetComponentInChildren<Animation>();
            Clips(l.A, n => { var k = n.Substring(n.LastIndexOf('|') + 1);
                if (k == "Walk") l.Walk = n; else if (k == "Gallop" || k == "Run") l.Run = n; else if (k == "Idle_Eating" || k == "Eating" || k == "Idle_Peck") l.Eat = n;
                else if (k == "Idle") l.Idle = n; else if (k == "Idle_2" && l.Idle == null) l.Idle = n; else if (k == "Jump_Loop" || k == "Jump") l.Jump = n; });
            if (l.Walk == null) l.Walk = l.Run; if (l.Walk == null) l.Walk = l.Idle;
            l.Until = Time.time + Random.Range(0.3f, 3.5f);
            var first = l.Eat ?? l.Idle; if (l.A && first != null) { l.A.Play(first); l.A[first].time = Random.Range(0f, 3f); }
            _lambs.Add(l);
        }
        void LambPlay(Lamb l, string clip, float speed = 1f) { if (!l.A || clip == null) return; l.A[clip].speed = speed; l.A.CrossFade(clip, 0.3f); }
        bool LambTarget(Lamb l)
        {
            for (int k = 0; k < 14; k++) {
                float a = Random.Range(0f, 6.283f), r = Random.Range(0.08f, 0.56f);
                var p = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                if ((p - l.Tok).magnitude < 0.36f || (p - l.Pos).magnitude < 0.16f) continue;
                bool clash = false;
                foreach (var o in _lambs) if (o != l && o.Home == l.Home && ((o.Pos - p).magnitude < 0.2f || (o.St == 1 && (o.Tgt - p).magnitude < 0.2f))) { clash = true; break; }
                if (clash) continue;
                l.Tgt = p; return true;
            }
            return false;
        }
        void LambTick()
        {
            float t = Time.time, dt = Mathf.Min(Time.deltaTime, 0.05f);
            foreach (var l in _lambs) {
                if (!l.T) continue;
                if (l.St == 1) {
                    var d = l.Tgt - l.Pos; float want = Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg;
                    l.Yaw = Mathf.MoveTowardsAngle(l.Yaw, want, 150f * dt);
                    float face = Mathf.Clamp01(Mathf.Cos(Mathf.DeltaAngle(l.Yaw, want) * Mathf.Deg2Rad));
                    float yr = l.Yaw * Mathf.Deg2Rad, sp = l.Spd * (l.Fast ? 3.2f : 1f) * face * Mathf.Clamp01(d.magnitude * 8f + 0.3f);
                    l.Pos += new Vector2(Mathf.Sin(yr), -Mathf.Cos(yr)) * (sp * dt);
                    if (l.A && l.Walk != null && !l.Fast) l.A[l.Walk].speed = 0.5f + 0.7f * face;
                    if (d.magnitude < 0.035f || t > l.Until) { l.St = 0; l.Until = t + Random.Range(2.5f, 6.5f); LambPlay(l, Random.value < 0.65f ? l.Eat ?? l.Idle : l.Idle ?? l.Eat); }
                } else if (t > l.Until) {
                    if (l.St == 0 && l.Jump != null && Random.value < 0.25f) { l.St = 2; l.Until = t + 2f; LambPlay(l, l.Jump, 1.1f); }
                    else if (LambTarget(l)) { l.St = 1; l.Until = t + 9f; l.Fast = l.Run != null && l.Run != l.Walk && Random.value < 0.22f; LambPlay(l, l.Fast ? l.Run : l.Walk); }
                    else l.Until = t + 1f;
                }
                l.T.localPosition = P(l.Home.x + l.Pos.x, l.Home.y + l.Pos.y, TileTop - 0.001f);
                l.T.localRotation = Quaternion.Euler(0f, l.Yaw, 0f);
            }
        }
        // hawks over the island: real wing-beat clip, climbs while flapping, long soaring glides, banks into its turns
        class Hawk { public Transform T; public Animation A; public string Fly; public float Th, Rad, Hgt, Dir, Ph, Bank, Next, Spd; public bool Glide; public Vector3 Last; }
        readonly List<Hawk> _hawks = new();
        void MakeHawks()
        {
            for (int i = 0; i < 2; i++) {
                var g = new GameObject("Hawk").transform; g.SetParent(_board, false);
                var m = Model("hawk", 0.52f * H, g, true); m.localRotation = Quaternion.Euler(0f, 180f, 0f);
                foreach (var r in m.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var h = new Hawk { T = g, A = m.GetComponentInChildren<Animation>(), Th = i * 3.1f, Rad = (3.6f + i * 1.1f) * H, Hgt = (2.4f + i * 0.6f) * H, Dir = i == 0 ? 1f : -1f, Ph = i * 1.7f, Next = Time.time + 2f + i, Spd = 1f };
                Clips(h.A, n => { if (n.EndsWith("Fly")) h.Fly = n; });
                if (h.A && h.Fly != null) { h.A.Play(h.Fly); h.A[h.Fly].time = i * 0.5f; }
                _hawks.Add(h);
            }
        }
        class Fish { public Transform T; public Animation A; public Vector3 From, To; public float T0 = -9f, Dur; }
        readonly List<Fish> _fish = new(); float _fishNext;
        void FishTick()
        {
            float t = Time.time;
            if (_fish.Count == 0) {
                if (!_board || Resources.Load<GameObject>("Isle/fish") == null) return;
                for (int i = 0; i < 3; i++) {
                    var g = new GameObject("Fish").transform; g.SetParent(_board, false);
                    var m = Model("fish", 0.17f * H, g, true);
                    var f = new Fish { T = g, A = m.GetComponentInChildren<Animation>() };
                    Clips(f.A, n => { f.A.Play(n); f.A[n].speed = 2.2f; });
                    g.gameObject.SetActive(false); _fish.Add(f);
                }
                _fishNext = t + 3f;
            }
            if (t > _fishNext) {
                _fishNext = t + Random.Range(1.8f, 4.5f);
                foreach (var f in _fish) {
                    if (t < f.T0 + f.Dur) continue;
                    float a = Random.Range(0f, 6.283f), r = Random.Range(5.1f, 5.9f) * H, da = Random.Range(0.55f, 0.8f) * H / r * (Random.value < 0.5f ? 1f : -1f);
                    f.From = C + new Vector3(Mathf.Cos(a) * r, SeaTop, Mathf.Sin(a) * r);
                    f.To = C + new Vector3(Mathf.Cos(a + da) * r, SeaTop, Mathf.Sin(a + da) * r);
                    f.T0 = t; f.Dur = Random.Range(0.8f, 1.05f); f.T.gameObject.SetActive(true);
                    StartCoroutine(Puff(f.From, 0.45f * H, new Color(0.92f, 0.97f, 1f, 0.75f)));
                    StartCoroutine(Puff(f.To, 0.5f * H, new Color(0.92f, 0.97f, 1f, 0.75f), f.Dur * 0.95f));
                    break;
                }
            }
            foreach (var f in _fish) {
                if (!f.T || !f.T.gameObject.activeSelf) continue;
                float u = (t - f.T0) / f.Dur;
                if (u >= 1f) { f.T.gameObject.SetActive(false); continue; }
                float hgt = 0.42f * H;
                Vector3 Pt(float v) => Vector3.Lerp(f.From, f.To, v) + Vector3.up * (4f * hgt * v * (1f - v) - 0.04f * H);
                var p = Pt(u); var d = Pt(Mathf.Min(u + 0.02f, 1f)) - Pt(Mathf.Max(u - 0.02f, 0f));
                f.T.localPosition = p; if (d.sqrMagnitude > 1e-10f) f.T.localRotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            }
        }
        void HawkTick()
        {
            float t = Time.time, dt = Mathf.Min(Time.deltaTime, 0.05f);
            foreach (var h in _hawks) {
                if (!h.T) continue;
                if (t > h.Next) { h.Glide = !h.Glide; h.Next = t + (h.Glide ? Random.Range(3.5f, 6f) : Random.Range(1.8f, 3f)); }
                var st = h.A && h.Fly != null ? h.A[h.Fly] : null;
                if (st != null) {
                    if (h.Glide) { float fr = st.normalizedTime % 1f; st.speed = st.speed < 0.05f || fr < 0.06f ? Mathf.MoveTowards(st.speed, 0f, dt * 6f) : st.speed; }
                    else st.speed = Mathf.MoveTowards(st.speed, 1.15f, dt * 3f);
                }
                h.Spd = Mathf.MoveTowards(h.Spd, h.Glide ? 0.85f : 1.15f, dt * 0.4f);
                float r = h.Rad * (1f + 0.28f * Mathf.Sin(h.Th * 2f + h.Ph));
                h.Th += h.Dir * h.Spd * H / Mathf.Max(r, 0.01f) * dt;
                h.Hgt = Mathf.Clamp(h.Hgt + (h.Glide ? -0.10f : 0.16f) * H * dt, 1.7f * H, 3.4f * H);
                var pos = C + new Vector3(Mathf.Cos(h.Th) * r, h.Hgt + Mathf.Sin(t * 0.7f + h.Ph) * 0.12f * H, Mathf.Sin(h.Th) * r);
                var vel = (pos - h.Last) / Mathf.Max(dt, 1e-4f);
                if (h.Last != Vector3.zero && vel.sqrMagnitude > 1e-8f) {
                    var flat = new Vector3(vel.x, 0f, vel.z); var prev = h.T.localRotation * Vector3.forward; prev.y = 0f;
                    float turn = Vector3.SignedAngle(prev, flat, Vector3.up) / Mathf.Max(dt, 1e-4f);
                    h.Bank = Mathf.Lerp(h.Bank, Mathf.Clamp(-turn * 0.9f, -38f, 38f), 1f - Mathf.Exp(-3f * dt));
                    h.T.localRotation = Quaternion.LookRotation(vel.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, h.Bank);
                }
                h.T.localPosition = h.Last = pos;
            }
        }
        void SpawnSmoke(Transform pc) {
            var rs = pc.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds);
            SmokeP p;
            if (_smokePool.Count > 0) { p = _smokePool[_smokePool.Count - 1]; _smokePool.RemoveAt(_smokePool.Count - 1); p.T.gameObject.SetActive(true); }
            else { var m = new Material(Shader.Find("Sprites/Default")) { mainTexture = SoftTex() }; p = new SmokeP { M = m, T = FxQuad("Smoke", _board, m).transform }; }
            float gr = Random.Range(0.80f, 0.93f); p.M.color = new Color(gr, gr, gr * 0.98f, 0f);
            p.P0 = _board.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z)) + new Vector3(Random.Range(-0.03f, 0.03f), -0.02f, Random.Range(-0.03f, 0.03f)) * H;
            p.Drift = new Vector3(0.35f + Random.Range(-0.08f, 0.08f), 0f, -0.12f + Random.Range(-0.08f, 0.08f)) * H;
            p.T0 = Time.time; p.Life = Random.Range(2.4f, 3.4f); p.Size = Random.Range(0.13f, 0.19f) * H; p.T.localScale = Vector3.zero;
            _smoke.Add(p);
        }
        IEnumerator RobberWake() {
            var r = _robber; if (!r) yield break;
            Vector3 p0 = r.localPosition, last = p0; Quaternion q0 = r.localRotation; float dur = 0.55f / Speed;
            for (float x = 0; x < 1f; x += Time.deltaTime / dur) {
                if (!r || r.localPosition != last) yield break;
                r.localPosition = last = p0 + Vector3.up * (Mathf.Sin(x * Mathf.PI) * 0.05f);
                r.localRotation = Quaternion.Euler(0f, 360f * x * x * (3f - 2f * x), 0f) * q0; yield return null;
            }
            if (!r || r.localPosition != last) yield break;
            r.localPosition = p0; r.localRotation = q0;
            StartCoroutine(Punch(r, 0.22f)); StartCoroutine(Puff(p0, 1.3f * H, new Color(0.60f, 0.12f, 0.08f, 0.7f)));
        }
        void AmbientTick()
        {
            float t = Time.time; var cam = Camera.main;
            LambTick(); HawkTick(); FishTick();
            if (_beam) {
                _beam.localRotation = Quaternion.Euler(0f, t * 38f, 0f);
                if (_lamp && cam) {
                    _lamp.rotation = cam.transform.rotation;
                    Vector3 to = cam.transform.position - _lamp.position; to.y = 0f; Vector3 bd = _beam.right; bd.y = 0f;
                    float face = Mathf.Pow(Mathf.Abs(Vector3.Dot(bd.normalized, to.normalized)), 8f);
                    _lamp.localScale = Vector3.one * (0.55f * H * (1f + 0.9f * face));
                    _lampMat.color = new Color(1f, 0.90f, 0.62f, 0.55f + 0.45f * face);
                }
            }
            if (t > _smokeNext && _vertPiece.Count > 0) {
                _smokeNext = t + 0.22f;
                int pick = Random.Range(0, _vertPiece.Count), i = 0; Transform pc = null;
                foreach (var kv in _vertPiece) { if (i++ == pick) { pc = kv.Value; break; } }
                if (pc && _smoke.Count < 48) SpawnSmoke(pc);
            }
            for (int i = _smoke.Count - 1; i >= 0; i--) {
                var p = _smoke[i]; float u = (t - p.T0) / p.Life;
                if (u >= 1f || !p.T) { if (p.T) { p.T.gameObject.SetActive(false); _smokePool.Add(p); } _smoke.RemoveAt(i); continue; }
                p.T.localPosition = p.P0 + Vector3.up * (u * 0.55f * H) + p.Drift * (u * u);
                if (cam) p.T.rotation = cam.transform.rotation;
                float sz = p.Size * (0.35f + 1.1f * u); p.T.localScale = new Vector3(sz, sz, sz);
                var col = p.M.color; col.a = 0.42f * Mathf.Clamp01(u * 6f) * (1f - u) * (1f - u); p.M.color = col;
            }
            float k = t - RollLandT; bool landed = RollLandT > LastRollT;
            for (int i = 0; i < _tokens.Length && i < G.Numbers.Length; i++) {
                var tk = _tokens[i]; if (!tk) continue;
                if (landed && LastSum != 7 && G.Numbers[i] == LastSum && k > 0f && k < 1.2f) {
                    float u = Mathf.Clamp01((k - 0.05f * (i % 4)) / 0.6f); bool robbed = G.Robber == i;
                    float h = Mathf.Sin(u * Mathf.PI) * (robbed ? 0.004f : 0.020f);
                    float spin = robbed ? Mathf.Sin(u * Mathf.PI * 6f) * 14f * (1f - u) : 360f * (u * u * (3f - 2f * u));
                    tk.localPosition = _tokRest[i] + Vector3.up * h; tk.localRotation = Quaternion.Euler(0f, spin, 0f) * _tokRot[i];
                } else if (tk.localPosition != _tokRest[i]) { tk.localPosition = _tokRest[i]; tk.localRotation = _tokRot[i]; }
            }
            if (!_sevenDone && LastSum == 7 && landed && t >= RollLandT) {
                _sevenDone = true; SevenT = t; StartCoroutine(RobberWake()); Sfx.At("bad", _board.position, 0.45f);
            }
        }
        void LifeTick()
        {
            float t = Time.time;
            for (int i = 0; i < _life.Count; i++) {
                var l = _life[i]; if (!l.T) continue;
                float gust = 0.6f + 0.4f * Mathf.Sin(t * 0.55f - l.P0.x * 6f - l.P0.z * 3f);
                switch (l.Kind) {
                    case 0: l.T.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.35f + l.Ph) * 1.7f * gust + gust * 1.2f, 0f, Mathf.Cos(t * 1.10f + l.Ph * 1.3f) * 1.3f * gust) * l.R0; break;
                    case 1: l.T.localRotation = Quaternion.Euler(Mathf.Sin(t * 2.0f + l.Ph) * 2.4f * gust, 0f, Mathf.Sin(t * 1.6f + l.Ph * 0.7f) * 1.6f * gust) * l.R0; break;
                    case 2: {
                        float graze = Mathf.Sin(t * 0.21f + l.Ph), step = Mathf.Max(0f, Mathf.Sin(t * 3.1f + l.Ph * 2f));
                        l.T.localRotation = Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(t * 0.7f + l.Ph)) * 6f, graze * 28f, 0f) * l.R0;
                        l.T.localPosition = l.P0 + Vector3.up * (step * step * 0.0012f);
                        break; }
                    case 3:
                        l.T.localPosition = l.P0 + Vector3.up * (0.0012f + Mathf.Sin(t * 1.4f + l.Ph) * 0.0016f);
                        l.T.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.1f + l.Ph) * 1.8f, 0f, Mathf.Sin(t * 1.4f + l.Ph + 0.8f) * 3.2f) * l.R0; break;
                }
            }
        }
        static void NoProbes(Transform t)
        {
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) {
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
        }
        void MakeArt()
        {
            if (ResArt != null && ResArt[0] != null) return;
            ResArt = new Texture2D[5]; ResCard = new Texture2D[5]; AwardCard = new Texture2D[2]; DevCard = new Texture2D[5];
            bool fog = RenderSettings.fog; RenderSettings.fog = false;
            var stage = new GameObject("ArtStage").transform; stage.position = new Vector3(0f, -60f, 0f);
            var cam = new GameObject("ArtCam").AddComponent<Camera>(); cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.fieldOfView = 24f; cam.nearClipPlane = 0.01f; cam.farClipPlane = 30f; cam.allowHDR = false;
            var sun = new GameObject("ArtSun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.3f; sun.color = new Color(1f, 0.95f, 0.86f);
            sun.transform.rotation = Quaternion.Euler(40f, -35f, 0f); sun.shadows = LightShadows.None;
            var rt = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            for (int r = 0; r < ArtModels.Length; r++) {
                var set = new GameObject("set" + r).transform; set.SetParent(stage, false);
                var ids = ArtModels[r];
                for (int k = 0; k < ids.Length; k++) {
                    var m = Model(ids[k], k == 0 ? 1f : 0.8f, set);
                    float a = k * 2.3f + 0.6f;
                    m.localPosition = ids.Length == 1 ? Vector3.zero : new Vector3(Mathf.Cos(a) * 0.42f, 0f, Mathf.Sin(a) * 0.42f + (k == 0 ? -0.25f : 0.1f));
                    m.localRotation = Quaternion.Euler(0f, k * 70f + 20f, 0f);
                }
                NoProbes(set);
                var rs = set.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0) {
                    var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds);
                    float rad = Mathf.Max(0.05f, b.extents.magnitude);
                    var rot = Quaternion.Euler(24f, 0f, 0f);
                    cam.transform.rotation = rot;
                    cam.transform.position = b.center - rot * Vector3.forward * (rad / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.86f);
                    cam.backgroundColor = r < 5 ? Color.Lerp(ResColor[r], new Color(1f, 0.97f, 0.88f), 0.55f) : r < 7 ? new Color(0.98f, 0.86f, 0.55f) : new Color(0.80f, 0.72f, 0.88f);
                    cam.Render();
                    var prev = RenderTexture.active; RenderTexture.active = rt;
                    var tex = new Texture2D(512, 512, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 512, 512), 0, 0); tex.Apply();
                    RenderTexture.active = prev;
                    if (r < 5) { ResArt[r] = tex; ResCard[r] = Compose(tex, ResColor[r]); } else if (r < 7) AwardCard[r - 5] = Compose(tex, new Color(0.80f, 0.60f, 0.16f)); else DevCard[r - 7] = Compose(tex, new Color(0.42f, 0.22f, 0.56f));
                }
                set.gameObject.SetActive(false); Destroy(set.gameObject);
            }
            cam.targetTexture = null; rt.Release(); Destroy(rt);
            DestroyImmediate(sun.gameObject); Destroy(cam.gameObject); Destroy(stage.gameObject);
            RenderSettings.fog = fog;
            CardBack = Compose(null, new Color(0.46f, 0.11f, 0.09f));
        }
        /// a card face: cream frame with rounded corners, the picture, and a colour band (or the red back)
        static Texture2D Compose(Texture2D art, Color band)
        {
            const int W = 320, HH = 448, R = 28; var px = new Color32[W * HH];
            Color cream = new(0.96f, 0.92f, 0.81f), edge = new(0.42f, 0.28f, 0.14f), edgeHi = new(0.72f, 0.54f, 0.30f), gold = new(0.92f, 0.74f, 0.34f), goldDk = new(0.55f, 0.40f, 0.14f);
            const int PX0 = 22, PY0 = 100, PY1 = HH - 22, BY0 = 24, BY1 = 90;
            for (int y = 0; y < HH; y++) for (int x = 0; x < W; x++) {
                float rx = Mathf.Max(0f, Mathf.Max(R - x, x - (W - 1 - R))), ry = Mathf.Max(0f, Mathf.Max(R - y, y - (HH - 1 - R)));
                float inset = Mathf.Min(Mathf.Min(x, W - 1 - x), Mathf.Min(y, HH - 1 - y));
                float e = rx > 0 && ry > 0 ? R - Mathf.Sqrt(rx * rx + ry * ry) : inset;
                float grain = (Mathf.PerlinNoise(x * 0.09f, y * 0.09f) - 0.5f) * 0.07f + (Mathf.PerlinNoise(x * 0.6f + 31f, y * 0.04f) - 0.5f) * 0.05f;
                Color c;
                if (e < 8f) {
                    float lit = Mathf.Clamp01(1f - Mathf.Abs(e - 3.5f) / 3.5f);
                    c = Color.Lerp(edge, edgeHi, lit * (0.55f + 0.45f * (float)y / HH)); c *= 1f + grain * 1.5f;
                } else if (art == null) {
                    float dd = Mathf.Abs(x - W * 0.5f) / 88f + Mathf.Abs(y - HH * 0.5f) / 124f;
                    float lat = Mathf.Repeat((x + y) * 0.09f, 1f) < 0.5f ^ Mathf.Repeat((x - y) * 0.09f, 1f) < 0.5f ? 1.08f : 0.94f;
                    bool line = (e >= 18f && e < 22f) || (dd > 0.86f && dd <= 0.92f) || (dd > 0.97f && dd <= 1.0f);
                    c = line ? gold : dd <= 0.86f ? band * 1.3f * lat : band * lat; c *= 1f + grain;
                } else if (x >= PX0 && x < W - PX0 && y >= PY0 && y < PY1) {
                    float u = 0.5f + (x - W * 0.5f) / 326f, v = (y - PY0) / 326f;
                    c = art.GetPixelBilinear(u, v);
                    float fx = Mathf.Min(x - PX0, W - PX0 - 1 - x), fy = Mathf.Min(y - PY0, PY1 - 1 - y), fe = Mathf.Min(fx, fy);
                    if (fe < 3f) c = Color.Lerp(goldDk, gold, fe / 3f);
                    else {
                        float vx = (x - W * 0.5f) / (W * 0.5f - PX0), vy = (y - (PY0 + PY1) * 0.5f) / ((PY1 - PY0) * 0.5f);
                        c *= 1f - 0.28f * Mathf.Clamp01((vx * vx + vy * vy - 0.45f) * 0.9f);
                        float sheen = Mathf.Clamp01(1f - Mathf.Abs((x * 0.6f + (PY1 - y)) - 150f) / 60f); c = Color.Lerp(c, Color.white, 0.10f * sheen * Mathf.Clamp01((y - PY0) / 120f));
                    }
                } else if (x >= PX0 && x < W - PX0 && y >= BY0 && y < BY1) {
                    float fy = (y - BY0) / (float)(BY1 - BY0), fe = Mathf.Min(Mathf.Min(x - PX0, W - PX0 - 1 - x), Mathf.Min(y - BY0, BY1 - 1 - y));
                    c = band * (0.78f + 0.36f * fy); if (fe < 2.5f) c = gold; else if (fe < 4f) c = goldDk;
                } else {
                    c = cream * (1f + grain);
                    float ie = e - 8f; if (ie < 6f) c *= 0.86f + 0.14f * ie / 6f;
                    if (Mathf.Abs(e - 14f) < 1.2f) c = Color.Lerp(c, goldDk, 0.6f);
                }
                c.a = Mathf.Clamp01(e + 0.5f);
                px[y * W + x] = c;
            }
            var t = new Texture2D(W, HH, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            t.SetPixels32(px); t.Apply(); return t;
        }
        readonly Dictionary<Texture, Material> _cardMats = new();
        Material CardMat(Texture tex)
        {
            if (_cardMats.TryGetValue(tex, out var m) && m) return m;
            return _cardMats[tex] = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
        }
        /// board-local point a card flies to for a seat: your view's bottom edge, or a computer player's chest
        Vector3 SeatPoint(int s)
        {
            var cam = Camera.main;
            if (s == Me || SeatedBots.I == null) return cam ? _board.InverseTransformPoint(cam.ViewportToWorldPoint(new Vector3(0.5f, 0.04f, 0.55f))) : C;
            var h = SeatedBots.I.HeadOf(s);
            return h ? _board.InverseTransformPoint(h.position + Vector3.down * 0.24f) : C;
        }
        Vector3 BankPoint() => _pile[2] ? _pile[2].localPosition + Vector3.up * 0.03f : C;
        /// the bank: a face-up stack per resource and the face-down development deck, on the table left of the board
        readonly Transform[] _pile = new Transform[6]; readonly int[] _pileN = { -1, -1, -1, -1, -1, -1 };
        void BuildPiles()
        {
            var side = Lit(new Color(0.93f, 0.89f, 0.79f), 0.1f);
            for (int i = 0; i < 6; i++) {
                var root = new GameObject(i < 5 ? "Bank " + ResName[i] : "Dev deck").transform; root.SetParent(_board, false);
                root.localPosition = P(-8.05f, 1.6f - i * 0.98f, 0f); root.localRotation = Quaternion.Euler(0f, 90f + (i % 2 == 0 ? 3f : -4f), 0f);
                var body = Prim(PrimitiveType.Cube); Destroy(body.GetComponent<Collider>()); body.name = "Stack";
                body.transform.SetParent(root, false); body.GetComponent<MeshRenderer>().sharedMaterial = side;
                var face = Prim(PrimitiveType.Quad); Destroy(face.GetComponent<Collider>()); face.name = "Face";
                face.transform.SetParent(root, false); face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                face.GetComponent<MeshRenderer>().sharedMaterial = Lit(Color.white, 0.18f, i < 5 ? (ResCard != null ? ResCard[i] : null) : CardBack);
                _pile[i] = root;
            }
        }
        /// the two award cards (longest road, largest army) lie on the table in front of whoever holds them
        readonly Transform[] _award = new Transform[2]; readonly int[] _awardAt = { -2, -2 };
        void BuildAwards()
        {
            for (int i = 0; i < 2; i++) {
                var q = Prim(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                q.name = i == 0 ? "Award road" : "Award army"; q.transform.SetParent(_board, false);
                q.transform.localScale = new Vector3(0.62f * H, 0.87f * H, 1f);
                q.GetComponent<MeshRenderer>().sharedMaterial = Lit(Color.white, 0.25f, AwardCard != null ? AwardCard[i] : null);
                q.SetActive(false); _award[i] = q.transform;
            }
        }
        Vector3 AwardSpot(int seat, int i)
        {
            if (seat == Me) return P(-4.6f + i * 0.8f, -6.35f, 0.003f + i * 0.001f);
            var ht = SeatedBots.I != null ? SeatedBots.I.HeadOf(seat) : null; Vector3 head = ht ? _board.InverseTransformPoint(ht.position) : C + Vector3.forward;
            var d = head - C; d.y = 0f; if (d.sqrMagnitude < 1e-6f) d = Vector3.forward;
            float t = Mathf.Min(7.75f * H / Mathf.Max(1e-4f, Mathf.Abs(d.x)), 6.25f * H / Mathf.Max(1e-4f, Mathf.Abs(d.z)));
            var side = Vector3.Cross(Vector3.up, d.normalized);
            return C + d * t + side * ((i - 0.5f) * 0.8f * H) + Vector3.up * (0.003f + i * 0.001f);
        }
        void AwardsTick()
        {
            if (G == null || _award[0] == null) return;
            for (int i = 0; i < 2; i++) {
                int h = i == 0 ? G.LongestHolder : G.ArmyHolder; var a = _award[i];
                if (h != _awardAt[i]) {
                    if (h >= 0 && !a.gameObject.activeSelf) { a.localPosition = BankPoint() + Vector3.up * 0.05f; a.gameObject.SetActive(true); }
                    if (h < 0) a.gameObject.SetActive(false);
                    if (_awardAt[i] != -2 && h >= 0) { Sfx.At("slide", _board.TransformPoint(a.localPosition)); StartCoroutine(Punch(a, 0.25f)); }
                    _awardAt[i] = h;
                }
                if (h < 0) continue;
                var to = AwardSpot(h, i); var fwd = to - C; fwd.y = 0f;
                float k = 1f - Mathf.Exp(-5f * Time.deltaTime), lift = Mathf.Clamp01((a.localPosition - to).magnitude / (2f * H)) * 0.06f;
                a.localPosition = Vector3.Lerp(a.localPosition, to + Vector3.up * lift, k);
                var rot = Quaternion.LookRotation(Vector3.down, fwd.sqrMagnitude > 1e-6f ? -fwd : Vector3.forward) * Quaternion.Euler(0f, 0f, i == 0 ? 6f : -5f);
                a.localRotation = Quaternion.Slerp(a.localRotation, rot, k);
            }
        }
        void PilesTick()
        {
            if (G == null || _pile[0] == null) return;
            for (int i = 0; i < 6; i++) {
                int n = i < 5 ? G.Bank[i] : G.DevDeck.Count; if (n == _pileN[i]) continue;
                _pileN[i] = n; var root = _pile[i];
                float h = 0.0016f + n * 0.0011f, w = 0.50f * H, d = 0.70f * H;
                var body = root.GetChild(0); body.localScale = new Vector3(w, h, d); body.localPosition = new Vector3(0f, h * 0.5f, 0f);
                var face = root.GetChild(1); face.localScale = new Vector3(w, d, 1f); face.localPosition = new Vector3(0f, h + 0.0004f, 0f);
                root.gameObject.SetActive(n > 0);
            }
        }
        IEnumerator FlyCard(Texture2D tex, Vector3 from, System.Func<Vector3> to, float delay, bool popUp = true)
        {
            if (tex == null) yield break;
            if (delay > 0f) yield return new WaitForSeconds(delay / Speed);
            var go = Prim(PrimitiveType.Quad); Destroy(go.GetComponent<Collider>());
            go.name = "FlyCard"; var t = go.transform; t.SetParent(_board, false);
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = CardMat(tex); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var size = new Vector3(0.50f * H, 0.70f * H, 1f);
            var cam = Camera.main;
            Sfx.At("slide", _board.TransformPoint(from), 0.3f);
            Vector3 a = from;
            if (popUp) {
                Vector3 up = from + Vector3.up * (0.75f * H);
                float pop = 0.24f / Speed;
                for (float x = 0; x < 1; x += Time.deltaTime / pop) {
                    if (!t) yield break;
                    float e = 1f - (1f - x) * (1f - x);
                    t.localPosition = Vector3.Lerp(from, up, e);
                    t.localScale = size * (0.15f + 0.85f * e + 0.22f * Mathf.Sin(e * Mathf.PI));
                    if (cam) t.rotation = cam.transform.rotation * Quaternion.Euler(0, 0, 8f * Mathf.Sin(x * 9f) * (1 - x));
                    yield return null;
                }
                if (!t) yield break;
                t.localScale = size; a = up;
                yield return new WaitForSeconds(0.22f / Speed);
            } else t.localScale = size * 0.6f;
            float fly = 0.62f / Speed;
            Vector3 s0 = t ? t.localScale : size;
            for (float x = 0; x < 1; x += Time.deltaTime / fly) {
                if (!t) yield break;
                float e = x * x * (3f - 2f * x);
                t.localPosition = Vector3.Lerp(a, to(), e) + Vector3.up * (1.1f * H * Mathf.Sin(e * Mathf.PI));
                t.localScale = Vector3.Lerp(s0, size * 0.40f, e);
                if (cam) t.rotation = cam.transform.rotation * Quaternion.Euler(0, 0, 14f * Mathf.Sin(e * Mathf.PI));
                yield return null;
            }
            if (t) { Sfx.At("chip", t.position, 0.25f); Destroy(go); }
        }
        void FlyTo(Texture2D tex, Vector3 from, int seat, float delay, bool popUp = true) => StartCoroutine(FlyCard(tex, from, () => SeatPoint(seat), delay, popUp));
        void FlyCards(int[] cards, int fromSeat, System.Func<Vector3> to, float delay, bool show)
        {
            int n = 0;
            for (int r = 0; r < 5; r++) for (int k = 0; k < cards[r] && n < 10; k++, n++)
                StartCoroutine(FlyCard(show ? ResCard[r] : CardBack, SeatPoint(fromSeat), to, delay + n * 0.10f, false));
        }
        /// the cards a roll pays: one per touching building (two for a city), flying from the tile to the owner
        void FlyProduce(int s, int sum)
        {
            int n = 0;
            for (int v = 0; v < Isle.VertCount; v++) {
                if (G.VertOwner[v] != s) continue;
                foreach (int t in Isle.VertTiles[v]) {
                    if (G.Numbers[t] != sum || G.Robber == t || G.Tiles[t] == Terrain.Desert) continue;
                    int k = G.VertCity[v] ? 2 : 1;
                    for (int j = 0; j < k && n < 12; j++, n++)
                        FlyTo(ResCard[(int)G.Tiles[t]], P(Isle.TileCenter(t), TileTop + 0.02f), s, 1.35f + n * 0.13f + s * 0.06f);
                }
            }
        }
        IEnumerator Punch(Transform t, float amt)
        {
            if (!t) yield break;
            Vector3 s0 = t.localScale; float dur = 0.34f / Speed;
            for (float x = 0; x < 1; x += Time.deltaTime / dur) {
                if (!t) yield break;
                float k = amt * Mathf.Sin(x * Mathf.PI * 2f) * (1f - x);
                t.localScale = Vector3.Scale(s0, new Vector3(1f + k, 1f - k, 1f + k)); yield return null;
            }
            if (t) t.localScale = s0;
        }
        IEnumerator Puff(Vector3 at, float size, Color c, float delay = 0f)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay / Speed);
            var go = Prim(PrimitiveType.Quad); Destroy(go.GetComponent<Collider>());
            go.name = "Puff"; var t = go.transform; t.SetParent(_board, false);
            t.localPosition = at + Vector3.up * 0.004f; t.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var m = new Material(Shader.Find("Sprites/Default")) { mainTexture = RingTex() };
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            float dur = 0.6f / Speed;
            for (float x = 0; x < 1; x += Time.deltaTime / dur) {
                float e = 1f - (1f - x) * (1f - x) * (1f - x);
                t.localScale = Vector3.one * size * (0.3f + 0.9f * e);
                var k = c; k.a = c.a * (1f - x) * (1f - x); m.color = k; yield return null;
            }
            Destroy(go); Destroy(m);
        }
        IEnumerator Confetti(int seat)
        {
            var mats = new Material[5];
            for (int i = 0; i < 5; i++) mats[i] = new Material(Shader.Find("Sprites/Default")) { color = i < 2 ? PColor[seat] : Color.HSVToRGB(0.1f + 0.2f * i, 0.55f, 1f) };
            var bits = new List<(Transform t, Vector3 v, Vector3 spin)>();
            for (int i = 0; i < 110; i++) {
                var go = Prim(PrimitiveType.Quad); Destroy(go.GetComponent<Collider>());
                var t = go.transform; t.SetParent(_board, false); t.localScale = new Vector3(0.011f, 0.017f, 1f);
                t.localPosition = C + new Vector3(Random.Range(-0.25f, 0.25f), 0.06f, Random.Range(-0.25f, 0.25f));
                var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = mats[i % 5]; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bits.Add((t, new Vector3(Random.Range(-0.7f, 0.7f), Random.Range(1.1f, 1.9f), Random.Range(-0.7f, 0.7f)), Random.insideUnitSphere * 720f));
            }
            Sfx.At("good", _board.position, 0.6f);
            for (float time = 0; time < 5f; time += Time.deltaTime) {
                float dt = Time.deltaTime;
                for (int i = 0; i < bits.Count; i++) {
                    var b = bits[i]; if (!b.t) continue;
                    b.v = new Vector3(b.v.x * (1f - 1.8f * dt), Mathf.Max(b.v.y - 3.2f * dt, -0.20f), b.v.z * (1f - 1.8f * dt));
                    b.t.localPosition += b.v * dt; b.t.Rotate(b.spin * dt, Space.Self); bits[i] = b;
                }
                yield return null;
            }
            foreach (var b in bits) if (b.t) Destroy(b.t.gameObject);
            foreach (var m in mats) Destroy(m);
        }

        // ------------------------------------------------------------ events from the rules
        float _glowUntil; int _glowSum;
        void Events()
        {
            var ev = G.Events;
            for (; _evSeen < ev.Count; _evSeen++) {
                var e = ev[_evSeen]; int s = e.Seat;
                switch (e.Kind) {
                    case IsleEvKind.Setup:
                        if (e.B == 1) { PlaceSettlement(s, e.A, false); Say($"{Who(s)} placed a settlement"); if (e.Cards.Sum() > 0 && s == Me) Say("You start with " + Cards(e.Cards));
                            if (e.Cards.Sum() > 0) { int n = 0; foreach (int t in Isle.VertTiles[e.A]) if (G.Tiles[t] != Terrain.Desert) FlyTo(ResCard[(int)G.Tiles[t]], P(Isle.TileCenter(t), TileTop + 0.02f), s, 0.55f + 0.15f * n++); } }
                        else PlaceRoad(s, e.A);
                        break;
                    case IsleEvKind.Roll:
                        LastSum = e.A + e.B; LastRollT = Time.time; _sevenDone = false;
                        StartCoroutine(RollDice(e.A, e.B)); _busyUntil = Time.time + 1.45f / Speed;
                        _glowSum = LastSum; _glowUntil = Time.time + 2.8f / Speed;
                        Say($"{Who(s)} rolled {LastSum}"); Shout(s, $"Rolled {LastSum}");
                        if (LastSum == 7) Say("Seven: the robber moves");
                        break;
                    case IsleEvKind.Produce:
                        if (s == Me) Say("You got " + Cards(e.Cards)); else Shout(s, "+" + e.Cards.Sum() + " cards");
                        FlyProduce(s, LastSum);
                        break;
                    case IsleEvKind.Build:
                        if (e.A == 0) { PlaceRoad(s, e.B); Say($"{Who(s)} built a road"); }
                        else { PlaceSettlement(s, e.B, e.A == 2); Say($"{Who(s)} built a {(e.A == 2 ? "city" : "settlement")}"); Shout(s, e.A == 2 ? "City!" : "Settlement!"); }
                        break;
                    case IsleEvKind.Robber:
                        StartCoroutine(Arc(_robber, RobberSpot(e.A), 0.7f, 0.12f)); StartCoroutine(Puff(RobberSpot(e.A), 1.4f * H, new Color(0.30f, 0.24f, 0.22f, 0.75f), 0.7f)); _busyUntil = Time.time + 0.8f / Speed;
                        Say($"{Who(s)} moved the robber"); break;
                    case IsleEvKind.Steal:
                        if (s == Me) Say($"You took 1 {ResName[(int)e.R]} from {Who(e.Other)}");
                        else if (e.Other == Me) Say($"{Who(s)} took 1 {ResName[(int)e.R]} from you");
                        else Say($"{Who(s)} took a card from {Who(e.Other)}");
                        { int thief = s; StartCoroutine(FlyCard(s == Me || e.Other == Me ? ResCard[(int)e.R] : CardBack, SeatPoint(e.Other), () => SeatPoint(thief), 0.05f, false)); }
                        break;
                    case IsleEvKind.Discard:
                        Say(s == Me ? "You gave up " + Cards(e.Cards) : $"{Who(s)} gave up {e.Cards.Sum()} cards"); FlyCards(e.Cards, s, BankPoint, 0f, s == Me); break;
                    case IsleEvKind.BuyDev:
                        if (s == Me) { DevShowT = Time.time + 0.35f / Speed; DevShowKind = e.A; DevShowSeat = s; DevShowBuy = true; }
                        Say(s == Me ? $"You bought a card: {DevName[e.A]}" : $"{Who(s)} bought a development card"); Sfx.At("slide", _board.position, 0.5f); FlyTo(CardBack, BankPoint(), s, 0f); break;
                    case IsleEvKind.PlayDev: {
                        DevShowT = Time.time; DevShowKind = e.A; DevShowSeat = s; DevShowBuy = false;
                        string n = DevName[e.A];
                        if (e.A == (int)Dev.Monopoly) Say($"{Who(s)} played {n}: took {e.B} {ResName[(int)e.R]}");
                        else if (e.A == (int)Dev.Plenty) Say($"{Who(s)} played {n}: took {Cards(e.Cards)}");
                        else Say($"{Who(s)} played {n}");
                        Shout(s, n + "!"); break; }
                    case IsleEvKind.BankTrade:
                        Say($"{Who(s)} traded {e.A} {ResName[(int)e.R]} for 1 {ResName[e.B]}");
                        { var give = new int[5]; give[(int)e.R] = e.A; FlyCards(give, s, BankPoint, 0f, true); FlyTo(ResCard[e.B], BankPoint(), s, 0.5f + 0.1f * e.A, false); } break;
                    case IsleEvKind.Trade: {
                        var give = e.Cards.Select(x => Mathf.Max(0, x)).ToArray(); var get = e.Cards.Select(x => Mathf.Max(0, -x)).ToArray();
                        Say($"{Who(s)} gave {WhoL(e.Other)} {Cards(give)} for {Cards(get)}"); Shout(e.Other, "Deal!");
                        { int a = s, b = e.Other; FlyCards(give, a, () => SeatPoint(b), 0f, true); FlyCards(get, b, () => SeatPoint(a), 0.35f, true); } break; }
                    case IsleEvKind.LongestRoad:
                        if (s >= 0) { Say($"{Who(s)} {(s == Me ? "have" : "has")} the longest road ({e.A})"); Shout(s, "Longest road!"); } break;
                    case IsleEvKind.LargestArmy:
                        if (s >= 0) { Say($"{Who(s)} {(s == Me ? "have" : "has")} the most rangers ({e.A})"); Shout(s, "Most rangers!"); } break;
                    case IsleEvKind.EndTurn:
                        if (e.Other == Me) Sfx.At("you", _board.position, 0.6f);
                        break;
                    case IsleEvKind.Win:
                        Say($"{Who(s)} {(s == Me ? "win" : "wins")} with {e.A} points"); Sfx.At(s == Me ? "good" : "bad", _board.position, 0.9f); StartCoroutine(Confetti(s)); break;
                }
            }
        }

        // ------------------------------------------------------------ turns
        void Update()
        {
            if (G == null) return;
            Events();
            for (int t = 0; t < Isle.TileCount; t++) {
                if (_glowMat[t] == null) continue;
                bool on = Time.time < _glowUntil && G.Numbers[t] == _glowSum && _glowSum != 7;
                bool robbed = on && G.Robber == t;
                var c = robbed ? new Color(1f, 0.3f, 0.25f) : new Color(1f, 0.86f, 0.42f);
                c.a = on ? 0.55f + 0.30f * Mathf.Sin(Time.time * 7f) : 0f;
                _glowMat[t].color = Color.Lerp(_glowMat[t].color, c, 1f - Mathf.Exp(-10f * Time.deltaTime));
            }
            PilesTick(); AwardsTick(); LifeTick(); AmbientTick();
            SpotsTick();
            if (G.Wait == IsleWait.Over || Time.time < _busyUntil) return;
            int who = G.WaitingOn;
            if (who < 0 || (who == Me && !AutoHuman)) return;
            if (Time.time < _next) return;
            BotMove(who);
            float d = G.Wait == IsleWait.Main || G.Wait == IsleWait.FreeRoads ? 0.75f : 1f;
            _next = Time.time + BotDelay * d * Random.Range(0.75f, 1.3f) / Speed;
        }

        int _fails;
        /// where on the table a computer player's hand goes for a move
        Vector3 MoveSpot(IsleBot.Move m) => m.A switch {
            IsleBot.Act.Setup => P(Isle.VertexPos(m.Index), TileTop),
            IsleBot.Act.SetupRoad => P(Isle.EdgeMid(m.Index), TileTop),
            IsleBot.Act.Build => m.Kind == 0 ? P(Isle.EdgeMid(m.Index), TileTop) : P(Isle.VertexPos(m.Index), TileTop),
            IsleBot.Act.Robber => P(Isle.TileCenter(m.Index), TileTop),
            IsleBot.Act.Roll => _diceRest[0],
            IsleBot.Act.BuyDev or IsleBot.Act.Bank => BankPoint(),
            _ => C };
        void BotMove(int seat)
        {
            var m = IsleBot.Decide(G, seat, _rng);
            bool ok = IsleBot.Apply(G, seat, m);
            if (!ok) {
                _fails++;
                Debug.LogWarning($"[Avalon] isle bot move refused: {m.A} wait {G.Wait} seat {seat}");
                if (G.Wait == IsleWait.Main || G.Wait == IsleWait.FreeRoads) G.EndTurn(seat);
            }
            if (ok && seat != Me && SeatedBots.I != null && m.A != IsleBot.Act.EndTurn) SeatedBots.I.Reach(seat, _board.TransformPoint(MoveSpot(m)));
        }

        // ------------------------------------------------------------ your moves (buttons in GameUI.Isle, clicks on the board)
        public bool MyTurn => G != null && G.WaitingOn == Me && G.Wait != IsleWait.Over && Time.time >= _busyUntil;
        public bool HRoll() => MyTurn && G.Wait == IsleWait.Roll && G.Roll(Me);
        public bool HEnd() => MyTurn && G.Wait == IsleWait.Main && G.EndTurn(Me);
        public bool HBuy() => MyTurn && G.Wait == IsleWait.Main && G.BuyDev(Me);
        public bool HBank(Res give, Res get) => MyTurn && G.Wait == IsleWait.Main && G.BankTrade(Me, give, get);
        public bool HDiscard(int[] cards) => G != null && G.Wait == IsleWait.Discard && G.WaitingOn == Me && G.Discard(Me, cards);
        public bool HSteal(int victim) => MyTurn && G.Wait == IsleWait.Steal && G.Steal(Me, victim);
        public bool HKnight() => MyTurn && (G.Wait == IsleWait.Main || G.Wait == IsleWait.Roll) && G.PlayKnight(Me);
        public bool HRoads() => MyTurn && G.Wait == IsleWait.Main && G.PlayRoads(Me);
        public bool HPlenty(Res a, Res b) => MyTurn && G.Wait == IsleWait.Main && G.PlayPlenty(Me, a, b);
        public bool HMonopoly(Res r) => MyTurn && G.Wait == IsleWait.Main && G.PlayMonopoly(Me, r);
        /// offer one card for one card to each other player in turn; true if someone took it
        public int HOffer(Res give, Res get)
        {
            if (!MyTurn || G.Wait != IsleWait.Main) return -1;
            var gv = new int[5]; var gt = new int[5]; gv[(int)give] = 1; gt[(int)get] = 1;
            for (int k = 1; k < G.N; k++) { int s = (Me + k) % G.N; if (G.OfferTrade(Me, s, gv, gt)) return s; }
            for (int k = 1; k < G.N; k++) Shout((Me + k) % G.N, "No thanks");
            return -1;
        }
        /// a click on the board: kind 0 road, 1 settlement, 2 city, 3 robber tile
        public bool HSpot(int kind, int index)
        {
            if (!MyTurn) return false;
            switch (G.Wait) {
                case IsleWait.SetupSettlement: return kind == 1 && G.PlaceSetup(Me, index);
                case IsleWait.SetupRoad: return kind == 0 && G.PlaceSetupRoad(Me, index);
                case IsleWait.MoveRobber: return kind == 3 && G.MoveRobber(Me, index);
                case IsleWait.FreeRoads: return kind == 0 && G.Build(Me, 0, index);
                case IsleWait.Main: return kind <= 2 && G.Build(Me, kind, index);
            }
            return false;
        }
        /// the spots you could click right now
        public List<(int kind, int index)> Spots()
        {
            var l = new List<(int, int)>();
            if (!MyTurn || AutoHuman) return l;
            switch (G.Wait) {
                case IsleWait.SetupSettlement: foreach (var v in G.LegalSettlements(Me)) l.Add((1, v)); break;
                case IsleWait.SetupRoad: case IsleWait.FreeRoads: foreach (var e in G.LegalRoads(Me)) l.Add((0, e)); break;
                case IsleWait.MoveRobber: for (int t = 0; t < Isle.TileCount; t++) if (t != G.Robber) l.Add((3, t)); break;
                case IsleWait.Main:
                    if (G.CanAfford(Me, 0)) foreach (var e in G.LegalRoads(Me)) l.Add((0, e));
                    if (G.CanAfford(Me, 1)) foreach (var v in G.LegalSettlements(Me)) l.Add((1, v));
                    if (G.CanAfford(Me, 2)) foreach (var v in G.LegalCities(Me)) l.Add((2, v));
                    break;
            }
            return l;
        }

        readonly Dictionary<Collider, (int kind, int index)> _spotOf = new();
        readonly List<(Transform t, Material m, int kind)> _spots = new();
        string _spotKey;
        Collider _hover;
        void SpotsTick()
        {
            var want = Spots();
            string key = string.Join(",", want.Select(s => s.kind * 100 + s.index));
            if (key != _spotKey) {
                _spotKey = key;
                foreach (var s in _spots) if (s.t) Destroy(s.t.gameObject);
                _spots.Clear(); _spotOf.Clear(); _hover = null;
                foreach (var (kind, index) in want) MakeSpot(kind, index);
            }
            if (_spots.Count == 0) return;
            var cam = Camera.main;
            Collider hit = null;
            bool overUI = UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
            if (cam != null && !overUI) {
                var ray = cam.ScreenPointToRay(Input.mousePosition);
                float best = float.MaxValue;
                foreach (var h in Physics.RaycastAll(ray, 6f)) if (_spotOf.ContainsKey(h.collider) && h.distance < best) { best = h.distance; hit = h.collider; }
            }
            _hover = hit;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
            foreach (var s in _spots) {
                if (!s.t) continue;
                bool hv = _hover != null && s.t == _hover.transform;
                var c = s.kind == 3 ? new Color(1f, 0.35f, 0.25f) : Color.Lerp(PColor[Me], Color.white, 0.35f);
                c.a = hv ? 0.95f : 0.35f + 0.35f * pulse;
                s.m.color = c;
            }
            if (hit != null && Input.GetMouseButtonDown(0)) { var (k, i) = _spotOf[hit]; if (HSpot(k, i)) Sfx.At("click", hit.transform.position, 0.6f); }
        }
        void MakeSpot(int kind, int index)
        {
            GameObject go; Vector3 at;
            var mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = RingTex() };
            if (kind == 0) {
                go = Prim(PrimitiveType.Quad);
                at = P(Isle.EdgeMid(index), TileTop + 0.004f);
                go.transform.SetParent(_board, false); go.transform.localPosition = at;
                go.transform.localRotation = Quaternion.Euler(90f, Isle.EdgeAngleDeg(index), 0f);
                go.transform.localScale = new Vector3(0.62f * H, 0.16f * H, 1f);
                mat.mainTexture = Texture2D.whiteTexture;
                Destroy(go.GetComponent<Collider>());
                var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(1f, 1.6f, 0.05f); _spotOf[bc] = (kind, index);
            } else {
                go = Prim(PrimitiveType.Quad);
                at = kind == 3 ? P(Isle.TileCenter(index), TileTop + 0.006f) : P(Isle.VertexPos(index), TileTop + (kind == 2 ? 0.03f : 0.005f));
                go.transform.SetParent(_board, false); go.transform.localPosition = at;
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                go.transform.localScale = Vector3.one * (kind == 3 ? 1.5f : 0.42f) * H;
                Destroy(go.GetComponent<Collider>());
                var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(kind == 3 ? 1f : 1.3f, kind == 3 ? 1f : 1.3f, 0.2f); _spotOf[bc] = (kind, index);
            }
            go.name = "Spot " + kind + " " + index;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _spots.Add((go.transform, mat, kind));
        }
        /// tests: the screen position of a spot, so the play test can click the board the way a player does
        public bool SpotScreen(int kind, int index, out Vector3 screen)
        {
            screen = default; var cam = Camera.main; if (cam == null) return false;
            var s = _spots.FirstOrDefault(x => x.t && x.t.name == "Spot " + kind + " " + index);
            if (!s.t) return false;
            screen = cam.WorldToScreenPoint(s.t.position); return screen.z > 0;
        }
        public int SpotCount => _spots.Count;
    }
}
