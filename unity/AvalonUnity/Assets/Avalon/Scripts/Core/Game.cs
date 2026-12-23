using System;
using System.Collections.Generic;
using System.Linq;

namespace Avalon.Core
{
    public class MissionRecord
    {
        public int[] Team = Array.Empty<int>();
        public int Leader;
        public int RejectedProposals;
        public int FailCards;
        public bool? Succeeded;
    }

    public class ProposalRecord
    {
        public int Leader;
        public int[] Team = Array.Empty<int>();
        public Dictionary<int, Vote> Votes = new();
        public bool? Approved;
    }

    public class Game
    {
        public int PlayerCount { get; }
        public List<Role> Roles { get; }
        public Phase Phase { get; private set; } = Phase.Setup;
        public int LeaderSeat { get; private set; }
        public int MissionIndex { get; private set; } // 0..4
        public int ConsecutiveRejects { get; private set; }
        public List<MissionRecord> Missions { get; } = new();
        public ProposalRecord? CurrentProposal { get; private set; }
        /// Every voted proposal, in order (public: votes are open in Avalon).
        public List<ProposalRecord> Proposals { get; } = new();
        public MissionRecord? CurrentMission { get; private set; }
        public Winner Winner { get; private set; } = Winner.None;
        public int? MerlinGuess { get; private set; }

        // Lady of the Lake (optional module)
        public int? LadySeat { get; private set; }
        public List<int> LadyPastHolders { get; } = new();
        public List<(int holder, int target)> LadyUses { get; } = new();
        private readonly List<(int holder, int target, Alignment seen)> _ladyChecks = new();

        private readonly Random _rng;
        private readonly Dictionary<int, MissionCard> _missionCardsPlayed = new();
        /// who has already played a mission card this mission (not what they played)
        public IReadOnlyCollection<int> MissionPlayers => _missionCardsPlayed.Keys;

        public Game(int playerCount, RoleConfig cfg, int seed)
        {
            if (!Setup.IsValidPlayerCount(playerCount))
                throw new ArgumentException("Need 5-10 players");
            PlayerCount = playerCount;
            _rng = new Random(seed);
            Roles = Setup.AssignRoles(playerCount, cfg, _rng);
            LeaderSeat = _rng.Next(playerCount);
            MissionIndex = 0;
            if (cfg.UseLadyOfTheLake) {
                // The token starts with the player to the right of the first leader.
                LadySeat = (LeaderSeat - 1 + playerCount) % playerCount;
                LadyPastHolders.Add(LadySeat.Value);
            }
            BeginProposal();
        }

        public Alignment AlignmentOfSeat(int seat) => RoleInfo.AlignmentOf(Roles[seat]);

        public int CurrentMissionTeamSize() =>
            Setup.MissionTeamSize(PlayerCount, MissionIndex);

        public int CurrentFailsRequired() =>
            Setup.FailsRequired(PlayerCount, MissionIndex);

        private void BeginProposal()
        {
            Phase = Phase.TeamProposal;
            CurrentProposal = new ProposalRecord { Leader = LeaderSeat };
        }

        public void ProposeTeam(int leader, int[] team)
        {
            Require(Phase.TeamProposal);
            if (leader != LeaderSeat) throw new InvalidOperationException("Not the leader");
            int size = CurrentMissionTeamSize();
            if (team.Length != size) throw new InvalidOperationException($"Team size must be {size}");
            if (team.Distinct().Count() != team.Length) throw new InvalidOperationException("Duplicate seat");
            foreach (var s in team) if (s < 0 || s >= PlayerCount) throw new InvalidOperationException("Bad seat");

            CurrentProposal!.Team = team.OrderBy(x => x).ToArray();
            CurrentProposal.Votes = new Dictionary<int, Vote>();
            Phase = Phase.TeamVote;
        }

        public void CastVote(int seat, Vote v)
        {
            Require(Phase.TeamVote);
            if (seat < 0 || seat >= PlayerCount) throw new InvalidOperationException("Bad seat");
            if (v != Vote.Approve && v != Vote.Reject) throw new InvalidOperationException("Vote must be Approve/Reject");
            CurrentProposal!.Votes[seat] = v;
            if (CurrentProposal.Votes.Count == PlayerCount) ResolveVote();
        }

        private void ResolveVote()
        {
            int approves = CurrentProposal!.Votes.Count(kv => kv.Value == Vote.Approve);
            bool approved = approves > PlayerCount / 2; // strict majority; tie = reject
            CurrentProposal.Approved = approved;
            Proposals.Add(CurrentProposal);

            if (approved)
            {
                ConsecutiveRejects = 0;
                Phase = Phase.Mission;
                CurrentMission = new MissionRecord
                {
                    Team = CurrentProposal.Team,
                    Leader = LeaderSeat
                };
                _missionCardsPlayed.Clear();
            }
            else
            {
                ConsecutiveRejects++;
                if (ConsecutiveRejects >= 5)
                {
                    Winner = Winner.Evil;
                    Phase = Phase.GameOver;
                    return;
                }
                LeaderSeat = (LeaderSeat + 1) % PlayerCount;
                BeginProposal();
            }
        }

        public void PlayMissionCard(int seat, MissionCard card)
        {
            Require(Phase.Mission);
            if (!CurrentMission!.Team.Contains(seat))
                throw new InvalidOperationException("Not on the mission");
            if (_missionCardsPlayed.ContainsKey(seat))
                throw new InvalidOperationException("Already played");
            if (card != MissionCard.Success && card != MissionCard.Fail)
                throw new InvalidOperationException("Bad card");
            if (card == MissionCard.Fail && AlignmentOfSeat(seat) == Alignment.Good)
                throw new InvalidOperationException("Good players cannot play Fail");

            _missionCardsPlayed[seat] = card;
            if (_missionCardsPlayed.Count == CurrentMission.Team.Length) ResolveMission();
        }

