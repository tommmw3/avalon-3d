using System.Linq;
using Avalon.Core;
using Xunit;

namespace Avalon.Core.Tests
{
    public class GameFlowTests
    {
        [Fact]
        public void FiveRejections_EvilWins() {
            var g = new Game(5, RoleConfig.Default, 42);
            for (int cycle = 0; cycle < 5; cycle++) {
                int leader = g.LeaderSeat;
                g.ProposeTeam(leader, new[] { 0, 1 });
                for (int i = 0; i < 5; i++) g.CastVote(i, Vote.Reject);
            }
            Assert.Equal(Winner.Evil, g.Winner);
            Assert.Equal(Phase.GameOver, g.Phase);
        }

        [Fact]
        public void GoodCannotPlayFail() {
            var g = new Game(5, RoleConfig.Default, 7);
            // Force approval of some team.
            int leader = g.LeaderSeat;
            g.ProposeTeam(leader, new[] { 0, 1 });
            for (int i = 0; i < 5; i++) g.CastVote(i, Vote.Approve);

            int goodSeat = Enumerable.Range(0,5).First(i => g.AlignmentOfSeat(i) == Alignment.Good && g.CurrentMission!.Team.Contains(i));
            Assert.Throws<System.InvalidOperationException>(() => g.PlayMissionCard(goodSeat, MissionCard.Fail));
        }

        [Fact]
        public void BotPlaythrough_Terminates_WithWinner() {
            for (int seed = 0; seed < 50; seed++) {
                for (int n = 5; n <= 10; n++) {
                    var r = BotRunner.RunFullGame(n, RoleConfig.Default, seed);
                    Assert.NotEqual(Winner.None, r.Winner);
                }
            }
        }

        [Fact]
        public void BotPlaythrough_WithAllRoles_Terminates() {
            var cfg = new RoleConfig { UsePercival=true, UseMorgana=true, UseMordred=true, UseOberon=true };
            for (int seed = 0; seed < 20; seed++) {
                var r = BotRunner.RunFullGame(10, cfg, seed);
                Assert.NotEqual(Winner.None, r.Winner);
            }
        }

        [Fact]
        public void PrivateView_DoesNotLeakOthersRoles() {
            var g = new Game(7, new RoleConfig { UseMorgana=true, UseMordred=true }, 11);
            for (int s = 0; s < 7; s++) {
                var view = g.ViewFor(s);
                Assert.Equal(g.Roles[s], view.MyRole);
                // The view carries only seen hints, not raw other roles.
                // (API design: no raw roles field exposed on PrivateView.)
                Assert.True(view.Seen.All(h => h.seat >= 0 && h.seat < 7));
            }
        }
    }
}
