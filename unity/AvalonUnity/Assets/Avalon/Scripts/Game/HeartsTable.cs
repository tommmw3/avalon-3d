using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Avalon.Game
{
    /// Hearts for four: pass three cards (left, right, across, keep), the two of clubs leads, follow suit,
    /// hearts can't be led until broken. Each heart is a point, the queen of spades is 13; take them all to shoot the moon.
    /// The game ends when someone reaches 100: lowest score wins.
    public class HeartsTable : CardTable
    {
        public const int Goal = 100;
        public static readonly int QS = 3 * 13 + 10, TwoC = 0;
        public int[] Total, Taken; public int HandNo, Tricks; readonly int[] _pn = new int[4];
        readonly List<int>[] _hand = new List<int>[4]; readonly Dictionary<int, Cd> _cd = new();
        readonly List<(int s, int c)> _trick = new(); readonly HashSet<int> _pick = new(); readonly bool[] _passed = new bool[4];
        public bool Passing, Broken; int _turn = -1, _lead;
        readonly List<int> _history = new();
        public static readonly string[] PassName = { "left", "right", "across", "" };
        public int PassDir => (HandNo - 1) % 4;
        public IReadOnlyList<(int s, int c)> Trick => _trick;
        public int Picked => _pick.Count;
        public override int Current => Winner >= 0 ? -1 : Passing ? (_passed[Me] ? -1 : Me) : _turn;
        public List<int> HandScores = new();

        protected override void Setup()
        {
            _top = Tray(AreaW * 0.96f, AreaD * 0.94f, new Color(0.10f, 0.30f, 0.52f), Resources.Load<Texture2D>("Cards/felt_hearts")); Rail();
            Total = new int[N]; Taken = new int[N];
            for (int s = 0; s < 4; s++) _hand[s] = new List<int>();
            Hint = "Avoid hearts and the queen of spades · lowest score when someone reaches 100 wins";
            Wait(0.3f, () => StartCoroutine(NewHand()));
        }
        Vector3 Seat(int s) => s == Me ? C + new Vector3(0f, 0f, -AreaD * 0.31f) : SeatSpot(s, AreaW * 0.33f, AreaD * 0.28f);
        Vector3 Inward(int s) { var d = C - Seat(s); d.y = 0; return d.normalized; }
        Vector3 Across(int s) { var i = Inward(s); return new Vector3(i.z, 0f, -i.x); }
        Vector3 HandPos(int s, int i, int n) => Seat(s) + Across(s) * ((i - (n - 1) * 0.5f) * (s == Me ? CW * 0.78f : CW * 0.30f)) + (s == Me && _pick.Contains(_hand[s][i]) ? Inward(s) * CH * 0.28f : Vector3.zero);
        string Takes(int s) => s == Me ? "You take" : Name(s) + " takes";
        Vector3 PlayPos(int s) => C - Inward(s) * CH * 0.62f;
        Vector3 PilePos(int s) => Seat(s) + Across(s) * CW * (s == Me ? 4.6f : 3.0f) * -1f;
        void Lay(int s, float dur = 0.25f)
        {
            if (s == Me) _hand[s].Sort((a, b) => SortKey(a).CompareTo(SortKey(b)));
            var h = _hand[s];
            for (int i = 0; i < h.Count; i++) StartCoroutine(Send(_cd[h[i]], OnTable(HandPos(s, i, h.Count), i), Face(s == Me ? Vector3.forward : -Inward(s), s == Me), dur, 0.02f));
        }
        static int SortKey(int c) => new[] { 0, 2, 3, 1 }[Suit(c)] * 20 + Rank(c);   /* clubs, spades, diamonds, hearts: colours alternate */

        IEnumerator NewHand()
        {
            Busy++;
            foreach (var cd in _cd.Values) Kill(cd); _cd.Clear(); _trick.Clear(); _pick.Clear(); _history.Clear();
            HandNo++; Round = HandNo; Tricks = 0; Broken = false; System.Array.Clear(_pn, 0, 4); for (int s = 0; s < N; s++) { Taken[s] = 0; _hand[s].Clear(); _passed[s] = false; }
            var deck = Shuffled(Rng); var at = C;
            for (int i = 0; i < 52; i++) { var cd = MakeCard(deck[i], OnTable(at, i), Face(Vector3.forward, false)); _cd[deck[i]] = cd; }
            Status = "Dealing";
            for (int i = 0; i < 52; i++) {
                int s = i % 4; _hand[s].Add(deck[51 - i]);
                var cd = _cd[deck[51 - i]];
                StartCoroutine(Send(cd, OnTable(HandPos(s, _hand[s].Count - 1, 13), _hand[s].Count), Face(s == Me ? Vector3.forward : -Inward(s), false), 0.18f, 0.02f));
                if (i % 4 == 0) Sfx.At("place", C, 0.25f);
                yield return new WaitForSeconds(0.025f / Mathf.Max(0.5f, Speed));
            }
            yield return new WaitForSeconds(0.25f / Mathf.Max(0.5f, Speed));
            for (int s = 0; s < N; s++) Lay(s);
            yield return new WaitForSeconds(0.3f / Mathf.Max(0.5f, Speed));
            Busy--;
            if (PassDir < 3) {
                Passing = true; Status = $"Pick three cards to pass {PassName[PassDir]}";
                for (int s = 0; s < N; s++) if (s != Me) { foreach (int c in BotPass(s)) _pick.Add(c); _passed[s] = true; }
                /* keep bot picks apart from yours */
                _botPick = _pick.ToList(); _pick.Clear();
            } else { Say("No passing this hand"); StartPlay(); }
        }
        List<int> _botPick = new();
        IEnumerable<int> BotPass(int s)
        {
            var h = _hand[s];
            int Danger(int c) { int r = Rank(c), su = Suit(c); if (c == QS) return 100; if (su == 3 && r >= 13 && !h.Contains(QS)) return 60 + r; if (su == 2) return 30 + r; return r + (h.Count(x => Suit(x) == su) <= 2 ? 15 : 0); }
            return h.OrderByDescending(Danger).Take(3).ToList();
        }
        void DoPass()
        {
            if (!Passing || _pick.Count != 3) return;
            StartCoroutine(PassCo());
        }
        IEnumerator PassCo()
        {
            Busy++; _passed[Me] = true;
            int off = PassDir == 0 ? 1 : PassDir == 1 ? 3 : 2;
            var give = new List<int>[4];
            for (int s = 0; s < 4; s++) give[s] = s == Me ? _pick.ToList() : _botPick.Where(c => _hand[s].Contains(c)).ToList();
            _pick.Clear();
            for (int s = 0; s < 4; s++) foreach (int c in give[s]) { _hand[s].Remove(c); _hand[(s + off) % 4].Add(c); }
            int to = (Me + off) % 4, from = (Me + 4 - off) % 4;
            Say($"You pass {string.Join(" ", give[Me].Select(Nm))} to {Name(to)}");
            foreach (int c in give[from]) { _pick.Add(c); }
            for (int s = 0; s < 4; s++) Lay(s, 0.4f);
            Sfx.Ui("click");
            yield return new WaitForSeconds(1.1f / Mathf.Max(0.5f, Speed));
            Say($"{Name(from)} passed you {string.Join(" ", give[from].Select(Nm))}");
            _pick.Clear(); Lay(Me, 0.25f);
            yield return new WaitForSeconds(0.3f / Mathf.Max(0.5f, Speed));
            Passing = false; Busy--;
            StartPlay();
        }
        void StartPlay()
        {
            _turn = Enumerable.Range(0, 4).First(s => _hand[s].Contains(TwoC)); _lead = _turn;
            Prompt();
        }
        void Prompt() { Status = _turn == Me ? (_trick.Count == 0 ? (Tricks == 0 ? "Lead the two of clubs" : "Your lead") : $"Your turn · follow {SuitName(Suit(_trick[0].c))} if you can") : Name(_turn) + "'s turn"; }
        static string SuitName(int s) => new[] { "clubs", "diamonds", "hearts", "spades" }[s];
        public List<int> Legal(int s)
        {
            var h = _hand[s];
            if (_trick.Count == 0) {
                if (Tricks == 0) return h.Contains(TwoC) ? new List<int> { TwoC } : h.ToList();
                var nonH = h.Where(c => Suit(c) != 2).ToList();
                return Broken || nonH.Count == 0 ? h.ToList() : nonH;
            }
            int led = Suit(_trick[0].c); var follow = h.Where(c => Suit(c) == led).ToList();
            if (follow.Count > 0) return follow;
            if (Tricks == 0) { var clean = h.Where(c => Suit(c) != 2 && c != QS).ToList(); if (clean.Count > 0) return clean; }
            return h.ToList();
        }
        void PlayCard(int s, int c)
        {
            if (s != _turn || Passing || !Legal(s).Contains(c)) return;
            StartCoroutine(PlayCo(s, c));
        }
        IEnumerator PlayCo(int s, int c)
        {
            Busy++;
            _hand[s].Remove(c); _trick.Add((s, c)); _history.Add(c);
            if (Suit(c) == 2 && !Broken) { Broken = true; if (Tricks > 0 || _trick.Count > 1) Say("Hearts are broken"); }
            if (c == QS) { Say($"{Name(s)} plays the queen of spades"); if (s != Me) Flash("Queen of spades!", false); }
            var cd = _cd[c];
            yield return Send(cd, OnTable(PlayPos(s), _trick.Count), Face(Quaternion.Euler(0, (s - Me) * 7f + R(9) - 4, 0) * Vector3.forward, true), 0.26f, 0.04f);
            Sfx.At("place", PlayPos(s), 0.5f);
            Lay(s, 0.18f);
            if (_trick.Count < 4) { _turn = (s + 1) % 4; Busy--; Prompt(); yield break; }
            int led = Suit(_trick[0].c);
            var win = _trick.Where(t => Suit(t.c) == led).OrderByDescending(t => Rank(t.c)).First().s;
            int pts = _trick.Sum(t => Points(t.c));
            Taken[win] += pts; Tricks++;
            Status = pts > 0 ? $"{Takes(win)} {pts} point{(pts == 1 ? "" : "s")}" : $"{Takes(win)} the trick";
            if (pts > 0) Say(Status);
            yield return new WaitForSeconds(0.75f / Mathf.Max(0.5f, Speed));
            foreach (var t in _trick) StartCoroutine(Send(_cd[t.c], OnTable(PilePos(win), _pn[win]++), Face(-Inward(win), false), 0.3f, 0.03f));
            yield return new WaitForSeconds(0.35f / Mathf.Max(0.5f, Speed));
            _trick.Clear();
            Busy--;
            if (Tricks == 13) { StartCoroutine(EndHand()); yield break; }
            _turn = win; _lead = win; Prompt();
        }
        public static int Points(int c) => c == QS ? 13 : Suit(c) == 2 ? 1 : 0;
        IEnumerator EndHand()
        {
            Busy++;
            int moon = Enumerable.Range(0, 4).Where(s => Taken[s] == 26).DefaultIfEmpty(-1).First();
            if (moon >= 0) { Say($"{Name(moon)} shot the moon!"); Flash(moon == Me ? "You shot the moon!" : Name(moon) + " shot the moon", moon == Me); for (int s = 0; s < 4; s++) Taken[s] = s == moon ? 0 : 26; }
            for (int s = 0; s < 4; s++) Total[s] += Taken[s];
            HandScores.AddRange(Taken);
            Say($"Hand {HandNo}: " + string.Join(", ", Enumerable.Range(0, 4).Select(s => $"{Name(s)} {Taken[s]}")));
            if (moon < 0) Flash(Taken[Me] == 0 ? "Clean hand!" : $"You took {Taken[Me]}", Taken[Me] == 0);
            yield return new WaitForSeconds(2.2f / Mathf.Max(0.5f, Speed));
            Busy--;
            if (Total.Max() >= Goal) {
                int low = Total.Min(); var best = Enumerable.Range(0, 4).Where(s => Total[s] == low).ToList();
                if (best.Count > 1) Say("A tie at the bottom: the first in seat order takes it");
                Win(best[0]); yield break;
            }
            StartCoroutine(NewHand());
        }

        // ---------- bots ----------
        int BotCard(int s)
        {
            var legal = Legal(s);
            if (legal.Count == 1) return legal[0];
            bool qsOut = !_history.Contains(QS) && !_hand[s].Contains(QS);
            if (_trick.Count == 0) {
                /* lead low from the suit you hold least of, never spades high while the queen is out */
                var safe = legal.Where(c => !(Suit(c) == 3 && Rank(c) >= 12 && qsOut) && c != QS).ToList(); if (safe.Count == 0) safe = legal;
                if (qsOut && safe.Any(c => Suit(c) == 3 && Rank(c) < 12) && R(2) == 0) return safe.Where(c => Suit(c) == 3 && Rank(c) < 12).OrderBy(Rank).First();
                return safe.OrderBy(c => _hand[s].Count(x => Suit(x) == Suit(c)) * 3 + Rank(c)).First();
            }
            int led = Suit(_trick[0].c); int high = _trick.Where(t => Suit(t.c) == led).Max(t => Rank(t.c));
            bool last = _trick.Count == 3; int pts = _trick.Sum(t => Points(t.c));
            if (Suit(legal[0]) == led) {
                var under = legal.Where(c => Rank(c) < high).ToList();
                if (led == 3 && legal.Contains(QS) && high > 12) return QS;     /* a king or ace is out: drop the queen on it */
                if (under.Count > 0) return under.OrderByDescending(Rank).First();
                if (last && pts == 0) return legal.Where(c => c != QS).DefaultIfEmpty(legal[0]).OrderByDescending(Rank).First();
                return legal.Where(c => c != QS).DefaultIfEmpty(legal[0]).OrderBy(Rank).First();
            }
            if (legal.Contains(QS)) return QS;
            var sp = legal.Where(c => Suit(c) == 3 && Rank(c) > 12 && qsOut).ToList(); if (sp.Count > 0) return sp.OrderByDescending(Rank).First();
            var hearts = legal.Where(c => Suit(c) == 2).ToList(); if (hearts.Count > 0) return hearts.OrderByDescending(Rank).First();
            return legal.OrderByDescending(Rank).First();
        }
        protected override void BotStep(int s) { if (!Passing && s == _turn) PlayCard(s, BotCard(s)); }
        protected override void Update()
        {
            if (Passing && AutoMe && Busy == 0 && !_passed[Me]) { _pick.Clear(); foreach (int c in BotPass(Me)) _pick.Add(c); DoPass(); return; }
            base.Update();
        }
        protected override void MyActs()
        {
            if (Passing) { Add(_pick.Count == 3 ? $"Pass {PassName[PassDir]}" : $"Pick {3 - _pick.Count} more", DoPass, true, _pick.Count == 3); Add("Suggest", () => { _pick.Clear(); foreach (int c in BotPass(Me)) _pick.Add(c); Lay(Me, 0.15f); }); return; }
            Add("Auto play", () => PlayCard(Me, BotCard(Me)));
        }
        public override void Pick(GameObject go)
        {
            if (!go.name.StartsWith("Card ") || Busy > 0) return;
            int c = int.Parse(go.name.Substring(5));
            if (!_hand[Me].Contains(c)) return;
            if (Passing && !_passed[Me]) {
                if (_pick.Contains(c)) _pick.Remove(c); else if (_pick.Count < 3) _pick.Add(c);
                Sfx.Ui("click"); Lay(Me, 0.12f); Status = _pick.Count == 3 ? $"Press pass to send them {PassName[PassDir]}" : $"Pick {3 - _pick.Count} more to pass {PassName[PassDir]}"; return;
            }
            if (MyTurn) { if (Legal(Me).Contains(c)) PlayCard(Me, c); else { Flash(_trick.Count > 0 ? "Follow suit" : Tricks == 0 ? "Lead the two of clubs" : "Hearts aren't broken yet", false); Sfx.Ui("bad"); } }
        }
        public override string Score(int s) => $"{Total[s]} pts" + (Taken[s] > 0 ? $" · +{Taken[s]}" : "");
        public bool IsLegalForMe(int c) => MyTurn && Legal(Me).Contains(c);
        public IReadOnlyList<int> MyHand => _hand[Me];
    }
}
