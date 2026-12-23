using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Avalon.Game
{
    /// The shared base for the smaller table games (Landlords, Race Home, Checkers, Dominoes, Chess and the card games).
    /// A game fills in its rules (Setup, Current, BotStep, MyActs, Score) and builds its pieces on Board; the base runs
    /// the bots' turns, keeps the log and the banner, and gives the pieces: boxes, turned (lathe) pieces, island models, dice.
    /// GameUI.Mini draws the HUD from Status / Acts / Score, so every game gets the same look.
    public abstract class MiniTable : MonoBehaviour
    {
        public static MiniTable I;
        public class Info { public string Id, Name, Sub, Rules; public int Min, Max, Def; public Func<GameObject, MiniTable> Make; }
        public static readonly List<Info> All = new() {
            new Info { Id = "landlords", Name = "Landlords", Min = 2, Max = 6, Def = 4, Make = g => g.AddComponent<LandlordsTable>(),
                Sub = "Buy the harbour streets, build cottages, collect the rent.",
                Rules = "Roll and walk the 40 squares. Buy what you land on, own a whole colour to build. Last one solvent, or the richest after 30 rounds, wins." },
            new Info { Id = "racehome", Name = "Race Home", Min = 2, Max = 4, Def = 4, Make = g => g.AddComponent<RaceHomeTable>(),
                Sub = "Four pawns each, one die, a lot of knocking each other home.",
                Rules = "Roll a 6 to bring a pawn out. Land on a rival to send it back. Get all four pawns home first. A 6 rolls again." },
            new Info { Id = "checkers", Name = "Checkers", Min = 2, Max = 2, Def = 2, Make = g => g.AddComponent<CheckersTable>(),
                Sub = "The classic: jump, capture, crown your pieces.",
                Rules = "Move diagonally forward. Jumps are forced and can chain. Reach the far row to crown a king that moves both ways." },
            new Info { Id = "dominoes", Name = "Dominoes", Min = 2, Max = 4, Def = 3, Make = g => g.AddComponent<DominoesTable>(),
                Sub = "Match the ends, block the table, empty your hand first.",
                Rules = "Play a tile whose number matches an open end, or draw. First to empty the hand wins the round; three round wins take the game." },
            new Info { Id = "chess", Name = "Chess", Min = 2, Max = 2, Def = 2, Make = g => g.AddComponent<ChessTable>(),
                Sub = "The real thing: a Staunton set, ten-minute clocks, a bot that thinks.",
                Rules = "Standard chess rules with castling, en passant and promotion. Checkmate wins; stalemate, repetition and the 50-move rule draw. Run out of time and you lose." },
            new Info { Id = "poker", Name = "Texas Hold'em", Min = 2, Max = 6, Def = 4, Make = g => g.AddComponent<PokerTable>(),
                Sub = "No-limit hold'em: two cards each, five on the board, all in.",
                Rules = "Make the best five-card hand from your two cards and the five on the board. Bet, call, raise or fold. Blinds double every five hands; the biggest stack after 30 hands wins." },
            new Info { Id = "blackjack", Name = "Blackjack", Min = 1, Max = 5, Def = 3, Make = g => g.AddComponent<BlackjackTable>(),
                Sub = "Beat the dealer to 21 from a six-deck shoe.",
                Rules = "Get closer to 21 than the dealer without going over. Hit, stand, double or split. Dealer stands on 17, blackjack pays 3 to 2. Richest after 15 rounds wins." },
            new Info { Id = "hearts", Name = "Hearts", Min = 4, Max = 4, Def = 4, Make = g => g.AddComponent<HeartsTable>(),
                Sub = "Pass three, dodge the hearts, never eat the queen of spades.",
                Rules = "Follow suit; the highest card of the led suit takes the trick. Hearts are a point each, the queen of spades 13. Take them all to shoot the moon. Lowest score when someone hits 100 wins." },
        };
        public static Info Find(string id) => All.FirstOrDefault(i => i.Id == id);

        public Info Meta; public int N, Me = 0, Winner = -1, Round = 1;
        public bool AutoMe; public float Speed = 1f, BotDelay = 1.0f;
        public string Status = "", Hint = "";
        public readonly List<string> Log = new();
        public class Act { public string Label; public Action Do; public bool On = true, Primary; }
        public readonly List<Act> Acts = new();
        public string FlashText = ""; public float FlashT = -10f; public bool FlashGood = true;
        public int Busy;   /* animations running: the bots and your buttons wait for them */
        protected System.Random Rng; public Transform Board; public Vector3 C; public float AreaW, AreaD;
        float _botAt;

        public abstract int Current { get; }
        protected abstract void Setup();
        protected abstract void BotStep(int seat);
        protected abstract void MyActs();
        public abstract string Score(int seat);
        public virtual bool Out(int seat) => false;
        public virtual string WinText => Winner >= N ? "It's a draw" : Winner == Me ? "You win!" : Name(Winner) + " wins";
        public virtual void Pick(GameObject go) { }
        public bool MyTurn => Winner < 0 && Busy == 0 && Current == Me && !AutoMe;
        public string Name(int s) => s == Me ? "You" : GameController.NameOf(s);
        public static Color Col(int s) => s < IsleTable.PColor.Length ? IsleTable.PColor[s] : Extra[(s - IsleTable.PColor.Length) % Extra.Length];
        static readonly Color[] Extra = { new(0.22f, 0.62f, 0.30f), new(0.55f, 0.30f, 0.70f), new(0.20f, 0.65f, 0.70f), new(0.85f, 0.75f, 0.20f) };

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; if (SeatedBots.I != null) SeatedBots.I.Rebuild(); }

        public void Begin(Info info, int players, int seed, Transform root)
        {
            I = this; Meta = info; N = Mathf.Clamp(players, info.Min, info.Max); Rng = new System.Random(seed);
            float depth = SeatedBots.TopZ1 - SeatedBots.NearZ;
            AreaD = depth * 0.86f; AreaW = Mathf.Min(SeatedBots.TopX * 2f - 0.16f, 1.6f);
            C = new Vector3(0f, 0f, (SeatedBots.NearZ + SeatedBots.TopZ1) * 0.5f + 0.03f);
            Board = new GameObject(info.Name + " board").transform; Board.SetParent(transform, false);
            var gl = Camera.main != null ? Camera.main.GetComponent<Glow>() : null;
            if (gl != null) { gl.Threshold = 1.7f; gl.Intensity = 0.3f; }
            Setup();
            NoProbes();
            _botAt = Time.time + 1.6f;
            if (SeatedBots.I != null) SeatedBots.I.Rebuild();
        }

        protected void NoProbes()
        {
            foreach (var r in Board.GetComponentsInChildren<Renderer>(true)) {
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
        }

        protected virtual void Update()
        {
            if (Winner >= 0 || Busy > 0) return;
            int c = Current; if (c < 0) return;
            if (c == Me && !AutoMe) { _botAt = Mathf.Max(_botAt, Time.time + 0.35f); return; }
            if (Time.time < _botAt) return;
            _botAt = Time.time + BotDelay / Mathf.Max(0.3f, Speed);
            BotStep(c);
        }

        /// your options right now, rebuilt by the HUD when they change
        public void RefreshActs() { Acts.Clear(); if (MyTurn) MyActs(); }
        protected void Add(string label, Action a, bool primary = false, bool on = true) => Acts.Add(new Act { Label = label, Do = () => { if (MyTurn) { a(); Sfx.Ui("click"); } }, Primary = primary, On = on });

        public void Say(string s) { Log.Add(You(s)); if (Log.Count > 6) Log.RemoveAt(0); }
        static readonly System.Text.RegularExpressions.Regex _you = new(@"(^|[:,.;] |\n)You ([a-z]+)\b");
        /// "You bets" -> "You bet", "You is" -> "You are": lines are written for any seat name
        public static string You(string s) => string.IsNullOrEmpty(s) || !s.Contains("You ") ? s : _you.Replace(s, m =>
        {
            string v = m.Groups[2].Value, f = v;
            if (v == "is") f = "are"; else if (v == "has") f = "have"; else if (v == "was") f = "were"; else if (v == "goes") f = "go"; else if (v == "does") f = "do";
            else if (v.EndsWith("ches") || v.EndsWith("shes") || v.EndsWith("sses") || v.EndsWith("xes")) f = v.Substring(0, v.Length - 2);
            else if (v.EndsWith("s") && !v.EndsWith("ss") && v.Length > 2) f = v.Substring(0, v.Length - 1);
            return m.Groups[1].Value + "You " + f;
        });
        public void Flash(string s, bool good = true) { FlashText = s; FlashT = Time.time; FlashGood = good; }
        protected void Win(int seat)
        {
            Winner = seat; Say(WinText); Flash(WinText, seat == Me);
            Sfx.Ui(seat == Me ? "good" : "bad");
            Debug.Log($"PLAYTEST winner {seat} {Meta.Id} round {Round}");
        }
        protected int R(int n) => Rng.Next(n);
        protected float Rf(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

        protected void Draw()
        {
            Winner = N; Say("It's a draw"); Flash("It's a draw"); Sfx.Ui("chip");
            Debug.Log($"PLAYTEST winner -1 {Meta.Id} round {Round} draw");
        }

        /// the wooden tray every game sits in: a frame and a felt (or printed) top; returns the height of the top
        protected float Tray(float w, float d, Color felt, Texture top = null)
        {
            var wood = Resources.Load<Texture2D>("Box/wood_diff");
            Box("Frame", w + 0.07f, d + 0.07f, 0.022f, Lit(new Color(0.80f, 0.60f, 0.40f), 0.28f, wood), C);
            if (top == null) Box("Mat", w, d, 0.026f, Lit(felt, 0.04f, Felt()), C);
            else Slab("Board", w, d, 0.026f, Lit(Color.white, 0.18f, top), Lit(new Color(0.30f, 0.20f, 0.12f), 0.2f, wood), C);
            return 0.0265f;
        }
        static Texture2D _felt;
        protected static Texture2D Felt()
        {
            if (_felt != null) return _felt;
            int n = 128; _felt = new Texture2D(n, n, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, name = "minifelt" };
            var px = new Color[n * n]; var rr = new System.Random(11);
            for (int i = 0; i < px.Length; i++) { float v = 0.86f + (float)rr.NextDouble() * 0.14f; px[i] = new Color(v, v, v); }
            _felt.SetPixels(px); _felt.Apply(); return _felt;
        }
        /// a spot around the table for seat s (you sit nearest the camera)
        protected Vector3 SeatSpot(int s, float rx, float rz)
        {
            float a = (-90f - s * 360f / N) * Mathf.Deg2Rad;
            return C + new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz);
        }

        // ---------- pieces ----------
        protected static Material Lit(Color c, float gloss = 0.3f, Texture tex = null) => IsleTable.Lit(c, gloss, tex);
        protected static Texture2D Tex(string name) => Resources.Load<Texture2D>("Mini/" + name);
        public GameObject Box(string name, float w, float d, float h, Material m, Vector3 pos, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
            go.transform.SetParent(parent != null ? parent : Board, false);
            go.transform.localScale = new Vector3(w, h, d); go.transform.position = pos + Vector3.up * h * 0.5f;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }
        public GameObject MeshObj(string name, Mesh mesh, Material m, Vector3 pos, Transform parent = null, bool collider = false)
        {
            var go = new GameObject(name); go.transform.SetParent(parent != null ? parent : Board, false); go.transform.position = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }
        /// a flat textured slab: the printed boards, cards and tiles (top face carries the whole texture)
        public GameObject Slab(string name, float w, float d, float h, Material top, Material side, Vector3 pos, Transform parent = null)
        {
            var root = new GameObject(name); root.transform.SetParent(parent != null ? parent : Board, false); root.transform.position = pos;
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube); body.name = "Side"; body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(w, h, d); body.transform.localPosition = Vector3.up * h * 0.5f; body.GetComponent<Renderer>().sharedMaterial = side;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "Top"; q.transform.SetParent(root.transform, false);
            UnityEngine.Object.Destroy(q.GetComponent<Collider>());
            q.transform.localScale = new Vector3(w, d, 1f); q.transform.localPosition = Vector3.up * (h + 0.0004f); q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.GetComponent<Renderer>().sharedMaterial = top;
            return root;
        }
        /// a turned piece: the profile is (radius, height) points from the bottom centre up to the top centre
        public static Mesh Lathe(Vector2[] prof, int seg = 28)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < prof.Length - 1; i++) {
                Vector2 a = prof[i], b = prof[i + 1]; var d = (b - a).normalized; var nn = new Vector2(d.y, -d.x);
                int s0 = v.Count;
                for (int k = 0; k <= seg; k++) {
                    float ang = k * Mathf.PI * 2f / seg; float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                    v.Add(new Vector3(a.x * cs, a.y, a.x * sn)); n.Add(new Vector3(nn.x * cs, nn.y, nn.x * sn));
                    v.Add(new Vector3(b.x * cs, b.y, b.x * sn)); n.Add(new Vector3(nn.x * cs, nn.y, nn.x * sn));
                }
                for (int k = 0; k < seg; k++) { int p = s0 + k * 2; t.AddRange(new[] { p, p + 1, p + 2, p + 1, p + 3, p + 2 }); }
            }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }
        public static Mesh Disc(float r, float h, float bevel = 0.15f)
        {
            float b = Mathf.Min(h * 0.45f, r * bevel);
            return Lathe(new[] { new Vector2(0f, 0f), new Vector2(r - b, 0f), new Vector2(r, b), new Vector2(r, h - b), new Vector2(r - b, h), new Vector2(r * 0.72f, h), new Vector2(r * 0.70f, h - b * 0.6f), new Vector2(0f, h - b * 0.6f) });
        }
        public static Mesh PawnMesh(float s)
        {
            return Lathe(new[] { new Vector2(0f, 0f), new Vector2(0.50f, 0f), new Vector2(0.52f, 0.06f), new Vector2(0.46f, 0.14f), new Vector2(0.30f, 0.22f), new Vector2(0.20f, 0.42f),
                new Vector2(0.16f, 0.62f), new Vector2(0.30f, 0.68f), new Vector2(0.20f, 0.74f), new Vector2(0.30f, 0.82f), new Vector2(0.33f, 0.92f), new Vector2(0.28f, 1.02f),
                new Vector2(0.14f, 1.10f), new Vector2(0f, 1.12f) }.Select(p => p * s).ToArray(), 30);
        }
        public static Mesh CupMesh(float r, float h)
        {
            return Lathe(new[] { new Vector2(0f, h * 0.90f), new Vector2(r * 0.62f, h * 0.90f), new Vector2(r * 0.78f, h * 0.5f), new Vector2(r * 0.86f, h * 0.06f), new Vector2(r * 0.90f, 0f),
                new Vector2(r, 0f), new Vector2(r * 1.04f, h * 0.02f), new Vector2(r * 0.98f, h * 0.08f), new Vector2(r * 0.88f, h * 0.5f), new Vector2(r * 0.80f, h * 0.96f), new Vector2(r * 0.70f, h), new Vector2(0f, h) }, 32);
        }

        static readonly Dictionary<string, GameObject> _prefabs = new();
        /// one of the island models (Resources/Isle), scaled so its biggest side is `size`, standing on its base
        protected string Is(int s) => s == Me ? "You are" : Name(s) + " is";
        public static Transform Model(string id, float size, Transform parent, bool center = false)
        {
            if (!_prefabs.TryGetValue(id, out var pf)) _prefabs[id] = pf = Resources.Load<GameObject>("Isle/" + id);
            var holder = new GameObject(id).transform; holder.SetParent(parent, false);
            if (pf == null) { Debug.LogWarning("[Avalon] missing Resources/Isle/" + id); return holder; }
            var inner = new GameObject("m").transform; inner.SetParent(holder, false);
            var go = Instantiate(pf, inner, false);
            var rs = go.GetComponentsInChildren<Renderer>(false); if (rs.Length == 0) return holder;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float ls = Mathf.Max(1e-5f, holder.lossyScale.x);
            float big = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) / ls; if (big < 1e-6f) return holder;
            inner.localScale = Vector3.one * (size / big);
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var off = holder.InverseTransformPoint(center ? b.center : new Vector3(b.center.x, b.min.y, b.center.z));
            inner.localPosition -= off;
            foreach (var r in rs) {
                IsleTable.BakeTinyScale(r);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
            var an = go.GetComponentInChildren<Animation>();
            if (an != null) { foreach (AnimationState st in an) { if (st.name.Contains("Idle")) { an.Play(st.name); break; } } }
            return holder;
        }
        public static Quaternion DieUp(int n, float yaw) => Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(IsleTable.DieRot[Mathf.Clamp(n, 1, 6)]);
        public Transform Die(float size, Transform parent = null) => Model("dice", size, parent != null ? parent : Board, true);

        /// dice thrown from `from` onto spots `to`, tumbling, bouncing twice and settling on `faces`
        protected IEnumerator Throw(Transform[] dice, int[] faces, Vector3[] to, float size)
        {
            Busy++;
            float S = Mathf.Max(0.5f, Speed), dur = 0.75f / S;
            var from = dice.Select(d => d.position).ToArray(); var spin = dice.Select(_ => UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(700f, 1100f)).ToArray();
            var r0 = dice.Select(d => d.rotation).ToArray();
            Sfx.At("slide", to[0], 0.6f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / dur) {
                float e = 1f - Mathf.Pow(1f - t, 2.2f);
                float hop = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2.5f)) * (1f - t) * 0.09f;
                for (int i = 0; i < dice.Length; i++) {
                    if (!dice[i]) continue;
                    dice[i].position = Vector3.Lerp(from[i], to[i], e) + Vector3.up * (size * 0.5f + hop);
                    dice[i].rotation = Quaternion.Euler(spin[i] * (1f - t) * (1f - t) * Time.deltaTime) * dice[i].rotation;
                }
                yield return null;
            }
            for (float t = 0f; t < 1f; t += Time.deltaTime / (0.18f / S)) {
                for (int i = 0; i < dice.Length; i++) if (dice[i]) dice[i].rotation = Quaternion.Slerp(dice[i].rotation, DieUp(faces[i], (i * 37 + faces[i] * 11) % 30 - 15), t);
                yield return null;
            }
            for (int i = 0; i < dice.Length; i++) if (dice[i]) { dice[i].rotation = DieUp(faces[i], (i * 37 + faces[i] * 11) % 30 - 15); dice[i].position = to[i] + Vector3.up * size * 0.5f; }
            Sfx.At("place", to[0], 0.5f);
            Busy--;
        }

        /// a piece hops from square to square along `path`
        protected IEnumerator HopAlong(Transform piece, IList<Vector3> path, float height = 0.035f, float perStep = 0.2f)
        {
            Busy++;
            foreach (var p in path) {
                var a = piece.position; float d = perStep / Mathf.Max(0.5f, Speed);
                for (float t = 0f; t < 1f; t += Time.deltaTime / d) {
                    float e = Mathf.SmoothStep(0f, 1f, t);
                    piece.position = Vector3.Lerp(a, p, e) + Vector3.up * Mathf.Sin(t * Mathf.PI) * height;
                    yield return null;
                }
                piece.position = p; Sfx.At("place", p, 0.35f);
            }
            Busy--;
        }
        protected IEnumerator Glide(Transform piece, Vector3 to, float dur, float height = 0.05f, Quaternion? rot = null)
        {
            Busy++;
            var a = piece.position; var ra = piece.rotation; dur /= Mathf.Max(0.5f, Speed);
            for (float t = 0f; t < 1f; t += Time.deltaTime / dur) {
                float e = Mathf.SmoothStep(0f, 1f, t);
                piece.position = Vector3.Lerp(a, to, e) + Vector3.up * Mathf.Sin(t * Mathf.PI) * height;
                if (rot.HasValue) piece.rotation = Quaternion.Slerp(ra, rot.Value, e);
                yield return null;
            }
            piece.position = to; if (rot.HasValue) piece.rotation = rot.Value;
            Busy--;
        }
        protected void Wait(float sec, Action then) => StartCoroutine(WaitCo(sec, then));
        IEnumerator WaitCo(float sec, Action then) { Busy++; yield return new WaitForSeconds(sec / Mathf.Max(0.5f, Speed)); Busy--; then(); }

        /// the selection glow: a thin bright ring under a piece or square
        protected GameObject Ring(float r, Color c, Vector3 at, Transform parent = null)
        {
            var m = Lit(c, 0.2f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 1.6f);
            var ring = Lathe(new[] { new Vector2(r * 0.80f, 0f), new Vector2(r, 0f), new Vector2(r, 0.003f), new Vector2(r * 0.80f, 0.003f), new Vector2(r * 0.80f, 0f) }, 32);
            return MeshObj("Ring", ring, m, at, parent);
        }
    }
}
