using System;
using System.Collections.Generic;
using System.Linq;

namespace Avalon.Core
{
    // Bot that reasons from what it may know (never from hidden roles), after the "opinion" idea in
    // LYiHub/liars-bar-llm (Apache-2.0): each bot keeps an opinion of every other player and revises it after
    // every round (reflect), and every action comes with a short spoken reason.
    //   - fixed knowledge: Merlin/evil sight, Percival's two candidates, Lady checks
    //   - evidence: failed missions spread their fail cards over the members it can't vouch for; clean missions
    //     clear members a little; approving a team that then failed is suspicious, rejecting it clears a bit
    //   - good bots build and approve the cleanest teams; evil bots slip onto teams, fail them without
    //     double-failing, and sometimes pass early missions to stay hidden; the assassin hunts for the player
    //     whose votes matched the evil players too well (that is Merlin).
    public class Bot
    {
        public int Seat { get; }
        public static double MerlinEarly = 0.45, MerlinMid = 0.75, AssassinDoubt = 0.9;
        private readonly Game _game;
        private readonly Random _rng;
        private readonly double[] _sus;          // evidence score per seat (added to the prior)
        private int _missionsSeen, _proposalsSeen;
        /// Seat name for spoken lines ("seat 3" / "you"); set by the presenter.
        public Func<int, string> Name = s => $"seat {s}";
        /// Last thing this bot said (null = said nothing new). The presenter reads and clears it.
        public string? Said;

        public Bot(int seat, Game game, int seed) {
            Seat = seat;
            _game = game;
            _rng = new Random(seed * 31 + seat);
            _sus = new double[game.PlayerCount];
        }

        public PrivateView View => _game.ViewFor(Seat);
        bool IAmGood => RoleInfo.AlignmentOf(View.MyRole) == Alignment.Good;
        int EvilCount => _game.Roles.Count(r => RoleInfo.AlignmentOf(r) == Alignment.Evil);   // public: set by player count

        HashSet<int> KnownEvil() {
            var v = View; var s = new HashSet<int>();
            if (!IAmGood || v.MyRole == Role.Merlin) foreach (var x in v.Seen) if (x.hint == Knowledge.Hint.Evil) s.Add(x.seat);
            foreach (var l in v.LadyChecks) if (l.seen == Alignment.Evil) s.Add(l.target);
            if (!IAmGood) s.Add(Seat);
            return s;
        }
        HashSet<int> KnownGood() {
            var s = new HashSet<int>();
            if (IAmGood) s.Add(Seat);
            foreach (var l in View.LadyChecks) if (l.seen == Alignment.Good) s.Add(l.target);
            if (View.MyRole == Role.Merlin)                                    // Merlin: everyone he doesn't see (Mordred aside)
                for (int i = 0; i < _game.PlayerCount; i++) if (!KnownEvil().Contains(i)) s.Add(i);
            return s;
        }

        /// Probability-like belief that a seat is evil, from this bot's point of view.
        public double Evil(int seat) => Evil(seat, false);
        /// cover: Merlin's public face, the belief a loyal servant would have from the same open evidence.
        double Evil(int seat, bool cover) {
            if (cover) {
                if (seat == Seat) return 0;
                return Math.Clamp((double)EvilCount / (_game.PlayerCount - 1) + _sus[seat], 0.02, 0.98);
            }
            if (KnownEvil().Contains(seat)) return 1;
            if (KnownGood().Contains(seat)) return 0;
            int unknown = _game.PlayerCount - KnownEvil().Count - KnownGood().Count;
            int evilLeft = EvilCount - KnownEvil().Count;
            double prior = unknown > 0 ? (double)evilLeft / unknown : 0;
            if (View.MyRole == Role.Percival && View.Seen.Any(x => x.seat == seat)) prior = 0.5;   // Merlin or Morgana
            return Math.Clamp(prior + _sus[seat], 0.02, 0.98);
        }

        /// Reflect on everything that happened since the last call (missions and votes).
        void Reflect() {
            var props = _game.Proposals;
            for (; _proposalsSeen < props.Count; _proposalsSeen++) {
                var p = props[_proposalsSeen];
                if (p.Approved != true) continue;
                var m = _game.Missions.FirstOrDefault(x => x.Team.SequenceEqual(p.Team) && x.Leader == p.Leader && x.Succeeded != null);
                if (m == null) break;                       // mission not played yet: look again later
                double w = m.Succeeded == false ? 0.10 : -0.03;
                foreach (var kv in p.Votes) if (kv.Key != Seat) _sus[kv.Key] += kv.Value == Vote.Approve ? w : -w * 0.6;
                _sus[p.Leader] += m.Succeeded == false ? 0.10 : -0.04;
            }
            var ms = _game.Missions;
            for (; _missionsSeen < ms.Count && ms[_missionsSeen].Succeeded != null; _missionsSeen++) {
                var m = ms[_missionsSeen];
                var vouch = new HashSet<int> { Seat };
                if (View.MyRole != Role.Merlin) { vouch = KnownGood(); vouch.UnionWith(KnownEvil()); }   // Merlin keeps public books too
                var open = m.Team.Where(s => !vouch.Contains(s)).ToList();
                if (open.Count == 0) continue;
                int fails = Math.Max(0, m.FailCards - m.Team.Count(s => KnownEvil().Contains(s)));
                if (fails > 0) {
                    double each = 0.75 * fails / open.Count;
                    foreach (var s in open) _sus[s] += each;
                    var worst = open.OrderByDescending(Evil).First();
                    if (IAmGood && _rng.NextDouble() < 0.7)
                        Said = open.Count == 1 ? $"{Cap(Name(worst))} was the only one I couldn't vouch for on that mission. I don't trust them."
                                               : $"That mission failed. I don't trust {Name(worst)} anymore.";
                } else foreach (var s in open) _sus[s] -= 0.12 / open.Count * m.Team.Length;
            }
        }

