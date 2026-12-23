using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Avalon.Game
{
    /// No-limit Texas Hold'em: two hole cards, five on the board, blinds that climb, side pots, showdown.
    /// Bots weigh their odds with a quick simulation against the players still in the hand.
    public class PokerTable : CardTable
    {
        public const int Start = 1000, MaxHands = 30;
        public int[] Stack, Bet, Put; bool[] _fold, _allin, _acted;
        public int CurBet, MinRaise, Dealer = -1, HandNo, SB = 10, BB = 20, Stage;
        int _toAct = -1;
        Cd[][] _hole; readonly List<Cd> _board = new(); List<int> _deck; int _deckAt;
        readonly List<GameObject>[] _pile = new List<GameObject>[8]; readonly List<GameObject>[] _betPile = new List<GameObject>[8]; readonly List<GameObject> _potPile = new();
        GameObject _button;
        public string Last = "";
        public static readonly string[] StageName = { "Pre-flop", "Flop", "Turn", "River", "Showdown" };
        public int Pot => Put.Sum();
        public int ToCall(int s) => CurBet - Bet[s];
        public bool Folded(int s) => _fold[s];
        public override int Current => Winner >= 0 ? -1 : _toAct;
        public override bool Out(int s) => Stack[s] <= 0 && (Put[s] == 0 || _fold[s]);
        public IReadOnlyList<int> BoardCards => _board.Select(b => b.C).ToList();

        protected override void Setup()
        {
            _top = Tray(AreaW * 0.96f, AreaD * 0.94f, new Color(0.07f, 0.36f, 0.20f), Resources.Load<Texture2D>("Cards/felt_poker"));
            Stack = new int[N]; Bet = new int[N]; Put = new int[N]; _fold = new bool[N]; _allin = new bool[N]; _acted = new bool[N]; _hole = new Cd[N][];
            for (int s = 0; s < N; s++) { Stack[s] = Start; _pile[s] = new(); _betPile[s] = new(); }
            _button = Puck("Dealer", new Color(0.97f, 0.97f, 0.95f), C, 0.022f);
            DeckStack(C + new Vector3(-CW * 3.75f, 0f, 0.02f), 4f);
            Rail();
            Hint = "Two cards each, five on the table: the best five-card hand wins the pot";
            RefreshChips();
            Wait(0.4f, () => StartCoroutine(NewHand()));
        }
        Vector3 Seat(int s) => s == Me ? C + new Vector3(0f, 0f, -AreaD * 0.30f) : SeatSpot(s, AreaW * 0.33f, AreaD * 0.27f);
        Vector3 Inward(int s) { var d = C - Seat(s); d.y = 0; return d.normalized; }
        Vector3 Across(int s) { var i = Inward(s); return new Vector3(i.z, 0f, -i.x); }
        Vector3 HolePos(int s, int k) => Seat(s) + Across(s) * ((k - 0.5f) * CW * (s == Me ? 1.08f : 0.62f)) + Inward(s) * (s == Me ? 0.0f : 0.0f);
        Vector3 StackPos(int s) => Seat(s) - Across(s) * CW * 2.2f + Inward(s) * 0.01f;
        Vector3 BetPos(int s) => Seat(s) + Inward(s) * CH * 1.05f;
        Vector3 BoardPos(int k) => C + new Vector3((k - 2) * CW * 1.12f, 0f, 0.02f);
        void RefreshChips()
        {
            for (int s = 0; s < N; s++) { Chips(_pile[s], Stack[s], StackPos(s), Across(s)); Chips(_betPile[s], Bet[s], BetPos(s), Across(s)); }
            Chips(_potPile, Pot - Bet.Sum(), C + new Vector3(0f, 0f, -CH * 0.95f), Vector3.right);
        }
        int NextIn(int s, Func<int, bool> ok) { for (int k = 1; k <= N; k++) { int t = (s + k) % N; if (ok(t)) return t; } return -1; }
        bool Live(int s) => !_fold[s] && !(Stack[s] <= 0 && Put[s] == 0);
        bool CanAct(int s) => Live(s) && !_allin[s];
        int DealCard() => _deck[_deckAt++];

        IEnumerator NewHand()
        {
            Busy++;
            foreach (var h in _hole) if (h != null) foreach (var c in h) Kill(c);
            foreach (var c in _board) Kill(c); _board.Clear();
            int alive = Enumerable.Range(0, N).Count(s => Stack[s] > 0);
            if (alive <= 1 || HandNo >= MaxHands) {
                Busy--;
                int best = Enumerable.Range(0, N).OrderByDescending(s => Stack[s]).First();
                Say(alive <= 1 ? Name(best) + " has every chip" : "Hand limit reached: biggest stack wins"); Win(best); yield break;
            }
            HandNo++; Round = HandNo;
            if (HandNo > 1 && (HandNo - 1) % 5 == 0) { SB = BB; BB *= 2; Say($"Blinds go up: {SB}/{BB}"); Flash($"Blinds {SB}/{BB}", true); }
            for (int s = 0; s < N; s++) { Bet[s] = Put[s] = 0; _fold[s] = Stack[s] <= 0; _allin[s] = false; _acted[s] = false; _hole[s] = null; }
            Dealer = NextIn(Dealer < 0 ? N - 1 : Dealer, s => Stack[s] > 0);
            StartCoroutine(Glide(_button.transform, new Vector3(0, C.y + _top + 0.003f, 0) + Flat(Seat(Dealer) + Across(Dealer) * CW * 1.6f + Inward(Dealer) * CH * 0.35f), 0.35f, 0.03f));
            _deck = Shuffled(Rng); _deckAt = 0;
            bool heads = alive == 2;
            int sb = heads ? Dealer : NextIn(Dealer, t => Stack[t] > 0), bb = NextIn(sb, t => Stack[t] > 0);
            Post(sb, SB); Post(bb, BB); CurBet = BB; MinRaise = BB; Stage = 0;
            Say($"Hand {HandNo}: {Name(sb)} posts {SB}, {Name(bb)} posts {BB}");
            RefreshChips();
            var deckAt = C + new Vector3(AreaW * 0.30f, 0f, CH * 0.2f);
            for (int s = 0; s < N; s++) if (Stack[s] > 0 || Put[s] > 0) _hole[s] = new Cd[2];
            for (int k = 0; k < 2; k++) for (int i = 1; i <= N; i++) {
                int s = (Dealer + i) % N; if (_hole[s] == null) continue;
                var cd = MakeCard(DealCard(), OnTable(deckAt, 40), Face(Vector3.forward, false)); _hole[s][k] = cd;
                bool up = s == Me;
                StartCoroutine(Send(cd, OnTable(HolePos(s, k), k), Face(s == Me ? Vector3.forward : -Inward(s), up), 0.26f));
                Sfx.At("place", HolePos(s, k), 0.35f);
                yield return new WaitForSeconds(0.07f / Mathf.Max(0.5f, Speed));
            }
            yield return new WaitForSeconds(0.3f / Mathf.Max(0.5f, Speed));
            _toAct = NextIn(bb, CanAct);
            if (Enumerable.Range(0, N).Count(CanAct) <= 1 && Enumerable.Range(0, N).All(s => !CanAct(s) || Bet[s] >= CurBet)) _toAct = -1;
            Busy--;
            if (_toAct < 0) StartCoroutine(NextStage()); else Prompt();
        }
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        void Post(int s, int amt) { amt = Mathf.Min(amt, Stack[s]); Stack[s] -= amt; Bet[s] += amt; Put[s] += amt; if (Stack[s] == 0) _allin[s] = true; }
        void Prompt()
        {
            if (_toAct < 0) return;
            int tc = ToCall(_toAct);
            Status = _toAct == Me ? (tc > 0 ? $"Your turn · {tc} to call" : "Your turn · check or bet") : Is(_toAct) + " thinking";
        }

        // ---------- betting ----------
        void Move(int s, int kind, int raiseTo = 0)
        {
            if (s != _toAct || Busy > 0) return;
            int tc = ToCall(s);
            if (kind == 0 && tc > 0) { _fold[s] = true; Last = Name(s) + " folds"; Sfx.At("place", Seat(s), 0.4f); FoldCards(s); }
            else if (kind == 0 || kind == 1) {
                if (tc <= 0) Last = Name(s) + " checks";
                else { int pay = Mathf.Min(tc, Stack[s]); Post(s, pay); Last = _allin[s] ? $"{Name(s)} calls all in ({pay})" : $"{Name(s)} calls {pay}"; Sfx.At("stack", BetPos(s), 0.6f); }
            } else {
                int max = Bet[s] + Stack[s]; raiseTo = Mathf.Clamp(raiseTo, Mathf.Min(max, CurBet + MinRaise), max);
                int by = raiseTo - CurBet; if (by >= MinRaise) MinRaise = by;
                Post(s, raiseTo - Bet[s]);
                Last = (_allin[s] ? $"{Name(s)} is all in: {raiseTo}" : CurBet == 0 ? $"{Name(s)} bets {raiseTo}" : $"{Name(s)} raises to {raiseTo}");
                if (raiseTo > CurBet) { CurBet = raiseTo; for (int t = 0; t < N; t++) if (t != s) _acted[t] = false; }
                Sfx.At("stack", BetPos(s), 0.8f);
                if (_allin[s] && s != Me) Flash(Name(s) + " is all in", false);
            }
            _acted[s] = true; Say(Last); RefreshChips();
            int live = Enumerable.Range(0, N).Count(Live);
            if (live == 1) { _toAct = -1; StartCoroutine(Award(Enumerable.Range(0, N).First(Live), false)); return; }
            bool done = Enumerable.Range(0, N).All(t => !CanAct(t) || (_acted[t] && Bet[t] == CurBet));
            if (done) { _toAct = -1; StartCoroutine(NextStage()); return; }
            _toAct = NextIn(s, t => CanAct(t) && !(_acted[t] && Bet[t] == CurBet));
            Prompt();
        }
        void FoldCards(int s)
        {
            if (_hole[s] == null) return;
            var muck = C + new Vector3(-AreaW * 0.30f, 0f, CH * 0.2f);
            for (int k = 0; k < 2; k++) StartCoroutine(Send(_hole[s][k], OnTable(muck + new Vector3(R(20) * 0.001f, 0, R(20) * 0.001f), HandNo % 30 + k), Face(Quaternion.Euler(0, R(40) - 20, 0) * Vector3.forward, false), 0.3f));
        }
        IEnumerator NextStage()
        {
            Busy++;
            for (int s = 0; s < N; s++) { Bet[s] = 0; _acted[s] = false; }
            CurBet = 0; MinRaise = BB; RefreshChips();
            yield return new WaitForSeconds(0.25f / Mathf.Max(0.5f, Speed));
            if (Stage >= 3) { Busy--; Stage = 4; yield return Showdown(); yield break; }
            Stage++;
            int n = Stage == 1 ? 3 : 1; _deckAt++;   /* burn one */
            var deckAt = C + new Vector3(AreaW * 0.30f, 0f, CH * 0.2f);
            for (int k = 0; k < n; k++) {
                var cd = MakeCard(DealCard(), OnTable(deckAt, 40), Face(Vector3.forward, false)); _board.Add(cd);
                int at = _board.Count - 1;
                yield return Send(cd, OnTable(BoardPos(at)), Face(Vector3.forward, true), 0.3f, 0.05f);
                Sfx.At("place", BoardPos(at), 0.5f);
            }
            Say($"{StageName[Stage]}: {string.Join(" ", _board.Skip(_board.Count - n).Select(b => Nm(b.C)))}");
            Busy--;
            if (Enumerable.Range(0, N).Count(CanAct) <= 1) { StartCoroutine(NextStage()); yield break; }
            _toAct = NextIn(Dealer, CanAct); Prompt();
        }
        IEnumerator Showdown()
        {
            Busy++;
            Status = "Showdown";
            for (int s = 0; s < N; s++) if (Live(s) && s != Me && _hole[s] != null)
                for (int k = 0; k < 2; k++) StartCoroutine(Send(_hole[s][k], OnTable(HolePos(s, k)), Face(Vector3.forward, true), 0.3f, 0.05f));
            yield return new WaitForSeconds(0.6f / Mathf.Max(0.5f, Speed));
            Busy--;
            yield return Award(-1, true);
        }
        int[] Cards7(int s) => _hole[s].Select(c => c.C).Concat(_board.Select(b => b.C)).ToArray();
        IEnumerator Award(int only, bool show)
        {
            Busy++;
            var paid = new int[N];
            if (only >= 0) { paid[only] = Pot; Say($"{(only == Me ? "You take" : Name(only) + " takes")} the pot of {Pot}"); }
            else {
                var score = new int[N]; for (int s = 0; s < N; s++) score[s] = Live(s) ? Eval7(Cards7(s)) : -1;
                var put = (int[])Put.Clone();
                while (put.Any(p => p > 0)) {
                    int layer = put.Where(p => p > 0).Min(); int pot = 0; var elig = new List<int>();
                    for (int s = 0; s < N; s++) if (put[s] > 0) { pot += layer; put[s] -= layer; if (Live(s)) elig.Add(s); }
                    if (elig.Count == 0) continue;
                    int top = elig.Max(s => score[s]); var w = elig.Where(s => score[s] == top).ToList();
                    for (int i = 0; i < w.Count; i++) paid[w[i]] += pot / w.Count + (i < pot % w.Count ? 1 : 0);
                }
                foreach (int s in Enumerable.Range(0, N).Where(s => paid[s] > 0))
                    Say($"{(s == Me ? "You win" : Name(s) + " wins")} {paid[s]} with {HandName(score[s])}");
                int big = Enumerable.Range(0, N).OrderByDescending(s => paid[s]).First();
                Flash(big == Me ? $"You win {paid[big]} · {HandName(score[big])}" : $"{Name(big)} · {HandName(score[big])}", big == Me);
            }
            for (int s = 0; s < N; s++) { Stack[s] += paid[s]; Put[s] = 0; Bet[s] = 0; }
            if (paid[Me] > 0) Sfx.Ui("good");
            RefreshChips();
            yield return new WaitForSeconds((show ? 2.2f : 1.0f) / Mathf.Max(0.5f, Speed));
            for (int s = 0; s < N; s++) if (Stack[s] <= 0 && paid[s] == 0 && _hole[s] != null) Say(Is(s) + " out of chips");
            Busy--;
            StartCoroutine(NewHand());
        }

        // ---------- hand values ----------
        public static readonly string[] Cat = { "High card", "One pair", "Two pair", "Three of a kind", "Straight", "Flush", "Full house", "Four of a kind", "Straight flush" };
        public static string HandName(int v) { int c = v >> 20; return c == 8 && ((v >> 16) & 15) == 14 ? "Royal flush" : Cat[c]; }
        static int Pack(int cat, IList<int> r) { int v = cat << 20; for (int i = 0; i < 5; i++) v |= (i < r.Count ? r[i] : 0) << (16 - 4 * i); return v; }
        static int StraightTop(int mask) { if ((mask & (1 << 14)) != 0) mask |= 2; for (int t = 14; t >= 5; t--) { int need = 0x1F << (t - 4); if ((mask & need) == need) return t; } return 0; }
        public static int Eval7(IList<int> cs)
        {
            var cnt = new int[15]; var sm = new int[4]; var sc = new int[4]; int mask = 0;
            foreach (int c in cs) { int r = Rank(c), s = Suit(c); cnt[r]++; sm[s] |= 1 << r; sc[s]++; mask |= 1 << r; }
            int flush = -1;
            for (int s = 0; s < 4; s++) if (sc[s] >= 5) {
                int sf = StraightTop(sm[s]); if (sf > 0) return Pack(8, new[] { sf });
                var fr = new List<int>(); for (int r = 14; r >= 2 && fr.Count < 5; r--) if ((sm[s] & (1 << r)) != 0) fr.Add(r);
                flush = Pack(5, fr);
            }
            int q = 0, t = 0; var pairs = new List<int>(); var singles = new List<int>(); var trips = new List<int>();
            for (int r = 14; r >= 2; r--) { if (cnt[r] == 4) q = r; else if (cnt[r] == 3) trips.Add(r); else if (cnt[r] == 2) pairs.Add(r); else if (cnt[r] == 1) singles.Add(r); }
            if (q > 0) { int k = 0; for (int r = 14; r >= 2; r--) if (r != q && cnt[r] > 0) { k = r; break; } return Pack(7, new[] { q, k }); }
            if (trips.Count > 0) { t = trips[0]; int p = trips.Count > 1 ? trips[1] : pairs.Count > 0 ? pairs[0] : 0; if (p > 0) return Pack(6, new[] { t, p }); }
            if (flush >= 0) return flush;
            int st = StraightTop(mask); if (st > 0) return Pack(4, new[] { st });
            if (t > 0) { var k = singles.Concat(pairs).OrderByDescending(x => x).Take(2).ToList(); k.Insert(0, t); return Pack(3, k); }
            if (pairs.Count >= 2) { int k = singles.Concat(pairs.Skip(2)).DefaultIfEmpty(0).Max(); return Pack(2, new[] { pairs[0], pairs[1], k }); }
            if (pairs.Count == 1) { var k = singles.Take(3).ToList(); k.Insert(0, pairs[0]); return Pack(1, k); }
            return Pack(0, singles.Take(5).ToList());
        }
        public string MyHandName() => _hole == null || _board == null || _hole[Me] == null || _hole[Me].Length < 2 || _hole[Me].Any(c => c == null) ? "" : _board.Count == 0 ? (Rank(_hole[Me][0].C) == Rank(_hole[Me][1].C) ? "Pocket pair" : "") : HandName(Eval7(Cards7(Me)));
        public IReadOnlyList<int> MyCards => _hole == null || _hole[Me] == null ? new List<int>() : _hole[Me].Select(c => c.C).ToList();

        // ---------- the bots ----------
        float Equity(int s, int trials)
        {
            var known = new HashSet<int>(_hole[s].Select(c => c.C).Concat(_board.Select(b => b.C)));
            var rest = Enumerable.Range(0, 52).Where(c => !known.Contains(c)).ToArray();
            int opp = Enumerable.Range(0, N).Count(t => t != s && Live(t)); float win = 0f;
            var mine = new int[7]; var theirs = new int[7];
            for (int n = 0; n < trials; n++) {
                for (int i = rest.Length - 1; i > 0; i--) { int j = Rng.Next(i + 1); (rest[i], rest[j]) = (rest[j], rest[i]); }
                int at = 0; var board = _board.Select(b => b.C).ToList(); while (board.Count < 5) board.Add(rest[at++]);
                mine[0] = _hole[s][0].C; mine[1] = _hole[s][1].C; for (int i = 0; i < 5; i++) { mine[2 + i] = board[i]; theirs[2 + i] = board[i]; }
                int me = Eval7(mine), best = 0, ties = 0;
                for (int o = 0; o < opp; o++) { theirs[0] = rest[at++]; theirs[1] = rest[at++]; int v = Eval7(theirs); if (v > best) { best = v; ties = 0; } if (v == best) ties++; }
                if (me > best) win += 1f; else if (me == best) win += 1f / (ties + 1);
            }
            return win / trials;
        }
        int Decide(int s, out int raiseTo)
        {
            float e = Equity(s, 160); int tc = ToCall(s), pot = Pot; raiseTo = 0;
            float odds = tc <= 0 ? 0f : tc / (float)(pot + tc);
            int opp = Enumerable.Range(0, N).Count(t => t != s && Live(t));
            float strong = Mathf.Lerp(0.70f, 0.42f, (opp - 1) / 4f), good = Mathf.Lerp(0.55f, 0.30f, (opp - 1) / 4f);
            float roll = (float)Rng.NextDouble();
            if (e > strong) { raiseTo = CurBet + Mathf.Max(MinRaise, (int)(pot * (0.6f + roll * 0.6f) / 5f) * 5); if (Stage == 3 && roll < 0.25f) raiseTo = Bet[s] + Stack[s]; return 2; }
            if (e > good && roll < 0.45f && tc < Stack[s] / 3) { raiseTo = CurBet + Mathf.Max(MinRaise, (int)(pot * 0.5f / 5f) * 5); return 2; }
            if (tc <= 0) { if (roll < 0.07f) { raiseTo = Mathf.Max(BB, (int)(pot * 0.5f / 5f) * 5); return 2; } return 1; }
            if (e >= odds + 0.04f || (tc <= BB && e > 0.18f)) return 1;
            return 0;
        }
        protected override void BotStep(int s)
        {
            if (s != _toAct) return;
            int k = Decide(s, out int to); Move(s, k, to);
        }
        protected override void MyActs()
        {
            int s = Me, tc = ToCall(s), pot = Pot, max = Bet[s] + Stack[s];
            if (tc > 0) Add("Fold", () => Move(s, 0));
            Add(tc > 0 ? (tc >= Stack[s] ? $"Call all in {Stack[s]}" : $"Call {tc}") : "Check", () => Move(s, 1), true);
            int minTo = CurBet + MinRaise;
            if (max > CurBet && Stack[s] > tc) {
                if (minTo < max) Add(CurBet == 0 ? $"Bet {minTo}" : $"Raise to {minTo}", () => Move(s, 2, minTo));
                int potTo = CurBet + Mathf.Max(MinRaise, (pot + tc) / 5 * 5);
                if (potTo < max && potTo > minTo) Add($"Pot {potTo}", () => Move(s, 2, potTo));
                Add($"All in {max}", () => Move(s, 2, max));
            }
        }
        public override string Score(int s) => Out(s) ? "Out" : $"{Money(Stack[s])}" + (Folded(s) && _hole[s] != null ? " · folded" : Bet[s] > 0 ? $" · bet {Bet[s]}" : "") + (s == Dealer ? " · D" : "");
        public override string WinText => Winner == Me ? "You win the table!" : base.WinText;
    }
}
