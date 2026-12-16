using System.Collections.Generic;
using UnityEngine;

public static class TeamBlackboard
{
    public class SharedEnemyReport
    {
        public GameObject enemy;
        public Vector3 lastKnownPosition;
        public float lastConfirmedTime;
    }

    private class TeamData
    {
        public readonly List<SharedEnemyReport> reports = new List<SharedEnemyReport>(16);
        public readonly HashSet<int> activeFlankers = new HashSet<int>();
        public readonly HashSet<int> activeAmbushers = new HashSet<int>();
    }

    private static readonly Dictionary<Team, TeamData> teams = new Dictionary<Team, TeamData>();
    private static readonly List<AiTargetingSystem> allAgents = new List<AiTargetingSystem>(32);
    private static readonly Dictionary<GameObject, AiTargetingSystem> agentsByRoot = new Dictionary<GameObject, AiTargetingSystem>(32);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticData()
    {
        teams.Clear();
        allAgents.Clear();
        agentsByRoot.Clear();
    }

    public static GameObject ResolveCharacterRoot(Transform t)
    {
        if (t == null) return null;

        Npc npc = t.GetComponentInParent<Npc>();
        if (npc != null) return npc.gameObject;

        CharacterController cc = t.GetComponentInParent<CharacterController>();
        if (cc != null) return cc.gameObject;

        return t.root.gameObject;
    }

    public static TeamIdentifier ResolveTeam(GameObject obj)
    {
        if (obj == null) return null;

        GameObject root = ResolveCharacterRoot(obj.transform);
        if (root != null)
        {
            TeamIdentifier found = root.GetComponentInChildren<TeamIdentifier>();
            if (found != null) return found;
        }

        return obj.GetComponentInParent<TeamIdentifier>();
    }

    private static TeamData GetTeamData(Team team)
    {
        if (!teams.TryGetValue(team, out TeamData data))
        {
            data = new TeamData();
            teams[team] = data;
        }
        return data;
    }

    public static void RegisterAgent(AiTargetingSystem agent)
    {
        if (agent == null) return;
        if (!allAgents.Contains(agent))
        {
            allAgents.Add(agent);
        }

        GameObject root = ResolveCharacterRoot(agent.transform);
        if (root != null)
        {
            agentsByRoot[root] = agent;
        }
    }

    public static void UnregisterAgent(AiTargetingSystem agent)
    {
        if (agent == null) return;
        allAgents.Remove(agent);

        GameObject root = ResolveCharacterRoot(agent.transform);
        if (root != null && agentsByRoot.TryGetValue(root, out AiTargetingSystem registered) && registered == agent)
        {
            agentsByRoot.Remove(root);
        }

        TeamIdentifier teamId = agent.MyTeam;
        if (teamId != null)
        {
            ReleaseAllSlots(teamId.team, agent.GetInstanceID());
        }
    }

    public static void ReportSighting(Team reporterTeam, AiTargetingSystem reporter, GameObject enemy, Vector3 enemyPos, float calloutRadius = 25f)
    {
        if (enemy == null) return;

        GameObject resolvedEnemy = ResolveCharacterRoot(enemy.transform);
        if (resolvedEnemy == null) return;

        TeamData data = GetTeamData(reporterTeam);
        SharedEnemyReport report = null;

        for (int i = data.reports.Count - 1; i >= 0; i--)
        {
            if (data.reports[i].enemy == null)
            {
                data.reports.RemoveAt(i);
                continue;
            }
            if (data.reports[i].enemy == resolvedEnemy)
            {
                report = data.reports[i];
                break;
            }
        }

        if (report == null)
        {
            report = new SharedEnemyReport { enemy = resolvedEnemy };
            data.reports.Add(report);
        }

        report.lastKnownPosition = enemyPos;
        report.lastConfirmedTime = Time.time;

        float radiusSqr = calloutRadius * calloutRadius;
        Vector3 reporterPos = reporter != null ? reporter.transform.position : enemyPos;

        for (int i = allAgents.Count - 1; i >= 0; i--)
        {
            AiTargetingSystem ally = allAgents[i];
            if (ally == null)
            {
                allAgents.RemoveAt(i);
                continue;
            }

            if (ally == reporter || ally.MyTeam == null || ally.MyTeam.team != reporterTeam)
                continue;

            if ((ally.transform.position - reporterPos).sqrMagnitude <= radiusSqr)
            {
                ally.ReceiveTeamCallout(resolvedEnemy, enemyPos);
            }
        }
    }

    public static void BroadcastSound(Vector3 soundPos, float radius, Team sourceTeam, GameObject sourceRoot)
    {
        GameObject resolvedSource = sourceRoot != null ? ResolveCharacterRoot(sourceRoot.transform) : null;
        if (resolvedSource == null) return;

        float radiusSqr = radius * radius;

        for (int i = allAgents.Count - 1; i >= 0; i--)
        {
            AiTargetingSystem listener = allAgents[i];
            if (listener == null)
            {
                allAgents.RemoveAt(i);
                continue;
            }

            if (listener.MyTeam != null && listener.MyTeam.team == sourceTeam)
                continue;

            if ((listener.transform.position - soundPos).sqrMagnitude <= radiusSqr)
            {
                listener.NotifySound(soundPos, resolvedSource);
            }
        }
    }

    public static void NotifyDamage(GameObject victimObj, GameObject attackerObj, Vector3 threatOrigin)
    {
        if (victimObj == null || attackerObj == null) return;

        GameObject victimRoot = ResolveCharacterRoot(victimObj.transform);
        GameObject attackerRoot = ResolveCharacterRoot(attackerObj.transform);
        if (victimRoot == null || attackerRoot == null) return;

        if (agentsByRoot.TryGetValue(victimRoot, out AiTargetingSystem targeting) && targeting != null)
        {
            targeting.NotifyDamage(attackerRoot, threatOrigin);
        }
    }

    public static bool TryClaimFlankSlot(Team team, int agentId, int maxFlankers = 2)
    {
        TeamData data = GetTeamData(team);
        if (data.activeFlankers.Contains(agentId)) return true;
        if (data.activeFlankers.Count >= maxFlankers) return false;
        data.activeFlankers.Add(agentId);
        return true;
    }

    public static void ReleaseFlankSlot(Team team, int agentId)
    {
        if (teams.TryGetValue(team, out TeamData data))
        {
            data.activeFlankers.Remove(agentId);
        }
    }

    public static bool TryClaimAmbushSlot(Team team, int agentId, int maxAmbushers = 2)
    {
        TeamData data = GetTeamData(team);
        if (data.activeAmbushers.Contains(agentId)) return true;
        if (data.activeAmbushers.Count >= maxAmbushers) return false;
        data.activeAmbushers.Add(agentId);
        return true;
    }

    public static void ReleaseAmbushSlot(Team team, int agentId)
    {
        if (teams.TryGetValue(team, out TeamData data))
        {
            data.activeAmbushers.Remove(agentId);
        }
    }

    public static void ReleaseAllSlots(Team team, int agentId)
    {
        if (teams.TryGetValue(team, out TeamData data))
        {
            data.activeFlankers.Remove(agentId);
            data.activeAmbushers.Remove(agentId);
        }
    }
}