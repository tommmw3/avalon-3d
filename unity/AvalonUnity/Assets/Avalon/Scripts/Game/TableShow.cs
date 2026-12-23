using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Avalon.Core;
using UnityEngine;

namespace Avalon.Game
{
    /// Plays the table the way the real box game is played (shuffle, deal, team tokens, face-down votes
    /// flipped together, mission cards shuffled and turned one by one). Watches the game state, so it
    /// works the same offline, as an online host or as an online guest. While it animates, Busy holds
    /// the bots and hides your action buttons, so every step can be seen.
    public class TableShow : MonoBehaviour
    {
        public static TableShow I;
        public static float Speed = 1f;        // the rules trailer runs it a little faster
        public static bool AutoAck;            // the trailer closes the "this is your card" panel by itself
        public static bool Busy => I != null && I._busy > 0 && Time.time < I._busyUntil;

        public enum Stage { Waiting, Shuffle, Deal, Reveal, Play }
        public Stage Now = Stage.Waiting;
        public bool Dealt, CardsDown;
        public string Banner = "";

        const float S = 1.7f;                  // pieces a bit larger than life, so they read from your chair
        static readonly Vector3 DeckPos = new(0, 0, -0.17f);
        int _busy; float _busyUntil;
        bool _started, _acked, _running, _overShown;
        int _leader = -1, _round = -1, _missionsShown, _proposalsShown;
        ProposalRecord _prop;
        Transform _leaderTok, _board, _roundTok;
        readonly Dictionary<int, Transform> _roleCards = new(), _teamToks = new(), _voteToks = new(), _missionCards = new();

        void Awake() { I = this; Speed = Mathf.Max(0.3f, Speed); }
        void OnDestroy() { if (I == this) I = null; }

        public void Ack() => _acked = true;

