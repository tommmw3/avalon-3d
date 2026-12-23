using System.Collections.Generic;

namespace Avalon.Core
{
    // What each player privately sees at game start.
    public static class Knowledge
    {
        // Returns a set of (seatIndex, hint) pairs indicating what the given seat perceives.
        // hint describes HOW the seen player appears (Merlin sees "Evil"; Percival sees "Merlin-or-Morgana").
        public enum Hint { Evil, MerlinOrMorgana }

        public static List<(int seat, Hint hint)> SeenBy(int mySeat, IList<Role> roles)
        {
            var result = new List<(int, Hint)>();
            var myRole = roles[mySeat];

            switch (myRole)
            {
                case Role.Merlin:
                    // Sees every Evil EXCEPT Mordred. Oberon is visible.
                    for (int i = 0; i < roles.Count; i++)
                    {
                        if (i == mySeat) continue;
                        if (RoleInfo.AlignmentOf(roles[i]) == Alignment.Evil && roles[i] != Role.Mordred)
                            result.Add((i, Hint.Evil));
                    }
                    break;

                case Role.Percival:
                    // Sees Merlin and Morgana as indistinguishable.
                    for (int i = 0; i < roles.Count; i++)
                    {
                        if (i == mySeat) continue;
                        if (roles[i] == Role.Merlin || roles[i] == Role.Morgana)
                            result.Add((i, Hint.MerlinOrMorgana));
                    }
                    break;

                case Role.Assassin:
                case Role.Morgana:
                case Role.Mordred:
                case Role.MinionOfMordred:
                    // Evil sees other Evil EXCEPT Oberon. Oberon sees no one.
                    for (int i = 0; i < roles.Count; i++)
                    {
                        if (i == mySeat) continue;
                        if (RoleInfo.AlignmentOf(roles[i]) == Alignment.Evil && roles[i] != Role.Oberon)
                            result.Add((i, Hint.Evil));
                    }
                    break;

                case Role.Oberon:
                case Role.LoyalServant:
                    // Oberon: evil, but invisible to and blind to all other evil. Knows nothing.
                    // Loyal Servant knows nothing.
                    break;
            }

            return result;
        }
    }
}
