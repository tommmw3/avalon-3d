using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Avalon.Game
{
    /// Dominoes (double six, draw game): match an open end or draw from the boneyard.
    /// Empty your hand to win the round; a blocked round goes to the lowest hand. Three round wins take the game.
    public class DominoesTable : MiniTable
    {
        class Tile { public int A, B; public Transform T; public int Pips => A + B; public bool Double => A == B; public override string ToString() => $"{A}|{B}"; }
        List<Tile>[] _hand; List<Tile> _bone = new(); List<Tile> _all = new();
        int[] _wins; int _turn, _left = -1, _right = -1, _nl, _nr, _passes, _starter = -1;
        bool _dealt; float _top;
        public int WinsOf(int s) => _wins[s]; public int HandOf(int s) => _hand[s].Count; public int Bone => _bone.Count; public int LeftEnd => _left; public int RightEnd => _right;
        const float TL = 0.08f, TW = 0.04f, TH = 0.013f, SL = 0.086f, RowGap = 0.11f;
        public override int Current => Winner >= 0 || !_dealt ? -1 : _turn;

        protected override void Setup()
        {
            _top = Tray(AreaW * 0.96f, AreaD * 0.94f, new Color(0.12f, 0.30f, 0.42f));
            _wins = new int[N]; _hand = new List<Tile>[N];
            for (int s = 0; s < N; s++) _hand[s] = new List<Tile>();
            StartCoroutine(Deal());
        }

        // ---------- tiles ----------
        static Material[] _pipMat; static Material _ivory, _ink;
        static Material Pips(int n)
        {
            if (_pipMat == null) {
                _pipMat = new Material[7];
                _ivory = Lit(new Color(0.95f, 0.93f, 0.86f), 0.55f); _ink = Lit(new Color(0.08f, 0.08f, 0.09f), 0.3f);
                var spots = new[] { new Vector2[0], new[] { V(.5f, .5f) }, new[] { V(.27f, .73f), V(.73f, .27f) }, new[] { V(.25f, .75f), V(.5f, .5f), V(.75f, .25f) },
                    new[] { V(.27f, .27f), V(.27f, .73f), V(.73f, .27f), V(.73f, .73f) }, new[] { V(.25f, .25f), V(.25f, .75f), V(.75f, .25f), V(.75f, .75f), V(.5f, .5f) },
                    new[] { V(.27f, .22f), V(.27f, .5f), V(.27f, .78f), V(.73f, .22f), V(.73f, .5f), V(.73f, .78f) } };
                for (int k = 0; k < 7; k++) {
                    int n2 = 64; var tex = new Texture2D(n2, n2, TextureFormat.RGB24, true) { name = "pips" + k, wrapMode = TextureWrapMode.Clamp };
                    var px = new Color[n2 * n2];
                    for (int y = 0; y < n2; y++) for (int x = 0; x < n2; x++) {
                        var p = new Vector2((x + 0.5f) / n2, (y + 0.5f) / n2); float v = 1f;
                        foreach (var sp in spots[k]) { float d = (p - sp).magnitude; v = Mathf.Min(v, Mathf.Clamp01((d - 0.085f) * 40f)); }
                        float edge = Mathf.Min(Mathf.Min(p.x, 1f - p.x), Mathf.Min(p.y, 1f - p.y));
                        var bg = new Color(0.96f, 0.94f, 0.87f) * (0.93f + Mathf.Clamp01(edge * 8f) * 0.07f);
                        px[y * n2 + x] = Color.Lerp(new Color(0.06f, 0.06f, 0.08f), bg, v);
                    }
                    tex.SetPixels(px); tex.Apply();
                    _pipMat[k] = Lit(Color.white, 0.55f, tex);
                }
            }
            return _pipMat[n];
        }
        static Vector2 V(float x, float y) => new(x, y);
        Tile Make(int a, int b)
        {
            var t = new Tile { A = a, B = b };
            var root = new GameObject($"Tile {a} {b}").transform; root.SetParent(Board, false);
            Pips(0);
            var body = Box("Body", TL, TW, TH, _ivory, Vector3.zero, root); body.transform.localPosition = Vector3.zero;
            var bar = Box("Bar", 0.0016f, TW * 0.8f, 0.001f, _ink, Vector3.zero, root); bar.transform.localPosition = Vector3.up * TH * 0.5f; Destroy(bar.GetComponent<Collider>());
            for (int h = 0; h < 2; h++) {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = h == 0 ? "A" : "B"; Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(root, false); q.transform.localScale = new Vector3(TL * 0.47f, TW * 0.94f, 1f);
                q.transform.localPosition = new Vector3((h == 0 ? -1f : 1f) * TL * 0.25f, TH * 0.5f + 0.0003f, 0f); q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                q.GetComponent<Renderer>().sharedMaterial = Pips(h == 0 ? a : b);
            }
            t.T = root; return t;
        }
        static Quaternion Yaw(Vector3 dir, bool down = false) => Quaternion.Euler(0f, -Mathf.Atan2(dir.z, dir.x) * Mathf.Rad2Deg, 0f) * (down ? Quaternion.Euler(180f, 0f, 0f) : Quaternion.identity);
        Vector3 Lift => Vector3.up * (_top + TH * 0.5f);
        /// k-th tile of an arm (side +1 right, -1 left): the chain snakes in rows 0.11 m apart
        (Vector3 pos, Vector3 dir) Slot(int side, int k)
        {
            if (k <= 5) return (C + new Vector3(side * k * SL, 0f, 0f) + Lift, new Vector3(side, 0f, 0f));
            float xEnd = side * 5 * SL, dir = side; int kk = k - 5;
            for (int j = 1; ; j++) {
                if (kk == 1) return (C + new Vector3(xEnd + dir * 0.74f * SL, 0f, side * (j - 0.5f) * RowGap) + Lift, new Vector3(0f, 0f, side));
                kk--;
                if (kk <= 11) return (C + new Vector3(xEnd - dir * (kk - 1) * SL, 0f, side * j * RowGap) + Lift, new Vector3(-dir, 0f, 0f));
                kk -= 11; xEnd -= dir * 10 * SL; dir = -dir;
            }
        }
        Vector3 HandPos(int s, int i, int n, out Quaternion rot)
        {
            if (s == Me) { rot = Yaw(Vector3.forward); return C + new Vector3((i - (n - 1) * 0.5f) * 0.052f, 0f, -AreaD * 0.40f) + Lift; }
            var c = SeatSpot(s, AreaW * 0.43f, AreaD * 0.39f); var inw = (C - c).normalized; var side = new Vector3(inw.z, 0f, -inw.x);
            rot = Yaw(inw, true);
            return c + side * ((i - (n - 1) * 0.5f) * 0.046f) + Lift;
        }
        Vector3 BonePos(int i) => C + new Vector3(-AreaW * 0.39f + (i % 9 % 3) * 0.05f, TH * (i / 9), -AreaD * 0.24f - (i % 9 / 3) * 0.09f) + Lift;
        void Lay(int s, bool snap = false)
        {
            var h = _hand[s];
            for (int i = 0; i < h.Count; i++) {
                var p = HandPos(s, i, h.Count, out var r);
                if (snap) { h[i].T.position = p; h[i].T.rotation = r; } else StartCoroutine(Glide(h[i].T, p, 0.3f, 0.03f, r));
            }
        }

        // ---------- rounds ----------
        IEnumerator Deal()
        {
            Busy++;
            _dealt = false; _left = _right = -1; _nl = _nr = 0; _passes = 0;
            foreach (var t in _all) if (t.T) Destroy(t.T.gameObject);
            _all.Clear(); _bone.Clear(); for (int s = 0; s < N; s++) _hand[s].Clear();
            for (int a = 0; a <= 6; a++) for (int b = a; b <= 6; b++) _all.Add(Make(a, b));
            var deck = _all.OrderBy(_ => R(10000)).ToList();
            for (int i = 0; i < deck.Count; i++) { deck[i].T.position = BonePos(i); deck[i].T.rotation = Yaw(Vector3.forward, true); }
            NoProbes();
            Sfx.Ui("shuffle");
            yield return new WaitForSeconds(0.3f / Mathf.Max(0.5f, Speed));
            int k = 0;
            for (int r = 0; r < 7; r++) for (int s = 0; s < N; s++) _hand[s].Add(deck[k++]);
            _bone = deck.Skip(k).ToList();
            for (int i = 0; i < _bone.Count; i++) StartCoroutine(Glide(_bone[i].T, BonePos(i), 0.3f, 0.02f, Yaw(Vector3.forward, true)));
            for (int s = 0; s < N; s++) { Sort(s); Lay(s); }
            yield return new WaitForSeconds(0.5f / Mathf.Max(0.5f, Speed));
            if (_starter < 0) {
                // the highest double starts the first round
                _starter = Enumerable.Range(0, N).OrderByDescending(s => _hand[s].Max(t => (t.Double ? 100 : 0) + t.Pips)).First();
            }
            _turn = _starter; _dealt = true;
            Say($"Round {Round}: {Name(_turn)} {(_turn == Me ? "start" : "starts")}");
            Status = _turn == Me ? "Your turn: play any tile" : Name(_turn) + " starts";
            Busy--;
        }
        void Sort(int s) => _hand[s] = _hand[s].OrderBy(t => t.A).ThenBy(t => t.B).ToList();
        bool Fits(Tile t, int end) => t.A == end || t.B == end;
        List<(Tile t, int side)> Plays(int s)
        {
            var l = new List<(Tile, int)>();
            foreach (var t in _hand[s]) {
                if (_left < 0) { l.Add((t, 0)); continue; }
                if (Fits(t, _right)) l.Add((t, 1));
                if (Fits(t, _left) && !(t.Double && _left == _right && Fits(t, _right))) l.Add((t, -1));
                else if (Fits(t, _left) && _left != _right) l.Add((t, -1));
            }
            return l.Distinct().ToList();
        }
        void Play(int s, Tile t, int side) { StartCoroutine(PlayCo(s, t, side)); }
        IEnumerator PlayCo(int s, Tile t, int side)
        {
            Busy++;
            _hand[s].Remove(t); _passes = 0;
            Vector3 pos, dir; int first, second;
            if (side == 0) { pos = C + Lift; dir = Vector3.right; first = t.A; second = t.B; _left = t.A; _right = t.B; }
            else {
                int end = side > 0 ? _right : _left;
                first = end; second = t.A == end ? t.B : t.A;
                (pos, dir) = Slot(side, side > 0 ? ++_nr : ++_nl);
                if (side > 0) _right = second; else _left = second;
            }
            // local -x is the first half: turn the tile so its matching half faces the chain
            var rot = Yaw(dir) * (first == t.A ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f));
            yield return Glide(t.T, pos, 0.42f, 0.07f, rot);
            Sfx.At("place", pos, 0.9f);
            Say($"{Name(s)} played {t}");
            Lay(s);
            Busy--;
            if (_hand[s].Count == 0) { yield return RoundOver(s, $"{Name(s)} {(s == Me ? "go" : "goes")} out"); yield break; }
            Next();
        }
        void Next() { _turn = (_turn + 1) % N; Status = _turn == Me ? $"Your turn · ends {_left} and {_right}" : Name(_turn) + "'s turn"; }
        void DrawOne(int s) { StartCoroutine(DrawCo(s)); }
        IEnumerator DrawCo(int s)
        {
            Busy++;
            if (_bone.Count > 0) {
                var t = _bone[^1]; _bone.RemoveAt(_bone.Count - 1); _hand[s].Add(t); Sort(s);
                Say($"{Name(s)} drew a tile"); Sfx.At("slide", t.T.position, 0.6f);
                Lay(s); yield return new WaitForSeconds(0.32f / Mathf.Max(0.5f, Speed));
            }
            else {
                Say($"{Name(s)} passed"); _passes++;
                if (_passes >= N) {
                    int low = Enumerable.Range(0, N).Min(o => _hand[o].Sum(t => t.Pips));
                    var who = Enumerable.Range(0, N).Where(o => _hand[o].Sum(t => t.Pips) == low).ToList();
                    Busy--;
                    yield return RoundOver(who.Count == 1 ? who[0] : -1, "The game is blocked");
                    yield break;
                }
                Next();
            }
            Busy--;
        }
        IEnumerator RoundOver(int w, string why)
        {
            Busy++; _dealt = false;
            // everyone shows their hand
            for (int s = 0; s < N; s++) if (s != Me) for (int i = 0; i < _hand[s].Count; i++) { var p = HandPos(s, i, _hand[s].Count, out var r); StartCoroutine(Glide(_hand[s][i].T, p, 0.3f, 0.04f, r * Quaternion.Euler(180f, 0f, 0f))); }
            if (w >= 0) {
                _wins[w]++;
                Say($"{why}: {Name(w)} {(w == Me ? "win" : "wins")} round {Round}");
                Flash($"{Name(w)} {(w == Me ? "win" : "wins")} the round", w == Me); Sfx.Ui(w == Me ? "good" : "turn");
            }
            else { Say(why + ": nobody scores"); Flash("Blocked: no winner", false); }
            yield return new WaitForSeconds(2.2f / Mathf.Max(0.5f, Speed));
            Busy--;
            if (w >= 0 && _wins[w] >= 3) { Win(w); yield break; }
            if (Round >= 12) {
                int best = _wins.Max(); var top = Enumerable.Range(0, N).Where(s => _wins[s] == best).ToList();
                if (top.Count > 1) Draw(); else Win(top[0]); yield break;
            }
            Round++; if (w >= 0) _starter = w;
            StartCoroutine(Deal());
        }
        public override string Score(int s) => $"{_wins[s]} rounds · {_hand[s].Count} tiles";

        // ---------- bots and you ----------
        protected override void BotStep(int s)
        {
            var p = Plays(s);
            if (p.Count == 0) { DrawOne(s); return; }
            // heavy tiles and doubles first; keep a varied hand
            var best = p.OrderByDescending(x => x.t.Pips + (x.t.Double ? 6 : 0) + _hand[s].Count(o => o != x.t && (Fits(o, x.t.A) || Fits(o, x.t.B))) * 2 + R(3)).First();
            Play(s, best.t, best.side);
        }
        protected override void MyActs()
        {
            var p = Plays(Me);
            if (p.Count == 0) { Add(_bone.Count > 0 ? $"Draw a tile ({_bone.Count} left)" : "Pass", () => DrawOne(Me), true); return; }
            bool first = true;
            foreach (var (t, side) in p) {
                var tt = t; int sd = side;
                Add(side == 0 ? $"Play {t}" : $"{t} on the {(side > 0 ? "right" : "left")}", () => Play(Me, tt, sd), first); first = false;
            }
        }
        public override void Pick(GameObject go)
        {
            var t = _hand[Me].FirstOrDefault(x => go.transform.IsChildOf(x.T));
            if (t == null) return;
            var p = Plays(Me).Where(x => x.t == t).ToList();
            if (p.Count == 0) { Flash($"{t} doesn't fit", false); return; }
            Play(Me, t, p[0].side);
        }
        protected override void Update()
        {
            base.Update();
            if (_dealt && Winner < 0) Hint = _left < 0 ? $"Round {Round} · first to 3 round wins" : $"Open ends {_left} and {_right} · {_bone.Count} in the boneyard · round {Round}";
        }
    }
}