        // ---------- where things go
        int Human => Bootstrap.I != null ? Bootstrap.I.HumanSeat : 0;
        (Vector3 pos, Vector3 fwd) Base(int seat, int n) {
            int k = (seat - Human + n) % n;
            if (k == 0) return (new Vector3(0, 0, -0.50f), Vector3.forward);
            var (p, f) = SeatedBots.Slot(k, n);
            p += f * 0.70f; p.y = 0; return (p, f);
        }
        Vector3 Spot(int seat, float inward, float side = 0) {
            var (p, f) = Base(seat, GameController.I.Game.PlayerCount);
            return p + f * inward + Vector3.Cross(Vector3.up, f) * side;
        }
        float Yaw(int seat) { var f = Base(seat, GameController.I.Game.PlayerCount).fwd; return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }
        static Quaternion Down(float yaw) => Quaternion.Euler(180, yaw, 0);
        static Quaternion Up(float yaw) => Quaternion.Euler(0, yaw, 0);
        FirstPersonHands _fph; FirstPersonHands Fph => _fph ? _fph : (_fph = FindObjectOfType<FirstPersonHands>());
        /// where this player's hand is right now, in table space
        Vector3 HandLocal(int seat) {
            if (seat == Human) return Fph ? transform.InverseTransformPoint(Fph.RightWrist) : new Vector3(0.12f, 0.12f, -0.55f);
            var h = SeatedBots.I ? SeatedBots.I.HandOf(seat) : null;
            return h ? transform.InverseTransformPoint(h.position) : Spot(seat, -0.05f, 0) + Vector3.up * 0.08f;
        }
        void ReachOut(int seat, Vector3 local) {
            if (seat == Human) { if (Fph) Fph.Place(transform.TransformPoint(local)); }
            else if (SeatedBots.I) SeatedBots.I.Reach(seat);
        }
        /// nothing moves by itself: the piece rides in the player's hand as it reaches out, then is laid down
        IEnumerator FromHand(int seat, Transform t, Vector3 to, Quaternion rot) {
            ReachOut(seat, to);
            for (float x = 0; x < 0.32f && t; x += Time.deltaTime * Speed) { t.localPosition = HandLocal(seat) + Vector3.down * 0.012f; yield return null; }
            if (t) yield return Fly(t, to, rot, 0.28f, 0.025f);
        }
        /// a random player at the table (never you) takes the pile in both paws and shuffles it in the air, then lays it down in front of them
        public static int Mixer = -1; public static float MixerT = -99f;
        int RandomMixer(int n) { if (n < 2) return 0; int s; do s = Random.Range(0, n); while (s == Human); return s; }
        IEnumerator HandShuffle(int mixer, List<Transform> pile, Vector3 lay, float yaw, float th, float secs) {
            var sb = SeatedBots.I; int n = pile.Count;
            if (sb == null || mixer == Human || n == 0) yield break;
            sb.Shuffle(mixer, secs + 0.6f); Mixer = mixer; MixerT = Time.time;
            Sfx.At("shuffle", transform.TransformPoint(HandLocal(mixer)), 0.9f);
            yield return null;
            if (sb.PawsOf(mixer, out var l0, out _, out _, out _)) {   // the pile flies into the left paw
                var ll = transform.InverseTransformPoint(l0);
                for (int i = 0; i < n; i++) StartCoroutine(Fly(pile[i], ll + Vector3.up * (i * th), Down(yaw), 0.4f, 0.06f));
            }
            yield return W(0.45f);
            int cut = 0; float lastU = 0f; var tilt = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            for (float x = 0; x < secs; x += Time.deltaTime * Speed) {
                if (!sb.PawsOf(mixer, out var lw, out var rw, out float u, out float w)) break;
                if (u < lastU && cut > 0) { var chunk = pile.GetRange(n - cut, cut); pile.RemoveRange(n - cut, cut); pile.InsertRange(0, chunk); cut = 0; }   // the chunk lands under the rest
                if (cut == 0) cut = Mathf.Clamp(Random.Range(n / 4, n / 2 + 1), 1, Mathf.Max(1, n - 1));
                lastU = u;
                var l = transform.InverseTransformPoint(lw); var r = transform.InverseTransformPoint(rw);
                for (int i = 0; i < n; i++) {
                    if (!pile[i]) continue;
                    bool top = n > 1 && i >= n - cut;
                    pile[i].localPosition = (top ? r : l) + Vector3.up * (i * th);
                    pile[i].localRotation = Quaternion.AngleAxis(top ? 25f * w : 4f, tilt) * Down(yaw);
                }
                yield return null;
            }
            for (int i = 0; i < n; i++) StartCoroutine(Fly(pile[i], lay + Vector3.up * (i * th), Down(yaw + Random.Range(-3f, 3f)), 0.3f, 0.03f));
            yield return W(0.35f);
        }
        /// a different player shuffles each time: the pile goes in front of them
        Vector3 ShufflePos(int seat) => seat == Human ? new Vector3(0, 0, -0.27f) : Spot(seat, 0.33f, 0);
        string Shuffles(int seat) => seat == Human ? "You shuffle the cards" : $"{Name(seat)} shuffles the cards";
        static string Name(int seat) => GameController.I != null ? GameController.I.Who(seat) : $"Seat {seat + 1}";

        Transform NewCard(string front, string back, Vector3 pos, Quaternion rot) {
            var t = BoxTable.Card(transform, front, back, pos, 0, true).transform;
            t.localPosition = pos; t.localRotation = rot; t.localScale = Vector3.one * S; return t;
        }
        Transform NewToken(string top, string bottom, Vector3 pos, Quaternion rot, float dia = 0.028f) {
            var t = BoxTable.Token(transform, top, bottom, pos, 0, dia).transform;
            t.localPosition = pos; t.localRotation = rot; t.localScale = Vector3.one * S; return t;
        }
        /// same place, new face: used to give a face-down card its real front once it is dealt
        Transform Swap(Transform old, string front, string back) {
            var t = NewCard(front, back, old.localPosition, old.localRotation); Destroy(old.gameObject); return t;
        }

        void Hold(float max) { _busy++; _busyUntil = Time.time + max; }
        void Free() { _busy = Mathf.Max(0, _busy - 1); }
        static WaitForSeconds W(float s) => new(s / Speed);

