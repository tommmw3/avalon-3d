using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Avalon.Core;

namespace Avalon.Game
{
    /// Central game runtime. Wraps the pure-C# Avalon.Core.Game, exposes events for UI/3D,
    /// and drives bot actions for empty seats. One instance per scene, singleton.
    public class GameController : MonoBehaviour
    {
        public static GameController I { get; private set; }

        [Header("Setup")]
        [Range(5, 10)] public int PlayerCount = 5;
        public int Seed = 42;
        public bool UsePercival = true;
        public bool UseMorgana = true;
        public bool UseMordred = false;
        public bool UseOberon = false;

        [Header("Players")]
        [Tooltip("Seat index(es) controlled by local human. Empty = all bots.")]
        public List<int> HumanSeats = new() { 0 };

        [Header("Timing")]
        public float BotActionDelay = 1.2f;

        public Avalon.Core.Game Game { get; private set; } = null!;
        public event Action<Phase>? PhaseChanged;
        public event Action<string>? Log;

        private float _nextBotActionAt;
        private Phase _lastPhase;

        void Awake() {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
        }

        public bool AutoStart = true;
        void Start() { if (AutoStart) StartGame(); }
        void OnDestroy() { if (I == this) I = null; }

        [Tooltip("Lady of the Lake module (only used with 7+ players, as the rules recommend)")]
        public bool UseLadyOfTheLake = true;

