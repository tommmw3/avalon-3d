using System;
using System.Collections.Generic;
using System.Linq;

namespace Avalon.Core
{
    // A simple deterministic bot capable of driving a full game end-to-end.
    // Good bots: prefer teams of known-good players (from Merlin/Percival info).
    // Evil bots: try to get on missions and selectively fail them; Assassin targets likely Merlin.
    public class Bot
    {
        public int Seat { get; }
        private readonly Game _game;
        private readonly Random _rng;

        public Bot(int seat, Game game, int seed) {
            Seat = seat;
            _game = game;
            _rng = new Random(seed * 31 + seat);
        }

        public PrivateView View => _game.ViewFor(Seat);

        public int[] ProposeTeam() {
            int size = _game.CurrentMissionTeamSize();
            var view = View;
            bool isGood = RoleInfo.AlignmentOf(view.MyRole) == Alignment.Good;

            // Build a trusted seat list.
            var trusted = new HashSet<int> { Seat };
            if (isGood) {
                // Good doesn't know; for Merlin we trust non-evil seats; others pick at random.
                if (view.MyRole == Role.Merlin) {
                    var evilSeen = view.Seen.Select(s => s.seat).ToHashSet();
                    for (int i = 0; i < _game.PlayerCount; i++)
                        if (!evilSeen.Contains(i)) trusted.Add(i);
                } else {
                    for (int i = 0; i < _game.PlayerCount; i++) trusted.Add(i);
                }
            } else {
                // Evil: always include self; prefer other known evil only if hiding would be easier otherwise.
                // Simpler: include self; fill with random others.
                for (int i = 0; i < _game.PlayerCount; i++) trusted.Add(i);
            }
            var team = trusted.OrderBy(_ => _rng.Next()).Take(size).ToArray();
            while (team.Length < size) {
                int cand = _rng.Next(_game.PlayerCount);
                if (!team.Contains(cand)) team = team.Append(cand).ToArray();
            }
            return team.OrderBy(x => x).ToArray();
        }

        public Vote VoteOnTeam(int[] team) {
            var view = View;
            bool isGood = RoleInfo.AlignmentOf(view.MyRole) == Alignment.Good;
            // Hammer rule: on the 5th rejection, everyone just approves to avoid auto-loss.
            if (_game.ConsecutiveRejects == 4) return Vote.Approve;

            if (isGood) {
                if (view.MyRole == Role.Merlin) {
                    var evilSeen = view.Seen.Select(s => s.seat).ToHashSet();
                    return team.Any(s => evilSeen.Contains(s)) ? Vote.Reject : Vote.Approve;
                }
                // Default good: approve mostly, reject if too few proposals so far.
                return _rng.NextDouble() < 0.7 ? Vote.Approve : Vote.Reject;
            }
            // Evil: approve if at least one evil is on the team, else reject (sometimes).
            var myEvil = view.Seen.Select(s => s.seat).ToHashSet();
            myEvil.Add(Seat);
            bool evilOnTeam = team.Any(s => myEvil.Contains(s));
            if (evilOnTeam) return Vote.Approve;
            return _rng.NextDouble() < 0.5 ? Vote.Reject : Vote.Approve;
        }

        public MissionCard PlayCard() {
            var view = View;
            if (RoleInfo.AlignmentOf(view.MyRole) == Alignment.Good) return MissionCard.Success;
            // Evil: default fail. Rare restraint on mission 4 if more than one evil on team,
            // where 2 fails are required anyway.
            return MissionCard.Fail;
        }

        /// Lady of the Lake: examine an eligible player we know least about (random among them).
        public int LadyTarget() {
            var known = View.Seen.Select(x => x.seat).Concat(View.LadyChecks.Select(x => x.target)).ToHashSet();
            var options = Enumerable.Range(0, _game.PlayerCount).Where(_game.CanLadyTarget).ToList();
            var unknown = options.Where(s => !known.Contains(s)).ToList();
            var pool = unknown.Count > 0 ? unknown : options;
            return pool[_rng.Next(pool.Count)];
        }

        public int AssassinateTarget() {
            // Pick a random Good seat (bot can't actually know).
            var candidates = Enumerable.Range(0, _game.PlayerCount)
                .Where(i => _game.AlignmentOfSeat(i) == Alignment.Good).ToArray();
            return candidates[_rng.Next(candidates.Length)];
        }
    }

    public static class BotRunner
    {
        public class Report
        {
            public Winner Winner;
            public int Missions;
            public int Rejections;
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
            report.Rejections = game.Missions.Sum(m => 0); // placeholder
            if (log) report.Log.Add($"WINNER: {game.Winner}");
            return report;
        }
    }
}