        IEnumerator Fly(Transform t, Vector3 to, Quaternion rot, float dur, float arc = 0.06f) {
            if (!t) yield break;
            Vector3 a = t.localPosition; Quaternion ra = t.localRotation;
            bool tok = t.name.StartsWith("token");
            if (!tok && dur >= 0.3f) Sfx.At("slide", t.position, 0.5f);   // the card leaves with a soft slide
            dur /= Speed;
            for (float x = 0; x < 1; x += Time.deltaTime / dur) {
                if (!t) yield break;
                float e = x * x * (3 - 2 * x);
                t.localPosition = Vector3.Lerp(a, to, e) + Vector3.up * (arc * 4 * e * (1 - e));
                t.localRotation = Quaternion.Slerp(ra, rot, e);
                yield return null;
            }
            if (t) { t.localPosition = to; t.localRotation = rot; Sfx.At(t.name.StartsWith("token_score") ? "stack" : tok ? "chip" : "place", t.position, 0.8f); }
        }
        IEnumerator FlyAway(Transform t, Vector3 to, float dur) { yield return Fly(t, to, t ? t.localRotation : Quaternion.identity, dur, 0.05f); if (t) Destroy(t.gameObject); }

        // ---------- the director: reacts to what changed in the game
        void Update() {
            var gc = GameController.I; var g = gc != null ? gc.Game : null;
            if (g == null || g.Roles == null || g.Roles.Count == 0) return;
            if (_board == null) {
                _board = transform.parent ? transform.parent.GetComponentsInChildren<Transform>().FirstOrDefault(c => c.name == "board_7") : null;
                if (_board) _roundTok = _board.GetComponentsInChildren<Transform>().FirstOrDefault(c => c.name == "token_round");
            }
            if (!_started) { _started = true; StartCoroutine(Deal(g)); return; }
            if (!Dealt) return;

            if (g.LeaderSeat != _leader && g.Phase != Phase.GameOver) {
                bool first = _leader < 0; _leader = g.LeaderSeat;
                var to = Spot(_leader, 0.10f, -0.13f);
                if (first) _leaderTok = NewToken("token_leader", "token_leader", to, Up(Yaw(_leader)), 0.036f);
                else StartCoroutine(Fly(_leaderTok, to, Up(Yaw(_leader)), 0.7f, 0.12f));
            }
            if (_board && g.MissionIndex != _round && g.MissionIndex < 5) {
                _round = g.MissionIndex;
                if (_roundTok) StartCoroutine(MoveOnBoard(_roundTok, BoxTable.QuestLocal(_round) + new Vector3(0, 0.002f, 0.031f)));
            }
            if (_running) return;

            // a new team was proposed: the leader hands out team tokens
            var p = g.CurrentProposal;
            if (p != null && p != _prop && p.Team.Length > 0) { StartCoroutine(Team(p)); return; }
            // votes are cast face down one by one
            if (_prop != null && _prop.Approved == null)
                foreach (var kv in _prop.Votes) if (!_voteToks.ContainsKey(kv.Key)) PlaceVote(kv.Key);
            // all voted: flip together
            if (g.Proposals.Count > _proposalsShown) { StartCoroutine(VoteFlip(g.Proposals[^1], g)); return; }
            // mission cards come in face down
            if (g.Phase == Phase.Mission) foreach (int s in g.MissionPlayers) if (!_missionCards.ContainsKey(s)) PlaceMissionCard(s);
            if (g.Missions.Count > _missionsShown) { StartCoroutine(MissionReveal(g.Missions[^1], g.Missions.Count - 1)); return; }
            if (g.Phase == Phase.Assassination) Banner = "Good won 3 missions. The assassin hunts for Merlin";
            if (g.Phase == Phase.GameOver && !_overShown) { _overShown = true; StartCoroutine(ShowAll(g)); }
        }

        IEnumerator MoveOnBoard(Transform t, Vector3 local) {
            Vector3 a = t.localPosition; float d = 0.8f / Speed;
            for (float x = 0; x < 1 && t; x += Time.deltaTime / d) { float e = x * x * (3 - 2 * x); t.localPosition = Vector3.Lerp(a, local, e) + Vector3.up * (0.02f * 4 * e * (1 - e)); yield return null; }
            if (t) t.localPosition = local;
        }

