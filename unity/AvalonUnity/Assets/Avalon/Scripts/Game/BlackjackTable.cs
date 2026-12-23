using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Avalon.Game
{
    /// Casino blackjack against the house: six-deck shoe, dealer stands on all 17s, blackjack pays 3 to 2,
    /// double on any two cards, one split. Bots play basic strategy. Richest after 15 rounds wins.
    public class BlackjackTable : CardTable
    {
        public const int Start = 1000, Rounds = 15;
        public class Hand { public readonly List<Cd> Cards = new(); public int Bet; public bool Done, Doubled, Split; public string Result = ""; }
        public int[] Bank; public List<Hand>[] Hands; public readonly List<Cd> Dealer = new();
        public int Phase;   /* 0 bets, 1 players, 2 dealer, 3 settle */
        int _seat = -1, _hand; List<int> _shoe; int _shoeAt;
        readonly List<GameObject>[] _pile = new List<GameObject>[8], _betPile = new List<GameObject>[10];
        public override int Current => Winner >= 0 ? -1 : _seat;
        public override bool Out(int s) => Bank[s] < 10 && Hands[s].Count == 0;
        public int ActiveHand => _hand;

        protected override void Setup()
        {
            _top = Tray(AreaW * 0.96f, AreaD * 0.94f, new Color(0.06f, 0.33f, 0.24f), Resources.Load<Texture2D>("Cards/felt_blackjack")); Rail();
            Bank = Enumerable.Repeat(Start, N).ToArray(); Hands = new List<Hand>[N];
            for (int s = 0; s < N; s++) { Hands[s] = new(); _pile[s] = new(); }
            for (int i = 0; i < _betPile.Length; i++) _betPile[i] = new();
            _shoe = Shuffled(Rng, 6); _shoeAt = 0;
            var shoe = Box("Shoe", CW * 1.35f, CH * 1.5f, 0.05f, Lit(new Color(0.12f, 0.10f, 0.09f), 0.5f), C + new Vector3(AreaW * 0.22f, 0f, AreaD * 0.12f));
            shoe.transform.rotation = Quaternion.Euler(0f, -25f, 0f);
            Hint = "Beat the dealer without going over 21 · dealer stands on 17 · blackjack pays 3 to 2";
            RefreshChips();
            Wait(0.4f, NewRound);
        }
        int Slot(int s) => (s + N / 2) % N;
        Vector3 Spot(int s)
        {
            float t = N == 1 ? 0f : Slot(s) / (float)(N - 1) * 2f - 1f;   /* -1..1, me in the middle */
            float x = t * AreaW * 0.28f, z = -AreaD * 0.10f - (1f - t * t) * AreaD * 0.10f;
            return C + new Vector3(x, 0f, z);
        }
        Vector3 Toward(int s) { var d = C + new Vector3(0, 0, AreaD * 0.3f) - Spot(s); d.y = 0; return d.normalized; }
        Vector3 CardPos(int s, int h, int k)
        {
            int nh = Hands[s].Count; var side = new Vector3(Toward(s).z, 0f, -Toward(s).x);
            return Spot(s) + side * ((h - (nh - 1) * 0.5f) * CW * 1.9f) + side * (k * CW * 0.24f) + Toward(s) * (k * CH * 0.14f);
        }
        Vector3 DealerPos(int k) => C + new Vector3((k - 0.5f) * CW * 1.12f - (Dealer.Count > 2 ? (Dealer.Count - 2) * CW * 0.56f : 0f), 0f, AreaD * 0.24f);
        void RefreshChips()
        {
            for (int s = 0; s < N; s++) {
                var side = new Vector3(Toward(s).z, 0f, -Toward(s).x);
                Chips(_pile[s], Bank[s], Spot(s) - Toward(s) * CH * 1.05f, side);
                int bet = Hands[s].Sum(h => h.Bet);
                Chips(_betPile[s], bet, Spot(s) + Toward(s) * CH * 1.0f - side * CW * 1.3f, side);
            }
        }
        int Next() { if (_shoeAt >= _shoe.Count - 20) { _shoe = Shuffled(Rng, 6); _shoeAt = 0; Say("The dealer shuffles a fresh shoe"); } return _shoe[_shoeAt++]; }
        public static int Value(IEnumerable<int> cs, out bool soft)
        {
            int v = 0, aces = 0; foreach (int c in cs) { int r = Rank(c); if (r == 14) { aces++; v += 11; } else v += Mathf.Min(r, 10); }
            while (v > 21 && aces > 0) { v -= 10; aces--; }
            soft = aces > 0; return v;
        }
        public static int Value(Hand h) => Value(h.Cards.Select(c => c.C), out _);
        public static bool Natural(Hand h) => h.Cards.Count == 2 && !h.Split && Value(h) == 21;
        public int DealerShows => Dealer.Count == 0 ? 0 : Value(Dealer.Where(d => d.Up).Select(d => d.C), out _);

        // ---------- rounds ----------
        void NewRound()
        {
            foreach (var hs in Hands) { foreach (var h in hs) foreach (var c in h.Cards) Kill(c); hs.Clear(); }
            foreach (var c in Dealer) Kill(c); Dealer.Clear();
            if (Round >= Rounds || Enumerable.Range(0, N).All(s => Bank[s] < 10)) { End(); return; }
            Round++; Phase = 0; RefreshChips();
            _seat = NextBettor(-1); Status = _seat == Me ? "Place your bet" : Name(_seat) + " is betting";
        }
        int NextBettor(int from) { for (int s = from + 1; s < N; s++) if (Bank[s] >= 10) return s; return -1; }
        void PlaceBet(int s, int amt)
        {
            if (Phase != 0 || s != _seat) return;
            amt = Mathf.Clamp(amt, 10, Bank[s]); Bank[s] -= amt; Hands[s].Add(new Hand { Bet = amt });
            Say($"{Name(s)} bets {amt}"); Sfx.At("stack", Spot(s), 0.7f); RefreshChips();
            _seat = NextBettor(s);
            if (_seat < 0) { _seat = -1; StartCoroutine(Deal()); } else Status = _seat == Me ? "Place your bet" : Name(_seat) + " is betting";
        }
        IEnumerator Deal()
        {
            Busy++; Phase = 1; Status = "Dealing";
            var from = C + new Vector3(AreaW * 0.22f, 0.05f, AreaD * 0.12f);
            for (int k = 0; k < 2; k++) {
                for (int s = 0; s < N; s++) if (Hands[s].Count > 0) {
                    var cd = MakeCard(Next(), OnTable(from, 50), Face(Vector3.forward, false)); Hands[s][0].Cards.Add(cd);
                    StartCoroutine(Send(cd, OnTable(CardPos(s, 0, k), k), Face(Toward(s), true), 0.28f)); Sfx.At("place", Spot(s), 0.35f);
                    yield return new WaitForSeconds(0.12f / Mathf.Max(0.5f, Speed));
                }
                var dc = MakeCard(Next(), OnTable(from, 50), Face(Vector3.forward, false)); Dealer.Add(dc);
                StartCoroutine(Send(dc, OnTable(DealerPos(k), k), Face(Vector3.back, k == 0), 0.28f));
                yield return new WaitForSeconds(0.14f / Mathf.Max(0.5f, Speed));
            }
            yield return new WaitForSeconds(0.3f / Mathf.Max(0.5f, Speed));
            bool peek = Rank(Dealer[0].C) == 14 || Rank(Dealer[0].C) >= 10;
            if (peek && Value(Dealer.Select(d => d.C), out _) == 21) {
                yield return Send(Dealer[1], Dealer[1].T.position, Face(Vector3.back, true), 0.3f, 0.04f);
                Say("Dealer has blackjack"); Flash("Dealer blackjack", false);
                Busy--; StartCoroutine(Settle()); yield break;
            }
            foreach (var hs in Hands) foreach (var h in hs) if (Natural(h)) { h.Done = true; }
            Busy--;
            _seat = -1; _hand = 0; Advance();
        }
        void Advance()
        {
            int s0 = Mathf.Max(0, _seat), h0 = _seat >= 0 ? _hand : 0;
            for (int s = s0; s < N; s++)
                for (int h = s == s0 ? h0 : 0; h < Hands[s].Count; h++)
                    if (!Hands[s][h].Done) { _seat = s; _hand = h; Prompt(); return; }
            _seat = -1; StartCoroutine(DealerPlays());
        }
        void Prompt()
        {
            var h = Hands[_seat][_hand]; int v = Value(h);
            Status = _seat == Me ? $"Your hand: {v} · dealer shows {DealerShows}" : $"{Name(_seat)} has {v}";
        }
        Hand Cur => _seat >= 0 && _seat < N && _hand < Hands[_seat].Count ? Hands[_seat][_hand] : null;
        bool CanDouble(int s) { var h = Cur; return h != null && h.Cards.Count == 2 && Bank[s] >= h.Bet; }
        bool CanSplit(int s) { var h = Cur; return h != null && h.Cards.Count == 2 && Hands[s].Count == 1 && Mathf.Min(Rank(h.Cards[0].C), 10) == Mathf.Min(Rank(h.Cards[1].C), 10) && Bank[s] >= h.Bet; }
        void Do(int s, int kind)
        {
            if (s != _seat || Phase != 1 || Busy > 0) return;
            StartCoroutine(DoCo(s, kind));
        }
        IEnumerator DoCo(int s, int kind)
        {
            Busy++; var h = Cur; var from = C + new Vector3(AreaW * 0.22f, 0.05f, AreaD * 0.12f);
            if (kind == 3) {   /* split */
                Bank[s] -= h.Bet; var b = new Hand { Bet = h.Bet, Split = true }; h.Split = true;
                var moved = h.Cards[1]; h.Cards.RemoveAt(1); b.Cards.Add(moved); Hands[s].Add(b);
                Say($"{Name(s)} splits"); RefreshChips();
                for (int hi = 0; hi < 2; hi++) for (int k = 0; k < Hands[s][hi].Cards.Count; k++) StartCoroutine(Send(Hands[s][hi].Cards[k], OnTable(CardPos(s, hi, k), k), Face(Toward(s), true), 0.25f));
                yield return new WaitForSeconds(0.3f / Mathf.Max(0.5f, Speed));
                for (int hi = 0; hi < 2; hi++) {
                    var cd = MakeCard(Next(), OnTable(from, 50), Face(Vector3.forward, false)); Hands[s][hi].Cards.Add(cd);
                    yield return Send(cd, OnTable(CardPos(s, hi, 1), 1), Face(Toward(s), true), 0.28f);
                }
                if (Rank(h.Cards[0].C) == 14) { h.Done = true; b.Done = true; }   /* split aces get one card each */
            } else if (kind == 0) { h.Done = true; Say($"{Name(s)} stands on {Value(h)}"); }
            else {
                if (kind == 2) { Bank[s] -= h.Bet; h.Bet *= 2; h.Doubled = true; Say($"{Name(s)} doubles down"); RefreshChips(); }
                var cd = MakeCard(Next(), OnTable(from, 50), Face(Vector3.forward, false)); h.Cards.Add(cd); int k = h.Cards.Count - 1;
                yield return Send(cd, OnTable(CardPos(s, _hand, k), k), Face(kind == 2 ? new Vector3(Toward(s).z, 0, -Toward(s).x) : Toward(s), true), 0.28f);
                Sfx.At("place", Spot(s), 0.4f);
                int v = Value(h);
                if (v > 21) { h.Done = true; h.Result = "Bust"; Say($"{Name(s)} busts with {v}"); if (s == Me) { Flash("Bust", false); Sfx.Ui("bad"); } }
                else if (v == 21 || kind == 2) h.Done = true;
                if (kind == 1 && !h.Done) Say($"{Name(s)} hits: {v}");
            }
            Busy--;
            if (Cur != null && !Cur.Done) Prompt(); else Advance();
        }
        IEnumerator DealerPlays()
        {
            Busy++; Phase = 2; Status = "Dealer's turn";
            yield return Send(Dealer[1], Dealer[1].T.position, Face(Vector3.back, true), 0.3f, 0.04f);
            bool anyLive = Hands.SelectMany(x => x).Any(h => Value(h) <= 21 && !Natural(h));
            var from = C + new Vector3(AreaW * 0.22f, 0.05f, AreaD * 0.12f);
            while (anyLive && Value(Dealer.Select(d => d.C), out _) < 17) {
                yield return new WaitForSeconds(0.35f / Mathf.Max(0.5f, Speed));
                var cd = MakeCard(Next(), OnTable(from, 50), Face(Vector3.forward, false)); Dealer.Add(cd);
                for (int k = 0; k < Dealer.Count - 1; k++) StartCoroutine(Glide(Dealer[k].T, OnTable(DealerPos(k), k), 0.2f, 0.01f));
                yield return Send(cd, OnTable(DealerPos(Dealer.Count - 1), Dealer.Count - 1), Face(Vector3.back, true), 0.28f);
                Sfx.At("place", DealerPos(0), 0.4f);
            }
            int dv = Value(Dealer.Select(d => d.C), out _);
            Say(dv > 21 ? $"Dealer busts with {dv}" : $"Dealer stands on {dv}");
            Busy--;
            StartCoroutine(Settle());
        }
        IEnumerator Settle()
        {
            Busy++; Phase = 3;
            int dv = Value(Dealer.Select(d => d.C), out _); bool dbj = Dealer.Count == 2 && dv == 21;
            int myNet = 0;
            for (int s = 0; s < N; s++) foreach (var h in Hands[s]) {
                int v = Value(h), pay;
                if (v > 21) { pay = 0; h.Result = "Bust"; }
                else if (Natural(h) && !dbj) { pay = h.Bet + h.Bet * 3 / 2; h.Result = "Blackjack!"; }
                else if (dbj) { pay = Natural(h) ? h.Bet : 0; h.Result = Natural(h) ? "Push" : "Lose"; }
                else if (dv > 21 || v > dv) { pay = h.Bet * 2; h.Result = "Win"; }
                else if (v == dv) { pay = h.Bet; h.Result = "Push"; }
                else { pay = 0; h.Result = "Lose"; }
                Bank[s] += pay; if (s == Me) myNet += pay - h.Bet;
                if (s != Me && pay > h.Bet) Say($"{Name(s)} wins {pay - h.Bet}");
            }
            if (Hands[Me].Count > 0) { Flash(myNet > 0 ? $"You win {myNet}" : myNet < 0 ? $"You lose {-myNet}" : "Push", myNet >= 0); Sfx.Ui(myNet > 0 ? "good" : myNet < 0 ? "bad" : "click"); }
            for (int s = 0; s < N; s++) foreach (var h in Hands[s]) h.Bet = 0;
            RefreshChips();
            yield return new WaitForSeconds(2.0f / Mathf.Max(0.5f, Speed));
            Busy--;
            NewRound();
        }
        bool _houseWins;
        void End()
        {
            _seat = -1; int best = Enumerable.Range(0, N).OrderByDescending(s => Bank[s]).First();
            if (N == 1 && Bank[0] <= Start) { _houseWins = true; Say("The house keeps the edge"); Draw(); return; }
            Say($"{Name(best)} leaves the table with {Bank[best]}"); Win(best);
        }
        public override string WinText => _houseWins ? "The house wins" : Winner == Me ? $"You win with {Bank[Me]}!" : base.WinText;

        // ---------- bots: basic strategy ----------
        int Basic(Hand h, int up)
        {
            int v = Value(h.Cards.Select(c => c.C), out bool soft); up = up == 14 ? 11 : Mathf.Min(up, 10);
            bool two = h.Cards.Count == 2;
            if (two && Hands[_seat].Count == 1 && CanSplit(_seat)) {
                int r = Mathf.Min(Rank(h.Cards[0].C), 10); if (Rank(h.Cards[0].C) == 14) r = 11;
                if (r == 11 || r == 8) return 3;
                if ((r == 2 || r == 3 || r == 7) && up <= 7) return 3; if (r == 6 && up <= 6) return 3; if (r == 9 && up != 7 && up < 10) return 3;
            }
            if (soft) {
                if (v >= 19) return 0; if (v == 18) return up >= 9 ? 1 : (two && up >= 3 && up <= 6 && Bank[_seat] >= h.Bet ? 2 : 0);
                if (two && up >= 4 && up <= 6 && Bank[_seat] >= h.Bet) return 2; return 1;
            }
            if (v >= 17) return 0;
            if (v >= 13) return up <= 6 ? 0 : 1;
            if (v == 12) return up >= 4 && up <= 6 ? 0 : 1;
            if (two && Bank[_seat] >= h.Bet && (v == 11 || (v == 10 && up <= 9) || (v == 9 && up >= 3 && up <= 6))) return 2;
            return 1;
        }
        protected override void BotStep(int s)
        {
            if (Phase == 0) { int unit = Mathf.Max(10, Bank[s] / 20 / 5 * 5); PlaceBet(s, unit * (1 + R(3))); return; }
            if (Phase == 1 && Cur != null) Do(s, Basic(Cur, Rank(Dealer[0].C)));
        }
        protected override void MyActs()
        {
            int s = Me;
            if (Phase == 0) {
                foreach (int b in new[] { 10, 25, 50, 100, 250 }) if (Bank[s] >= b) { int bb = b; Add($"Bet {b}", () => PlaceBet(s, bb), b == 25); }
                return;
            }
            if (Phase != 1 || Cur == null) return;
            Add("Hit", () => Do(s, 1), true); Add("Stand", () => Do(s, 0));
            if (CanDouble(s)) Add("Double", () => Do(s, 2));
            if (CanSplit(s)) Add("Split", () => Do(s, 3));
        }
        public override string Score(int s)
        {
            if (Out(s)) return "Out";
            string hand = string.Join(" / ", Hands[s].Where(h => h.Cards.Count > 0).Select(h => h.Result != "" && Phase == 3 ? h.Result : Natural(h) ? "BJ" : Value(h).ToString()));
            return Money(Bank[s]) + (hand != "" ? " · " + hand : "");
        }
    }
}