        static string Cap(string s) => s.Length > 0 ? char.ToUpper(s[0]) + s.Substring(1) : s;
        double Noise(double a) => (_rng.NextDouble() - 0.5) * a;

        public int[] ProposeTeam() {
            Reflect();
            int size = _game.CurrentMissionTeamSize();
            var others = Enumerable.Range(0, _game.PlayerCount).Where(i => i != Seat);
            int[] team;
            if (View.MyRole == Role.Merlin) {
                // Merlin picks like a servant would, then quietly swaps out most of the evil he can see
                var t = others.OrderBy(i => Evil(i, true) + Noise(0.08)).Take(size - 1).ToList();
                var bench = others.Where(i => !t.Contains(i) && !KnownEvil().Contains(i)).OrderBy(i => Evil(i, true)).ToList();
                for (int k = 0; k < t.Count; k++)
                    if (KnownEvil().Contains(t[k]) && bench.Count > 0 && _rng.NextDouble() < 0.7) { t[k] = bench[0]; bench.RemoveAt(0); }
                team = t.Append(Seat).ToArray();
                Said = $"I'm going with {string.Join(", ", team.Where(s => s != Seat).Select(Name))}. They look the cleanest to me.";
            } else if (IAmGood) {
                team = others.OrderBy(i => Evil(i) + Noise(0.08)).Take(size - 1).Append(Seat).ToArray();
                Said = $"I'm going with {string.Join(", ", team.Where(s => s != Seat).Select(Name))}. They look the cleanest to me.";
            } else {
                // evil: take myself, sometimes one partner, and fill with players who look trustworthy to the table
                var mates = KnownEvil().Where(s => s != Seat).ToList();
                var pick = new List<int> { Seat };
                if (mates.Count > 0 && size >= 3 && _rng.NextDouble() < 0.25) pick.Add(mates[_rng.Next(mates.Count)]);
                pick.AddRange(others.Where(i => !KnownEvil().Contains(i)).OrderBy(i => PublicSuspicion(i) + Noise(0.15)).Take(size - pick.Count));
                team = pick.Take(size).ToArray();
                Said = $"I trust {string.Join(", ", team.Where(s => s != Seat).Select(Name))}. Let's go.";
            }
            while (team.Length < size) { int c = _rng.Next(_game.PlayerCount); if (!team.Contains(c)) team = team.Append(c).ToArray(); }
            return team.OrderBy(x => x).ToArray();
        }

        /// How suspicious a seat looks from public information alone (what an evil bot expects good bots to think).
        double PublicSuspicion(int seat) {
            double s = 0;
            foreach (var m in _game.Missions) if (m.Succeeded == false && m.Team.Contains(seat)) s += (double)m.FailCards / m.Team.Length;
            return s;
        }

        public Vote VoteOnTeam(int[] team) {
            Reflect();
            if (_game.ConsecutiveRejects == 4) return Vote.Approve;                         // hammer: a fifth reject loses
            int failsSoFar = _game.Missions.Count(m => m.Succeeded == false), winsSoFar = _game.Missions.Count(m => m.Succeeded == true);
            if (IAmGood) {
                bool merlin = View.MyRole == Role.Merlin;
                if (merlin && team.Any(s => KnownEvil().Contains(s))) {
                    // Merlin can't reject every dirty team or the assassin spots him: he pushes back harder as it gets close
                    double p = failsSoFar == 0 ? MerlinEarly : failsSoFar == 1 ? MerlinMid : 0.9;
                    if (_rng.NextDouble() < p) return Vote.Reject;
                }
                double risk = team.Where(s => s != Seat).Sum(x => Evil(x, merlin));
                double bar = 0.45 + 0.12 * _game.ConsecutiveRejects + (team.Contains(Seat) ? 0.15 : 0);
                if (risk > bar) {
                    var worst = team.Where(s => s != Seat).OrderByDescending(Evil).First();
                    if (_rng.NextDouble() < 0.35) Said = $"Not with {Name(worst)} on it.";
                    return Vote.Reject;
                }
                return Vote.Approve;
            }
            var evil = KnownEvil();
            int evilOn = team.Count(evil.Contains);
            if (evilOn > 0) return Vote.Approve;
            if (winsSoFar == 2) return Vote.Reject;                                          // a clean team would win it for good
            return _rng.NextDouble() < 0.55 ? Vote.Reject : Vote.Approve;
        }