        // ---------- 1. shuffle and deal the character cards
        IEnumerator Deal(Avalon.Core.Game g) {
            _running = true; Hold(40); Now = Stage.Shuffle;
            int n = g.PlayerCount; float th = 0.0013f * S;
            int dealer = RandomMixer(n); var dp = ShufflePos(dealer); float dy = dealer == Human ? 0 : Yaw(dealer);
            Banner = Shuffles(dealer);
            var deck = new List<Transform>();
            for (int i = 0; i < n; i++) deck.Add(NewCard("back_character", "back_character", DeckPos + Vector3.up * (i * th), Down(Random.Range(-3f, 3f))));
            yield return W(0.35f);
            yield return HandShuffle(dealer, deck, dp, dy, th, 2.6f);
            Now = Stage.Deal; Banner = "Dealing one secret character to each player";
            int seat = (Human + 1) % n;
            for (int c = n - 1; c >= 0; c--, seat = (seat + 1) % n) {   // from the top of the deck, clockwise, you last
                if (c % 2 == 1) ReachOut(dealer, dp);
                var to = seat == Human ? new Vector3(0.06f, 0.001f, -0.42f) : Spot(seat, 0.0f, 0.10f);
                float yaw = seat == Human ? 6 : Yaw(seat) + Random.Range(-6f, 6f);
                _roleCards[seat] = deck[c];
                StartCoroutine(Fly(deck[c], to, Down(yaw), 0.42f, 0.10f));
                yield return W(0.18f);
            }
            yield return W(0.6f);
            foreach (var kv in _roleCards.ToList()) _roleCards[kv.Key] = Swap(kv.Value, CardFactory.RoleArt(g.Roles[kv.Key], kv.Key), "back_character");
            // each player picks their card up to look at it; yours becomes the card you can pick up yourself
            Banner = "Everyone looks at their card in secret";
            var bots = SeatedBots.I;
            foreach (var kv in _roleCards.ToList()) {
                if (kv.Key == Human) { Destroy(kv.Value.gameObject); _roleCards.Remove(kv.Key); continue; }
                var hand = bots ? bots.CardOf(kv.Key) : null;
                if (hand) StartCoroutine(FlyAway(kv.Value, transform.InverseTransformPoint(hand.position), 0.45f));
            }
            yield return W(0.5f);
            foreach (var k in _roleCards.Keys.ToList()) if (!_roleCards[k]) _roleCards.Remove(k);
            Dealt = true;
            // 2. you see your card: good or evil, and what you know
            Now = Stage.Reveal; Banner = ""; _acked = false; Hold(900);
            float t0 = Time.time;
            while (!_acked && !(AutoAck && Time.time - t0 > 6f / Speed) && Time.time - t0 < 30f) yield return null;   // never hold the table longer than 30 s
            Free();
            Now = Stage.Play; Banner = "";
            Free(); _running = false;
        }

        // ---------- 3. team tokens from the leader
        IEnumerator Team(ProposalRecord p) {
            _running = true; Hold(15); _prop = p;
            foreach (var t in _teamToks.Values) if (t) Destroy(t.gameObject);
            _teamToks.Clear();
            Banner = $"{Name(p.Leader)} {(p.Leader == Human ? "pick" : "picks")} the team: {string.Join(", ", p.Team.Select(Name))}";
            var from = Spot(p.Leader, 0.18f, -0.05f);
            foreach (int s in p.Team) {
                var t = NewToken("token_team", "token_team", from, Up(0)); _teamToks[s] = t;
                StartCoroutine(Fly(t, Spot(s, 0.17f, 0.12f), Up(Yaw(s) + Random.Range(-15f, 15f)), 0.6f, 0.12f));
                yield return W(0.32f);
            }
            yield return W(1.3f);
            Banner = "Everyone votes on this team, face down";
            Free(); _running = false;
        }

        void PlaceVote(int seat) {
            var to = seat == Human ? new Vector3(0.05f, 0, -0.25f) : Spot(seat, 0.28f, 0);
            var t = NewToken("token_approve", "back_loyalty", HandLocal(seat), Down(Yaw(seat)));
            _voteToks[seat] = t;
            StartCoroutine(FromHand(seat, t, to, Down(Yaw(seat))));
        }

