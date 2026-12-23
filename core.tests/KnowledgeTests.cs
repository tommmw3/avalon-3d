using System.Linq;
using Avalon.Core;
using Xunit;

namespace Avalon.Core.Tests
{
    public class KnowledgeTests
    {
        // Hand-built roster to pin down each rule.
        private System.Collections.Generic.List<Role> Roster(params Role[] r) => r.ToList();

        [Fact]
        public void Merlin_Sees_Evil_Except_Mordred() {
            var roles = Roster(Role.Merlin, Role.Assassin, Role.Mordred, Role.LoyalServant, Role.MinionOfMordred);
            var seen = Knowledge.SeenBy(0, roles).Select(s => s.seat).OrderBy(x=>x).ToArray();
            Assert.Equal(new[] { 1, 4 }, seen); // Assassin + Minion, not Mordred
        }

        [Fact]
        public void Merlin_Sees_Oberon() {
            var roles = Roster(Role.Merlin, Role.Oberon, Role.LoyalServant, Role.LoyalServant, Role.Assassin);
            var seen = Knowledge.SeenBy(0, roles).Select(s => s.seat).OrderBy(x=>x).ToArray();
            Assert.Equal(new[] { 1, 4 }, seen);
        }

        [Fact]
        public void Percival_Sees_Merlin_And_Morgana_Mixed() {
            var roles = Roster(Role.Percival, Role.Merlin, Role.Morgana, Role.Assassin, Role.LoyalServant);
            var seen = Knowledge.SeenBy(0, roles).OrderBy(s=>s.seat).ToArray();
            Assert.Equal(2, seen.Length);
            Assert.All(seen, s => Assert.Equal(Knowledge.Hint.MerlinOrMorgana, s.hint));
            Assert.Equal(new[] {1, 2}, seen.Select(s => s.seat).ToArray());
        }

        [Fact]
        public void Evil_Sees_Other_Evil_Except_Oberon() {
            var roles = Roster(Role.Assassin, Role.Morgana, Role.Oberon, Role.Merlin, Role.LoyalServant);
            var seenByAssassin = Knowledge.SeenBy(0, roles).Select(s => s.seat).ToArray();
            Assert.Equal(new[] { 1 }, seenByAssassin); // Morgana only, not Oberon
            var seenByOberon = Knowledge.SeenBy(2, roles);
            Assert.Empty(seenByOberon);
        }

        [Fact]
        public void LoyalServant_Sees_Nothing() {
            var roles = Roster(Role.LoyalServant, Role.Merlin, Role.Assassin, Role.Morgana, Role.Mordred);
            Assert.Empty(Knowledge.SeenBy(0, roles));
        }
    }
}
