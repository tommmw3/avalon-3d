using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Avalon.Game
{
    /// Checkers on an 8x8 board: men move diagonally forward, jumps are forced and chain, the far row crowns a king.
    public class CheckersTable : MiniTable
    {
        int[] _b = new int[64]; Transform[] _pc = new Transform[64];
        int _turn, _ply, _sel = -1, _taken0, _taken1; float _cell, _top;
        readonly List<GameObject> _marks = new();
        Material _red, _black, _gold;
        const int MaxPly = 160;
        public override int Current => Winner >= 0 ? -1 : _turn;
        static int Sgn(int seat) => seat == 0 ? 1 : -1;

        protected override void Setup()
        {
            float L = Mathf.Min(AreaW, AreaD) * 0.9f; _cell = L / 8f;
            _top = Tray(L, L, Color.white, BoardTex());
            _red = Lit(new Color(0.72f, 0.12f, 0.10f), 0.55f); _black = Lit(new Color(0.10f, 0.10f, 0.11f), 0.6f); _gold = Lit(new Color(0.95f, 0.75f, 0.25f), 0.8f);
            for (int r = 0; r < 8; r++) for (int c = 0; c < 8; c++) {
                int i = r * 8 + c;
                var sq = new GameObject($"Sq {i}"); sq.transform.SetParent(Board, false); sq.transform.position = Pos(i) + Vector3.up * _cell * 0.15f;
                sq.AddComponent<BoxCollider>().size = new Vector3(_cell, _cell * 0.3f, _cell);
                if ((r + c) % 2 != 0) continue;
                if (r < 3) Place(i, 1); else if (r > 4) Place(i, -1);
            }
            _turn = 0; Status = "Your move: tap a piece"; Hint = "Red moves first · jumps are forced";
            Marks();
        }
        static Texture2D _tex;
        static Texture2D BoardTex()
        {
            if (_tex != null) return _tex;
            int n = 512, k = n / 8; _tex = new Texture2D(n, n, TextureFormat.RGB24, true) { name = "checkers", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n]; var rr = new System.Random(5);
            var dark = new Color(0.30f, 0.17f, 0.09f); var light = new Color(0.93f, 0.84f, 0.66f);
            for (int y = 0; y < n; y++) {
                float grain = Mathf.PerlinNoise(0.3f, y * 0.05f) * 0.08f;
                for (int x = 0; x < n; x++) {
                    int c = x / k, r = y / k;   /* Unity textures start at the bottom row, the near side */
                    var col = (r + c) % 2 == 0 ? dark : light;
                    float v = 1f - grain + Mathf.PerlinNoise(x * 0.02f, y * 0.4f) * 0.08f + (float)rr.NextDouble() * 0.02f;
                    if (x % k == 0 || y % k == 0) v *= 0.85f;
                    px[y * n + x] = col * v;
                }
            }
            _tex.SetPixels(px); _tex.Apply(); return _tex;
        }
        Vector3 Pos(int i) => C + new Vector3((i % 8 - 3.5f) * _cell, _top, (i / 8 - 3.5f) * _cell);
        void Place(int i, int v)
        {
            _b[i] = v;
            var go = MeshObj("Piece", Disc(_cell * 0.40f, _cell * 0.2f, 0.25f), v > 0 ? _red : _black, Pos(i));
            var groove = MeshObj("Groove", Disc(_cell * 0.28f, _cell * 0.205f, 0.1f), Lit(v > 0 ? new Color(0.55f, 0.08f, 0.07f) : new Color(0.2f, 0.2f, 0.22f), 0.5f), Pos(i), go.transform);
            groove.transform.localPosition = Vector3.up * 0.0005f;
            _pc[i] = go.transform;
        }
        void Crown(int i)
        {
            var t = _pc[i]; if (t == null) return;
            var top = MeshObj("King", Disc(_cell * 0.40f, _cell * 0.2f, 0.25f), _b[i] > 0 ? _red : _black, t.position + Vector3.up * _cell * 0.2f, t);
            MeshObj("Crown", Disc(_cell * 0.22f, _cell * 0.05f, 0.3f), _gold, t.position + Vector3.up * _cell * 0.4f, t);
            Sfx.At("good", t.position, 0.8f);
        }

        // ---------- rules ----------
        static IEnumerable<int> Dirs(int v) => v == 2 || v == -2 ? new[] { 7, 9, -7, -9 } : v > 0 ? new[] { 7, 9 } : new[] { -7, -9 };
        static bool Step(int from, int d, out int to)
        {
            int r = from / 8 + (d > 0 ? 1 : -1), c = from % 8 + (d == 9 || d == -7 ? 1 : -1);
            to = r * 8 + c; return r >= 0 && r < 8 && c >= 0 && c < 8;
        }
        /// every legal move for a side: the list of squares the piece visits (jump chains are whole)
        static List<List<int>> Moves(int[] b, int side)
        {
            var jumps = new List<List<int>>(); var plain = new List<List<int>>();
            for (int i = 0; i < 64; i++) {
                if (b[i] == 0 || System.Math.Sign(b[i]) != side) continue;
                Jumps(b, i, b[i], new List<int> { i }, jumps);
                if (jumps.Count > 0) continue;
                foreach (int d in Dirs(b[i])) if (Step(i, d, out int t) && b[t] == 0) plain.Add(new List<int> { i, t });
            }
            return jumps.Count > 0 ? jumps : plain;
        }
        static void Jumps(int[] b, int at, int v, List<int> path, List<List<int>> outList)
        {
            bool any = false;
            foreach (int d in Dirs(v)) {
                if (!Step(at, d, out int mid) || !Step(mid, d, out int land)) continue;
                if (b[mid] == 0 || System.Math.Sign(b[mid]) == System.Math.Sign(v) || b[land] != 0) continue;
                int keep = b[mid]; b[mid] = 0; b[land] = v; b[at] = 0;
                bool crowned = (v == 1 && land / 8 == 7) || (v == -1 && land / 8 == 0);
                var p = new List<int>(path) { land };
                if (crowned) outList.Add(p); else Jumps(b, land, v, p, outList);
                b[mid] = keep; b[land] = 0; b[at] = v; any = true;
            }
            if (!any && path.Count > 1) outList.Add(path);
        }
        static int Mid(int a, int b) => (a + b) / 2;
        static void Apply(int[] b, List<int> m)
        {
            int v = b[m[0]]; b[m[0]] = 0;
            for (int k = 1; k < m.Count; k++) if (Mathf.Abs(m[k] - m[k - 1]) > 9) b[Mid(m[k], m[k - 1])] = 0;
            int end = m[^1];
            if (v == 1 && end / 8 == 7) v = 2; if (v == -1 && end / 8 == 0) v = -2;
            b[end] = v;
        }
        static int Eval(int[] b)
        {
            int s = 0;
            for (int i = 0; i < 64; i++) {
                int v = b[i]; if (v == 0) continue;
                int r = i / 8, c = i % 8;
                int val = Mathf.Abs(v) == 2 ? 165 : 100 + (v > 0 ? r : 7 - r) * 4;
                if (c == 0 || c == 7) val += 4;
                if (Mathf.Abs(v) == 1 && ((v > 0 && r == 0) || (v < 0 && r == 7))) val += 6;
                s += v > 0 ? val : -val;
            }
            return s;
        }
        static int Search(int[] b, int side, int depth, int alpha, int beta)
        {
            var ms = Moves(b, side);
            if (ms.Count == 0) return -100000 - depth;
            if (depth == 0) return side * Eval(b);
            foreach (var m in ms) {
                var nb = (int[])b.Clone(); Apply(nb, m);
                int v = -Search(nb, -side, depth - 1, -beta, -alpha);
                if (v > alpha) alpha = v;
                if (alpha >= beta) break;
            }
            return alpha;
        }
        List<int> Best(int side)
        {
            var ms = Moves(_b, side); List<int> best = ms[0]; int bv = int.MinValue;
            foreach (var m in ms.OrderBy(_ => R(1000))) {
                var nb = (int[])_b.Clone(); Apply(nb, m);
                int v = -Search(nb, -side, 4, -1000000, 1000000);
                if (v > bv) { bv = v; best = m; }
            }
            return best;
        }
        public int Left(int seat) => Count(Sgn(seat)); public int Kings(int seat) => _b.Count(v => v == 2 * Sgn(seat)); public int Taken(int seat) => seat == 0 ? _taken1 : _taken0; public int Ply => _ply;
        int Count(int side) => _b.Count(v => System.Math.Sign(v) == side);
        public override string Score(int s) => $"{Count(Sgn(s))} pieces · {_b.Count(v => v == 2 * Sgn(s))} kings";

        // ---------- playing a move ----------
        void Play(List<int> m) { _sel = -1; ClearMarks(); StartCoroutine(PlayCo(m)); }
        IEnumerator PlayCo(List<int> m)
        {
            Busy++;
            int from = m[0]; var piece = _pc[from]; _pc[from] = null;
            int v = _b[from];
            for (int k = 1; k < m.Count; k++) {
                bool jump = Mathf.Abs(m[k] - m[k - 1]) > 9;
                yield return Glide(piece, Pos(m[k]), jump ? 0.34f : 0.26f, jump ? 0.06f : 0.025f);
                Sfx.At(jump ? "stack" : "place", Pos(m[k]), 0.7f);
                if (jump) {
                    int mid = Mid(m[k], m[k - 1]); var cap = _pc[mid]; _pc[mid] = null;
                    bool mine = _b[mid] > 0; int n = mine ? _taken0++ : _taken1++;
                    var side = C + new Vector3((mine ? -1f : 1f) * (_cell * 4f + 0.07f), _top, (mine ? 1f : -1f) * (_cell * 3.5f - (n % 6) * _cell * 0.9f));
                    StartCoroutine(Glide(cap, side + Vector3.up * (n / 6) * _cell * 0.2f, 0.45f, 0.1f));
                    _b[mid] = 0;
                }
            }
            _b[from] = 0; int end = m[^1];
            bool crown = (v == 1 && end / 8 == 7) || (v == -1 && end / 8 == 0);
            if (crown) v *= 2;
            _b[end] = v; _pc[end] = piece;
            if (crown) { Crown(end); Say(Name(_turn) + " crowned a king"); Flash(_turn == Me ? "You crowned a king!" : Name(_turn) + " crowned a king", _turn == Me); }
            int caps = m.Count - 1; if (Mathf.Abs(m[1] - m[0]) > 9) Say($"{Name(_turn)} jumped {caps} piece{(caps > 1 ? "s" : "")}"); else Say($"{Name(_turn)} moved");
            Busy--;
            _ply++; if (_ply % 2 == 0) Round++;
            _turn = 1 - _turn;
            if (Moves(_b, Sgn(_turn)).Count == 0) { Say(Name(_turn) + (_turn == Me ? " have" : " has") + " no moves left"); Win(1 - _turn); yield break; }
            if (_ply >= MaxPly) {
                int a = Count(1) * 2 + _b.Count(x => x == 2), b = Count(-1) * 2 + _b.Count(x => x == -2);
                Say("Move limit reached");
                if (a == b) Draw(); else Win(a > b ? 0 : 1); yield break;
            }
            Status = _turn == Me ? "Your move: tap a piece" : Is(_turn) + " thinking";
            Marks();
        }

        // ---------- bot and you ----------
        protected override void BotStep(int s) => Play(Best(Sgn(s)));
        protected override void MyActs() { Add("Auto move", () => Play(Best(Sgn(Me))), false); }
        void ClearMarks() { foreach (var g in _marks) if (g) Destroy(g); _marks.Clear(); }
        void Marks()
        {
            ClearMarks();
            if (_turn != Me || AutoMe || Winner >= 0) return;
            var ms = Moves(_b, Sgn(Me));
            if (_sel < 0) foreach (int i in ms.Select(m => m[0]).Distinct()) _marks.Add(Ring(_cell * 0.46f, new Color(1f, 0.8f, 0.3f), Pos(i) + Vector3.up * 0.001f));
            else {
                _marks.Add(Ring(_cell * 0.47f, new Color(0.4f, 1f, 0.5f), Pos(_sel) + Vector3.up * 0.001f));
                foreach (var m in ms.Where(m => m[0] == _sel)) _marks.Add(Ring(_cell * 0.3f, new Color(0.4f, 1f, 0.5f), Pos(m[1]) + Vector3.up * 0.001f));
            }
            Hint = ms.Any(m => Mathf.Abs(m[1] - m[0]) > 9) ? "You must jump" : "Red moves first · jumps are forced";
        }
        public override void Pick(GameObject go)
        {
            if (!go.name.StartsWith("Sq ")) return;
            int i = int.Parse(go.name.Substring(3));
            var ms = Moves(_b, Sgn(Me));
            if (_sel >= 0) {
                var hit = ms.Where(m => m[0] == _sel && m[1] == i).OrderByDescending(m => m.Count).FirstOrDefault();
                if (hit != null) { Play(hit); return; }
            }
            if (ms.Any(m => m[0] == i)) { _sel = i; Sfx.Ui("click"); Status = "Tap a green square"; Marks(); }
        }
    }
}