        // ---------- 4. all votes flip together
        IEnumerator VoteFlip(ProposalRecord p, Avalon.Core.Game g) {
            _running = true; Hold(22); _proposalsShown = g.Proposals.Count;
            if (_prop != p) { _prop = p; }
            foreach (var kv in p.Votes) if (!_voteToks.ContainsKey(kv.Key)) PlaceVote(kv.Key);
            Banner = "Every vote lies face down";
            yield return W(0.9f);
            // a random player gathers the face-down votes, shuffles them so nobody knows whose is whose, then turns them over one by one
            int mixer = RandomMixer(g.PlayerCount); var mp = ShufflePos(mixer); float my = mixer == Human ? 0 : Yaw(mixer);
            Banner = mixer == Human ? "You shuffle the votes" : $"{Name(mixer)} shuffles the votes";
            var pile = _voteToks.Values.Where(t => t).ToList(); int n = pile.Count; float th = 0.0016f * S;
            yield return HandShuffle(mixer, pile, mp, my, th, 2.2f);
            var faces = p.Votes.Select(v => v.Value == Vote.Approve ? "token_approve" : "token_reject").OrderBy(_ => Random.value).ToList();
            ReachOut(mixer, DeckPos);
            int per = n > 6 ? (n + 1) / 2 : n;
            for (int i = 0; i < n; i++) {   // laid out in a row in the middle, still face down
                pile[i] = Swap(pile[i], i < faces.Count ? faces[i] : "token_approve", "back_loyalty");
                int row = i / per, col = i % per, inRow = row == 0 ? per : n - per;
                StartCoroutine(Fly(pile[i], DeckPos + new Vector3((col - (inRow - 1) * 0.5f) * 0.082f, 0, 0.02f - row * 0.085f), Down(0), 0.32f, 0.04f));
                yield return W(0.09f);
            }
            _voteToks.Clear(); var seats = p.Votes.Keys.ToList();
            for (int i = 0; i < n; i++) _voteToks[i < seats.Count ? seats[i] : -1 - i] = pile[i];
            yield return W(0.45f);
            int ya = 0, na = 0;
            for (int i = 0; i < n; i++) {
                StartCoroutine(Fly(pile[i], pile[i].localPosition, Up(0), 0.32f, 0.07f));
                bool ok = i < faces.Count && faces[i] == "token_approve"; if (ok) ya++; else na++;
                Banner = $"{ya} approve, {na} reject";
                yield return W(n > 7 ? 0.38f : 0.5f);
            }
            yield return W(0.4f);
            Banner = (p.Approved == true ? $"Team approved {ya} to {na}" : $"Team rejected {ya} to {na}");
            if (p.Approved == true) Sfx.Ui("good", 0.7f); else Sfx.Sting("bad", 0.7f);
            yield return W(3.4f);
            foreach (var kv in _voteToks) if (kv.Value) { if (kv.Key >= 0) { ReachOut(kv.Key, kv.Value.localPosition); StartCoroutine(TakeBack(kv.Key, kv.Value)); } else Destroy(kv.Value.gameObject); }
            _voteToks.Clear();
            if (p.Approved != true) { foreach (var kv in _teamToks) if (kv.Value) StartCoroutine(FlyAway(kv.Value, Spot(p.Leader, 0.18f, 0) + Vector3.up * 0.06f, 0.5f)); _teamToks.Clear(); }
            Banner = p.Approved == true ? "The team goes on the mission"
                   : g.Phase == Phase.GameOver ? "" : (g.LeaderSeat == Human ? "You are the leader now" : $"The crown passes to {Name(g.LeaderSeat)}");
            yield return W(0.6f);
            Free(); _running = false;
        }

        void PlaceMissionCard(int seat) {
            int k = _missionCards.Count;
            var t = NewCard("quest_success", "back_quest", HandLocal(seat), Down(Yaw(seat)));
            _missionCards[seat] = t;
            StartCoroutine(FromHand(seat, t, DeckPos + Vector3.up * (k * 0.0013f * S), Down(Random.Range(-12f, 12f))));
        }
        IEnumerator TakeBack(int seat, Transform t) {   // the hand reaches the token, then it rides back with the hand
            yield return W(0.3f);
            for (float x = 0; x < 0.45f && t; x += Time.deltaTime * Speed) { t.localPosition = Vector3.Lerp(t.localPosition, HandLocal(seat), 1f - Mathf.Exp(-14f * Time.deltaTime)); yield return null; }
            if (t) Destroy(t.gameObject);
        }

