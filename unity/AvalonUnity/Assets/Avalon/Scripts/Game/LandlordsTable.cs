using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Avalon.Game
{
    /// Landlords: roll round a ring of 40 squares, buy streets, collect rent, build cottages and town halls.
    /// The last player still solvent wins; after 30 rounds the richest does.
    public class LandlordsTable : MiniTable
    {
        class Sq { public string Kind, Name; public int Price, Owner = -1, Houses; public GameObject Mark; public readonly List<GameObject> Builds = new(); }
        static readonly (string k, string n, int p)[] Defs = {
            ("go", "Start", 0), ("brown", "Mill Lane", 60), ("fortune", "Fortune", 0), ("brown", "Clay Road", 60), ("tax", "Income tax", 200),
            ("rail", "North Station", 200), ("sky", "Birch Avenue", 100), ("fortune", "Fortune", 0), ("sky", "Elm Street", 100), ("sky", "Oak Street", 120),
            ("jail", "Jail", 0), ("pink", "Rose Court", 140), ("util", "Power Works", 150), ("pink", "Lily Row", 140), ("pink", "Tulip Way", 160),
            ("rail", "East Station", 200), ("orange", "Harbor Road", 180), ("fortune", "Fortune", 0), ("orange", "Dock Street", 180), ("orange", "Pier Avenue", 200),
            ("rest", "Rest", 0), ("red", "Market Square", 220), ("fortune", "Fortune", 0), ("red", "Bell Street", 220), ("red", "Castle Hill", 240),
            ("rail", "South Station", 200), ("yellow", "Sun Plaza", 260), ("yellow", "Gold Lane", 260), ("util", "Water Works", 150), ("yellow", "Amber Road", 280),
            ("gojail", "Go to jail", 0), ("green", "Fern Park", 300), ("green", "Ivy Gardens", 300), ("fortune", "Fortune", 0), ("green", "Moss Avenue", 320),
            ("rail", "West Station", 200), ("fortune", "Fortune", 0), ("navy", "Crown Walk", 350), ("tax", "Luxury tax", 100), ("navy", "Kings Row", 400) };
        static readonly string[] Groups = { "brown", "sky", "pink", "orange", "red", "yellow", "green", "navy" };
        static readonly string[] GroupName = { "Brown", "Sky", "Pink", "Orange", "Red", "Yellow", "Green", "Navy" };
        static readonly string[] Animals = { "horse", "cow", "sheep", "hen", "deer", "stag" };
        static readonly string[] Cards = {
            "Advance to Start. Collect $200", "The bank pays you a dividend of $50", "Doctor's fee. Pay $50", "Go back three spaces",
            "Go straight to jail", "It's your birthday! Collect $10 from every player", "Street repairs: $25 per cottage, $100 per town hall",
            "Take a trip to Castle Hill", "Ride to the nearest station", "Tax refund. Collect $20", "You won a baking contest. Collect $100", "Pay school fees of $150" };

        Sq[] _sq; int[] _cash, _pos, _jail; bool[] _out; Transform[] _pawn; Transform[] _dice;
        int _turn, _phase, _doubles, _d1 = 1, _d2 = 1; bool _again; float _u, _top; List<int> _deck = new();
        const int MaxRounds = 30;
        public override int Current => Winner >= 0 ? -1 : _turn;

        protected override void Setup()
        {
            float L = Mathf.Min(AreaW, AreaD) * 0.98f; _u = L / 13f;
            _top = Tray(L, L, Color.white, Tex("landlords"));
            _sq = Defs.Select(d => new Sq { Kind = d.k, Name = d.n, Price = d.p }).ToArray();
            _cash = Enumerable.Repeat(1500, N).ToArray(); _pos = new int[N]; _jail = new int[N]; _out = new bool[N];
            _pawn = new Transform[N];
            for (int s = 0; s < N; s++) {
                var h = new GameObject("Pawn " + s).transform; h.SetParent(Board, false); h.position = PawnAt(0, s);
                MeshObj("Base", Disc(0.016f, 0.006f), Lit(Col(s), 0.5f), h.position, h);
                var m = Model(Animals[s % Animals.Length], 0.044f, h); m.localPosition = Vector3.up * 0.006f;
                h.rotation = Face(0); _pawn[s] = h;
            }
            _dice = new[] { Die(0.034f), Die(0.034f) };
            _dice[0].position = C + new Vector3(-0.05f, _top + 0.017f, -0.1f); _dice[1].position = C + new Vector3(0.05f, _top + 0.017f, -0.1f);
            Shuffle();
            Say("Everyone starts with $1500."); _turn = 0; StartTurn();
        }
        void Shuffle() { _deck = Enumerable.Range(0, Cards.Length).OrderBy(_ => R(1000)).ToList(); }

        // ---------- the board ----------
        Vector2 Local(int i)
        {
            int side = i / 10, k = i % 10;
            var v = k == 0 ? new Vector2(5.5f, -5.5f) : new Vector2(5f - k, -5.5f);
            for (int r = 0; r < side; r++) v = new Vector2(v.y, -v.x);
            return v;
        }
        Vector2 Inward(int i) { var v = new Vector2(0f, 1f); for (int r = 0; r < i / 10; r++) v = new Vector2(v.y, -v.x); return v; }
        Vector3 At(Vector2 l, float lift = 0f) => C + new Vector3(l.x * _u, _top + lift, l.y * _u);
        Vector3 PawnAt(int i, int s)
        {
            var l = Local(i); var inw = Inward(i); var side = new Vector2(inw.y, -inw.x);
            float a = (s % 3 - 1) * 0.3f, b = (s / 3 - 0.5f) * 0.42f;
            if (i == 10 && _jail != null && _jail[s] > 0) { l += new Vector2(0.45f, 0.45f); return At(l + side * a * 0.6f); }
            return At(l + side * a + inw * (b + 0.1f));
        }
        Quaternion Face(int i) { var d = Inward(i); var t = new Vector2(-d.y, d.x); return Quaternion.LookRotation(new Vector3(t.x, 0f, t.y)); }
        int Group(int i) => System.Array.IndexOf(Groups, _sq[i].Kind);
        bool Lot(int i) => Group(i) >= 0 || _sq[i].Kind == "rail" || _sq[i].Kind == "util";
        IEnumerable<int> InGroup(int g) => Enumerable.Range(0, 40).Where(i => Group(i) == g);
        bool HasSet(int s, int g) => g >= 0 && InGroup(g).All(i => _sq[i].Owner == s);
        int HouseCost(int g) => 50 * (InGroup(g).First() / 10 + 1);
        int Rent(int i, int roll)
        {
            var q = _sq[i];
            if (q.Kind == "rail") return 25 << (Enumerable.Range(0, 40).Count(j => _sq[j].Kind == "rail" && _sq[j].Owner == q.Owner) - 1);
            if (q.Kind == "util") return roll * (Enumerable.Range(0, 40).Count(j => _sq[j].Kind == "util" && _sq[j].Owner == q.Owner) == 2 ? 10 : 4);
            int b = q.Price * q.Price / 3200 + 2; int[] mul = { 1, 4, 12, 28, 34, 40 };
            return q.Houses == 0 ? (HasSet(q.Owner, Group(i)) ? b * 2 : b) : b * mul[q.Houses];
        }
        // ---------- read by the HUD: deed cards, cash, the last Fortune card ----------
        public static readonly Color[] GCol = { new(0.47f, 0.28f, 0.16f), new(0.51f, 0.77f, 0.89f), new(0.80f, 0.31f, 0.59f), new(0.91f, 0.55f, 0.16f), new(0.81f, 0.18f, 0.16f), new(0.94f, 0.81f, 0.16f), new(0.16f, 0.59f, 0.30f), new(0.13f, 0.25f, 0.59f) };
        public string LastCard = ""; public float CardT = -10f;
        public int CashOf(int s) => _cash[s];
        public bool Jailed(int s) => _jail[s] > 0;
        public int Focus => _turn >= 0 && _turn < N && Lot(_pos[_turn]) ? _pos[_turn] : -1;
        public bool Deciding => _phase == 2;
        public List<int> Owned(int s) => Enumerable.Range(0, 40).Where(i => _sq[i].Owner == s).ToList();
        public Color LotCol(int i) => Group(i) >= 0 ? GCol[Group(i)] : _sq[i].Kind == "rail" ? new Color(0.12f, 0.12f, 0.12f) : new Color(0.55f, 0.55f, 0.6f);
        public string Deed(int i, out string title, out string kind, out int owner)
        {
            var q = _sq[i]; title = q.Name; kind = q.Kind; owner = q.Owner;
            if (q.Kind == "rail") return $"Rent|$25\nIf 2 stations are owned|$50\nIf 3 stations are owned|$100\nIf 4 stations are owned|$200\n\nPrice|${q.Price}";
            if (q.Kind == "util") return $"If one utility is owned, rent is 4 times the dice roll.|\n\nIf both are owned, rent is 10 times the dice roll.|\n\nPrice|${q.Price}";
            int b = q.Price * q.Price / 3200 + 2, hc = HouseCost(Group(i));
            return $"Rent|${b}\nRent with colour set|${b * 2}\nWith 1 house|${b * 4}\nWith 2 houses|${b * 12}\nWith 3 houses|${b * 28}\nWith 4 houses|${b * 34}\nWith a town hall|${b * 40}\n\nHouses cost|${hc} each\nTown hall cost|${hc} + 4 houses\nPrice|${q.Price}" + (q.Houses > 0 ? $"\n\nBuilt here|{(q.Houses == 5 ? "town hall" : q.Houses + (q.Houses == 1 ? " house" : " houses"))}" : "");
        }
        int Worth(int s) => _out[s] ? 0 : _cash[s] + Enumerable.Range(0, 40).Where(i => _sq[i].Owner == s).Sum(i => _sq[i].Price + (Group(i) >= 0 ? _sq[i].Houses * HouseCost(Group(i)) : 0));
        int Lots(int s) => Enumerable.Range(0, 40).Count(i => _sq[i].Owner == s);
        public override bool Out(int s) => _out[s];
        public override string Score(int s) => _out[s] ? "Out" : $"${_cash[s]} · {Lots(s)} lots";

        // ---------- the turn ----------
        void StartTurn()
        {
            _phase = 0; _doubles = 0; _again = false;
            Status = _turn == Me ? (_jail[Me] > 0 ? "You're in jail: roll doubles or pay $50" : "Your turn: roll the dice") : Name(_turn) + "'s turn";
            Hint = $"Round {Round} of {MaxRounds}";
        }
        void Roll()
        {
            _d1 = R(6) + 1; _d2 = R(6) + 1; _phase = 1;
            StartCoroutine(RollCo());
        }
        IEnumerator RollCo()
        {
            Busy++;
            int s = _turn;
            var to = new[] { C + new Vector3(Rf(-0.12f, -0.02f), _top, Rf(-0.16f, -0.04f)), C + new Vector3(Rf(0.02f, 0.12f), _top, Rf(-0.16f, -0.04f)) };
            foreach (var d in _dice) d.position = _pawn[s].position + Vector3.up * 0.08f;
            yield return Throw(_dice, new[] { _d1, _d2 }, to, 0.034f);
            bool dbl = _d1 == _d2;
            Say($"{Name(s)} rolled {_d1} + {_d2}" + (dbl ? " (doubles)" : ""));
            if (_jail[s] > 0) {
                if (dbl) { _jail[s] = 0; Say(Name(s) + " rolled out of jail"); }
                else if (_jail[s] >= 3) { Pay(s, 50, -1); _jail[s] = 0; Say(Name(s) + " paid $50 to leave jail"); }
                else { _jail[s]++; _phase = 3; Busy--; yield break; }
                dbl = false;
            }
            else if (dbl && ++_doubles == 3) { Say("Three doubles in a row!"); yield return GoJail(s); _phase = 3; Busy--; yield break; }
            _again = dbl;
            yield return Move(s, _d1 + _d2);
            if (!_out[s]) yield return Land(s, _d1 + _d2);
            if (_phase == 1) _phase = 3;
            Busy--;
        }
        IEnumerator Move(int s, int steps)
        {
            var path = new List<Vector3>(); int p = _pos[s];
            int dir = steps < 0 ? -1 : 1;
            for (int k = 0; k < Mathf.Abs(steps); k++) {
                p = (p + dir + 40) % 40; path.Add(PawnAt(p, s));
                if (p == 0 && dir > 0) { _cash[s] += 200; Say(Name(s) + " passed Start: +$200"); }
            }
            _pawn[s].rotation = Face(_pos[s]);
            yield return HopAlong(_pawn[s], path, 0.035f, 0.15f);
            _pos[s] = p; _pawn[s].rotation = Face(p);
        }
        IEnumerator GoJail(int s)
        {
            _jail[s] = 1; _again = false; _pos[s] = 10;
            Flash(Name(s) + (s == Me ? " go to jail" : " goes to jail"), false); Sfx.Ui("fail");
            yield return Glide(_pawn[s], PawnAt(10, s), 0.6f, 0.12f);
        }
        IEnumerator Land(int s, int roll)
        {
            int p = _pos[s]; var q = _sq[p];
            if (Lot(p)) {
                if (q.Owner < 0) { if (_cash[s] >= q.Price) _phase = 2; else Say($"{Name(s)} can't afford {q.Name}"); }
                else if (q.Owner != s && !_out[q.Owner]) {
                    int rent = Rent(p, roll);
                    Say($"{Name(s)} paid {Name(q.Owner)} ${rent} rent"); Flash($"Rent ${rent} to {Name(q.Owner)}", s != Me);
                    Sfx.At("chip", _pawn[s].position, 0.8f); Pay(s, rent, q.Owner);
                }
            }
            else if (q.Kind == "tax") { Say($"{Name(s)} paid ${q.Price} {q.Name.ToLower()}"); Flash($"{q.Name}: ${q.Price}", false); Pay(s, q.Price, -1); }
            else if (q.Kind == "gojail") yield return GoJail(s);
            else if (q.Kind == "fortune") yield return Fortune(s, roll);
        }
        IEnumerator Fortune(int s, int roll)
        {
            if (_deck.Count == 0) Shuffle();
            int c = _deck[0]; _deck.RemoveAt(0);
            LastCard = Cards[c]; CardT = Time.time; Say(Name(s) + ": " + Cards[c]); Sfx.Ui("shuffle");
            yield return new WaitForSeconds(0.8f / Mathf.Max(0.5f, Speed));
            switch (c) {
                case 0: yield return Move(s, (40 - _pos[s]) % 40 == 0 ? 40 : (40 - _pos[s]) % 40); break;
                case 1: _cash[s] += 50; break;
                case 2: Pay(s, 50, -1); break;
                case 3: yield return Move(s, -3); yield return Land(s, roll); break;
                case 4: yield return GoJail(s); break;
                case 5: for (int o = 0; o < N; o++) if (o != s && !_out[o]) Pay(o, 10, s); break;
                case 6: Pay(s, Enumerable.Range(0, 40).Where(i => _sq[i].Owner == s).Sum(i => _sq[i].Houses == 5 ? 100 : _sq[i].Houses * 25), -1); break;
                case 7: yield return Move(s, (24 - _pos[s] + 40) % 40); yield return Land(s, roll); break;
                case 8: { int k = 1; while (_sq[(_pos[s] + k) % 40].Kind != "rail") k++; yield return Move(s, k); yield return Land(s, roll); break; }
                case 9: _cash[s] += 20; break;
                case 10: _cash[s] += 100; break;
                case 11: Pay(s, 150, -1); break;
            }
        }
        void Pay(int s, int amt, int to)
        {
            if (amt <= 0 || _out[s]) return;
            _cash[s] -= amt; if (to >= 0) _cash[to] += amt;
            if (_cash[s] >= 0) return;
            // raise money: sell buildings at half price, then lots back to the bank at half price
            foreach (int i in Enumerable.Range(0, 40).Where(i => _sq[i].Owner == s && _sq[i].Houses > 0).OrderByDescending(i => _sq[i].Houses).ToList()) {
                while (_sq[i].Houses > 0 && _cash[s] < 0) { _sq[i].Houses--; _cash[s] += HouseCost(Group(i)) / 2; Builds(i); }
            }
            foreach (int i in Enumerable.Range(0, 40).Where(i => _sq[i].Owner == s).OrderBy(i => _sq[i].Price).ToList()) {
                if (_cash[s] >= 0) break;
                _cash[s] += _sq[i].Price / 2; SetOwner(i, -1); Say($"{Name(s)} sold {_sq[i].Name} to the bank");
            }
            if (_cash[s] >= 0) return;
            _out[s] = true; _cash[s] = 0;
            foreach (int i in Enumerable.Range(0, 40).Where(i => _sq[i].Owner == s).ToList()) SetOwner(i, -1);
            Flash(Name(s) + (s == Me ? " are" : " is") + " bankrupt", s != Me); Say(Name(s) + " went bankrupt"); Sfx.Ui("bad");
            _pawn[s].gameObject.SetActive(false);
            var alive = Enumerable.Range(0, N).Where(o => !_out[o]).ToList();
            if (alive.Count == 1) Win(alive[0]);
        }
        void SetOwner(int i, int s)
        {
            var q = _sq[i]; q.Owner = s; q.Houses = 0; Builds(i);
            if (q.Mark) Destroy(q.Mark);
            if (s < 0) return;
            var inw = Inward(i); var l = Local(i) - inw * 1.17f;   /* a coloured tag on the frame, at the outer end of the lot */
            var side = new Vector2(inw.y, -inw.x);
            q.Mark = Box("Owner " + i, (Mathf.Abs(side.x) * 0.82f + Mathf.Abs(inw.x) * 0.26f) * _u, (Mathf.Abs(side.y) * 0.82f + Mathf.Abs(inw.y) * 0.26f) * _u, 0.006f, Lit(Col(s), 0.5f), At(l, -0.0045f));
            Destroy(q.Mark.GetComponent<Collider>());
        }
        void Builds(int i)
        {
            var q = _sq[i];
            foreach (var b in q.Builds) if (b) Destroy(b); q.Builds.Clear();
            var inw = Inward(i); var side = new Vector2(inw.y, -inw.x); var l = Local(i) + inw * 0.74f;
            if (q.Houses == 5) { var t = Model("townhall", 0.055f, Board); t.position = At(l); t.rotation = Face(i); q.Builds.Add(t.gameObject); }
            else for (int h = 0; h < q.Houses; h++) {
                var c = Model("cottage", 0.03f, Board); c.position = At(l + side * ((h - (q.Houses - 1) * 0.5f) * 0.24f)); c.rotation = Face(i); q.Builds.Add(c.gameObject);
            }
            NoProbes();
        }
        void Buy(int s)
        {
            int p = _pos[s]; var q = _sq[p];
            _cash[s] -= q.Price; SetOwner(p, s); _phase = 3;
            Say($"{Name(s)} bought {q.Name} for ${q.Price}"); Sfx.At("place", _pawn[s].position, 0.8f);
            if (Group(p) >= 0 && HasSet(s, Group(p))) Flash($"{Name(s)} {(s == Me ? "own" : "owns")} all of {GroupName[Group(p)]}!", s == Me);
        }
        /// groups seat s can build on now, with where the next cottage goes
        List<(int g, int at)> CanBuild(int s)
        {
            var list = new List<(int, int)>();
            for (int g = 0; g < Groups.Length; g++) {
                if (!HasSet(s, g)) continue;
                var lots = InGroup(g).ToList(); int min = lots.Min(i => _sq[i].Houses);
                if (min >= 5) continue;
                list.Add((g, lots.First(i => _sq[i].Houses == min)));
            }
            return list;
        }
        void Build(int s, int g, int at)
        {
            int cost = HouseCost(g); if (_cash[s] < cost) return;
            _cash[s] -= cost; _sq[at].Houses++; Builds(at);
            Say($"{Name(s)} built {(_sq[at].Houses == 5 ? "a town hall" : "a cottage")} on {_sq[at].Name}"); Sfx.At("stack", At(Local(at)), 0.8f);
        }
        void EndTurn()
        {
            if (Winner >= 0) return;
            if (_again && !_out[_turn] && _jail[_turn] == 0) { _phase = 0; Status = _turn == Me ? "Doubles! Roll again" : Name(_turn) + " rolls again"; return; }
            int n = _turn;
            do { n = (n + 1) % N; if (n == 0) Round++; } while (_out[n]);
            if (Round > MaxRounds) {
                int best = Enumerable.Range(0, N).OrderByDescending(Worth).First();
                Say($"{MaxRounds} rounds are up: the richest wins"); Win(best); return;
            }
            _turn = n; StartTurn();
        }

        // ---------- bots and you ----------
        protected override void BotStep(int s)
        {
            if (_phase == 0) {
                if (_jail[s] > 0 && _cash[s] > 400) { Pay(s, 50, -1); _jail[s] = 0; Say(Name(s) + " paid $50 to leave jail"); return; }
                if (BotBuild(s)) return;
                Roll();
            }
            else if (_phase == 2) {
                var q = _sq[_pos[s]]; int g = Group(_pos[s]);
                bool set = g >= 0 && InGroup(g).All(i => i == _pos[s] || _sq[i].Owner == s);
                if (_cash[s] - q.Price >= 150 || (set && _cash[s] >= q.Price)) Buy(s);
                else { Say($"{Name(s)} passed on {q.Name}"); _phase = 3; }
            }
            else if (_phase == 3) { if (!BotBuild(s)) EndTurn(); }
        }
        bool BotBuild(int s)
        {
            foreach (var (g, at) in CanBuild(s)) if (_cash[s] - HouseCost(g) >= 250) { Build(s, g, at); return true; }
            return false;
        }
        protected override void MyActs()
        {
            int s = Me;
            if (_phase == 0) {
                if (_jail[s] > 0) { Add("Pay $50 to leave", () => { Pay(s, 50, -1); _jail[s] = 0; Status = "Your turn: roll the dice"; }, false, _cash[s] >= 50); Add("Roll for doubles", Roll, true); }
                else Add(_again ? "Roll again" : "Roll dice", Roll, true);
            }
            else if (_phase == 2) {
                var q = _sq[_pos[s]];
                Add($"Buy {q.Name} for ${q.Price}", () => Buy(s), true);
                Add("Don't buy", () => { Say($"You passed on {q.Name}"); _phase = 3; });
            }
            else if (_phase == 3) {
                Add(_again && _jail[s] == 0 ? "Roll again" : "End turn", EndTurn, true);
            }
            if (_phase == 0 || _phase == 3)
                foreach (var (g, at) in CanBuild(s)) { int gg = g, aa = at; Add($"Build on {GroupName[g]} (${HouseCost(g)})", () => Build(s, gg, aa), false, _cash[s] >= HouseCost(g)); }
        }
        protected override void Update()
        {
            base.Update();
            if (Winner >= 0 || _sq == null) return;
            if (_turn == Me && !AutoMe) {
                var q = _sq[_pos[Me]];
                if (_phase == 2) Status = $"Buy {q.Name} for ${q.Price}?";
                else if (_phase == 3) Status = _again && _jail[Me] == 0 ? "Doubles! Roll again" : "Build, or end your turn";
                Hint = Lot(_pos[Me]) && q.Owner >= 0 ? $"{q.Name} · owner {Name(q.Owner)} · rent ${Rent(_pos[Me], _d1 + _d2)}" : $"You're on {q.Name} · round {Round} of {MaxRounds}";
            }
            else if (_turn != Me) Hint = $"Round {Round} of {MaxRounds}";
        }
    }
}
