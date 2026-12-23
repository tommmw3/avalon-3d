using System;
using System.Collections.Generic;
using System.Linq;

namespace Avalon.Core
{
    public static class RoleInfo
    {
        public static Alignment AlignmentOf(Role r) => r switch
        {
            Role.LoyalServant => Alignment.Good,
            Role.Merlin => Alignment.Good,
            Role.Percival => Alignment.Good,
            _ => Alignment.Evil
        };
    }

    public static class Setup
    {
        // (good, evil) per player count
        private static readonly Dictionary<int, (int good, int evil)> TeamSplit = new()
        {
            { 5, (3, 2) }, { 6, (4, 2) }, { 7, (4, 3) },
            { 8, (5, 3) }, { 9, (6, 3) }, { 10,(6, 4) }
        };

        // Mission team sizes per player count, indexed [mission-1]
        private static readonly Dictionary<int, int[]> MissionSizes = new()
        {
            { 5,  new[]{2,3,2,3,3} },
            { 6,  new[]{2,3,4,3,4} },
            { 7,  new[]{2,3,3,4,4} },
            { 8,  new[]{3,4,4,5,5} },
            { 9,  new[]{3,4,4,5,5} },
            { 10, new[]{3,4,4,5,5} }
        };

        public static int GoodCount(int players) => TeamSplit[players].good;
        public static int EvilCount(int players) => TeamSplit[players].evil;

        public static int MissionTeamSize(int players, int missionIndex /*0..4*/) =>
            MissionSizes[players][missionIndex];

        // Mission 4 (index 3) with 7+ players requires 2 fails.
        public static int FailsRequired(int players, int missionIndex) =>
            (missionIndex == 3 && players >= 7) ? 2 : 1;

        public static bool IsValidPlayerCount(int n) => n >= 5 && n <= 10;

        // Assign roles given a role config and player count. Deterministic given RNG.
        public static List<Role> AssignRoles(int players, RoleConfig cfg, Random rng)
        {
            if (!IsValidPlayerCount(players))
                throw new ArgumentException($"Players must be 5-10, got {players}");

            var (good, evil) = TeamSplit[players];
            var roles = new List<Role>();

            // Good roster: Merlin always, + optional Percival, + Loyal Servants
            roles.Add(Role.Merlin);
            if (cfg.UsePercival) roles.Add(Role.Percival);
            while (roles.Count(r => RoleInfo.AlignmentOf(r) == Alignment.Good) < good)
                roles.Add(Role.LoyalServant);

            // Evil roster: Assassin always, + optional Morgana, Mordred, Oberon, + Minions
            roles.Add(Role.Assassin);
            if (cfg.UseMorgana) roles.Add(Role.Morgana);
            if (cfg.UseMordred) roles.Add(Role.Mordred);
            if (cfg.UseOberon) roles.Add(Role.Oberon);
            while (roles.Count(r => RoleInfo.AlignmentOf(r) == Alignment.Evil) < good + evil - roles.Count(r => RoleInfo.AlignmentOf(r) == Alignment.Good))
                roles.Add(Role.MinionOfMordred);

            if (roles.Count(r => RoleInfo.AlignmentOf(r) == Alignment.Good) != good ||
                roles.Count(r => RoleInfo.AlignmentOf(r) == Alignment.Evil) != evil)
                throw new InvalidOperationException("Role config does not fit player count");

            // Shuffle (Fisher-Yates) — deterministic given rng
            for (int i = roles.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (roles[i], roles[j]) = (roles[j], roles[i]);
            }
            return roles;
        }
    }

    public class RoleConfig
    {
        public bool UsePercival { get; set; } = true;
        public bool UseMorgana  { get; set; } = true;
        public bool UseMordred  { get; set; } = false;
        public bool UseOberon   { get; set; } = false;
        /// Optional module (recommended for 7+ players): after quests 2, 3 and 4 the holder
        /// secretly learns one player's loyalty, then passes the token to that player.
        public bool UseLadyOfTheLake { get; set; } = false;

        public static RoleConfig Default => new();
    }
}
