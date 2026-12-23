using System.Linq;
using Avalon.Core;
using Xunit;

namespace Avalon.Core.Tests
{
    public class SetupTests
    {
        [Theory]
        [InlineData(5,3,2)]
        [InlineData(6,4,2)]
        [InlineData(7,4,3)]
        [InlineData(8,5,3)]
        [InlineData(9,6,3)]
        [InlineData(10,6,4)]
        public void TeamSplits(int n, int g, int e) {
            Assert.Equal(g, Setup.GoodCount(n));
            Assert.Equal(e, Setup.EvilCount(n));
        }

        [Theory]
        [InlineData(5, new[]{2,3,2,3,3})]
        [InlineData(6, new[]{2,3,4,3,4})]
        [InlineData(7, new[]{2,3,3,4,4})]
        [InlineData(8, new[]{3,4,4,5,5})]
        [InlineData(9, new[]{3,4,4,5,5})]
        [InlineData(10,new[]{3,4,4,5,5})]
        public void MissionSizes(int n, int[] expected) {
            for (int i = 0; i < 5; i++)
                Assert.Equal(expected[i], Setup.MissionTeamSize(n, i));
        }

        [Theory]
        [InlineData(5, 3, 1)]
        [InlineData(6, 3, 1)]
        [InlineData(7, 3, 2)]
        [InlineData(8, 3, 2)]
        [InlineData(9, 3, 2)]
        [InlineData(10,3, 2)]
        [InlineData(7, 0, 1)]
        public void FailsRequired_TwoFailsOnMission4When7Plus(int n, int missionIdx, int expected) {
            Assert.Equal(expected, Setup.FailsRequired(n, missionIdx));
        }

        [Fact]
        public void AssignRoles_HasMerlinAndAssassin_Always() {
            for (int n = 5; n <= 10; n++) {
                var roles = Setup.AssignRoles(n, RoleConfig.Default, new System.Random(1));
                Assert.Contains(Role.Merlin, roles);
                Assert.Contains(Role.Assassin, roles);
                Assert.Equal(n, roles.Count);
                Assert.Equal(Setup.GoodCount(n), roles.Count(r => RoleInfo.AlignmentOf(r) == Alignment.Good));
                Assert.Equal(Setup.EvilCount(n), roles.Count(r => RoleInfo.AlignmentOf(r) == Alignment.Evil));
            }
        }

        [Fact]
        public void AssignRoles_AllSpecials_Fit10p() {
            // 10p has 4 evil slots — enough for Assassin + Morgana + Mordred + Oberon.
            var cfg = new RoleConfig { UsePercival=true, UseMorgana=true, UseMordred=true, UseOberon=true };
            var roles = Setup.AssignRoles(10, cfg, new System.Random(2));
            Assert.Contains(Role.Merlin, roles);
            Assert.Contains(Role.Percival, roles);
            Assert.Contains(Role.Assassin, roles);
            Assert.Contains(Role.Morgana, roles);
            Assert.Contains(Role.Mordred, roles);
            Assert.Contains(Role.Oberon, roles);
        }

        [Fact]
        public void AssignRoles_TooManyEvilSpecials_Throws() {
            // 7p only has 3 evil slots; Assassin + Morgana + Mordred + Oberon would be 4.
            var cfg = new RoleConfig { UseMorgana=true, UseMordred=true, UseOberon=true };
            Assert.Throws<System.InvalidOperationException>(() =>
                Setup.AssignRoles(7, cfg, new System.Random(2)));
        }
    }
}
