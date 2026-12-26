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
    [Tooltip("Optional. If assigned on playerTeam, the Player spawns as this General instead of a random squad member.")]
    public GangsterCard generalCard;
    public List<GangsterCard> cards = new List<GangsterCard>();
}

public class BattleLaunchData
{
    public BattleType battleType = BattleType.OpenStreet;
    public Team playerTeam = Team.TeamAlpha;
    public TeamBattleSpec teamAlpha = new TeamBattleSpec { team = Team.TeamAlpha };
    public TeamBattleSpec teamBeta = new TeamBattleSpec { team = Team.TeamBeta };
}

public class BattleResultData
{
    public BattleType battleType;
    public Team playerTeam;
    public Team winningTeam;
    public bool playerWon;
    public bool playerSurvived;
    public int adTakeoversUsed;

    public List<GangsterCard> alphaSurvivors = new List<GangsterCard>();
    public List<GangsterCard> alphaCasualties = new List<GangsterCard>();
    public List<GangsterCard> betaSurvivors = new List<GangsterCard>();
    public List<GangsterCard> betaCasualties = new List<GangsterCard>();
}

public static class BattleSession
{
    public static BattleLaunchData PendingBattle;
    public static BattleResultData LastResult;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticData()
    {
        PendingBattle = null;
        LastResult = null;
    }
}