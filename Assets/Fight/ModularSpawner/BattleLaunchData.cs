using System.Collections.Generic;
using UnityEngine;

public enum BattleType
{
    OpenStreet, // Both teams spawn face-to-face across their staging zones
    ClosedRaid  // TeamAlpha breaches from outside; TeamBeta spawns pre-positioned behind interior cover
}

[System.Serializable]
public class TeamBattleSpec
{
    public Team team = Team.TeamAlpha;
    public AiConfig aiProfile;
    public List<GangsterCard> cards = new List<GangsterCard>();
}

public class BattleLaunchData
{
    public BattleType battleType = BattleType.OpenStreet;
    public Team playerTeam = Team.TeamAlpha;
    public TeamBattleSpec teamAlpha = new TeamBattleSpec { team = Team.TeamAlpha };
    public TeamBattleSpec teamBeta = new TeamBattleSpec { team = Team.TeamBeta };
}

public static class BattleSession
{
    public static BattleLaunchData PendingBattle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticData()
    {
        PendingBattle = null;
    }
}