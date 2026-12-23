using System;
using System.Linq;
using Avalon.Core;
using Xunit;

namespace Avalon.Core.Tests
{
    public class LadyOfTheLakeTests
    {
        static RoleConfig Cfg => new() { UseLadyOfTheLake = true };

        // Approve a team of the right size and have everyone on it play Success.
        static void PassRound(Game g) {
            int size = g.CurrentMissionTeamSize();
            var team = Enumerable.Range(0, g.PlayerCount).Take(size).ToArray();
            g.ProposeTeam(g.LeaderSeat, team);
            for (int i = 0; i < g.PlayerCount; i++) g.CastVote(i, Vote.Approve);
            foreach (var s in team) g.PlayMissionCard(s, MissionCard.Success);
        }

        [Fact]
        public void Token_StartsRightOfFirstLeader() {
            var g = new Game(7, Cfg, 3);
            Assert.Equal((g.LeaderSeat + 6) % 7, g.LadySeat);
        }

        [Fact]
        public void NoToken_WhenModuleOff() {
            var g = new Game(7, RoleConfig.Default, 3);
            Assert.Null(g.LadySeat);
        }

        [Fact]
        public void UsedAfterQuest2_NotAfterQuest1() {
            var g = new Game(7, Cfg, 5);
            PassRound(g);
            Assert.Equal(Phase.TeamProposal, g.Phase);
            Assert.Equal(1, g.MissionIndex);
            PassRound(g);
            Assert.Equal(Phase.LadyOfTheLake, g.Phase);
        }

        [Fact]
        public void Use_RevealsLoyaltyPrivately_AndPassesToken() {
            var g = new Game(8, Cfg, 11);
            PassRound(g); PassRound(g);
            int holder = g.LadySeat!.Value;
            int target = Enumerable.Range(0, 8).First(g.CanLadyTarget);
            int leaderBefore = g.LeaderSeat;
            var seen = g.UseLady(holder, target);
            Assert.Equal(g.AlignmentOfSeat(target), seen);
            Assert.Equal(target, g.LadySeat);
            Assert.Contains((target, seen), g.ViewFor(holder).LadyChecks);
            Assert.Empty(g.ViewFor(target).LadyChecks);
            Assert.Contains((holder, target), g.PublicView().LadyUses);
            Assert.Equal(Phase.TeamProposal, g.Phase);
            Assert.Equal(2, g.MissionIndex);
            Assert.Equal((leaderBefore + 1) % 8, g.LeaderSeat);
        }

        [Fact]
        public void CannotExamine_SelfOrPastHolder() {
            var g = new Game(7, Cfg, 2);
            PassRound(g); PassRound(g);
            int first = g.LadySeat!.Value;
            Assert.Throws<InvalidOperationException>(() => g.UseLady(first, first));
            int t = Enumerable.Range(0, 7).First(g.CanLadyTarget);
            g.UseLady(first, t);
            // A Good win ends at 3 quests, so fail quest 3 to reach quest 4's Lady.
            int size = g.CurrentMissionTeamSize();
            int evil = Enumerable.Range(0, 7).First(i => g.AlignmentOfSeat(i) == Alignment.Evil);
            var team = new[] { evil }.Concat(Enumerable.Range(0, 7).Where(i => i != evil)).Take(size).ToArray();
            g.ProposeTeam(g.LeaderSeat, team);
            for (int i = 0; i < 7; i++) g.CastVote(i, Vote.Approve);
            foreach (var s in team) g.PlayMissionCard(s, s == evil ? MissionCard.Fail : MissionCard.Success);
            Assert.Equal(Phase.LadyOfTheLake, g.Phase);
            Assert.False(g.CanLadyTarget(first));
            Assert.Throws<InvalidOperationException>(() => g.UseLady(t, first));
        }

        [Fact]
        public void OnlyHolderMayUse() {
            var g = new Game(7, Cfg, 9);
            PassRound(g); PassRound(g);
            int holder = g.LadySeat!.Value;
            int other = (holder + 1) % 7;
            int t = Enumerable.Range(0, 7).First(g.CanLadyTarget);
            Assert.Throws<InvalidOperationException>(() => g.UseLady(other, t));
        }

        [Fact]
        public void BotGames_WithLady_AllFinish() {
            for (int seed = 0; seed < 40; seed++)
                for (int n = 5; n <= 10; n++)
                    Assert.NotEqual(Winner.None, BotRunner.RunFullGame(n, Cfg, seed).Winner);
        }
    }
}
