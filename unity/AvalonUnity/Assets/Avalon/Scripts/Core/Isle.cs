#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Avalon.Core
{
    // "Harbor Isle": the hex-island settlement game (3-4 players, classic base rules).
    // 19 land hexes, 54 corners, 72 sides; roll for resources, build roads/settlements/cities, buy development
    // cards, trade with the bank/harbors, the robber on a 7, longest road / largest army, first to 10 points.
    public enum Res { Wood, Brick, Wool, Grain, Ore }
    public enum Terrain { Forest, Hills, Pasture, Fields, Mountains, Desert }   // Forest->Wood, Hills->Brick, Pasture->Wool, Fields->Grain, Mountains->Ore
    public enum Dev { Knight, Point, Roads, Plenty, Monopoly }
    public enum IsleWait { SetupSettlement, SetupRoad, Roll, Discard, MoveRobber, Steal, Main, FreeRoads, Over }

    public enum IsleEvKind
    {
        Setup,        // Seat; B=1 settlement at vertex A (Cards = starting resources from the 2nd one), B=0 road on edge A
        Roll,         // Seat rolled A + B (the two dice)
        Produce,      // Seat received Cards; A = dice sum
        Build,        // Seat built A (0 road, 1 settlement, 2 city) at B (edge or vertex index); Text "free road" for road-building roads
        Robber,       // Seat moved the robber to tile A from tile B
        Steal,        // Seat stole card R from Other
        Discard,      // Seat discarded Cards on a 7
        BuyDev,       // Seat bought dev card A (=(int)Dev, private to the buyer: show others a face-down card)
        PlayDev,      // Seat played dev card A (=(int)Dev). Monopoly: R taken, B = how many. Plenty: Cards taken. Knight: B = knights now
        BankTrade,    // Seat gave A cards of R to the bank/harbor for one card of B (=(int)Res)
        Trade,        // Seat traded with Other: Cards[r] = cards moved Seat -> Other (negative = Other -> Seat)
        LongestRoad,  // Seat now holds longest road (-1 = nobody), Other = previous holder, A = length
        LargestArmy,  // Seat now holds largest army, Other = previous holder, A = knights
        EndTurn,      // Seat ended the turn, Other = next player, A = new turn number
        Win           // Seat won with A points
    }

    public sealed class IsleEv
    {
        public IsleEvKind Kind;
        public int Seat, Other = -1, A, B;
        public Res R;
        public int[] Cards = new int[5];
        public string Text = "";
    }

    /// A trading harbor on a coastal edge. Kind null = generic 3:1, otherwise 2:1 for that resource.
    /// Pos is a spot in the water just off the edge; AngleDeg points from the island out to sea.
    public struct Harbor
    {
        public int V1, V2, Edge;
        public Res? Kind;
        public (float x, float y) Pos;
        public float AngleDeg;
    }

    public sealed class Isle
    {
        // ---------------------------------------------------------------- board geometry (static)
        // Pointy-top hexes, axial (q, r). Positions in hex units (circumradius 1): x = sqrt3*(q + r/2), y = 1.5*r.
        // y grows with r (map it to the table's forward/back axis).
        public const int TileCount = 19, VertCount = 54, EdgeCount = 72;
        public static readonly (int q, int r)[] TileQR;
        public static readonly int[][] TileVerts;     // [t][6] corners, clockwise from the upper-right (angle -30)
        public static readonly int[][] VertTiles;     // 1-3 land tiles touching each vertex
        public static readonly int[][] VertAdjVerts;  // 2-3 neighbouring vertices
        public static readonly int[][] VertEdges;     // 2-3 edges at each vertex
        public static readonly int[][] EdgeVerts;     // [e][2]
        public static readonly int[][] EdgeAdjEdges;  // edges sharing a vertex with e
        public static readonly int[][] TileAdjTiles;  // neighbouring land tiles
        public static readonly int[] Spiral;          // tile order outer ring -> inner ring -> centre (number placement)
        public static readonly (float x, float y)[] SeaCenters;   // 18 sea hexes round the island (radius 3)
        public static readonly Harbor[] Harbors;      // 9 harbors, evenly round the coast
        static readonly (double x, double y)[] _vpos;
        static readonly int[] Tokens = { 5, 2, 6, 3, 8, 10, 9, 12, 11, 4, 8, 10, 9, 4, 5, 6, 3, 11 };
        static readonly (int q, int r)[] Dirs = { (1, 0), (1, -1), (0, -1), (-1, 0), (-1, 1), (0, 1) };

        static (double x, double y) Center(int q, int r) => (Math.Sqrt(3) * (q + r / 2.0), 1.5 * r);
        public static (float x, float y) TileCenter(int t) { var c = Center(TileQR[t].q, TileQR[t].r); return ((float)c.x, (float)c.y); }
        public static (float x, float y) VertexPos(int v) => ((float)_vpos[v].x, (float)_vpos[v].y);
        public static (float x, float y) EdgeMid(int e)
        {
            var a = _vpos[EdgeVerts[e][0]]; var b = _vpos[EdgeVerts[e][1]];
            return ((float)((a.x + b.x) / 2), (float)((a.y + b.y) / 2));
        }
        public static float EdgeAngleDeg(int e)
        {
            var a = _vpos[EdgeVerts[e][0]]; var b = _vpos[EdgeVerts[e][1]];
            return (float)(Math.Atan2(b.y - a.y, b.x - a.x) * 180 / Math.PI);
        }
        public static int Pips(int number) => number == 0 ? 0 : 6 - Math.Abs(7 - number);
        public static Res? Yield(Terrain t) => t == Terrain.Desert ? (Res?)null : (Res)(int)t;
        public static int OtherEnd(int e, int v) => EdgeVerts[e][0] == v ? EdgeVerts[e][1] : EdgeVerts[e][0];

        static IEnumerable<(int q, int r)> Ring(int k)
        {
            if (k == 0) { yield return (0, 0); yield break; }
            var h = (q: Dirs[4].q * k, r: Dirs[4].r * k);
            for (int i = 0; i < 6; i++)
                for (int j = 0; j < k; j++) { yield return h; h = (h.q + Dirs[i].q, h.r + Dirs[i].r); }
        }

        static Isle()
        {
            var qr = new List<(int q, int r)>();
            for (int r = -2; r <= 2; r++) for (int q = -2; q <= 2; q++) if (Math.Abs(q + r) <= 2) qr.Add((q, r));
            TileQR = qr.ToArray();

            var vpos = new List<(double x, double y)>(); var vkey = new Dictionary<(long, long), int>();
            TileVerts = new int[TileCount][];
            for (int t = 0; t < TileCount; t++) {
                var c = Center(TileQR[t].q, TileQR[t].r); TileVerts[t] = new int[6];
                for (int i = 0; i < 6; i++) {
                    double a = (60 * i - 30) * Math.PI / 180, x = c.x + Math.Cos(a), y = c.y + Math.Sin(a);
                    var key = ((long)Math.Round(x * 1000), (long)Math.Round(y * 1000));
                    if (!vkey.TryGetValue(key, out int v)) { v = vpos.Count; vkey[key] = v; vpos.Add((x, y)); }
                    TileVerts[t][i] = v;
                }
            }
            _vpos = vpos.ToArray();
            var edges = new List<int[]>(); var ekey = new Dictionary<(int, int), int>();
            for (int t = 0; t < TileCount; t++)
                for (int i = 0; i < 6; i++) {
                    int a = TileVerts[t][i], b = TileVerts[t][(i + 1) % 6];
                    var key = (Math.Min(a, b), Math.Max(a, b));
                    if (!ekey.ContainsKey(key)) { ekey[key] = edges.Count; edges.Add(new[] { key.Item1, key.Item2 }); }
                }
            EdgeVerts = edges.ToArray();
            if (_vpos.Length != VertCount || EdgeVerts.Length != EdgeCount) throw new InvalidOperationException("isle geometry");

            VertTiles = new int[VertCount][]; VertEdges = new int[VertCount][]; VertAdjVerts = new int[VertCount][];
            for (int v = 0; v < VertCount; v++) {
                VertTiles[v] = Enumerable.Range(0, TileCount).Where(t => TileVerts[t].Contains(v)).ToArray();
                VertEdges[v] = Enumerable.Range(0, EdgeCount).Where(e => EdgeVerts[e][0] == v || EdgeVerts[e][1] == v).ToArray();
                VertAdjVerts[v] = VertEdges[v].Select(e => OtherEnd(e, v)).ToArray();
            }
            EdgeAdjEdges = new int[EdgeCount][];
            for (int e = 0; e < EdgeCount; e++)
                EdgeAdjEdges[e] = EdgeVerts[e].SelectMany(v => VertEdges[v]).Where(x => x != e).Distinct().ToArray();
            TileAdjTiles = new int[TileCount][];
            for (int t = 0; t < TileCount; t++)
                TileAdjTiles[t] = Enumerable.Range(0, TileCount).Where(o => o != t && Dirs.Any(d =>
                    TileQR[t].q + d.q == TileQR[o].q && TileQR[t].r + d.r == TileQR[o].r)).ToArray();

            var index = new Dictionary<(int, int), int>();
            for (int t = 0; t < TileCount; t++) index[TileQR[t]] = t;
            Spiral = Ring(2).Concat(Ring(1)).Concat(Ring(0)).Select(h => index[h]).ToArray();
            SeaCenters = Ring(3).Select(h => { var c = Center(h.q, h.r); return ((float)c.x, (float)c.y); }).ToArray();

            // harbors: the 30 coastal edges sorted round the coast, 9 picked evenly
            var coast = new List<(int e, int t, double ang)>();
            for (int e = 0; e < EdgeCount; e++) {
                var ts = VertTiles[EdgeVerts[e][0]].Intersect(VertTiles[EdgeVerts[e][1]]).ToArray();
                if (ts.Length != 1) continue;
                var m = EdgeMid(e); coast.Add((e, ts[0], Math.Atan2(m.y, m.x)));
            }
            coast.Sort((a, b) => a.ang.CompareTo(b.ang));
            Res?[] kinds = { null, Res.Wood, null, Res.Brick, Res.Wool, null, Res.Grain, Res.Ore, null };
            Harbors = new Harbor[9];
            for (int i = 0; i < 9; i++) {
                var (e, t, _) = coast[i * coast.Count / 9];
                var m = EdgeMid(e); var c = TileCenter(t);
                double ox = m.x - c.x, oy = m.y - c.y, len = Math.Sqrt(ox * ox + oy * oy); ox /= len; oy /= len;
                Harbors[i] = new Harbor {
                    V1 = EdgeVerts[e][0], V2 = EdgeVerts[e][1], Edge = e, Kind = kinds[i],
                    Pos = ((float)(m.x + ox * 0.55), (float)(m.y + oy * 0.55)),
                    AngleDeg = (float)(Math.Atan2(oy, ox) * 180 / Math.PI)
                };
            }
        }

        // ---------------------------------------------------------------- game state
        public readonly int N;
        public readonly bool Beginner;
        public readonly Terrain[] Tiles = new Terrain[TileCount];
        public readonly int[] Numbers = new int[TileCount];    // 0 for desert
        public int Robber;
        public readonly int[] VertOwner = Enumerable.Repeat(-1, VertCount).ToArray();
        public readonly bool[] VertCity = new bool[VertCount];
        public readonly int[] EdgeOwner = Enumerable.Repeat(-1, EdgeCount).ToArray();
        public readonly int[][] Hands;
        public readonly List<Dev>[] Devs, NewDevs;
        public readonly int[] Knights;
        public int LongestHolder = -1, ArmyHolder = -1;
        public readonly int[] Bank = { 19, 19, 19, 19, 19 };
        public readonly List<Dev> DevDeck = new();
        public int Turn, Current, D1, D2;
        public bool DevPlayedThisTurn, Rolled;
        public IsleWait Wait = IsleWait.SetupSettlement;
        public readonly List<int> MustDiscard = new();
        public int Winner = -1;
        public readonly List<IsleEv> Events = new();
        public int SetupStep;              // 0..2N-1 (snake order)
        public int LastSetupVert = -1;     // the setup settlement the setup road must touch
        public int FreeRoadsLeft;          // road-building card roads still to place
        public int ActionsThisTurn;        // successful actions by Current this turn (bot cap)
        readonly Random _rng;

        public const int MaxRoads = 15, MaxSettlements = 5, MaxCities = 4;

        public Isle(int players, int seed, bool beginner)
        {
            if (players < 3 || players > 4) throw new ArgumentOutOfRangeException(nameof(players));
            N = players; Beginner = beginner; _rng = new Random(seed);
            Hands = new int[N][]; Devs = new List<Dev>[N]; NewDevs = new List<Dev>[N]; Knights = new int[N];
            for (int i = 0; i < N; i++) { Hands[i] = new int[5]; Devs[i] = new List<Dev>(); NewDevs[i] = new List<Dev>(); }

            if (beginner) {
                // fixed balanced layout in spiral order, desert in the centre
                Terrain[] lay = {
                    Terrain.Mountains, Terrain.Pasture, Terrain.Forest, Terrain.Fields, Terrain.Hills, Terrain.Pasture,
                    Terrain.Forest, Terrain.Fields, Terrain.Mountains, Terrain.Forest, Terrain.Pasture, Terrain.Hills,
                    Terrain.Fields, Terrain.Forest, Terrain.Hills, Terrain.Fields, Terrain.Pasture, Terrain.Mountains,
                    Terrain.Desert };
                for (int k = 0; k < TileCount; k++) Tiles[Spiral[k]] = lay[k];
                // standard token sequence along the spiral; rotate the start corner until no 6/8 touch
                for (int rot = 0; rot < 6; rot++) {
                    var order = new List<int>();
                    for (int k = 0; k < 12; k++) order.Add(Spiral[(k + 2 * rot) % 12]);
                    for (int k = 0; k < 6; k++) order.Add(Spiral[12 + (k + rot) % 6]);
                    order.Add(Spiral[18]);
                    Array.Clear(Numbers, 0, TileCount);
                    int ti = 0;
                    foreach (int t in order) if (Tiles[t] != Terrain.Desert) Numbers[t] = Tokens[ti++];
                    if (HotOk()) break;
                }
            } else {
                var bag = new List<Terrain>();
                void Add(Terrain t, int n) { for (int i = 0; i < n; i++) bag.Add(t); }
                Add(Terrain.Forest, 4); Add(Terrain.Hills, 3); Add(Terrain.Pasture, 4); Add(Terrain.Fields, 4); Add(Terrain.Mountains, 3); Add(Terrain.Desert, 1);
                Shuffle(bag);
                for (int t = 0; t < TileCount; t++) Tiles[t] = bag[t];
                var tok = Tokens.ToList();
                for (int tries = 0; tries < 20000; tries++) {
                    Shuffle(tok);
                    int ti = 0;
                    for (int t = 0; t < TileCount; t++) Numbers[t] = Tiles[t] == Terrain.Desert ? 0 : tok[ti++];
                    if (HotOk()) break;
                }
            }
            Robber = Array.IndexOf(Tiles, Terrain.Desert);

            void AddDev(Dev d, int n) { for (int i = 0; i < n; i++) DevDeck.Add(d); }
            AddDev(Dev.Knight, 14); AddDev(Dev.Point, 5); AddDev(Dev.Roads, 2); AddDev(Dev.Plenty, 2); AddDev(Dev.Monopoly, 2);
            Shuffle(DevDeck);
            Current = 0;
        }

        bool HotOk()
        {
            for (int t = 0; t < TileCount; t++) {
                if (Numbers[t] != 6 && Numbers[t] != 8) continue;
                foreach (int o in TileAdjTiles[t]) if (Numbers[o] == 6 || Numbers[o] == 8) return false;
            }
            return true;
        }

        void Shuffle<T>(List<T> l) { for (int i = l.Count - 1; i > 0; i--) { int j = _rng.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); } }

        IsleEv Ev(IsleEvKind k, int seat, int other = -1, int a = 0, int b = 0, Res r = Res.Wood, int[]? cards = null, string text = "")
        {
            var e = new IsleEv { Kind = k, Seat = seat, Other = other, A = a, B = b, R = r, Text = text };
            if (cards != null) Array.Copy(cards, e.Cards, 5);
            Events.Add(e); return e;
        }

        static string Who(int p) => p < 0 ? "Nobody" : $"Player {p + 1}";

        // ---------------------------------------------------------------- queries
        public int WaitingOn => Wait switch {
            IsleWait.Over => -1,
            IsleWait.Discard => MustDiscard.Count > 0 ? MustDiscard[0] : Current,
            _ => Current
        };

        public int HandCount(int p) => Hands[p].Sum();

        /// Cost per kind: 0 road, 1 settlement, 2 city, 3 development card. Returns a fresh array (Wood, Brick, Wool, Grain, Ore).
        public static int[] Cost(int kind) => kind switch {
            0 => new[] { 1, 1, 0, 0, 0 },
            1 => new[] { 1, 1, 1, 1, 0 },
            2 => new[] { 0, 0, 0, 2, 3 },
            3 => new[] { 0, 0, 1, 1, 1 },
            _ => new int[5]
        };

        public bool CanAfford(int p, int kind)
        {
            var c = Cost(kind);
            for (int r = 0; r < 5; r++) if (Hands[p][r] < c[r]) return false;
            return true;
        }

        public int RoadCount(int p) => EdgeOwner.Count(o => o == p);
        public int SettlementCount(int p) { int n = 0; for (int v = 0; v < VertCount; v++) if (VertOwner[v] == p && !VertCity[v]) n++; return n; }
        public int CityCount(int p) { int n = 0; for (int v = 0; v < VertCount; v++) if (VertOwner[v] == p && VertCity[v]) n++; return n; }

        public int Points(int p, bool includeHidden)
        {
            int s = 0;
            for (int v = 0; v < VertCount; v++) if (VertOwner[v] == p) s += VertCity[v] ? 2 : 1;
            if (LongestHolder == p) s += 2;
            if (ArmyHolder == p) s += 2;
            if (includeHidden) s += Devs[p].Count(d => d == Dev.Point) + NewDevs[p].Count(d => d == Dev.Point);
            return s;
        }

        /// Longest continuous trail of p's roads; an opponent's settlement/city breaks it at that corner.
        public int LongestRoad(int p)
        {
            int best = 0; var used = new bool[EdgeCount];
            for (int v = 0; v < VertCount; v++)
                if (VertEdges[v].Any(e => EdgeOwner[e] == p)) best = Math.Max(best, RoadDfs(p, v, used, true));
            return best;
        }

        int RoadDfs(int p, int v, bool[] used, bool start)
        {
            if (!start && VertOwner[v] >= 0 && VertOwner[v] != p) return 0;
            int best = 0;
            foreach (int e in VertEdges[v]) {
                if (EdgeOwner[e] != p || used[e]) continue;
                used[e] = true;
                best = Math.Max(best, 1 + RoadDfs(p, OtherEnd(e, v), used, false));
                used[e] = false;
            }
            return best;
        }

        /// Trade rate for giving r to the bank: 4, 3 with a generic harbor, 2 with the matching harbor.
        public int Rate(int p, Res r)
        {
            int rate = 4;
            foreach (var h in Harbors) {
                if (VertOwner[h.V1] != p && VertOwner[h.V2] != p) continue;
                if (h.Kind == null) rate = Math.Min(rate, 3);
                else if (h.Kind == r) rate = 2;
            }
            return rate;
        }

        bool DistanceOk(int v) => VertOwner[v] < 0 && VertAdjVerts[v].All(u => VertOwner[u] < 0);

        public List<int> LegalSettlements(int p)
        {
            var list = new List<int>();
            bool setup = Wait == IsleWait.SetupSettlement;
            if (!setup && SettlementCount(p) >= MaxSettlements) return list;
            for (int v = 0; v < VertCount; v++) {
                if (!DistanceOk(v)) continue;
                if (!setup && !VertEdges[v].Any(e => EdgeOwner[e] == p)) continue;
                list.Add(v);
            }
            return list;
        }

        public List<int> LegalRoads(int p)
        {
            var list = new List<int>();
            if (Wait == IsleWait.SetupRoad) {
                if (LastSetupVert >= 0) foreach (int e in VertEdges[LastSetupVert]) if (EdgeOwner[e] < 0) list.Add(e);
                return list;
            }
            if (RoadCount(p) >= MaxRoads) return list;
            for (int e = 0; e < EdgeCount; e++) {
                if (EdgeOwner[e] >= 0) continue;
                foreach (int v in EdgeVerts[e]) {
                    if (VertOwner[v] == p) { list.Add(e); break; }
                    if (VertOwner[v] >= 0) continue;   // an opponent's piece blocks connection through this corner
                    if (VertEdges[v].Any(x => x != e && EdgeOwner[x] == p)) { list.Add(e); break; }
                }
            }
            return list;
        }

        public List<int> LegalCities(int p)
        {
            var list = new List<int>();
            if (CityCount(p) >= MaxCities) return list;
            for (int v = 0; v < VertCount; v++) if (VertOwner[v] == p && !VertCity[v]) list.Add(v);
            return list;
        }

        public List<int> RobberTargets(int p)
        {
            var list = new List<int>();
            foreach (int v in TileVerts[Robber]) {
                int o = VertOwner[v];
                if (o >= 0 && o != p && HandCount(o) > 0 && !list.Contains(o)) list.Add(o);
            }
            return list;
        }

        // ---------------------------------------------------------------- setup
        public bool PlaceSetup(int p, int v)
        {
            if (Wait != IsleWait.SetupSettlement || p != Current || v < 0 || v >= VertCount || !DistanceOk(v)) return false;
            VertOwner[v] = p; LastSetupVert = v;
            var got = new int[5];
            if (SetupStep >= N)
                foreach (int t in VertTiles[v]) {
                    var y = Yield(Tiles[t]);
                    if (y != null && Bank[(int)y] > 0) { Bank[(int)y]--; Hands[p][(int)y]++; got[(int)y]++; }
                }
            Ev(IsleEvKind.Setup, p, a: v, b: 1, cards: got, text: $"{Who(p)} placed a settlement");
            Wait = IsleWait.SetupRoad;
            return true;
        }

        public bool PlaceSetupRoad(int p, int e)
        {
            if (Wait != IsleWait.SetupRoad || p != Current || !LegalRoads(p).Contains(e)) return false;
            EdgeOwner[e] = p;
            Ev(IsleEvKind.Setup, p, a: e, b: 0, text: $"{Who(p)} placed a road");
            SetupStep++; LastSetupVert = -1;
            if (SetupStep >= 2 * N) { Current = 0; Turn = 1; Rolled = false; Wait = IsleWait.Roll; }
            else { Current = SetupStep < N ? SetupStep : 2 * N - 1 - SetupStep; Wait = IsleWait.SetupSettlement; }
            return true;
        }

        // ---------------------------------------------------------------- dice, production, robber
        public bool Roll(int p, int forced = 0)
        {
            if (Wait != IsleWait.Roll || p != Current) return false;
            if (forced >= 2 && forced <= 12) { D1 = Math.Max(1, forced - 6); D2 = forced - D1; }
            else { D1 = _rng.Next(1, 7); D2 = _rng.Next(1, 7); }
            int sum = D1 + D2; Rolled = true; ActionsThisTurn++;
            Ev(IsleEvKind.Roll, p, a: D1, b: D2, text: $"{Who(p)} rolled {sum}");
            if (sum == 7) {
                MustDiscard.Clear();
                for (int k = 0; k < N; k++) { int s = (p + k) % N; if (HandCount(s) > 7) MustDiscard.Add(s); }
                Wait = MustDiscard.Count > 0 ? IsleWait.Discard : IsleWait.MoveRobber;
            } else {
                Produce(sum);
                Wait = IsleWait.Main;
            }
            return true;
        }

        void Produce(int sum)
        {
            var owed = new int[N, 5];
            for (int t = 0; t < TileCount; t++) {
                if (Numbers[t] != sum || t == Robber) continue;
                var y = Yield(Tiles[t]); if (y == null) continue;
                foreach (int v in TileVerts[t]) if (VertOwner[v] >= 0) owed[VertOwner[v], (int)y] += VertCity[v] ? 2 : 1;
            }
            var got = new int[N, 5];
            for (int r = 0; r < 5; r++) {
                int total = 0, owedTo = 0;
                for (int p = 0; p < N; p++) { total += owed[p, r]; if (owed[p, r] > 0) owedTo++; }
                if (total == 0) continue;
                if (total <= Bank[r]) { for (int p = 0; p < N; p++) got[p, r] = owed[p, r]; }
                else if (owedTo == 1) { for (int p = 0; p < N; p++) if (owed[p, r] > 0) got[p, r] = Bank[r]; }
                for (int p = 0; p < N; p++) { Bank[r] -= got[p, r]; Hands[p][r] += got[p, r]; }
            }
            for (int p = 0; p < N; p++) {
                var c = new int[5]; for (int r = 0; r < 5; r++) c[r] = got[p, r];
                if (c.Sum() > 0) Ev(IsleEvKind.Produce, p, a: sum, cards: c, text: $"{Who(p)} collected {c.Sum()}");
            }
        }

        public bool Discard(int p, int[] cards)
        {
            if (Wait != IsleWait.Discard || !MustDiscard.Contains(p) || cards == null || cards.Length != 5) return false;
            int need = HandCount(p) / 2, sum = 0;
            for (int r = 0; r < 5; r++) { if (cards[r] < 0 || cards[r] > Hands[p][r]) return false; sum += cards[r]; }
            if (sum != need) return false;
            for (int r = 0; r < 5; r++) { Hands[p][r] -= cards[r]; Bank[r] += cards[r]; }
            MustDiscard.Remove(p);
            Ev(IsleEvKind.Discard, p, cards: cards, text: $"{Who(p)} discarded {sum}");
            if (MustDiscard.Count == 0) Wait = IsleWait.MoveRobber;
            return true;
        }

        public bool MoveRobber(int p, int tile)
        {
            if (Wait != IsleWait.MoveRobber || p != Current || tile < 0 || tile >= TileCount || tile == Robber) return false;
            int old = Robber; Robber = tile; ActionsThisTurn++;
            Ev(IsleEvKind.Robber, p, a: tile, b: old, text: $"{Who(p)} moved the robber");
            Wait = RobberTargets(p).Count > 0 ? IsleWait.Steal : AfterRobber;
            return true;
        }

        IsleWait AfterRobber => Rolled ? IsleWait.Main : IsleWait.Roll;

        public bool Steal(int p, int victim)
        {
            if (Wait != IsleWait.Steal || p != Current || !RobberTargets(p).Contains(victim)) return false;
            int k = _rng.Next(HandCount(victim)), r = 0;
            while (k >= Hands[victim][r]) { k -= Hands[victim][r]; r++; }
            Hands[victim][r]--; Hands[p][r]++; ActionsThisTurn++;
            Ev(IsleEvKind.Steal, p, other: victim, r: (Res)r, text: $"{Who(p)} stole a card from {Who(victim)}");
            Wait = AfterRobber;
            return true;
        }

        // ---------------------------------------------------------------- building
        void Pay(int p, int kind)
        {
            var c = Cost(kind);
            for (int r = 0; r < 5; r++) { Hands[p][r] -= c[r]; Bank[r] += c[r]; }
        }

        /// kind 0 road (edge index), 1 settlement (vertex), 2 city (vertex). During FreeRoads, roads are free.
        public bool Build(int p, int kind, int index)
        {
            if (p != Current) return false;
            bool free = Wait == IsleWait.FreeRoads;
            if (free) { if (kind != 0) return false; }
            else if (Wait != IsleWait.Main) return false;
            switch (kind) {
                case 0:
                    if (!LegalRoads(p).Contains(index) || (!free && !CanAfford(p, 0))) return false;
                    if (!free) Pay(p, 0);
                    EdgeOwner[index] = p;
                    Ev(IsleEvKind.Build, p, a: 0, b: index, text: free ? "free road" : $"{Who(p)} built a road");
                    UpdateLongest();
                    if (free) {
                        FreeRoadsLeft--;
                        if (FreeRoadsLeft <= 0 || LegalRoads(p).Count == 0) { FreeRoadsLeft = 0; Wait = IsleWait.Main; }
                    }
                    break;
                case 1:
                    if (!CanAfford(p, 1) || !LegalSettlements(p).Contains(index)) return false;
                    Pay(p, 1); VertOwner[index] = p;
                    Ev(IsleEvKind.Build, p, a: 1, b: index, text: $"{Who(p)} built a settlement");
                    UpdateLongest();   // may cut an opponent's road
                    break;
                case 2:
                    if (!CanAfford(p, 2) || !LegalCities(p).Contains(index)) return false;
                    Pay(p, 2); VertCity[index] = true;
                    Ev(IsleEvKind.Build, p, a: 2, b: index, text: $"{Who(p)} built a city");
                    break;
                default: return false;
            }
            ActionsThisTurn++;
            CheckWin(p);
            return true;
        }

        void UpdateLongest()
        {
            var len = new int[N]; for (int p = 0; p < N; p++) len[p] = LongestRoad(p);
            int max = len.Max(), old = LongestHolder, now;
            if (old >= 0 && len[old] == max && max >= 5) now = old;   // ties keep the holder
            else {
                var top = Enumerable.Range(0, N).Where(p => len[p] == max).ToList();
                now = max >= 5 && top.Count == 1 ? top[0] : -1;
            }
            if (now == old) return;
            LongestHolder = now;
            Ev(IsleEvKind.LongestRoad, now, other: old, a: now >= 0 ? len[now] : 0, text: $"{Who(now)} holds the longest road");
        }

        void UpdateArmy(int p)
        {
            if (Knights[p] < 3 || ArmyHolder == p) return;
            if (ArmyHolder >= 0 && Knights[p] <= Knights[ArmyHolder]) return;
            int old = ArmyHolder; ArmyHolder = p;
            Ev(IsleEvKind.LargestArmy, p, other: old, a: Knights[p], text: $"{Who(p)} holds the largest army");
        }

        void CheckWin(int p)
        {
            if (Wait == IsleWait.Over || p != Current) return;
            int pts = Points(p, true);
            if (pts < 10) return;
            Winner = p; Wait = IsleWait.Over;
            Ev(IsleEvKind.Win, p, a: pts, text: $"{Who(p)} wins with {pts} points");
        }

        // ---------------------------------------------------------------- development cards
        public bool BuyDev(int p)
        {
            if (Wait != IsleWait.Main || p != Current || DevDeck.Count == 0 || !CanAfford(p, 3)) return false;
            Pay(p, 3);
            var d = DevDeck[DevDeck.Count - 1]; DevDeck.RemoveAt(DevDeck.Count - 1);
            NewDevs[p].Add(d); ActionsThisTurn++;
            Ev(IsleEvKind.BuyDev, p, a: (int)d, text: $"{Who(p)} bought a development card");
            CheckWin(p);
            return true;
        }

        bool CanPlayDev(int p, Dev d, bool beforeRoll = false) =>
            p == Current && !DevPlayedThisTurn && Devs[p].Contains(d) &&
            (Wait == IsleWait.Main || (beforeRoll && Wait == IsleWait.Roll));

        void UseDev(int p, Dev d) { Devs[p].Remove(d); DevPlayedThisTurn = true; ActionsThisTurn++; }

        public bool PlayKnight(int p)
        {
            if (!CanPlayDev(p, Dev.Knight, true)) return false;
            UseDev(p, Dev.Knight); Knights[p]++;
            Ev(IsleEvKind.PlayDev, p, a: (int)Dev.Knight, b: Knights[p], text: $"{Who(p)} played a knight");
            UpdateArmy(p);
            Wait = IsleWait.MoveRobber;
            CheckWin(p);
            return true;
        }

        public bool PlayRoads(int p)
        {
            if (!CanPlayDev(p, Dev.Roads)) return false;
            UseDev(p, Dev.Roads);
            Ev(IsleEvKind.PlayDev, p, a: (int)Dev.Roads, text: $"{Who(p)} played road building");
            FreeRoadsLeft = 2;
            if (LegalRoads(p).Count > 0) Wait = IsleWait.FreeRoads; else FreeRoadsLeft = 0;
            return true;
        }

        public bool PlayPlenty(int p, Res a, Res b)
        {
            if (!CanPlayDev(p, Dev.Plenty)) return false;
            if (a == b ? Bank[(int)a] < 2 : Bank[(int)a] < 1 || Bank[(int)b] < 1) return false;
            UseDev(p, Dev.Plenty);
            var got = new int[5]; got[(int)a]++; got[(int)b]++;
            for (int r = 0; r < 5; r++) { Bank[r] -= got[r]; Hands[p][r] += got[r]; }
            Ev(IsleEvKind.PlayDev, p, a: (int)Dev.Plenty, cards: got, text: $"{Who(p)} played year of plenty");
            return true;
        }

        public bool PlayMonopoly(int p, Res r)
        {
            if (!CanPlayDev(p, Dev.Monopoly)) return false;
            UseDev(p, Dev.Monopoly);
            int n = 0;
            for (int o = 0; o < N; o++) if (o != p) { n += Hands[o][(int)r]; Hands[o][(int)r] = 0; }
            Hands[p][(int)r] += n;
            Ev(IsleEvKind.PlayDev, p, a: (int)Dev.Monopoly, b: n, r: r, text: $"{Who(p)} took every {r.ToString().ToLowerInvariant()} ({n})");
            return true;
        }

        // ---------------------------------------------------------------- trading
        public bool BankTrade(int p, Res give, Res get)
        {
            if (Wait != IsleWait.Main || p != Current || give == get) return false;
            int rate = Rate(p, give);
            if (Hands[p][(int)give] < rate || Bank[(int)get] < 1) return false;
            Hands[p][(int)give] -= rate; Bank[(int)give] += rate;
            Bank[(int)get]--; Hands[p][(int)get]++; ActionsThisTurn++;
            Ev(IsleEvKind.BankTrade, p, a: rate, b: (int)get, r: give, text: $"{Who(p)} traded {rate} {give.ToString().ToLowerInvariant()} for 1 {get.ToString().ToLowerInvariant()}");
            return true;
        }

        /// p offers `give` to `to` for `get`. Executes only if the target (a bot) accepts.
        public bool OfferTrade(int p, int to, int[] give, int[] get)
        {
            if (Wait != IsleWait.Main || p != Current || to == p || to < 0 || to >= N) return false;
            if (give == null || get == null || give.Length != 5 || get.Length != 5) return false;
            int gs = 0, ts = 0;
            for (int r = 0; r < 5; r++) {
                if (give[r] < 0 || get[r] < 0 || give[r] > Hands[p][r] || get[r] > Hands[to][r]) return false;
                if (give[r] > 0 && get[r] > 0) return false;
                gs += give[r]; ts += get[r];
            }
            if (gs == 0 || ts == 0) return false;
            if (!IsleBot.WouldAccept(this, to, give, get)) return false;
            var net = new int[5];
            for (int r = 0; r < 5; r++) {
                Hands[p][r] += get[r] - give[r]; Hands[to][r] += give[r] - get[r];
                net[r] = give[r] - get[r];
            }
            ActionsThisTurn++;
            Ev(IsleEvKind.Trade, p, other: to, cards: net, text: $"{Who(p)} traded with {Who(to)}");
            return true;
        }

        public bool EndTurn(int p)
        {
            if (p != Current || (Wait != IsleWait.Main && Wait != IsleWait.FreeRoads)) return false;
            Devs[p].AddRange(NewDevs[p]); NewDevs[p].Clear();
            FreeRoadsLeft = 0;
            Current = (Current + 1) % N; Turn++;
            Rolled = false; DevPlayedThisTurn = false; ActionsThisTurn = 0;
            Wait = IsleWait.Roll;
            Ev(IsleEvKind.EndTurn, p, other: Current, a: Turn, text: $"{Who(p)} ended the turn");
            CheckWin(Current);   // points gained off-turn (e.g. longest road passing) count at the start of your turn
            return true;
        }

        // ---------------------------------------------------------------- self test
        /// null when every invariant holds, else a description of the first broken one.
        public string? CheckInvariants()
        {
            for (int r = 0; r < 5; r++) {
                int s = Bank[r];
                if (Bank[r] < 0) return $"bank {(Res)r} negative";
                for (int p = 0; p < N; p++) { if (Hands[p][r] < 0) return $"hand {p} {(Res)r} negative"; s += Hands[p][r]; }
                if (s != 19) return $"{(Res)r} total {s}";
            }
            for (int v = 0; v < VertCount; v++)
                if (VertOwner[v] >= 0 && VertAdjVerts[v].Any(u => VertOwner[u] >= 0)) return $"distance rule at {v}";
            for (int p = 0; p < N; p++) {
                if (RoadCount(p) > MaxRoads) return $"roads {p}";
                if (SettlementCount(p) > MaxSettlements) return $"settlements {p}";
                if (CityCount(p) > MaxCities) return $"cities {p}";
            }
            int devs = DevDeck.Count + Knights.Sum();
            for (int p = 0; p < N; p++) devs += Devs[p].Count + NewDevs[p].Count;
            if (devs > 25) return "dev card count";
            if (Wait == IsleWait.Over && (Winner < 0 || Points(Winner, true) < 10)) return "winner without 10 points";
            return null;
        }

        public static string SelfTest(int games)
        {
            int finished = 0, turns = 0, violations = 0; var wins = new int[4]; string firstBad = "";
            for (int i = 1; i <= games; i++) {
                int n = i % 2 == 1 ? 3 : 4;
                var g = new Isle(n, i, i % 3 == 0);
                var rng = new Random(i * 7919);
                int moves = 0;
                while (g.Wait != IsleWait.Over && moves < 1500) {
                    int seat = g.WaitingOn;
                    var m = IsleBot.Decide(g, seat, rng);
                    if (!IsleBot.Apply(g, seat, m)) {
                        violations++;
                        if (firstBad == "") firstBad = $"game {i}: illegal bot move {m.A} in {g.Wait}";
                        if (!g.EndTurn(g.Current)) break;
                    }
                    moves++;
                    var bad = g.CheckInvariants();
                    if (bad != null) { violations++; if (firstBad == "") firstBad = $"game {i}: {bad}"; }
                }
                if (g.Wait == IsleWait.Over) { finished++; turns += g.Turn; wins[g.Winner]++; }
            }
            string s = $"games {games}, finished {finished}, avg turns {(finished > 0 ? turns / finished : 0)}, winners [{string.Join(", ", wins)}], violations {violations}";
            return firstBad == "" ? s : s + " (" + firstBad + ")";
        }
    }

    public static class IsleBot
    {
        public enum Act { Setup, SetupRoad, Roll, Discard, Robber, Steal, Build, BuyDev, Knight, Roads, Plenty, Monopoly, Bank, EndTurn }
        public struct Move { public Act A; public int Index, Kind, Target; public Res R1, R2; public int[] Cards; }

        const int ActionCap = 30;

        public static Move Decide(Isle g, int seat, Random rng)
        {
            switch (g.Wait) {
                case IsleWait.SetupSettlement: {
                    var legal = g.LegalSettlements(seat);
                    int best = legal.OrderByDescending(v => VertValue(g, v, seat) + rng.NextDouble() * 0.3).First();
                    return new Move { A = Act.Setup, Index = best };
                }
                case IsleWait.SetupRoad: {
                    var legal = g.LegalRoads(seat);
                    int best = legal.OrderByDescending(e => SpotScore(g, seat, Isle.OtherEnd(e, g.LastSetupVert)) + rng.NextDouble() * 0.1).First();
                    return new Move { A = Act.SetupRoad, Index = best };
                }
                case IsleWait.Roll:
                    return WantKnight(g, seat) ? new Move { A = Act.Knight } : new Move { A = Act.Roll };
                case IsleWait.Discard: return new Move { A = Act.Discard, Cards = DiscardPick(g, seat) };
                case IsleWait.MoveRobber: return new Move { A = Act.Robber, Index = RobberTile(g, seat, rng) };
                case IsleWait.Steal: {
                    var t = g.RobberTargets(seat).OrderByDescending(o => g.Points(o, false) * 10 + g.HandCount(o)).First();
                    return new Move { A = Act.Steal, Target = t };
                }
                case IsleWait.FreeRoads: {
                    if (g.ActionsThisTurn >= ActionCap) return new Move { A = Act.EndTurn };
                    int e = BestRoad(g, seat, out _);
                    return e >= 0 ? new Move { A = Act.Build, Kind = 0, Index = e } : new Move { A = Act.EndTurn };
                }
                case IsleWait.Main: return MainMove(g, seat, rng);
            }
            return new Move { A = Act.EndTurn };
        }

        public static bool Apply(Isle g, int seat, Move m) => m.A switch {
            Act.Setup => g.PlaceSetup(seat, m.Index),
            Act.SetupRoad => g.PlaceSetupRoad(seat, m.Index),
            Act.Roll => g.Roll(seat),
            Act.Discard => g.Discard(seat, m.Cards ?? new int[5]),
            Act.Robber => g.MoveRobber(seat, m.Index),
            Act.Steal => g.Steal(seat, m.Target),
            Act.Build => g.Build(seat, m.Kind, m.Index),
            Act.BuyDev => g.BuyDev(seat),
            Act.Knight => g.PlayKnight(seat),
            Act.Roads => g.PlayRoads(seat),
            Act.Plenty => g.PlayPlenty(seat, m.R1, m.R2),
            Act.Monopoly => g.PlayMonopoly(seat, m.R1),
            Act.Bank => g.BankTrade(seat, m.R1, m.R2),
            Act.EndTurn => g.EndTurn(seat),
            _ => false
        };

        /// Would `seat` take a deal where it receives `give` and pays `get`?
        public static bool WouldAccept(Isle g, int seat, int[] give, int[] get)
        {
            if (give == null || get == null || give.Length != 5 || get.Length != 5) return false;
            for (int r = 0; r < 5; r++) if (get[r] < 0 || give[r] < 0 || g.Hands[seat][r] < get[r]) return false;
            if (g.Points(g.Current, false) >= 8 && g.Current != seat) return false;   // don't feed a near-winner
            int target = Target(g, seat);
            var need = target >= 0 ? Isle.Cost(target) : new int[5];
            double value = 0; int gCount = 0, pCount = 0;
            for (int r = 0; r < 5; r++) {
                int shortBefore = Math.Max(0, need[r] - g.Hands[seat][r]);
                int spare = Math.Max(0, g.Hands[seat][r] - need[r]);
                value += give[r] * (shortBefore > 0 ? 2.0 : 1.0);
                value -= get[r] * (get[r] <= spare ? 1.0 : 2.5);
                gCount += give[r]; pCount += get[r];
            }
            return gCount >= pCount && value > 0.01;
        }

        // ---------------------------------------------------------------- main phase
        static Move MainMove(Isle g, int seat, Random rng)
        {
            if (g.ActionsThisTurn >= ActionCap) return new Move { A = Act.EndTurn };
            var hand = g.Hands[seat];

            var cities = g.LegalCities(seat);
            if (cities.Count > 0 && g.CanAfford(seat, 2))
                return new Move { A = Act.Build, Kind = 2, Index = cities.OrderByDescending(v => TilePips(g, v)).First() };
            var spots = g.LegalSettlements(seat);
            if (spots.Count > 0 && g.CanAfford(seat, 1))
                return new Move { A = Act.Build, Kind = 1, Index = spots.OrderByDescending(v => VertValue(g, v, seat)).First() };

            // development cards
            if (!g.DevPlayedThisTurn) {
                if (g.Devs[seat].Contains(Dev.Knight) && WantKnight(g, seat)) return new Move { A = Act.Knight };
                int roadSpot = BestRoad(g, seat, out double roadScore);
                if (g.Devs[seat].Contains(Dev.Roads) && spots.Count == 0 && roadSpot >= 0 && roadScore > 0
                    && g.SettlementCount(seat) < Isle.MaxSettlements) return new Move { A = Act.Roads };
                if (g.Devs[seat].Contains(Dev.Monopoly)) {
                    int bestR = 0, bestN = -1;
                    for (int r = 0; r < 5; r++) {
                        int n = 0; for (int o = 0; o < g.N; o++) if (o != seat) n += g.Hands[o][r];
                        if (n > bestN) { bestN = n; bestR = r; }
                    }
                    if (bestN >= 3) return new Move { A = Act.Monopoly, R1 = (Res)bestR };
                }
                if (g.Devs[seat].Contains(Dev.Plenty)) {
                    int t = Target(g, seat);
                    if (t >= 0) {
                        var miss = Missing(hand, Isle.Cost(t));
                        var want = new List<Res>();
                        for (int r = 0; r < 5; r++) for (int k = 0; k < miss[r]; k++) want.Add((Res)r);
                        if (want.Count >= 1 && want.Count <= 2) {
                            if (want.Count == 1) want.Add((Res)Enumerable.Range(0, 5).OrderBy(r => hand[r]).First());
                            var a = want[0]; var b = want[1];
                            bool ok = a == b ? g.Bank[(int)a] >= 2 : g.Bank[(int)a] >= 1 && g.Bank[(int)b] >= 1;
                            if (ok) return new Move { A = Act.Plenty, R1 = a, R2 = b };
                        }
                    }
                }
            }

            // trade with the bank / a harbor when it completes a build
            var kinds = new List<int>();
            if (cities.Count > 0) kinds.Add(2);
            if (spots.Count > 0) kinds.Add(1);
            if (g.DevDeck.Count > 0) kinds.Add(3);
            BestRoad(g, seat, out double rs);
            if (rs > 0 && spots.Count == 0 && g.SettlementCount(seat) < Isle.MaxSettlements) kinds.Add(0);
            foreach (int k in kinds) {
                if (g.CanAfford(seat, k)) break;   // affordable already, handled below
                var tr = TradeToward(g, seat, Isle.Cost(k));
                if (tr.HasValue) return new Move { A = Act.Bank, R1 = tr.Value.give, R2 = tr.Value.get };
            }

            // dev card with spare wool/grain/ore
            if (g.DevDeck.Count > 0 && g.CanAfford(seat, 3)) {
                int t = cities.Count > 0 ? 2 : spots.Count > 0 ? 1 : -1;
                bool spare = true;
                if (t >= 0) {
                    var need = Isle.Cost(t); var dc = Isle.Cost(3);
                    for (int r = 0; r < 5; r++) if (hand[r] - dc[r] < Math.Min(hand[r], need[r])) spare = false;
                }
                if (spare || g.HandCount(seat) > 7) return new Move { A = Act.BuyDev };
            }

            // road toward the best reachable free spot
            if (g.CanAfford(seat, 0)) {
                int e = BestRoad(g, seat, out double score);
                bool useful = score > 0 && spots.Count == 0 && g.SettlementCount(seat) < Isle.MaxSettlements;
                if (e >= 0 && (useful || g.HandCount(seat) > 7 || LongestRace(g, seat))) return new Move { A = Act.Build, Kind = 0, Index = e };
            }
            return new Move { A = Act.EndTurn };
        }

        // a road extends the longest road race: we are close to taking/keeping it
        static bool LongestRace(Isle g, int seat)
        {
            if (g.LongestHolder == seat || g.RoadCount(seat) >= Isle.MaxRoads) return false;
            int mine = g.LongestRoad(seat);
            int best = g.LongestHolder >= 0 ? g.LongestRoad(g.LongestHolder) : 4;
            return mine >= 3 && mine >= best - 1 && g.Points(seat, true) >= 7;
        }

        /// Which build the bot is working toward: city > settlement > dev > road (-1 none).
        static int Target(Isle g, int seat)
        {
            if (g.LegalCities(seat).Count > 0) return 2;
            if (g.LegalSettlements(seat).Count > 0) return 1;
            if (g.DevDeck.Count > 0) return 3;
            if (g.LegalRoads(seat).Count > 0) return 0;
            return -1;
        }

        static int[] Missing(int[] hand, int[] need)
        {
            var m = new int[5]; for (int r = 0; r < 5; r++) m[r] = Math.Max(0, need[r] - hand[r]); return m;
        }

        static (Res give, Res get)? TradeToward(Isle g, int seat, int[] need)
        {
            var hand = g.Hands[seat]; var miss = Missing(hand, need);
            int missing = miss.Sum(); if (missing == 0) return null;
            int capacity = 0; int bestGive = -1; double bestSurplus = 0;
            for (int r = 0; r < 5; r++) {
                int surplus = hand[r] - need[r]; if (surplus <= 0) continue;
                int rate = g.Rate(seat, (Res)r);
                capacity += surplus / rate;
                if (surplus >= rate && (double)surplus / rate > bestSurplus) { bestSurplus = (double)surplus / rate; bestGive = r; }
            }
            if (bestGive < 0 || capacity < missing) return null;
            for (int r = 0; r < 5; r++) if (miss[r] > g.Bank[r]) return null;
            int get = Enumerable.Range(0, 5).First(r => miss[r] > 0);
            return ((Res)bestGive, (Res)get);
        }

        static bool WantKnight(Isle g, int seat)
        {
            if (g.DevPlayedThisTurn || !g.Devs[seat].Contains(Dev.Knight)) return false;
            if (g.Wait != IsleWait.Roll && g.Wait != IsleWait.Main) return false;
            if (Isle.TileVerts[g.Robber].Any(v => g.VertOwner[v] == seat)) return true;
            int k = g.Knights[seat] + 1;
            return k >= 3 && g.ArmyHolder != seat && (g.ArmyHolder < 0 || k > g.Knights[g.ArmyHolder]);
        }

        static int[] DiscardPick(Isle g, int seat)
        {
            var h = (int[])g.Hands[seat].Clone(); var cards = new int[5];
            int n = g.HandCount(seat) / 2;
            int[] keepOrder = { 4, 3, 1, 0, 2 };   // when tied, discard wool first, ore last
            for (int i = 0; i < n; i++) {
                int pick = -1;
                foreach (int r in keepOrder.Reverse()) if (h[r] > 0 && (pick < 0 || h[r] > h[pick])) pick = r;
                h[pick]--; cards[pick]++;
            }
            return cards;
        }

        static int RobberTile(Isle g, int seat, Random rng)
        {
            int leader = -1;
            for (int o = 0; o < g.N; o++) if (o != seat && (leader < 0 || g.Points(o, false) > g.Points(leader, false))) leader = o;
            int best = -1; double bestS = double.NegativeInfinity;
            for (int t = 0; t < Isle.TileCount; t++) {
                if (t == g.Robber) continue;
                double s = 0; bool own = false;
                foreach (int v in Isle.TileVerts[t]) {
                    int o = g.VertOwner[v];
                    if (o == seat) own = true;
                    else if (o >= 0) {
                        double w = (g.VertCity[v] ? 2 : 1) * Math.Max(1, Isle.Pips(g.Numbers[t])) * (1 + g.Points(o, false) * 0.25);
                        if (o == leader) w *= 1.6;
                        if (g.HandCount(o) > 0) w += 1;
                        s += w;
                    }
                }
                if (own) s -= 1000;
                s += rng.NextDouble() * 0.1;
                if (s > bestS) { bestS = s; best = t; }
            }
            return best;
        }

        // ---------------------------------------------------------------- spot values
        static double[] Production(Isle g, int seat)
        {
            var p = new double[5];
            for (int v = 0; v < Isle.VertCount; v++) {
                if (g.VertOwner[v] != seat) continue;
                foreach (int t in Isle.VertTiles[v]) {
                    var y = Isle.Yield(g.Tiles[t]); if (y == null) continue;
                    p[(int)y] += Isle.Pips(g.Numbers[t]) * (g.VertCity[v] ? 2 : 1);
                }
            }
            return p;
        }

        static double TilePips(Isle g, int v)
        {
            double s = 0;
            foreach (int t in Isle.VertTiles[v]) s += Isle.Pips(g.Numbers[t]) * (t == g.Robber ? 0.5 : 1);
            return s;
        }

        /// Value of settling at v: dice pips + resource diversity + resources not yet produced + harbor.
        static double VertValue(Isle g, int v, int seat)
        {
            var prod = Production(g, seat);
            var kinds = new HashSet<Res>();
            double s = 0;
            foreach (int t in Isle.VertTiles[v]) {
                var y = Isle.Yield(g.Tiles[t]); if (y == null) continue;
                s += Isle.Pips(g.Numbers[t]) * (t == g.Robber ? 0.5 : 1);
                kinds.Add(y.Value);
            }
            s += kinds.Count * 1.2;
            foreach (var k in kinds) if (prod[(int)k] == 0) s += 1.5;
            foreach (var h in Isle.Harbors) {
                if (h.V1 != v && h.V2 != v) continue;
                if (h.Kind == null) s += 1;
                else {
                    double hp = prod[(int)h.Kind.Value];
                    foreach (int t in Isle.VertTiles[v]) if (Isle.Yield(g.Tiles[t]) == h.Kind) hp += Isle.Pips(g.Numbers[t]);
                    s += hp >= 5 ? 2.5 : 0.5;
                }
            }
            return s;
        }

        static bool Settleable(Isle g, int v) => g.VertOwner[v] < 0 && Isle.VertAdjVerts[v].All(u => g.VertOwner[u] < 0);

        /// Best settle-able spot reachable from vertex `from` within 3 steps, discounted by distance.
        static double SpotScore(Isle g, int seat, int from)
        {
            var dist = new Dictionary<int, int> { [from] = 0 };
            var q = new Queue<int>(); q.Enqueue(from);
            double best = 0;
            while (q.Count > 0) {
                int v = q.Dequeue(); int d = dist[v];
                if (Settleable(g, v)) best = Math.Max(best, VertValue(g, v, seat) / (1 + d));
                if (d >= 3) continue;
                if (g.VertOwner[v] >= 0 && g.VertOwner[v] != seat) continue;
                foreach (int e in Isle.VertEdges[v]) {
                    if (g.EdgeOwner[e] >= 0 && g.EdgeOwner[e] != seat) continue;
                    int u = Isle.OtherEnd(e, v);
                    if (dist.ContainsKey(u)) continue;
                    dist[u] = d + 1; q.Enqueue(u);
                }
            }
            return best;
        }

        static bool Anchored(Isle g, int seat, int v, int except) =>
            g.VertOwner[v] == seat || Isle.VertEdges[v].Any(e => e != except && g.EdgeOwner[e] == seat);

        /// Best legal road by the spot it leads to (scored from its new, un-anchored end). -1 if none legal.
        static int BestRoad(Isle g, int seat, out double score)
        {
            score = 0; int best = -1; double bestS = -1;
            foreach (int e in g.LegalRoads(seat)) {
                double s = 0;
                foreach (int v in Isle.EdgeVerts[e])
                    if (!Anchored(g, seat, v, e) && !(g.VertOwner[v] >= 0 && g.VertOwner[v] != seat)) s = Math.Max(s, SpotScore(g, seat, v));
                if (s > bestS) { bestS = s; best = e; }
            }
            score = Math.Max(0, bestS);
            return best;
        }
    }
}
