using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Avalon.Game
{
    /// Race Home: roll a six to bring a pawn out, race it once round the cross and up your coloured lane.
    /// Land on a rival to send it back to its yard. First to bring all four pawns home wins.
    public class RaceHomeTable : MiniTable
    {
        static readonly Vector2Int[] Path = BuildPath();
        static readonly int[] Safe = { 0, 8, 13, 21, 26, 34, 39, 47 };
        static readonly Vector2Int[] Yard = { new(0, 9), new(0, 0), new(9, 0), new(9, 9) };
        static readonly Vector2[] Goal = { new(7.5f, 8.45f), new(6.55f, 7.5f), new(7.5f, 6.55f), new(8.45f, 7.5f) };
        const int Home = 56, MaxRounds = 70;

        int[,] _p; Transform[,] _pc; Transform _die; GameObject[] _rings = new GameObject[0];
        public int HomeOf(int s) { int n = 0; for (int k = 0; k < 4; k++) if (_p[s, k] >= Home) n++; return n; }
        public int YardOf(int s) { int n = 0; for (int k = 0; k < 4; k++) if (_p[s, k] < 0) n++; return n; }
        public int LastRoll => _roll; public bool Rolled => _rolled;
        int _turn, _roll, _sixes; bool _rolled; float _cell, _top;
        public override int Current => Winner >= 0 ? -1 : _turn;

        static Vector2Int[] BuildPath()
        {
            var p = new List<Vector2Int>();
            for (int r = 13; r >= 9; r--) p.Add(new(6, r));
            for (int c = 5; c >= 0; c--) p.Add(new(c, 8));
            p.Add(new(0, 7));
            for (int c = 0; c <= 5; c++) p.Add(new(c, 6));
            for (int r = 5; r >= 0; r--) p.Add(new(6, r));
            p.Add(new(7, 0));
            for (int r = 0; r <= 5; r++) p.Add(new(8, r));
            for (int c = 9; c <= 14; c++) p.Add(new(c, 6));
            p.Add(new(14, 7));
            for (int c = 14; c >= 9; c--) p.Add(new(c, 8));
            for (int r = 9; r <= 14; r++) p.Add(new(8, r));
            p.Add(new(7, 14)); p.Add(new(6, 14));
            return p.ToArray();
        }
        static Vector2Int Lane(int s, int k) => s switch { 0 => new(7, 13 - k), 1 => new(1 + k, 7), 2 => new(7, 1 + k), _ => new(13 - k, 7) };

        protected override void Setup()
        {
            float L = Mathf.Min(AreaW, AreaD) * 0.98f; _cell = L / 15f;
            _top = Tray(L, L, Color.white, Tex("racehome"));
            _p = new int[N, 4]; _pc = new Transform[N, 4];
            for (int s = 0; s < N; s++) for (int k = 0; k < 4; k++) {
                _p[s, k] = -1;
                var go = MeshObj($"Pawn {s} {k}", PawnMesh(_cell * 0.6f), Lit(Col(s), 0.72f), Spot(s, k), null, true);
                _pc[s, k] = go.transform;
            }
            _die = Die(0.04f); _die.position = C + new Vector3(0f, _top + 0.02f, 0f);
            _turn = 0; StartTurn();
        }
        Vector3 Cell(float c, float r) => C + new Vector3((c + 0.5f - 7.5f) * _cell, _top, (7.5f - r - 0.5f) * _cell);
        Vector3 Spot(int s, int k) => Spot(s, k, _p[s, k]);
        Vector3 Spot(int s, int k, int p)
        {
            if (p < 0) { var y = Yard[s]; return Cell(y.x + (k % 2 == 0 ? 1.9f : 4.1f) - 0.5f, y.y + (k < 2 ? 1.9f : 4.1f) - 0.5f); }
            if (p >= Home) { var g = Goal[s]; return Cell(g.x - 0.5f + (k % 2 - 0.5f) * 0.42f, g.y - 0.5f + (k / 2 - 0.5f) * 0.42f); }
            var v = p <= 50 ? Path[(13 * s + p) % 52] : Lane(s, p - 51);
            return Cell(v.x, v.y);
        }
        int Abs(int s, int p) => (13 * s + p) % 52;
        bool CanMove(int s, int k, int roll) => _p[s, k] < 0 ? roll == 6 : _p[s, k] < Home && _p[s, k] + roll <= Home;
        List<int> Movable(int s) => Enumerable.Range(0, 4).Where(k => CanMove(s, k, _roll)).ToList();
        int Done(int s) => Enumerable.Range(0, 4).Count(k => _p[s, k] >= Home);
        public override string Score(int s) => $"{Done(s)} home · {Enumerable.Range(0, 4).Sum(k => Mathf.Max(0, _p[s, k]))} steps";

        void StartTurn() { _rolled = false; _sixes = 0; Status = _turn == Me ? "Your turn: roll the die" : Name(_turn) + "'s turn"; Hint = $"Round {Round} · a six brings a pawn out and rolls again"; }
        void Roll() { _roll = R(6) + 1; StartCoroutine(RollCo()); }
        IEnumerator RollCo()
        {
            Busy++;
            _die.position = C + new Vector3(Rf(-0.1f, 0.1f), _top + 0.1f, -0.25f);
            yield return Throw(new[] { _die }, new[] { _roll }, new[] { C + new Vector3(Rf(-0.08f, 0.08f), _top, Rf(-0.08f, 0.08f)) }, 0.04f);
            _rolled = true; if (_roll == 6) _sixes++;
            Say($"{Name(_turn)} rolled {_roll}");
            var m = Movable(_turn);
            if (m.Count == 0) { Say(Name(_turn) + (_turn == Me ? " can't move" : " can't move")); yield return new WaitForSeconds(0.4f / Mathf.Max(0.5f, Speed)); Busy--; Next(false); yield break; }
            if (_turn == Me && !AutoMe) { Status = m.Count == 1 ? "Move your pawn" : "Pick a pawn to move"; ShowRings(m); }
            Busy--;
        }
        void ShowRings(List<int> ks)
        {
            foreach (var r in _rings) if (r) Destroy(r);
            _rings = ks.Select(k => Ring(_cell * 0.42f, new Color(1f, 0.85f, 0.3f), _pc[Me, k].position + Vector3.up * 0.002f)).ToArray();
        }
        void MovePawn(int s, int k) { foreach (var r in _rings) if (r) Destroy(r); _rings = new GameObject[0]; _rolled = false; StartCoroutine(MoveCo(s, k)); }
        IEnumerator MoveCo(int s, int k)
        {
            Busy++;
            int from = _p[s, k], to = from < 0 ? 0 : from + _roll;
            var path = new List<Vector3>();
            if (from < 0) path.Add(Spot(s, k, 0)); else for (int q = from + 1; q <= to; q++) path.Add(Spot(s, k, q));
            yield return HopAlong(_pc[s, k], path, 0.05f, 0.16f);
            _p[s, k] = to;
            if (from < 0) Say(Name(s) + " brought a pawn out");
            bool bonus = _roll == 6;
            if (to <= 50 && !Safe.Contains(Abs(s, to))) {
                for (int o = 0; o < N; o++) for (int j = 0; j < 4; j++) {
                    if (o == s || _p[o, j] < 0 || _p[o, j] > 50 || Abs(o, _p[o, j]) != Abs(s, to)) continue;
                    _p[o, j] = -1; bonus = true;
                    Flash($"{Name(s)} sent {(o == Me ? "your" : Name(o) + "'s")} pawn home!", s == Me); Say($"{Name(s)} captured {Name(o)}"); Sfx.Ui(o == Me ? "bad" : "good");
                    yield return Glide(_pc[o, j], Spot(o, j), 0.5f, 0.15f);
                }
            }
            if (to >= Home) { Say(Name(s) + " got a pawn home"); Sfx.At("good", _pc[s, k].position, 0.7f); bonus = true; }
            Busy--;
            if (Done(s) == 4) { Win(s); yield break; }
            Next(bonus && _sixes < 3);
        }
        void Next(bool again)
        {
            if (Winner >= 0) return;
            if (again) { _rolled = false; Status = _turn == Me ? "Roll again" : Name(_turn) + " rolls again"; return; }
            _turn = (_turn + 1) % N; if (_turn == 0) Round++;
            if (Round > MaxRounds) {
                int best = Enumerable.Range(0, N).OrderByDescending(s => Done(s) * 100 + Enumerable.Range(0, 4).Sum(k => Mathf.Max(0, _p[s, k]))).First();
                Say("Time's up: the furthest along wins"); Win(best); return;
            }
            StartTurn();
        }

        protected override void BotStep(int s)
        {
            if (!_rolled) { Roll(); return; }
            var m = Movable(s); if (m.Count == 0) { Next(false); return; }
            // capture if possible, else leave the yard on a six, else bring the leader home, else the furthest back
            int best = m.OrderByDescending(k => BotValue(s, k)).First();
            MovePawn(s, best);
        }
        float BotValue(int s, int k)
        {
            int from = _p[s, k], to = from < 0 ? 0 : from + _roll; float v = 0f;
            if (to >= Home) v += 50f;
            if (from < 0) v += 30f;
            if (to <= 50 && !Safe.Contains(Abs(s, to)))
                for (int o = 0; o < N; o++) for (int j = 0; j < 4; j++) if (o != s && _p[o, j] >= 0 && _p[o, j] <= 50 && Abs(o, _p[o, j]) == Abs(s, to)) v += 60f + _p[o, j];
            if (to <= 50 && Safe.Contains(Abs(s, to))) v += 8f;
            if (to > 50) v += 12f;
            return v + to * 0.2f + R(5);
        }
        protected override void MyActs()
        {
            if (!_rolled) { Add(_sixes > 0 ? "Roll again" : "Roll die", Roll, true); return; }
            var m = Movable(Me);
            foreach (int k in m) {
                int kk = k; string where = _p[Me, k] < 0 ? "out of the yard" : $"pawn on {_p[Me, k]} → {Mathf.Min(Home, _p[Me, k] + _roll)}";
                Add(m.Count == 1 ? "Move " + where : $"Pawn {k + 1}: {where}", () => MovePawn(Me, kk), kk == m[0]);
            }
        }
        public override void Pick(GameObject go)
        {
            if (!_rolled) return;
            for (int k = 0; k < 4; k++) if (_pc[Me, k] && _pc[Me, k].gameObject == go && CanMove(Me, k, _roll)) { MovePawn(Me, k); Sfx.Ui("click"); return; }
        }
    }
}