        public void StartGame() {
            Cast.NewGame(); if (SeatedBots.I != null) SeatedBots.I.Rebuild();
            var cfg = new RoleConfig {
                UsePercival = UsePercival,
                UseMorgana = UseMorgana,
                UseMordred = UseMordred,
                UseOberon = UseOberon,
                UseLadyOfTheLake = UseLadyOfTheLake && PlayerCount >= 7
            };
            _bots.Clear();
            Game = new Avalon.Core.Game(PlayerCount, cfg, Seed);
            {   // test hook: -role Percival gives seat 0 that role (swapped with whoever had it)
                var args = System.Environment.GetCommandLineArgs(); int ri = System.Array.IndexOf(args, "-role");
                if (ri >= 0 && ri + 1 < args.Length && System.Enum.TryParse<Avalon.Core.Role>(args[ri + 1], true, out var want)) {
                    int at = Game.Roles.IndexOf(want); if (at > 0) { Game.Roles[at] = Game.Roles[0]; Game.Roles[0] = want; }
                }
            }
            _lastPhase = Game.Phase;
            { var ar = System.Environment.GetCommandLineArgs(); int ti = System.Array.IndexOf(ar, "-turnlimit");   // test runs: a shorter clock
              if (ti >= 0 && ti + 1 < ar.Length && float.TryParse(ar[ti + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var tl)) TurnLimit = tl; }
            _turnStart = Time.time;
            _nextBotActionAt = Time.time + 0.5f;
            Log?.Invoke($"Game started. {PlayerCount} players, leader seat {Game.LeaderSeat}.");
        }

        void Update() {
            if (Game == null || Game.Phase == Phase.GameOver) return;

            if (Game.Phase != _lastPhase) {
                _lastPhase = Game.Phase;
                _turnStart = Time.time;
                PhaseChanged?.Invoke(Game.Phase);
            }

            if (TableShow.Busy) { _turnStart += Time.deltaTime; _nextBotActionAt = Mathf.Max(_nextBotActionAt, Time.time + 0.5f); return; }   // let the table show finish
            if (Remote) return;   // online players only apply the host's moves (the host also runs the clock)
            if (WaitingOnPeople && TurnLeft <= 0f) TimeUp();
            if (Time.time < _nextBotActionAt) return;

            switch (Game.Phase) {
                case Phase.TeamProposal:
                    if (IsBot(Game.LeaderSeat)) {
                        int leader = Game.LeaderSeat;
                        Exec(leader, 'P', 0, BotFor(leader).ProposeTeam());
                        Speak(leader);
                        _nextBotActionAt = Time.time + Think();
                    }
                    break;

                case Phase.TeamVote:
                    // Collect votes from bots that haven't voted yet.
                    var team2 = Game.CurrentProposal!.Team;
                    bool anyBot = false;
                    // one bot at a time, each after its own short think, like people around a table
                    for (int i = 0; i < PlayerCount; i++) {
                        if (Game.CurrentProposal.Votes.ContainsKey(i)) continue;
                        if (IsBot(i)) {
                            Exec(i, 'V', (int)BotFor(i).VoteOnTeam(team2), null);
                            Speak(i);
                            anyBot = true;
                            break;
                        }
                    }
                    if (anyBot) {
                        _nextBotActionAt = Time.time + Think() * 0.3f;
                    }
                    break;

                case Phase.Mission:
                    foreach (var seat in Game.CurrentMission!.Team) {
                        if (Game.ViewFor(seat).MyMissionCard != MissionCard.None) continue;
                        if (IsBot(seat)) {
                            Exec(seat, 'M', (int)BotFor(seat).PlayCard(), null);
                            _nextBotActionAt = Time.time + Think() * 0.5f;
                            break;
                        }
                    }
                    break;

                case Phase.LadyOfTheLake:
                    int holder = Game.LadySeat!.Value;
                    if (IsBot(holder)) {
                        Exec(holder, 'L', BotFor(holder).LadyTarget(), null);
                        _nextBotActionAt = Time.time + Think();
                    }
                    break;

                case Phase.Assassination:
                    int ass = Game.AssassinSeat();
                    if (IsBot(ass)) {
                        Speak(ass);
                        Exec(ass, 'A', BotFor(ass).AssassinateTarget(), null);
                        _nextBotActionAt = Time.time + Think();
                    }
                    break;
            }
        }

        // About one game in five, the first truly big moment (a mission sunk by two or more fail cards, the fourth team
        // rejected in a row, the assassin's guess) makes someone at the table lose it and flip everything on it.
        bool _flipped;
        void FlipCheck(Phase before, char k, int seat) {
            var g = Game; if (_flipped || g == null || !TableBang.IsFlipGame(Seed)) return;
            bool big = false; int who = -1;
            if (k == 'M' && before == Phase.Mission && g.Phase != Phase.Mission) {
                var m = g.Missions.LastOrDefault(x => x.Succeeded != null);
                if (m != null && m.Succeeded == false && (m.FailCards >= 2 || TableBang.ForceFlip)) { big = true; who = m.Team.Where(s => IsBot(s) && RoleInfo.AlignmentOf(g.Roles[s]) == Alignment.Good).DefaultIfEmpty(-1).First(); }
            }
            if (k == 'V' && before == Phase.TeamVote && g.Phase != Phase.TeamVote && g.Phase != Phase.Mission && g.ConsecutiveRejects >= 4) big = true;
            if (k == 'A') { big = true; who = seat; }
            if (!big) return;
            _flipped = true;
            if (who < 0 || !IsBot(who)) { var bots = Enumerable.Range(0, g.PlayerCount).Where(IsBot).ToArray(); who = bots.Length > 0 ? bots[(Seed + g.Missions.Count()) % bots.Length] : -1; }
            StartCoroutine(FlipSoon(who));
        }
        System.Collections.IEnumerator FlipSoon(int who) {
            yield return new WaitForSeconds(1.4f);
            // never while cards or tokens are still flying into place: a piece moved by both would land in the wrong spot
            for (float t = 0f; TableShow.Busy && t < 8f; t += Time.deltaTime) yield return null;
            TableBang.FlipNext = true;
            if (who >= 0 && SeatedBots.I != null) { SeatedBots.I.Shout(who); yield return new WaitForSeconds(1.6f); }
            if (TableBang.FlipNext) TableBang.Hit(new Vector3(0f, 0f, 0.1f), 1f);   // nobody seated could do it: the slam comes anyway
        }

        public bool IsBot(int seat) => !HumanSeats.Contains(seat) || AutoSeats.Contains(seat);

        // ---------- turn clock: every decision has a minute, so nobody can stall the table.
        // When it runs out, the computer decides for whoever is still thinking, the way a player of their side would.
        public static float TurnLimit = 60f;
        float _turnStart;
        /// votes and mission cards are quick (20 s); picking a team, the lady and the assassin get 40 s
        public float Limit => Game == null ? TurnLimit : Game.Phase is Phase.TeamVote or Phase.Mission ? Mathf.Min(TurnLimit, 20f) : Mathf.Min(TurnLimit, 40f);
        public float TurnLeft => Mathf.Max(0f, Limit - (Time.time - _turnStart));
        /// Seats of people (not computer players) that the game is waiting on right now.
        public IEnumerable<int> PendingPeople() {
            var g = Game; if (g == null) yield break;
            switch (g.Phase) {
                case Phase.TeamProposal: if (!IsBot(g.LeaderSeat)) yield return g.LeaderSeat; break;
                case Phase.TeamVote: for (int i = 0; i < PlayerCount; i++) if (!IsBot(i) && !g.CurrentProposal!.Votes.ContainsKey(i)) yield return i; break;
                case Phase.Mission: foreach (var s in g.CurrentMission!.Team) if (!IsBot(s) && g.ViewFor(s).MyMissionCard == MissionCard.None) yield return s; break;
                case Phase.LadyOfTheLake: if (g.LadySeat.HasValue && !IsBot(g.LadySeat.Value)) yield return g.LadySeat.Value; break;
                case Phase.Assassination: if (!IsBot(g.AssassinSeat())) yield return g.AssassinSeat(); break;
            }
        }
        public bool WaitingOnPeople => PendingPeople().Any();
        public bool WaitingOnMe => PendingPeople().Contains(Me);
        public event Action<int> TimedOut;   // seat the clock decided for

        void TimeUp() {
            var g = Game; var phase = g.Phase;
            foreach (var seat in PendingPeople().ToList()) {
                if (g.Phase != phase) break;
                var b = BotFor(seat);
                bool done = phase switch {
                    Phase.TeamProposal => Exec(seat, 'P', 0, b.ProposeTeam()),
                    Phase.TeamVote => Exec(seat, 'V', (int)b.VoteOnTeam(g.CurrentProposal!.Team), null),
                    Phase.Mission => Exec(seat, 'M', (int)b.PlayCard(), null),
                    Phase.LadyOfTheLake => Exec(seat, 'L', b.LadyTarget(), null),
                    Phase.Assassination => Exec(seat, 'A', b.AssassinateTarget(), null),
                    _ => false
                };
                b.Said = null;
                Debug.Log($"[Avalon] time up: seat {seat} {phase} decided by the clock ({(done ? "ok" : "refused")})");
                TimedOut?.Invoke(seat);
            }
            _turnStart = Time.time;   // a fresh minute if anything is still open
        }
        /// Online: this copy only applies the host's moves (no computer players, no checks of its own).
        public bool Remote;
        /// Seats a computer plays even though a person sits there (test runs).
        public readonly HashSet<int> AutoSeats = new();
        int Me => HumanSeats.Count > 0 ? HumanSeats[0] : 0;
        public string Who(int seat) => seat == Me ? "You" : NameOf(seat);
        /// A player's name: the online name, else the animal the computer player is (same order as SeatedBots.Ids).
        public static string NameOf(int seat) => NetSession.NameOf(seat) ?? BotName(seat);
        static readonly System.Collections.Generic.Dictionary<string, string> Animals = new() {
            ["ch_rabbit"] = "Rabbit", ["ch_fox2"] = "Fox", ["ch_bull"] = "Bull", ["ch_toad"] = "Toad", ["ch_cat"] = "Cat", ["ch_avian"] = "Eagle",
            ["ch_gator"] = "Crocodile", ["ch_chicken"] = "Rooster", ["ch_tiger"] = "Tiger", ["ch_orc"] = "Orc", ["ch_ant"] = "Ant", ["ch_bear"] = "Bear" };
        /// The computer player is named after the animal it is, so the name matches the face (12 animals, no repeats up to 10 seats).
        public static string BotName(int seat) => Animals.TryGetValue(Cast.IdFor(seat), out var n) ? n : "Player " + (seat + 1);
        /// A line in the log (also used for online messages such as someone leaving).
        public void Say(string s) => Log?.Invoke(s);

        /// Each bot takes its own time to decide (0.6x to 1.6x the base delay), so the table doesn't tick like a clock.
        float Think() => BotActionDelay * UnityEngine.Random.Range(0.6f, 1.6f);

        /// Put a bot's spoken reason in the log, once.
        void Speak(int seat) {
            if (!IsBot(seat)) return;
            var b = BotFor(seat);
            if (string.IsNullOrEmpty(b.Said)) return;
            var line = $"{Who(seat)}: \"{b.Said}\"";
            Log?.Invoke(line);
            if (NetSession.IsHostGame) NetSession.I.BroadcastSay(line);
            b.Said = null;
        }

        private readonly Dictionary<int, Bot> _bots = new();
        private Bot BotFor(int seat) {
            if (!_bots.TryGetValue(seat, out var b)) {
                b = new Bot(seat, Game, Seed) { Name = s => HumanSeats.Contains(s) ? "you" : $"seat {s}" };
                _bots[seat] = b;
            }
            return b;
        }

        // Human action entry points -------------------------------------------------
        public void HumanProposeTeam(int seat, int[] team) => Exec(seat, 'P', 0, team);
        public void HumanVote(int seat, Vote v) => Exec(seat, 'V', (int)v, null);
        public void HumanPlayMissionCard(int seat, MissionCard c) => Exec(seat, 'M', (int)c, null);
        public void HumanUseLady(int seat, int target) => Exec(seat, 'L', target, null);
        public void HumanAssassinate(int seat, int target) => Exec(seat, 'A', target, null);

        // Every move goes through here: P propose (team), V vote (arg = Vote), M mission card (arg = MissionCard),
        // L lady (arg = target), A assassinate (arg = target). Offline and on the host it is checked and applied (and the
        // host sends it to everyone); an online player's own moves go to the host instead and come back as ApplyNet.
        bool _net; string _lastRefused;
        public void ApplyNet(int seat, char k, int arg, int[] team) { _net = true; try { Exec(seat, k, arg, team); } finally { _net = false; } }

        public bool Exec(int seat, char k, int arg, int[] team) {
            if (Game == null) return false;
            if (NetSession.IsClientGame && !_net) { NetSession.I.Request(seat, k, arg, team); return true; }
            var g = Game;
            if (!_net) {
                bool ok = k switch {
                    'P' => seat == g.LeaderSeat && g.Phase == Phase.TeamProposal && team != null && team.Length == g.CurrentMissionTeamSize()
                           && team.Distinct().Count() == team.Length && team.All(s => s >= 0 && s < g.PlayerCount),
                    'V' => g.Phase == Phase.TeamVote && !g.CurrentProposal!.Votes.ContainsKey(seat) && (arg == (int)Vote.Approve || arg == (int)Vote.Reject),
                    'M' => g.Phase == Phase.Mission && g.CurrentMission!.Team.Contains(seat) && g.ViewFor(seat).MyMissionCard == MissionCard.None
                           && (arg == (int)MissionCard.Success || (arg == (int)MissionCard.Fail && RoleInfo.AlignmentOf(g.Roles[seat]) == Alignment.Evil)),
                    'L' => g.Phase == Phase.LadyOfTheLake && g.LadySeat == seat && arg != seat && g.CanLadyTarget(arg),
                    'A' => g.Phase == Phase.Assassination && seat == g.AssassinSeat() && arg >= 0 && arg < g.PlayerCount,
                    _ => false
                };
                if (!ok) { if (_lastRefused != $"{seat}{k}{arg}") Debug.Log($"[Avalon] move check failed: seat {seat} {k} {arg} in {g.Phase}"); _lastRefused = $"{seat}{k}{arg}"; return false; }
            }
            var before = g.Phase;
            try {
                switch (k) {
                    case 'P':
                        g.ProposeTeam(seat, team);
                        Log?.Invoke($"{Who(seat)} proposed a team: {string.Join(", ", team.Select(Who))}");
                        break;
                    case 'V':
                        g.CastVote(seat, (Vote)arg);
                        if (seat == Me) Log?.Invoke($"You voted {(Vote)arg}");
                        if (before == Phase.TeamVote && g.Phase != Phase.TeamVote) Log?.Invoke(g.Phase == Phase.Mission ? "The team is approved." : "The team is rejected.");
                        break;
                    case 'M':
                        g.PlayMissionCard(seat, (MissionCard)arg);
                        if (seat == Me) Log?.Invoke($"You played {(MissionCard)arg}");
                        break;
                    case 'L':
                        var seen = g.UseLady(seat, arg);
                        Log?.Invoke(seat == Me ? $"The Lady of the Lake shows you {Who(arg)} is {seen}" : $"{Who(seat)} uses the Lady of the Lake on {Who(arg)}");
                        break;
                    case 'A':
                        g.AssassinateMerlin(seat, arg);
                        Log?.Invoke($"The assassin ({Who(seat)}) names {Who(arg)} as Merlin. Winner: {g.Winner}");
                        break;
                    default: return false;
                }
            } catch (Exception e) { Debug.LogWarning("[Avalon] move refused: " + e.Message); return false; }
            if (NetSession.InRoom) Debug.Log($"[Avalon] move seat {seat} {k} {arg} {(team == null ? "" : string.Join("-", team))} -> {g.Phase}");
            if (NetSession.IsHostGame) NetSession.I.BroadcastAct(seat, k, arg, team);
            FlipCheck(before, k, seat);
            if (before != Phase.GameOver && g.Phase == Phase.GameOver)
                Debug.Log($"[Avalon] game over: winner {g.Winner}, missions {string.Join("", g.Missions.Select(m => m.Succeeded == null ? "-" : m.Succeeded.Value ? "S" : "F"))}, roles {string.Join(",", g.Roles)}, I am seat {Me}");
            return true;
        }
    }
}