        private void ResolveMission()
        {
            int fails = _missionCardsPlayed.Count(kv => kv.Value == MissionCard.Fail);
            int required = CurrentFailsRequired();
            bool succeeded = fails < required;
            CurrentMission!.FailCards = fails;
            CurrentMission.Succeeded = succeeded;
            Missions.Add(CurrentMission);
            CurrentMission = null;

            int goodWins = Missions.Count(m => m.Succeeded == true);
            int evilWins = Missions.Count(m => m.Succeeded == false);

            if (evilWins >= 3)
            {
                Winner = Winner.Evil;
                Phase = Phase.GameOver;
                return;
            }
            if (goodWins >= 3)
            {
                Phase = Phase.Assassination;
                return;
            }

            // Lady of the Lake is used after quests 2, 3 and 4.
            if (LadySeat.HasValue && MissionIndex >= 1 && MissionIndex <= 3) {
                Phase = Phase.LadyOfTheLake;
                return;
            }
            NextRound();
        }

        private void NextRound()
        {
            MissionIndex++;
            LeaderSeat = (LeaderSeat + 1) % PlayerCount;
            BeginProposal();
        }

        public bool CanLadyTarget(int target) =>
            target >= 0 && target < PlayerCount && target != LadySeat && !LadyPastHolders.Contains(target);

        /// The holder examines a player: learns their loyalty (returned, private to the holder),
        /// then the token passes to that player. Players who held the token can't be examined.
        public Alignment UseLady(int holder, int target)
        {
            Require(Phase.LadyOfTheLake);
            if (holder != LadySeat) throw new InvalidOperationException("Not the Lady of the Lake");
            if (!CanLadyTarget(target)) throw new InvalidOperationException("That player can't be examined");
            var seen = AlignmentOfSeat(target);
            _ladyChecks.Add((holder, target, seen));
            LadyUses.Add((holder, target));
            LadySeat = target;
            LadyPastHolders.Add(target);
            NextRound();
            return seen;
        }

        public int AssassinSeat() =>
            Enumerable.Range(0, PlayerCount).First(i => Roles[i] == Role.Assassin);

        public void AssassinateMerlin(int assassinSeat, int targetSeat)
        {
            Require(Phase.Assassination);
            if (assassinSeat != AssassinSeat()) throw new InvalidOperationException("Not the assassin");
            if (targetSeat < 0 || targetSeat >= PlayerCount) throw new InvalidOperationException("Bad seat");
            if (AlignmentOfSeat(targetSeat) != Alignment.Good) throw new InvalidOperationException("Target must be Good");

            MerlinGuess = targetSeat;
            Winner = Roles[targetSeat] == Role.Merlin ? Winner.Evil : Winner.Good;
            Phase = Phase.GameOver;
        }

        private void Require(Phase p)
        {
            if (Phase != p) throw new InvalidOperationException($"Expected {p}, in {Phase}");
        }

        // Public (safe-to-reveal) snapshot for everyone.
        public PublicState PublicView() => new()
        {
            PlayerCount = PlayerCount,
            Phase = Phase,
            LeaderSeat = LeaderSeat,
            MissionIndex = MissionIndex,
            ConsecutiveRejects = ConsecutiveRejects,
            Missions = Missions.Select(m => new MissionRecord
            {
                Team = m.Team,
                Leader = m.Leader,
                FailCards = m.FailCards,
                Succeeded = m.Succeeded
            }).ToList(),
            CurrentProposalTeam = CurrentProposal?.Team ?? Array.Empty<int>(),
            CurrentProposalVotes = (CurrentProposal?.Approved.HasValue ?? false)
                ? CurrentProposal.Votes.ToDictionary(kv => kv.Key, kv => kv.Value)
                : new Dictionary<int, Vote>(),
            Winner = Winner,
            MerlinGuess = MerlinGuess,
            LadySeat = LadySeat,
            LadyUses = LadyUses.ToList()
        };

        // Private per-seat view: your role + what you can see.
        public PrivateView ViewFor(int seat) => new()
        {
            Seat = seat,
            MyRole = Roles[seat],
            Seen = Knowledge.SeenBy(seat, Roles),
            MyMissionCard = _missionCardsPlayed.TryGetValue(seat, out var c) ? c : MissionCard.None,
            LadyChecks = _ladyChecks.Where(x => x.holder == seat).Select(x => (x.target, x.seen)).ToList()
        };
    }

    public class PublicState
    {
        public int PlayerCount;
        public Phase Phase;
        public int LeaderSeat;
        public int MissionIndex;
        public int ConsecutiveRejects;
        public List<MissionRecord> Missions = new();
        public int[] CurrentProposalTeam = Array.Empty<int>();
        public Dictionary<int, Vote> CurrentProposalVotes = new();
        public Winner Winner;
        public int? MerlinGuess;
        public int? LadySeat;
        public List<(int holder, int target)> LadyUses = new();
    }

    public class PrivateView
    {
        public int Seat;
        public Role MyRole;
        public List<(int seat, Knowledge.Hint hint)> Seen = new();
        public MissionCard MyMissionCard;
        public List<(int target, Alignment seen)> LadyChecks = new();
    }
}