        // ---------- 5. mission cards shuffled and turned one by one
        IEnumerator MissionReveal(MissionRecord m, int index) {
            _running = true; Hold(25); _missionsShown = index + 1;
            foreach (int s in m.Team) if (!_missionCards.ContainsKey(s)) PlaceMissionCard(s);
            yield return W(0.8f);
            int mixer = RandomMixer(GameController.I != null ? GameController.I.Game.PlayerCount : 5); var mp = ShufflePos(mixer); float my = mixer == Human ? 0 : Yaw(mixer);
            Banner = Shuffles(mixer);
            var pile = _missionCards.Values.Where(t => t).ToList(); int n = pile.Count; float th = 0.0013f * S;
            yield return HandShuffle(mixer, pile, mp, my, th, 2.2f);
            ReachOut(mixer, DeckPos);
            var fronts = Enumerable.Range(0, n).Select(i => i < m.FailCards ? "quest_fail" : "quest_success").OrderBy(_ => Random.value).ToList();
            for (int i = 0; i < n; i++) {   // lay them in a row, still face down
                pile[i] = Swap(pile[i], fronts[i], "back_quest");
                StartCoroutine(Fly(pile[i], DeckPos + new Vector3((i - (n - 1) * 0.5f) * 0.125f, 0, -0.02f), Down(0), 0.35f, 0.04f));
                yield return W(0.12f);
            }
            yield return W(0.5f);
            int fails = 0;
            for (int i = 0; i < n; i++) {
                StartCoroutine(Fly(pile[i], pile[i].localPosition, Up(0), 0.4f, 0.08f));
                if (fronts[i] == "quest_fail") fails++;
                Banner = $"Card {i + 1}: {(fronts[i] == "quest_fail" ? "fail" : "success")}";
                yield return W(0.75f);
            }
            Banner = m.Succeeded == true ? $"Mission {index + 1} succeeded" + (fails > 0 ? $" (with {fails} fail)" : "")
                                         : $"Mission {index + 1} failed: {fails} fail card{(fails == 1 ? "" : "s")}";
            if (m.Succeeded == true) Sfx.Ui("good", 0.9f); else Sfx.Sting("fail", 1f);
            if (_board) {   // the score marker goes on the board: blue for good, red for evil
                int lp = m.Leader;
                var start = _board.InverseTransformPoint(transform.TransformPoint(HandLocal(lp)));
                var tok = BoxTable.Token(_board, m.Succeeded == true ? "token_score_good" : "token_score_evil", "token_score_good", start, 0, 0.038f).transform;
                ReachOut(lp, transform.InverseTransformPoint(_board.TransformPoint(BoxTable.QuestLocal(index))));
                StartCoroutine(Fly(tok, BoxTable.QuestLocal(index) + Vector3.up * 0.0016f, Quaternion.identity, 0.6f, 0.04f));
            }
            yield return W(3.2f);
            foreach (var t in pile) if (t) StartCoroutine(FlyAway(t, DeckPos + new Vector3(0, 0.15f, 0.3f), 0.45f));
            foreach (var t in _teamToks.Values) if (t) Destroy(t.gameObject);
            _missionCards.Clear(); _teamToks.Clear();
            Banner = "";
            Free(); _running = false;
        }

        // ---------- the end: every character card is turned face up
        IEnumerator ShowAll(Avalon.Core.Game g) {
            Banner = "";
            var bots = SeatedBots.I;
            for (int s = 0; s < g.PlayerCount; s++) {
                if (s == Human) continue;
                var hand = bots ? bots.CardOf(s) : null;
                var from = hand ? transform.InverseTransformPoint(hand.position) : Spot(s, 0, 0) + Vector3.up * 0.2f;
                CardsDown = true;
                var t = NewCard(CardFactory.RoleArt(g.Roles[s], s), "back_character", from, Down(Yaw(s)));
                StartCoroutine(Fly(t, Spot(s, 0.05f, 0.10f), Up(Yaw(s) + 180), 0.7f, 0.1f));
                yield return W(0.2f);
            }
        }
    }
}
