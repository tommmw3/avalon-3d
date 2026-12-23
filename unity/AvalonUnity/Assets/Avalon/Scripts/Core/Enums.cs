namespace Avalon.Core
{
    public enum Alignment { Good, Evil }

    public enum Role
    {
        LoyalServant,
        Merlin,
        Percival,
        MinionOfMordred,
        Assassin,
        Morgana,
        Mordred,
        Oberon
    }

    public enum Phase
    {
        Setup,
        TeamProposal,
        TeamVote,
        Mission,
        Assassination,
        GameOver,
        LadyOfTheLake
    }

    public enum Vote { None, Approve, Reject }
    public enum MissionCard { None, Success, Fail }
    public enum Winner { None, Good, Evil }
}