        public MissionCard PlayCard() {
            Reflect();
            if (IAmGood) return MissionCard.Success;
            var team = _game.CurrentMission!.Team;
            var mates = team.Where(s => s != Seat && KnownEvil().Contains(s)).ToList();
            int need = _game.CurrentFailsRequired();
            int failsSoFar = _game.Missions.Count(m => m.Succeeded == false);
            if (failsSoFar == 2) return MissionCard.Fail;                                    // this fail wins the game
            if (need == 1 && mates.Count > 0 && mates.Min() < Seat) return MissionCard.Success; // one fail is enough: lowest seat does it
            if (_game.MissionIndex == 0 && team.Length <= 2 && _rng.NextDouble() < 0.4) return MissionCard.Success; // lie low on a tiny first mission
            return MissionCard.Fail;
        }

        /// Lady of the Lake: examine the player it is least sure about.
        public int LadyTarget() {
            Reflect();
            var options = Enumerable.Range(0, _game.PlayerCount).Where(_game.CanLadyTarget).ToList();
            if (!IAmGood) return options.Where(s => !KnownEvil().Contains(s)).DefaultIfEmpty(options[0]).OrderBy(_ => _rng.Next()).First();
            return options.OrderBy(s => Math.Abs(Evil(s) - 0.5) + Noise(0.05)).First();
        }

        /// The assassin knows the evil team, so Merlin is the good player whose votes and teams kept avoiding them.
        public int AssassinateTarget() {
            var evil = KnownEvil();
            var cands = Enumerable.Range(0, _game.PlayerCount).Where(i => !evil.Contains(i)).ToList();
            var score = cands.ToDictionary(i => i, i => 0.0);
            var seen = cands.ToDictionary(i => i, i => 0.0);
            foreach (var p in _game.Proposals) {
                if (p.Team.Length == 0) continue;
                bool dirty = p.Team.Any(evil.Contains);
                foreach (var kv in p.Votes) if (score.ContainsKey(kv.Key)) {
                    score[kv.Key] += (dirty == (kv.Value == Vote.Reject)) ? 1.0 : -1.0; seen[kv.Key] += 1; }
                if (score.ContainsKey(p.Leader)) { score[p.Leader] += dirty ? -1.5 : 1.0; seen[p.Leader] += 1; }
            }
            foreach (var i in cands) score[i] = score[i] / Math.Max(1, seen[i]) + Noise(AssassinDoubt);   // a hunch, not proof
            int t = score.OrderByDescending(kv => kv.Value).First().Key;
            Said = $"{Cap(Name(t))} knew too much. You're Merlin.";
            return t;
        }
    }

    public static class BotRunner
    {
        public class Report
        {
            public Winner Winner;
            public int Missions;
            public int Rejections;
            public bool GoodWonMissions;
            public List<string> Log = new();
        }

        public static Report RunFullGame(int playerCount, RoleConfig cfg, int seed, bool log = false) {
            var game = new Game(playerCount, cfg, seed);
            var bots = Enumerable.Range(0, playerCount).Select(i => new Bot(i, game, seed)).ToArray();
            var report = new Report();

            int safety = 0;
            while (game.Phase != Phase.GameOver) {
                if (++safety > 1000) throw new Exception("Infinite loop");
                switch (game.Phase) {
                    case Phase.TeamProposal: {
                        var team = bots[game.LeaderSeat].ProposeTeam();
                        game.ProposeTeam(game.LeaderSeat, team);
                        if (log) report.Log.Add($"M{game.MissionIndex+1} leader {game.LeaderSeat} proposes [{string.Join(",",team)}]");
                        break;
                    }
                    case Phase.TeamVote: {
                        var team = game.CurrentProposal!.Team;
                        for (int i = 0; i < playerCount; i++)
                            game.CastVote(i, bots[i].VoteOnTeam(team));
                        break;
                    }
                    case Phase.Mission: {
                        foreach (var s in game.CurrentMission!.Team.OrderBy(_ => seed ^ _))
                            game.PlayMissionCard(s, bots[s].PlayCard());
                        break;
                    }
                    case Phase.LadyOfTheLake: {
                        int holder = game.LadySeat!.Value;
                        int target = bots[holder].LadyTarget();
                        var seen = game.UseLady(holder, target);
                        if (log) report.Log.Add($"Lady: {holder} examines {target} -> {seen}");
                        break;
                    }
                    case Phase.Assassination: {
                        int ass = game.AssassinSeat();
                        int target = bots[ass].AssassinateTarget();
                        game.AssassinateMerlin(ass, target);
                        break;
                    }
                }
            }

            report.Winner = game.Winner;
            report.Missions = game.Missions.Count;
            report.GoodWonMissions = game.Missions.Count(m => m.Succeeded == true) >= 3;
            report.Rejections = game.Missions.Sum(m => 0); // placeholder
            if (log) report.Log.Add($"WINNER: {game.Winner}");
            return report;
        }
    }
}
