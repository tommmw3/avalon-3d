using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Avalon.Core;
using UnityEngine;

namespace Avalon.Game
{
    /// Word Trail on the same table: teams of two race their animal pawns along a 36-tile trail. In each 60 second round
    /// one partner explains words without saying them and the other guesses; every word guessed is a step forward, every
    /// skip a step back. Partners sit across the table (team t = seats t and t + T). The explainer swaps every turn.
    public class WordTable : MonoBehaviour
    {
        public static WordTable I;
        public enum Phase { Intro, Ready, Play, Summary, Move, Over }
        public enum Role { Watch, Explain, Guess, Party }
        public class Entry { public string W; public string[] Clues; public HashSet<string> Keys; }

        public const int Tiles = 36, Finish = 35;
        public static readonly int[] Stars = { 5, 13, 22, 29 }, Dice = { 8, 17, 26 }, Mud = { 11, 20, 31 };
        public static readonly string[] TeamName = { "Red", "Blue", "Cream", "Orange" };
        static readonly string[] Pawns = { "horse", "cow", "lamb", "deer" };

        public int N, T, Me = 0; public bool Party;
        public int Team; public Phase Ph = Phase.Intro; public float PhT;
        public float RoundLen = 60f, BotRound = 24f, Ends;
        public int[] Pos; int[] _exp; public int Winner = -1, LastSteps, Rounds;
        public Entry Cur; public readonly List<(string w, bool ok)> Done = new();
        public readonly List<string> Heard = new();
        public readonly Dictionary<int, (string text, float until)> Shouts = new();
        public string Flash = "", Special = ""; bool _special; public float FlashT = -10f; public bool FlashGood;
        public int Streak; public bool Fast;
        List<Entry> _bank; readonly List<int> _deck = new(); int _deckAt; System.Random _rng;

        public int Explainer => Team + _exp[Team] * T;
        public int Guesser => Team + (1 - _exp[Team]) * T;
        public int TeamOf(int seat) => seat % T;
        public Role MyRole => Party ? Role.Party : Team != TeamOf(Me) ? Role.Watch : Explainer == Me ? Role.Explain : Role.Guess;
        public float Left => Mathf.Max(0f, Ends - Time.time);
        public int Got => Done.Count(d => d.ok);
        public int Net => Got - Done.Count(d => !d.ok);
        public string Who(int seat) => seat == Me && !Party ? "You" : GameController.NameOf(seat);
        public string TeamLabel(int t) => TeamName[t] + " team";
        public string Pair(int t) => Party ? $"{GameController.NameOf(t)} & {GameController.NameOf(t + T)}" : t == TeamOf(Me) ? $"You & {GameController.NameOf(t + T)}" : $"{GameController.NameOf(t)} & {GameController.NameOf(t + T)}";

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; if (SeatedBots.I != null) SeatedBots.I.Rebuild(); }

        public void Begin(int players, bool party, int seed, Transform root)
        {
            I = this; N = Mathf.Clamp(players / 2 * 2, 4, 8); T = N / 2; Party = party; _rng = new System.Random(seed);
            Pos = new int[T]; _exp = new int[T];
            for (int t = 0; t < T; t++) _exp[t] = _rng.Next(2);
            if (!party) _exp[0] = 1;   /* your first turn: your partner explains to you, the easy way in */
            Team = 0;
            _bank = WordBank.Raw.Select(Parse).Where(e => e != null).ToList();
            for (int i = 0; i < _bank.Count; i++) _deck.Add(i);
            Shuffle();
            float depth = SeatedBots.TopZ1 - SeatedBots.NearZ;
            Pz = Mathf.Min(0.165f, Mathf.Min((depth * 0.90f - 0.10f) / 6.9f, (SeatedBots.TopX * 1.4f - 0.12f) / 6f));
            Pz *= 0.86f; P = Pz; Pz *= 1.12f;
            C = new Vector3(0f, 0f, (SeatedBots.NearZ + SeatedBots.TopZ1) * 0.5f + 0.03f);
            BuildBoard();
            var gl = Camera.main != null ? Camera.main.GetComponent<Glow>() : null;
            if (gl != null) { gl.Threshold = 1.7f; gl.Intensity = 0.3f; }
            Ph = Phase.Intro; PhT = Time.time;
        }

