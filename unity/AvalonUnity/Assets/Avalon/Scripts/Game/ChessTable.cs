using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Avalon.Game
{
    /// Chess on a real wooden set (Poly Haven, CC0): full rules (castling, en passant, promotion, check, mate,
    /// stalemate, the fifty-move rule, threefold repetition), ten-minute clocks, and a bot that searches on a worker thread.
    public class ChessTable : MiniTable
    {
        // board: + white (you, seat 0), - black. 1 pawn 2 knight 3 bishop 4 rook 5 queen 6 king. square = row*8+col, row 0 = white's back rank
        struct P { public int[] b; public int side, castle, ep; }
        P _p; readonly Transform[] _pc = new Transform[64];
        int _turn, _ply, _sel = -1, _quiet, _lastFrom = -1, _lastTo = -1; float _cell, _top, _k;
        readonly List<GameObject> _marks = new(); readonly Dictionary<string, int> _seen = new();
        Task<int> _think; float _thinkFrom;
        public readonly List<string> Moves = new();           /* the score sheet, one entry per ply */
        public readonly List<int> TakenBy0 = new(), TakenBy1 = new();
        public float[] Clock = { 600f, 600f };
        public bool Check => InCheck(_p.b, _p.side);
        public int Ply => _ply;
        public override int Current => Winner >= 0 ? -1 : _turn;
        static int Sgn(int seat) => seat == 0 ? 1 : -1;
        static readonly string[] Kind = { "", "pawn", "knight", "bishop", "rook", "queen", "king" };
        static readonly float[] Hgt = { 0f, 0.0537f, 0.075f, 0.0858f, 0.0606f, 0.0907f, 0.095f };
        public static readonly string Letters = " PNBRQK";
        static readonly int[] Val = { 0, 100, 320, 330, 500, 900, 0 };

        protected override void Setup()
        {
            float bw = Mathf.Min(AreaW, AreaD) * 0.92f; _k = bw / 0.5532f; _cell = 0.0579f * _k; _top = 0.0173f * _k;
            var board = Model("chess_board", bw, Board); board.position = C;
            for (int i = 0; i < 64; i++) {
                var sq = new GameObject($"Sq {i}"); sq.transform.SetParent(Board, false); sq.transform.position = Pos(i) + Vector3.up * _cell * 0.4f;
                sq.AddComponent<BoxCollider>().size = new Vector3(_cell, _cell * 0.8f, _cell);
            }
            _p = new P { b = new int[64], side = 1, castle = 15, ep = -1 };
            int[] back = { 4, 2, 3, 5, 6, 3, 2, 4 };
            for (int c = 0; c < 8; c++) { _p.b[c] = back[c]; _p.b[8 + c] = 1; _p.b[48 + c] = -1; _p.b[56 + c] = -back[c]; }
            for (int i = 0; i < 64; i++) if (_p.b[i] != 0) _pc[i] = Piece(_p.b[i], i);
            _turn = 0; Status = "Your move: tap a piece"; Hint = "White moves first · tap a piece, then a square";
            _seen[Key(_p)] = 1;
            Marks();
            BuildClock(bw);
        }

        // ---------- the digital chess clock beside the board ----------
        readonly Texture2D[] _lcd = new Texture2D[2]; Color32[] _lcdPx; readonly int[] _lcdShown = { -1, -1 };
        readonly Transform[] _btn = new Transform[2]; float _btnY, _btnUp; Transform _clock;
        const int LW = 200, LH = 72;
        static GameObject Part(PrimitiveType t, Transform par, Vector3 lp, Vector3 ls, Quaternion lr, Material m)
        {
            var go = GameObject.CreatePrimitive(t); var col = go.GetComponent<Collider>(); if (col) Destroy(col);
            go.transform.SetParent(par, false); go.transform.localPosition = lp; go.transform.localRotation = lr; go.transform.localScale = ls;
            go.GetComponent<Renderer>().sharedMaterial = m; return go;
        }
        void BuildClock(float bw)
        {
            float L = bw * 0.34f, D = bw * 0.13f, H = bw * 0.062f;
            var at = C + new Vector3(bw * 0.5f - L * 0.80f, 0f, -bw * 0.5f - D * 0.80f);
            var cam = C + new Vector3(0f, 0f, -AreaD * 1.1f);
            _clock = new GameObject("Chess clock").transform; _clock.SetParent(Board, false); _clock.position = at;
            var away = at - cam; away.y = 0f; _clock.rotation = Quaternion.LookRotation(away.normalized);
            var body = Lit(new Color(0.055f, 0.055f, 0.06f), 0.55f); var trim = Lit(new Color(0.16f, 0.16f, 0.17f), 0.75f);
            var bezel = Lit(new Color(0.015f, 0.015f, 0.015f), 0.9f); var metal = Lit(new Color(0.72f, 0.72f, 0.74f), 0.85f);
            Part(PrimitiveType.Cube, _clock, new Vector3(0f, H * 0.5f, D * 0.275f), new Vector3(L, H, D * 0.45f), Quaternion.identity, body);
            Part(PrimitiveType.Cube, _clock, new Vector3(0f, H * 0.175f, -D * 0.225f), new Vector3(L, H * 0.35f, D * 0.55f), Quaternion.identity, body);
            Part(PrimitiveType.Cube, _clock, new Vector3(0f, H * 0.03f, 0f), new Vector3(L * 1.015f, H * 0.06f, D * 1.02f), Quaternion.identity, trim);
            float dz = D * 0.55f, dy = H * 0.65f, len = Mathf.Sqrt(dz * dz + dy * dy), ang = Mathf.Atan2(dy, dz) * Mathf.Rad2Deg, th = H * 0.30f;
            var tilt = Quaternion.Euler(-ang, 0f, 0f); var mid = new Vector3(0f, H * 0.35f + dy * 0.5f, -D * 0.5f + dz * 0.5f); var nrm = tilt * Vector3.up;
            Part(PrimitiveType.Cube, _clock, mid - nrm * th * 0.5f, new Vector3(L, th, len), tilt, body);
            var face = new GameObject("Face").transform; face.SetParent(_clock, false); face.localPosition = mid + nrm * 0.0008f; face.localRotation = tilt;
            _lcdPx = new Color32[LW * LH];
            for (int s = 0; s < 2; s++) {
                float x = (s == 0 ? -1f : 1f) * L * 0.235f, w = L * 0.40f, h = len * 0.62f;
                Part(PrimitiveType.Quad, face, new Vector3(x, 0.0004f, 0f), new Vector3(w * 1.08f, h * 1.16f, 1f), Quaternion.Euler(90f, 0f, 0f), bezel);
                _lcd[s] = new Texture2D(LW, LH, TextureFormat.RGBA32, false) { name = "lcd" + s, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                Part(PrimitiveType.Quad, face, new Vector3(x, 0.0010f, 0f), new Vector3(w, h, 1f), Quaternion.Euler(90f, 0f, 0f), Lit(Color.white, 0.35f, _lcd[s]));
                _btn[s] = Part(PrimitiveType.Cube, _clock, new Vector3(x, H, D * 0.29f), new Vector3(L * 0.30f, H * 0.16f, D * 0.26f), Quaternion.identity, metal).transform;
                Part(PrimitiveType.Cube, _clock, new Vector3(x, H + 0.0004f, D * 0.29f), new Vector3(L * 0.33f, H * 0.04f, D * 0.30f), Quaternion.identity, trim);
            }
            Part(PrimitiveType.Cube, _clock, new Vector3(0f, H * 1.005f, D * 0.29f), new Vector3(L * 0.05f, H * 0.03f, D * 0.10f), Quaternion.identity, Lit(new Color(0.55f, 0.08f, 0.06f), 0.6f));
            _btnY = H; _btnUp = H * 0.11f;
            TickClock(true);
        }
        static readonly int[] Seg7 = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };
        void Rect(int x, int y, int w, int h, Color32 c)
        {
            for (int j = y; j < y + h; j++) { if (j < 0 || j >= LH) continue; int row = (LH - 1 - j) * LW; for (int i = x; i < x + w; i++) if (i >= 0 && i < LW) _lcdPx[row + i] = c; }
        }
        void Digit(int x0, int y0, int d, Color32 on, Color32 off)
        {
            const int w = 30, h = 50, t = 6; int bits = d < 0 ? 0 : Seg7[d];
            var r = new (int x, int y, int w, int h)[] { (x0 + t, y0, w - 2 * t, t), (x0 + w - t, y0 + t, t, h / 2 - t), (x0 + w - t, y0 + h / 2, t, h / 2 - t),
                (x0 + t, y0 + h - t, w - 2 * t, t), (x0, y0 + h / 2, t, h / 2 - t), (x0, y0 + t, t, h / 2 - t), (x0 + t, y0 + h / 2 - t / 2, w - 2 * t, t) };
            for (int k = 0; k < 7; k++) { var q = r[k]; int sl = 0; Rect(q.x + sl, q.y, q.w, q.h, ((bits >> k) & 1) == 1 ? on : off); }
        }
        void DrawLcd(int s, int secs, bool active, bool colon)
        {
            var bg = new Color32(150, 162, 136, 255); var on = new Color32(22, 26, 22, 255); var off = new Color32(139, 151, 126, 255);
            if (active) bg = new Color32(170, 186, 150, 255);
            for (int i = 0; i < _lcdPx.Length; i++) _lcdPx[i] = bg;
            int m = secs / 60, sec = secs % 60; int y0 = 12, gap = 8, cx = 18;
            Digit(cx, y0, m >= 10 ? m / 10 % 10 : -1, on, off); Digit(cx + 30 + gap, y0, m % 10, on, off);
            int colX = cx + 2 * (30 + gap) + 2; var cc = colon ? on : off; Rect(colX, y0 + 13, 7, 7, cc); Rect(colX, y0 + 32, 7, 7, cc);
            int sx = colX + 7 + gap + 2; Digit(sx, y0, sec / 10, on, off); Digit(sx + 30 + gap, y0, sec % 10, on, off);
            if (active) { Rect(6, 6, 8, 8, on); }
            if (secs < 30 && Winner < 0) Rect(LW - 16, 6, 9, 9, new Color32(150, 20, 15, 255));
            _lcd[s].SetPixels32(_lcdPx); _lcd[s].Apply(false);
        }
        void TickClock(bool force = false)
        {
            if (_clock == null) return;
            for (int s = 0; s < 2; s++) {
                bool act = Winner < 0 && _turn == s && _ply > 0; int secs = Mathf.CeilToInt(Mathf.Max(0f, Clock[s]));
                bool colon = !act || (Time.time % 1f) < 0.5f; int key = secs * 4 + (act ? 2 : 0) + (colon ? 1 : 0);
                if (force || key != _lcdShown[s]) { _lcdShown[s] = key; DrawLcd(s, secs, act, colon); }
                bool up = Winner < 0 && _turn == s;
                var lp = _btn[s].localPosition; float ty = _btnY + (up ? _btnUp : 0f);
                lp.y = Mathf.MoveTowards(lp.y, ty, Time.deltaTime * 0.08f); _btn[s].localPosition = lp;
            }
        }
        Vector3 Pos(int i) => C + new Vector3((i % 8 - 3.5f) * _cell, _top, (i / 8 - 3.5f) * _cell);
        Transform Piece(int v, int sq)
        {
            int a = Math.Abs(v);
            var t = Model($"chess_{Kind[a]}_{(v > 0 ? "w" : "b")}", Hgt[a] * _k, Board);
            t.position = Pos(sq); return t;
        }

        // ---------- rules ----------
        static readonly int[,] KN = { { 1, 2 }, { 2, 1 }, { -1, 2 }, { -2, 1 }, { 1, -2 }, { 2, -1 }, { -1, -2 }, { -2, -1 } };
        static readonly int[,] DG = { { 1, 1 }, { 1, -1 }, { -1, 1 }, { -1, -1 } }, OR = { { 1, 0 }, { -1, 0 }, { 0, 1 }, { 0, -1 } };
        static bool On(int r, int c) => r >= 0 && r < 8 && c >= 0 && c < 8;
        static bool Attacked(int[] b, int sq, int by)
        {
            int r = sq / 8, c = sq % 8, pr = r - by;
            for (int dc = -1; dc <= 1; dc += 2) if (On(pr, c + dc) && b[pr * 8 + c + dc] == by) return true;
            for (int k = 0; k < 8; k++) { int rr = r + KN[k, 0], cc = c + KN[k, 1]; if (On(rr, cc) && b[rr * 8 + cc] == 2 * by) return true; }
            for (int dr = -1; dr <= 1; dr++) for (int dc = -1; dc <= 1; dc++) { if (dr == 0 && dc == 0) continue; int rr = r + dr, cc = c + dc; if (On(rr, cc) && b[rr * 8 + cc] == 6 * by) return true; }
            for (int k = 0; k < 4; k++) {
                for (int rr = r + DG[k, 0], cc = c + DG[k, 1]; On(rr, cc); rr += DG[k, 0], cc += DG[k, 1]) { int v = b[rr * 8 + cc]; if (v == 0) continue; if (v == 3 * by || v == 5 * by) return true; break; }
                for (int rr = r + OR[k, 0], cc = c + OR[k, 1]; On(rr, cc); rr += OR[k, 0], cc += OR[k, 1]) { int v = b[rr * 8 + cc]; if (v == 0) continue; if (v == 4 * by || v == 5 * by) return true; break; }
            }
            return false;
        }
        static bool InCheck(int[] b, int side) { int k = Array.IndexOf(b, 6 * side); return k < 0 || Attacked(b, k, -side); }
        static int M(int f, int t, int promo = 0) => f | (t << 6) | (promo << 12);
        static void Gen(P p, List<int> ms, bool capsOnly)
        {
            var b = p.b; int s = p.side;
            for (int sq = 0; sq < 64; sq++) {
                int v = b[sq]; if (v == 0 || Math.Sign(v) != s) continue;
                int a = Math.Abs(v), r = sq / 8, c = sq % 8;
                if (a == 1) {
                    int r1 = r + s, last = s > 0 ? 7 : 0;
                    if (On(r1, c) && b[r1 * 8 + c] == 0 && (!capsOnly || r1 == last)) {
                        ms.Add(M(sq, r1 * 8 + c, r1 == last ? 5 : 0));
                        if (r1 != last && r1 == last - s && false) { }
                        int start = s > 0 ? 1 : 6;
                        if (!capsOnly && r == start && b[(r + 2 * s) * 8 + c] == 0) ms.Add(M(sq, (r + 2 * s) * 8 + c));
                    }
                    for (int dc = -1; dc <= 1; dc += 2) {
                        if (!On(r1, c + dc)) continue; int t = r1 * 8 + c + dc;
                        if ((b[t] != 0 && Math.Sign(b[t]) == -s) || t == p.ep) ms.Add(M(sq, t, r1 == last ? 5 : 0));
                    }
                } else if (a == 2 || a == 6) {
                    for (int k = 0; k < 8; k++) {
                        int rr = a == 2 ? r + KN[k, 0] : r + (k < 4 ? DG[k, 0] : OR[k - 4, 0]), cc = a == 2 ? c + KN[k, 1] : c + (k < 4 ? DG[k, 1] : OR[k - 4, 1]);
                        if (!On(rr, cc)) continue; int t = rr * 8 + cc;
                        if (b[t] == 0 ? !capsOnly : Math.Sign(b[t]) == -s) ms.Add(M(sq, t));
                    }
                    if (a == 6 && !capsOnly) {
                        int hr = s > 0 ? 0 : 56, ks = s > 0 ? 1 : 4, qs = s > 0 ? 2 : 8;
                        if (sq == hr + 4 && (p.castle & ks) != 0 && b[hr + 5] == 0 && b[hr + 6] == 0 && b[hr + 7] == 4 * s
                            && !Attacked(b, hr + 4, -s) && !Attacked(b, hr + 5, -s) && !Attacked(b, hr + 6, -s)) ms.Add(M(sq, hr + 6));
                        if (sq == hr + 4 && (p.castle & qs) != 0 && b[hr + 3] == 0 && b[hr + 2] == 0 && b[hr + 1] == 0 && b[hr] == 4 * s
                            && !Attacked(b, hr + 4, -s) && !Attacked(b, hr + 3, -s) && !Attacked(b, hr + 2, -s)) ms.Add(M(sq, hr + 2));
                    }
                } else {
                    for (int k = 0; k < 8; k++) {
                        bool diag = k < 4; if (diag && a == 4) continue; if (!diag && a == 3) continue;
                        int dr = diag ? DG[k, 0] : OR[k - 4, 0], dc = diag ? DG[k, 1] : OR[k - 4, 1];
                        for (int rr = r + dr, cc = c + dc; On(rr, cc); rr += dr, cc += dc) {
                            int t = rr * 8 + cc;
                            if (b[t] == 0) { if (!capsOnly) ms.Add(M(sq, t)); continue; }
                            if (Math.Sign(b[t]) == -s) ms.Add(M(sq, t));
                            break;
                        }
                    }
                }
            }
        }
        static P Make(P p, int m)
        {
            var b = (int[])p.b.Clone(); int f = m & 63, t = (m >> 6) & 63, pr = (m >> 12) & 7, v = b[f], a = Math.Abs(v), ep = -1;
            if (a == 1 && t == p.ep) b[t - 8 * p.side] = 0;
            if (a == 1 && Math.Abs(t - f) == 16) ep = (f + t) / 2;
            if (a == 6 && Math.Abs(t - f) == 2) { if (t > f) { b[f + 1] = b[f + 3]; b[f + 3] = 0; } else { b[f - 1] = b[f - 4]; b[f - 4] = 0; } }
            b[t] = pr > 0 ? pr * p.side : v; b[f] = 0;
            int cs = p.castle;
            if (a == 6) cs &= p.side > 0 ? ~3 : ~12;
            foreach (int q in new[] { f, t }) { if (q == 0) cs &= ~2; if (q == 7) cs &= ~1; if (q == 56) cs &= ~8; if (q == 63) cs &= ~4; }
            return new P { b = b, side = -p.side, castle = cs, ep = ep };
        }
        static List<int> Legal(P p)
        {
            var ps = new List<int>(48); Gen(p, ps, false); var r = new List<int>(ps.Count);
            foreach (int m in ps) if (!InCheck(Make(p, m).b, p.side)) r.Add(m);
            return r;
        }
        static string Key(P p) => string.Join(",", p.b) + "|" + p.side + "|" + p.castle + "|" + p.ep;

        // ---------- the bot: alpha-beta with a capture search and piece-square terms ----------
        static int Eval(int[] b)
        {
            int score = 0, queens = 0; foreach (int v in b) if (Math.Abs(v) == 5) queens++;
            for (int sq = 0; sq < 64; sq++) {
                int v = b[sq]; if (v == 0) continue; int s = Math.Sign(v), a = Math.Abs(v), r = sq / 8, c = sq % 8, rr = s > 0 ? r : 7 - r;
                float cd = Mathf.Abs(r - 3.5f) + Mathf.Abs(c - 3.5f);
                int e = Val[a];
                switch (a) {
                    case 1: e += rr * rr * 2 + ((c == 3 || c == 4) && rr >= 3 ? 18 : 0) + (rr >= 5 ? 20 : 0); break;
                    case 2: e += (int)(28 - cd * 8); break;
                    case 3: e += (int)(14 - cd * 4) + (rr == 0 ? -10 : 0); break;
                    case 4: e += rr == 6 ? 20 : 0; break;
                    case 5: e += (int)(6 - cd * 2); break;
                    case 6: e += queens > 0 ? -rr * 18 + (c <= 2 || c >= 6 ? 16 : 0) : (int)(20 - cd * 8); break;
                }
                score += s * e;
            }
            return score;
        }
        static int Order(int[] b, int m) { int t = (m >> 6) & 63, f = m & 63; return b[t] != 0 ? 10 * Val[Math.Abs(b[t])] - Val[Math.Abs(b[f])] / 10 + 1000 : ((m >> 12) & 7) != 0 ? 900 : 0; }
        static int Quiesce(P p, int alpha, int beta, int depth)
        {
            int stand = Eval(p.b) * p.side; if (stand >= beta) return beta; if (stand > alpha) alpha = stand; if (depth == 0) return alpha;
            var ms = new List<int>(); Gen(p, ms, true); ms.Sort((x, y) => Order(p.b, y).CompareTo(Order(p.b, x)));
            foreach (int m in ms) {
                var q = Make(p, m); if (InCheck(q.b, p.side)) continue;
                int sc = -Quiesce(q, -beta, -alpha, depth - 1);
                if (sc >= beta) return beta; if (sc > alpha) alpha = sc;
            }
            return alpha;
        }
        static int Search(P p, int depth, int alpha, int beta, int ply)
        {
            if (depth == 0) return Quiesce(p, alpha, beta, 4);
            var ms = new List<int>(48); Gen(p, ms, false); ms.Sort((x, y) => Order(p.b, y).CompareTo(Order(p.b, x)));
            bool any = false;
            foreach (int m in ms) {
                var q = Make(p, m); if (InCheck(q.b, p.side)) continue; any = true;
                int sc = -Search(q, depth - 1, -beta, -alpha, ply + 1);
                if (sc >= beta) return beta; if (sc > alpha) alpha = sc;
            }
            if (!any) return InCheck(p.b, p.side) ? -100000 + ply : 0;
            return alpha;
        }
        static int Best(P p, int depth, int seed)
        {
            var rnd = new System.Random(seed); var ms = Legal(p); if (ms.Count == 0) return -1;
            ms.Sort((x, y) => Order(p.b, y).CompareTo(Order(p.b, x)));
            int best = ms[0], bestSc = int.MinValue;
            foreach (int m in ms) {
                int sc = -Search(Make(p, m), depth - 1, -1000000, 1000000, 1) + rnd.Next(12);
                if (sc > bestSc) { bestSc = sc; best = m; }
            }
            return best;
        }

        // ---------- playing a move ----------
        string San(P p, int m, List<int> legal)
        {
            int f = m & 63, t = (m >> 6) & 63, a = Math.Abs(p.b[f]);
            if (a == 6 && Math.Abs(t - f) == 2) return t > f ? "O-O" : "O-O-O";
            bool cap = p.b[t] != 0 || (a == 1 && t == p.ep);
            string sq = "" + (char)('a' + t % 8) + (t / 8 + 1), s;
            if (a == 1) s = (cap ? (char)('a' + f % 8) + "x" : "") + sq + ((((m >> 12) & 7) != 0) ? "=Q" : "");
            else {
                var twins = legal.Where(o => o != m && ((o >> 6) & 63) == t && Math.Abs(p.b[o & 63]) == a).ToList();
                string dis = twins.Count == 0 ? "" : twins.All(o => (o & 63) % 8 != f % 8) ? "" + (char)('a' + f % 8) : "" + (f / 8 + 1);
                s = Letters[a] + dis + (cap ? "x" : "") + sq;
            }
            var q = Make(p, m); if (InCheck(q.b, q.side)) s += Legal(q).Count == 0 ? "#" : "+";
            return s;
        }
        void Play(int m) { if (m < 0) return; _sel = -1; ClearMarks(); StartCoroutine(PlayCo(m)); }
        IEnumerator PlayCo(int m)
        {
            Busy++;
            int f = m & 63, t = (m >> 6) & 63, v = _p.b[f], a = Math.Abs(v);
            string san = San(_p, m, Legal(_p));
            int capSq = _p.b[t] != 0 ? t : (a == 1 && t == _p.ep ? t - 8 * _p.side : -1);
            var piece = _pc[f]; _pc[f] = null;
            if (capSq >= 0 && _pc[capSq] != null) {
                var cap = _pc[capSq]; _pc[capSq] = null; var list = _turn == 0 ? TakenBy0 : TakenBy1; list.Add(Math.Abs(_p.b[capSq]));
                int n = list.Count - 1; float side = _turn == 0 ? 1f : -1f;
                var to = C + new Vector3(side * (_cell * 4.9f + (n / 8) * _cell * 0.8f), 0f, -side * (_cell * 3.5f - (n % 8) * _cell));
                StartCoroutine(Glide(cap, to, 0.5f, 0.12f));
            }
            yield return Glide(piece, Pos(t), a == 2 ? 0.42f : 0.32f, a == 2 ? 0.07f : 0.02f);
            Sfx.At(capSq >= 0 ? "stack" : "place", Pos(t), 0.8f);
            if (a == 6 && Math.Abs(t - f) == 2) {
                int rf = t > f ? f + 3 : f - 4, rt = t > f ? f + 1 : f - 1; var rook = _pc[rf]; _pc[rf] = null; _pc[rt] = rook;
                yield return Glide(rook, Pos(rt), 0.3f, 0.06f); Sfx.At("place", Pos(rt), 0.7f);
            }
            if (((m >> 12) & 7) != 0) { Destroy(piece.gameObject); piece = Piece(5 * _p.side, t); NoProbes(); Sfx.At("good", Pos(t), 0.8f); }
            _pc[t] = piece;
            bool quiet = capSq < 0 && a != 1;
            _p = Make(_p, m); _lastFrom = f; _lastTo = t;
            _quiet = quiet ? _quiet + 1 : 0;
            Moves.Add(san); Say($"{Name(_turn)}: {san}");
            Busy--;
            _ply++; if (_ply % 2 == 0) Round++;
            _turn = 1 - _turn;
            string key = Key(_p); _seen[key] = _seen.TryGetValue(key, out int k) ? k + 1 : 1;
            var legal = Legal(_p); bool chk = InCheck(_p.b, _p.side);
            if (legal.Count == 0) {
                if (chk) { Say("Checkmate"); Win(1 - _turn); } else { Say("Stalemate"); Draw(); }
                yield break;
            }
            if (_quiet >= 100) { Say("Fifty moves without a capture or pawn move"); Draw(); yield break; }
            if (_seen[key] >= 3) { Say("The same position three times"); Draw(); yield break; }
            if (Material(1) + Material(-1) <= 3 && !_p.b.Any(x => Math.Abs(x) == 1 || Math.Abs(x) == 4 || Math.Abs(x) == 5)) { Say("Not enough pieces left to mate"); Draw(); yield break; }
            if (_ply >= 400) { Say("Move limit reached"); Draw(); yield break; }
            if (chk) { Flash(_turn == Me ? "Check!" : "Check", _turn != Me); Sfx.Ui("bad"); }
            Status = _turn == Me ? (chk ? "Check! Your move" : "Your move: tap a piece") : Is(_turn) + " thinking";
            Marks();
        }
        int Material(int side) { int s = 0; foreach (int v in _p.b) if (Math.Sign(v) == side) s += new[] { 0, 1, 3, 3, 5, 9, 0 }[Math.Abs(v)]; return s; }
        public int MaterialOf(int seat) => Material(Sgn(seat));
        public override string Score(int s)
        {
            int d = Material(Sgn(s)) - Material(-Sgn(s));
            float c = Mathf.Max(0f, Clock[s]);
            return $"{(int)c / 60}:{(int)c % 60:00}" + (d > 0 ? $" · +{d}" : "");
        }

        // ---------- the bot, the clocks and you ----------
        protected override void Update()
        {
            TickClock();
            if (Winner < 0 && Busy == 0 && _ply > 0) {
                Clock[_turn] -= Time.deltaTime * (_turn == Me && !AutoMe ? 1f : 0.25f);
                if (Clock[_turn] <= 0f) { Clock[_turn] = 0f; Say(Name(_turn) + " ran out of time"); Win(1 - _turn); return; }
            }
            if (_think != null && _think.IsCompleted) {
                int m = _think.Result; _think = null; Busy--;
                float wait = 0.55f / Mathf.Max(0.3f, Speed) - (Time.time - _thinkFrom);
                if (wait > 0f) Wait(wait, () => Play(m)); else Play(m);
                return;
            }
            base.Update();
        }
        protected override void BotStep(int s)
        {
            if (_think != null) return;
            var p = _p; int seed = R(1 << 20), depth = _ply < 6 ? 2 : 3;
            Busy++; _thinkFrom = Time.time; Status = Is(s) + " thinking";
            _think = Task.Run(() => Best(p, depth, seed));
        }
        protected override void MyActs() { Add("Hint move", () => { int m = Best(_p, 2, R(1000)); if (m >= 0) { _sel = m & 63; Marks(); _marks.Add(Ring(_cell * 0.46f, new Color(0.3f, 0.7f, 1f), Pos((m >> 6) & 63) + Vector3.up * 0.002f)); } }, false); }
        void ClearMarks() { foreach (var g in _marks) if (g) Destroy(g); _marks.Clear(); }
        void Marks()
        {
            ClearMarks();
            var gold = new Color(1f, 0.8f, 0.3f); var green = new Color(0.4f, 1f, 0.5f);
            if (_lastFrom >= 0) { _marks.Add(Ring(_cell * 0.49f, new Color(0.95f, 0.85f, 0.35f), Pos(_lastFrom) + Vector3.up * 0.001f)); _marks.Add(Ring(_cell * 0.49f, new Color(0.95f, 0.85f, 0.35f), Pos(_lastTo) + Vector3.up * 0.001f)); }
            if (InCheck(_p.b, _p.side)) { int k = Array.IndexOf(_p.b, 6 * _p.side); if (k >= 0) _marks.Add(Ring(_cell * 0.5f, new Color(1f, 0.2f, 0.15f), Pos(k) + Vector3.up * 0.0015f)); }
            if (_turn != Me || AutoMe || Winner >= 0) return;
            if (_sel >= 0) {
                _marks.Add(Ring(_cell * 0.47f, green, Pos(_sel) + Vector3.up * 0.002f));
                foreach (int m in Legal(_p).Where(m => (m & 63) == _sel)) _marks.Add(Ring(_cell * (_p.b[(m >> 6) & 63] != 0 ? 0.44f : 0.16f), green, Pos((m >> 6) & 63) + Vector3.up * 0.002f));
            }
            _ = gold;
        }
        public override void Pick(GameObject go)
        {
            if (!go.name.StartsWith("Sq ") || !MyTurn) return;
            int i = int.Parse(go.name.Substring(3));
            var ms = Legal(_p);
            if (_sel >= 0) {
                int hit = ms.Where(m => (m & 63) == _sel && ((m >> 6) & 63) == i).DefaultIfEmpty(-1).First();
                if (hit >= 0) { Play(hit); return; }
            }
            if (ms.Any(m => (m & 63) == i)) { _sel = i; Sfx.Ui("click"); Status = "Tap a green square"; Marks(); }
            else if (_sel >= 0) { _sel = -1; Status = "Your move: tap a piece"; Marks(); }
        }
    }
}