        static readonly HashSet<string> Stop = new() { "the", "a", "an", "it", "its", "is", "you", "your", "and", "of", "to", "in", "on", "at", "with", "for",
            "that", "this", "has", "have", "can", "are", "like", "very", "thing", "something", "what", "when", "where", "who", "do", "does", "be", "or", "from",
            "they", "them", "there", "one", "some", "but", "not", "no", "yes", "so", "if", "by", "as", "out", "up", "get", "go", "use", "used", "make", "lot" };
        static Entry Parse(string raw)
        {
            var p = raw.Split('|'); if (p.Length < 3) return null;
            var e = new Entry { W = p[0].Trim(), Clues = p[1].Split(';').Select(s => s.Trim()).ToArray(), Keys = new HashSet<string>() };
            foreach (var k in Tokens(p[2])) e.Keys.Add(k);
            foreach (var c in e.Clues) foreach (var k in Tokens(c)) e.Keys.Add(k);
            return e;
        }
        public static List<string> Tokens(string s) =>
            Regex.Split((s ?? "").ToLowerInvariant(), "[^a-z]+").Where(x => x.Length > 1 && !Stop.Contains(x)).Select(Stem).ToList();
        static string Stem(string x) => x.Length > 4 && x.EndsWith("es") && !x.EndsWith("ses") ? x.Substring(0, x.Length - 2) : x.Length > 3 && x.EndsWith("s") && !x.EndsWith("ss") ? x.Substring(0, x.Length - 1) : x;

        public static string Norm(string s)
        {
            var sb = new StringBuilder(); foreach (char ch in (s ?? "").ToLowerInvariant()) if ((ch >= 'a' && ch <= 'z') || ch == ' ') sb.Append(ch);
            var r = Regex.Replace(sb.ToString(), " +", " ").Trim();
            foreach (var a in new[] { "a ", "an ", "the ", "its ", "it is " }) if (r.StartsWith(a)) r = r.Substring(a.Length);
            return r;
        }
        public static int Lev(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++) for (int j = 1; j <= b.Length; j++)
                d[i, j] = Mathf.Min(Mathf.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[a.Length, b.Length];
        }
        /// your typed guess against the word: case, "a"/"the", plurals and one typo in a longer word all count
        public static bool Match(string guess, string word)
        {
            string g = Norm(guess).Replace(" ", ""), w = Norm(word).Replace(" ", "");
            if (g.Length == 0) return false;
            if (g == w || g == w + "s" || g == w + "es" || w == g + "s") return true;
            return w.Length >= 5 && Lev(g, w) <= 1;
        }
        bool SaysWord(string clue)
        {
            var low = Norm(clue); var parts = Norm(Cur.W).Split(' ');
            if (low.Replace(" ", "").Contains(Norm(Cur.W).Replace(" ", "")) && Cur.W.Length >= 3) return true;
            foreach (var tok in Regex.Split(low, "[^a-z]+")) {
                if (tok.Length < 3) continue;
                foreach (var part in parts) {
                    if (part.Length < 3) continue;
                    if (tok == part || tok == part + "s" || tok == part + "es") return true;
                    if (part.Length >= 4 && tok.StartsWith(part)) return true;
                    if (tok.Length >= 4 && part.StartsWith(tok) && tok.Length >= part.Length - 1) return true;
                }
            }
            return false;
        }
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);
        float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        T1 Pick<T1>(IList<T1> l) => l[_rng.Next(l.Count)];
        void Shuffle() { for (int i = _deck.Count - 1; i > 0; i--) { int j = _rng.Next(i + 1); (_deck[i], _deck[j]) = (_deck[j], _deck[i]); } _deckAt = 0; }

        public void Shout(int seat, string s, float secs = 2.6f)
        {
            if (seat == Me && !Party) return;
            Shouts[seat] = (s, Time.time + secs);
            if (SeatedBots.I != null) SeatedBots.I.Shout(seat);
        }
        void Say(string s, bool good) { Flash = s; FlashGood = good; FlashT = Time.time; }

        // ------------------------------------------------------------ the flow of a turn
        void SetPhase(Phase p) { Ph = p; PhT = Time.time; }

        void BeginRound()
        {
            Done.Clear(); Heard.Clear(); Streak = 0; Fast = false; Special = "";
            SetPhase(Phase.Ready);
            Sfx.Ui(MyRole == Role.Watch ? "turn" : "you", 0.8f);
        }
        /// the Start button (or the computer team's own start)
        public void StartRound()
        {
            if (Ph != Phase.Ready) return;
            SetPhase(Phase.Play); Rounds++;
            Ends = Time.time + (MyRole == Role.Watch ? BotRound : RoundLen);
            _tick = 99; NextWord();
            Sfx.Ui("shuffle", 0.9f);
        }
        void NextWord()
        {
            if (_deckAt >= _deck.Count) Shuffle();
            Cur = _bank[_deck[_deckAt++]];
            Heard.Clear(); _clueStep = 0; _clueNext = Time.time + 0.7f; _hits = 0; _pending = false; _wrong = 0;
            _simStep = 0; _simNext = Time.time + R(0.7f, 1.3f);
        }
        void Score(bool ok)
        {
            Done.Add((Cur.W, ok));
            if (ok) { Streak++; Sfx.Ui("good", 0.8f); Say(Streak >= 3 ? $"{Cap(Cur.W)}! {Streak} in a row" : $"{Cap(Cur.W)}: +1", true); }
            else { Streak = 0; Sfx.Ui("bad", 0.6f); Say($"{Cap(Cur.W)}: skipped, −1", false); }
            NextWord();
        }
        void EndRound()
        {
            if (Ph != Phase.Play) return;
            SetPhase(Phase.Summary);
            Sfx.Sting(Net > 0 ? "turn" : "fail", 0.8f);
        }
        /// the Continue button on the round summary
        public void Continue()
        {
            if (Ph == Phase.Summary) {
                LastSteps = Net; SetPhase(Phase.Move); _special = false;
                MovePawn(Team, LastSteps);
                if (LastSteps <= 0) _special = true;
            }
        }
        void AfterMove()
        {
            int t = Team;
            if (Pos[t] >= Finish) { Winner = t; SetPhase(Phase.Over); Sfx.Sting(Party || t == TeamOf(Me) ? "good" : "fail", 1f); return; }
            if (!_special) {
                _special = true; int p = Pos[t];
                if (Stars.Contains(p)) { Special = "Star tile: 2 more steps!"; Sfx.Ui("good"); MovePawn(t, 2); return; }
                if (Dice.Contains(p)) { int d = 1 + _rng.Next(3); Special = $"Dice tile: rolled a {d}, forward {d}"; Sfx.Ui("chip"); MovePawn(t, d); return; }
                if (Mud.Contains(p)) { Special = "Back 2 tile: slip back 2 steps"; Sfx.Ui("bad"); MovePawn(t, -2); return; }
            }
            _exp[Team] ^= 1; Team = (Team + 1) % T;
            BeginRound();
        }
        /// Skip ahead: a computer team's round is played out at once, the pawn hops fast
        public void SkipAhead()
        {
            Fast = true;
            if (Ph == Phase.Ready && MyRole == Role.Watch) StartRound();
            if (Ph == Phase.Play && MyRole == Role.Watch) {
                int n = Mathf.RoundToInt(Left / 3.6f);
                for (int i = 0; i < n; i++) Done.Add((Cur.W, _rng.NextDouble() < 0.72)); NextWord();
                Ends = Time.time; EndRound();
            }
            if (Ph == Phase.Summary && MyRole == Role.Watch) Continue();
        }

        int _tick = 99;
        void Update()
        {
            if (Pos == null) return;
            float dt = Time.deltaTime;
            HopTick(dt);
            switch (Ph) {
                case Phase.Intro: if (Time.time - PhT > 2.6f) BeginRound(); break;
                case Phase.Ready:
                    if (MyRole == Role.Watch && Time.time - PhT > (Fast ? 0.2f : 1.8f)) StartRound();
                    break;
                case Phase.Play:
                    int sec = Mathf.CeilToInt(Left);
                    if (sec != _tick) { _tick = sec; if (sec <= 5 && sec > 0) Sfx.Ui("click", 0.9f, 0f); }
                    if (Left <= 0f) { EndRound(); break; }
                    if (MyRole == Role.Watch) SimTick();
                    else if (MyRole == Role.Guess) ClueTick();
                    else if (MyRole == Role.Explain) AnswerTick();
                    break;
                case Phase.Summary:
                    if (Time.time - PhT > (MyRole == Role.Watch ? (Fast ? 0.6f : 3.2f) : 9f)) Continue();
                    break;
                case Phase.Move:
                    if (!Hopping && Time.time - PhT > 0.4f) AfterMove();
                    break;
            }
        }

        // a computer team playing: the explainer says a clue, the guesser answers
        float _simNext; int _simStep, _wrong;
        void SimTick()
        {
            if (Time.time < _simNext) return;
            int ex = Explainer, gu = Guesser;
            if (_simStep == 0) { Shout(ex, Cur.Clues[_rng.Next(Cur.Clues.Length)], 2.4f); _simStep = 1; _simNext = Time.time + R(1.0f, 1.9f); return; }
            double p = _rng.NextDouble();
            if (p < 0.66 - _wrong * 0.12) { Shout(gu, Cap(Cur.W) + "!", 1.8f); Done.Add((Cur.W, true)); Sfx.Ui("good", 0.35f); NextWord(); }
            else if (_wrong >= 1 && p > 0.82) { Shout(ex, "Pass!", 1.6f); Done.Add((Cur.W, false)); Sfx.Ui("bad", 0.3f); NextWord(); }
            else { Shout(gu, Cap(OtherWord(null)) + "?", 1.6f); _wrong++; _simStep = 0; _simNext = Time.time + R(0.7f, 1.3f); return; }
            _simNext = Time.time + R(0.8f, 1.5f);
        }

        // your partner explains to you: a clue every few seconds, then letter hints, then a pass
        float _clueNext; int _clueStep;
        void ClueTick()
        {
            if (Time.time < _clueNext) return;
            string w = Cur.W, s;
            var words = w.Split(' ');
            if (_clueStep < Cur.Clues.Length) s = Cur.Clues[_clueStep];
            else if (_clueStep == Cur.Clues.Length) s = words.Length > 1 ? $"Two words: {words[0].Length} and {words[1].Length} letters" : $"{w.Length} letters";
            else if (_clueStep == Cur.Clues.Length + 1) s = $"It starts with \"{char.ToUpper(w[0])}\"";
            else if (_clueStep == Cur.Clues.Length + 2) s = $"\"{w.Substring(0, Mathf.Min(2, w.Length)).ToUpper()}...\"";
            else { Shout(Explainer, "Let's pass this one", 1.8f); Score(false); return; }
            Heard.Add(s); Shout(Explainer, s, 4.2f); _clueStep++; _clueNext = Time.time + (_clueStep <= Cur.Clues.Length ? 4.6f : 5.2f);
        }
        public void SubmitGuess(string g)
        {
            if (Ph != Phase.Play || (MyRole != Role.Guess)) return;
            if (string.IsNullOrWhiteSpace(g)) return;
            if (Match(g, Cur.W)) { Shout(Explainer, Pick(new[] { "Yes!", "That's it!", "Correct!", "Yes, next!" }), 1.4f); Score(true); return; }
            string gn = Norm(g).Replace(" ", ""), wn = Norm(Cur.W).Replace(" ", "");
            bool close = wn.Length >= 4 && Lev(gn, wn) <= 2;
            Shout(Explainer, close ? "So close!" : Pick(new[] { "No", "Nope", "Not quite", "Keep going", "Think again" }), 1.6f);
            Say(close ? "So close!" : $"Not \"{g.Trim()}\"", false); Sfx.Ui("bad", 0.35f);
        }

        // you explain to your partner: it thinks, then guesses the word if your clues touch it
        bool _pending; float _answerAt; int _hits;
        public void SubmitClue(string clue)
        {
            if (Ph != Phase.Play || MyRole != Role.Explain || string.IsNullOrWhiteSpace(clue)) return;
            if (SaysWord(clue)) { Say("You said the word! That's a skip", false); Shout(Guesser, "Hey, no saying it!", 1.6f); Score(false); return; }
            Heard.Add(clue.Trim());
            var tok = Tokens(clue); _lastTok = tok;
            _hits += tok.Count(k => Cur.Keys.Contains(k));
            _pending = true; _answerAt = Time.time + R(0.9f, 1.7f);
            Shout(Guesser, Pick(new[] { "Hmm...", "Wait...", "Let me think", "Ooh..." }), 1.0f);
        }
        List<string> _lastTok = new();
        void AnswerTick()
        {
            if (!_pending || Time.time < _answerAt) return;
            _pending = false;
            float p = _hits == 0 ? 0.05f : Mathf.Min(0.94f, 0.40f + 0.22f * _hits);
            if (_rng.NextDouble() < p) { Shout(Guesser, Cap(Cur.W) + "!", 1.8f); Score(true); return; }
            var other = OtherWord(_lastTok);
            if (other != null) { Shout(Guesser, Cap(other) + "?", 2.2f); Heard.Add($"→ {Cap(other)}?"); }
            else { var s = Pick(new[] { "No idea... say more!", "Hmm, give me another clue", "I'm lost!" }); Shout(Guesser, s, 2.2f); Heard.Add("→ " + s); }
        }
        /// a wrong guess: the word whose keywords fit the clues best, or any word
        string OtherWord(List<string> tok)
        {
            if (tok != null && tok.Count > 0) {
                var best = _bank.Where(e => e != Cur && !Done.Any(d => d.w == e.W)).Select(e => (e, s: tok.Count(k => e.Keys.Contains(k)))).Where(x => x.s > 0).ToList();
                if (best.Count > 0) { int m = best.Max(x => x.s); return Pick(best.Where(x => x.s == m).Select(x => x.e.W).ToList()); }
                return null;
            }
            Entry o; do o = _bank[_rng.Next(_bank.Count)]; while (o == Cur);
            return o.W;
        }
        /// Party mode buttons and your Skip
        public void GotIt() { if (Ph == Phase.Play && MyRole == Role.Party) Score(true); }
        public void Skip() { if (Ph == Phase.Play && MyRole != Role.Watch) { if (MyRole == Role.Guess) Shout(Explainer, "OK, next one", 1.2f); Score(false); } }

        // ------------------------------------------------------------ the board
        Vector3 C; float P, Pz;
        Transform _board;
        Transform[] _pawn; Animation[] _pawnA; string[] _walk, _idle; Vector3[] _at;
        readonly List<Vector3>[] _hops = { new(), new(), new(), new() };
        float[] _hopU; Vector3[] _hopFrom;
        public bool Hopping => _hops.Any(h => h.Count > 0);
        public float TileTop => 0.040f;
        public Vector3 TileAt(int i)
        {
            i = Mathf.Clamp(i, 0, Finish);
            int r = i / 6, c = i % 6; if (r % 2 == 1) c = 5 - c;
            return C + new Vector3((c - 2.5f) * P, 0f, (r - 2.5f) * Pz);
        }
        public Vector3 BoardCentre => C;
        Vector3 Slot(int t, int tile)
        {
            var at = TileAt(tile); int k = 0, n = 0;
            for (int o = 0; o < T; o++) if (Pos[o] == tile) { if (o < t) k++; n++; }
            if (n <= 1) return at + Vector3.up * TileTop;
            var off = new[] { new Vector2(-1, 1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, -1) }[k] * P * 0.22f;
            return at + new Vector3(off.x, TileTop, off.y);
        }
        void MovePawn(int t, int steps)
        {
            int from = Pos[t], to = Mathf.Clamp(from + steps, 0, Finish);
            Pos[t] = to;
            int dir = to > from ? 1 : -1;
            for (int i = from + dir; dir > 0 ? i <= to : i >= to; i += dir) _hops[t].Add(TileAt(i) + Vector3.up * TileTop);
            if (_hops[t].Count > 0) { _hops[t][_hops[t].Count - 1] = Slot(t, to); _hopU[t] = 0f; _hopFrom[t] = _pawn[t].position; }
        }
        void HopTick(float dt)
        {
            if (_pawn == null) return;
            for (int t = 0; t < T; t++) {
                var p = _pawn[t]; if (p == null) continue;
                if (_hops[t].Count == 0) {
                    var want = Slot(t, Pos[t]);
                    p.position = Vector3.Lerp(p.position, want, 1f - Mathf.Exp(-8f * dt));
                    Play(t, false); continue;
                }
                Play(t, true);
                float hopT = Fast ? 0.12f : 0.30f;
                _hopU[t] += dt / hopT;
                var to = _hops[t][0];
                var flat = to - _hopFrom[t]; flat.y = 0f;
                if (flat.sqrMagnitude > 1e-6f) p.rotation = Quaternion.Slerp(p.rotation, Quaternion.LookRotation(flat), 1f - Mathf.Exp(-14f * dt));
                float u = Mathf.Clamp01(_hopU[t]);
                p.position = Vector3.Lerp(_hopFrom[t], to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * P * 0.32f;
                if (u >= 1f) {
                    Sfx.At("place", to, 0.55f);
                    _hops[t].RemoveAt(0); _hopFrom[t] = to; _hopU[t] = 0f;
                }
            }
        }
        void Play(int t, bool walk)
        {
            var a = _pawnA[t]; if (!a) return;
            var c = walk ? _walk[t] : _idle[t]; if (c == null) return;
            if (!a.IsPlaying(c)) a.CrossFade(c, 0.2f);
        }

        void BuildBoard()
        {
            _board = new GameObject("WordBoard").transform; _board.SetParent(transform, false);
            float w = 6 * P + 0.07f, d = 5 * Pz + P + 0.07f;
            var wood = Resources.Load<Texture2D>("Box/wood_diff");
            /* a wooden tray, a green baize mat inside it, the trail of picture tiles on the mat */
            Box("Frame", w + 0.09f, d + 0.09f, 0.026f, IsleTable.Lit(new Color(0.80f, 0.60f, 0.40f), 0.28f, wood), C, 0.010f);
            Box("Mat", w, d, 0.030f, IsleTable.Lit(new Color(0.25f, 0.45f, 0.28f), 0.04f, Felt()), C, 0.002f);
            var tile = IsleTable.Prism(4, P * 0.45f * 1.41421f, TileTop, 45f, 0.005f);
            var edge = IsleTable.Lit(new Color(0.42f, 0.30f, 0.20f), 0.2f, null);
            for (int i = 0; i < Tiles; i++) {
                var tex = Resources.Load<Texture2D>("Words/tile_" + i);
                var m = IsleTable.Lit(Color.white, 0.22f, tex);
                var go = MeshObj("Tile " + i, tile, m, TileAt(i), 0f);
                /* a darker base under each tile so the trail reads as raised pieces */
                var b = MeshObj("Base " + i, IsleTable.Prism(4, P * 0.47f * 1.41421f, TileTop - 0.004f, 45f, 0.002f), edge, TileAt(i), 0f);
                b.transform.SetParent(go.transform, true);
            }
            /* footprints along each turn between rows */
            var dot = IsleTable.Prism(12, P * 0.045f, 0.034f, 0f, 0.002f); var dm = IsleTable.Lit(new Color(0.92f, 0.86f, 0.70f), 0.1f, null);
            for (int r = 0; r < 5; r++) {
                var a = TileAt(r * 6 + 5); var b = TileAt(r * 6 + 6);
                for (int k = 1; k <= 2; k++) MeshObj("Dot", dot, dm, Vector3.Lerp(a, b, k / 3f), 0f);
            }
            /* a little scenery in the strips between the rows: trees, rocks and wheat from the island set */
            var props = new[] { "pine", "rocks", "wheat", "pine" };
            for (int r = 0; r < 5; r++) for (int c = 0; c < 5; c++) {
                if (_rng.NextDouble() < 0.35) continue;
                float x = (c - 2f) * P + R(-0.25f, 0.25f) * P, z = (r - 2f) * Pz;
                var id = props[_rng.Next(props.Length)];
                var pr = WordModel(id, id == "pine" ? P * 0.34f : P * 0.20f, _board);
                pr.position = C + new Vector3(x, 0.030f, z); pr.rotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
            }
            /* the card deck beside the board */
            var back = IsleTable.Lit(Color.white, 0.15f, Resources.Load<Texture2D>("Words/card_back"));
            var sideM = IsleTable.Lit(new Color(0.95f, 0.92f, 0.84f), 0.1f, null);
            var deckAt = C + new Vector3(w * 0.5f + 0.17f, 0f, -0.05f);
            for (int k = 0; k < 9; k++) {
                var cgo = Box("Card", 0.075f, 0.11f, 0.0032f, k == 8 ? back : sideM, deckAt + new Vector3(R(-0.003f, 0.003f), k * 0.0032f, R(-0.003f, 0.003f)), 0.0008f);
                cgo.transform.rotation = Quaternion.Euler(0f, 8f + R(-3f, 3f), 0f);
            }
            /* the pawns: a farm animal per team on a disc in the team's colour */
            _pawn = new Transform[T]; _pawnA = new Animation[T]; _walk = new string[T]; _idle = new string[T]; _hopU = new float[T]; _hopFrom = new Vector3[T];
            var disc = IsleTable.Prism(24, P * 0.24f, 0.012f, 0f, 0.003f);
            for (int t = 0; t < T; t++) {
                var root = new GameObject("Pawn " + TeamName[t]).transform; root.SetParent(_board, false);
                MeshObj("Disc", disc, IsleTable.Lit(IsleTable.PColor[t] * 0.92f, 0.45f, null), Vector3.zero, 0f).transform.SetParent(root, false);
                var an = WordModel(Pawns[t], P * 0.80f, root); an.localPosition = new Vector3(0f, 0.012f, 0f);
                _pawnA[t] = an.GetComponentInChildren<Animation>();
                int tt = t;
                if (_pawnA[t]) IsleTable.Clips(_pawnA[t], n => {
                    var s = n.Contains("|") ? n.Substring(n.LastIndexOf('|') + 1) : n;
                    if (_walk[tt] == null && (s == "Jump" || s == "Jump_Loop")) _walk[tt] = n;
                    if (s == "Walk" || s == "Gallop") _walk[tt] ??= n;
                    if (s == "Idle" || (_idle[tt] == null && s.StartsWith("Idle"))) _idle[tt] = n;
                });
                root.position = Slot(t, 0); root.rotation = Quaternion.Euler(0f, 90f, 0f);
                _pawn[t] = root;
            }
            /* the board, not the scene's probes, lights these pieces */
            foreach (var r in _board.GetComponentsInChildren<Renderer>(true)) { r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; }
        }
        static Texture2D _felt;
        static Texture2D Felt()
        {
            if (_felt != null) return _felt;
            int n = 128; _felt = new Texture2D(n, n, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, name = "felt" };
            var px = new Color[n * n]; var rr = new System.Random(7);
            for (int i = 0; i < px.Length; i++) { float v = 0.86f + (float)rr.NextDouble() * 0.14f; px[i] = new Color(v, v, v); }
            _felt.SetPixels(px); _felt.Apply(); return _felt;
        }
        GameObject MeshObj(string name, Mesh mesh, Material mat, Vector3 at, float yaw)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_board, false); go.transform.position = at; go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.GetComponent<MeshFilter>().sharedMesh = mesh; var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true;
            return go;
        }
        GameObject Box(string name, float sx, float sz, float h, Material mat, Vector3 at, float bevel)
        {
            /* a square prism stretched to the box's size */
            var go = MeshObj(name, IsleTable.Prism(4, 0.5f * 1.41421f, 1f, 45f, Mathf.Min(0.2f, bevel / Mathf.Max(0.001f, h))), mat, at, 0f);
            go.transform.localScale = new Vector3(sx, h, sz);
            return go;
        }
        static readonly Dictionary<Material, Material> _wm = new();
        /// the island's trick against black faces: rebuild glTF materials on Avalon/IsleLit with the same picture and colour
        static Material WMatte(Material src)
        {
            if (_wm.TryGetValue(src, out var m) && m != null) return m;
            if (src.shader == null || !(src.shader.name.StartsWith("glTF") || src.shader.name.StartsWith("Standard")) || src.renderQueue >= 3000) return _wm[src] = src;
            m = new Material(IsleTable.IsleShader) { name = src.name + " (word)" };
            Texture tx = src.HasProperty("baseColorTexture") ? src.GetTexture("baseColorTexture") : (src.HasProperty("_MainTex") ? src.mainTexture : null);
            if (tx) m.mainTexture = tx;
            var bc = src.HasProperty("baseColorFactor") ? src.GetColor("baseColorFactor") : (src.HasProperty("_Color") ? src.color : Color.white);
            var cc = bc * 0.86f; cc.a = 1f; m.color = cc;
            m.SetFloat("_Metallic", 0f); m.SetFloat("_Glossiness", 0.2f);
            if (src.renderQueue >= 2400 || src.IsKeywordEnabled("_ALPHATEST_ON")) {
                m.SetFloat("_Mode", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON"); m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = 2450;
            }
            return _wm[src] = m;
        }
        static readonly Dictionary<string, GameObject> _pf = new();
        Transform WordModel(string id, float size, Transform parent)
        {
            if (!_pf.TryGetValue(id, out var pf) || pf == null) _pf[id] = pf = Resources.Load<GameObject>("Isle/" + id);
            var holder = new GameObject(id).transform; holder.SetParent(parent, false);
            if (pf == null) return holder;
            var inner = new GameObject("m").transform; inner.SetParent(holder, false);
            var go = Instantiate(pf, inner, false);
            var rs = go.GetComponentsInChildren<Renderer>(false); if (rs.Length == 0) return holder;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float ls = Mathf.Max(1e-5f, holder.lossyScale.x);
            float big = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) / ls; if (big < 1e-6f) return holder;
            inner.localScale = Vector3.one * (size / big);
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            inner.localPosition -= holder.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            foreach (var r in rs) {
                IsleTable.BakeTinyScale(r);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true;
                var sm = r.sharedMaterials;
                for (int i = 0; i < sm.Length; i++) if (sm[i] != null) sm[i] = WMatte(sm[i]);
                r.sharedMaterials = sm;
            }
            return holder;
        }
    }
}
