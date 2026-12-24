using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public static class TeamBlackboard
{
    public class SharedEnemyReport
    {
        public GameObject enemy;
        public Vector3 lastKnownPosition;
        public float lastConfirmedTime;
    }

    public struct ObjectiveZoneData
    {
        public Vector3 center;
        public Vector3 size;
        public Quaternion rotation;
        public Vector3 breachOrigin;
        public bool isHoldingZone;
        public bool useInteriorMask;
    }

    private struct TimedZone
    {
        public Vector3 position;
        public float expireTime;
    }

    private class TeamData
    {
        public readonly List<SharedEnemyReport> reports = new List<SharedEnemyReport>(16);
        public readonly HashSet<int> activeFlankers = new HashSet<int>();
        public readonly HashSet<int> activeAmbushers = new HashSet<int>();
        public readonly HashSet<int> activeCoverUsers = new HashSet<int>();
        public readonly Dictionary<int, Vector3> activePinners = new Dictionary<int, Vector3>();
        public readonly Dictionary<int, GameObject> agentTargets = new Dictionary<int, GameObject>();
        public readonly List<TimedZone> coverRequests = new List<TimedZone>(8);
        public readonly List<TimedZone> dangerZones = new List<TimedZone>(12);
    }

    private static readonly Dictionary<Team, TeamData> teams = new Dictionary<Team, TeamData>();
    private static readonly List<AiTargetingSystem> allAgents = new List<AiTargetingSystem>(32);
    private static readonly Dictionary<GameObject, AiTargetingSystem> agentsByRoot = new Dictionary<GameObject, AiTargetingSystem>(32);
    private static readonly Dictionary<Team, ObjectiveZoneData> objectiveZones = new Dictionary<Team, ObjectiveZoneData>();
    private static int cachedInteriorAreaIndex = -2;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticData()
    {
        teams.Clear();
        allAgents.Clear();
        agentsByRoot.Clear();
        objectiveZones.Clear();
        cachedInteriorAreaIndex = -2;
    }

    // --- OBJECTIVE ZONES & INTERIOR NAVMESH HELPERS ---

    public static int GetInteriorAreaMask()
    {
        if (cachedInteriorAreaIndex == -2)
        {
            cachedInteriorAreaIndex = NavMesh.GetAreaFromName("Interior");
        }
        return cachedInteriorAreaIndex >= 0 ? (1 << cachedInteriorAreaIndex) : 0;
    }

    public static bool HasInteriorArea => GetInteriorAreaMask() != 0;

    public static bool TryGetNearestInteriorPoint(Vector3 fromPos, float maxRadius, out Vector3 interiorPos)
    {
        int mask = GetInteriorAreaMask();
        if (mask != 0 && NavMesh.SamplePosition(fromPos, out NavMeshHit hit, maxRadius, mask))
        {
            interiorPos = hit.position;
            return true;
        }

        interiorPos = fromPos;
        return false;
    }

    // Returns ~0m when inside the building; returns horizontal distance to nearest Interior edge when outside
    public static float GetDistanceOutsideInterior(Vector3 worldPos, float maxCheckRadius = 12f)
    {
        int mask = GetInteriorAreaMask();
        if (mask == 0) return 0f;

        if (!NavMesh.SamplePosition(worldPos, out NavMeshHit hit, maxCheckRadius, mask))
        {
            return maxCheckRadius + 1f;
        }

        Vector3 delta = worldPos - hit.position;
        delta.y = 0f;
        return delta.magnitude;
    }

    public static void SetTeamObjectiveZone(
        Team team,
        Vector3 center,
        Vector3 size,
        Quaternion rotation,
        Vector3 breachOrigin,
        bool isHoldingZone,
        bool useInteriorMask)
    {
        objectiveZones[team] = new ObjectiveZoneData
        {
            center = center,
            size = size,
            rotation = rotation,
            breachOrigin = breachOrigin,
            isHoldingZone = isHoldingZone,
            useInteriorMask = useInteriorMask
        };
    }

    public static bool TryGetTeamObjectiveZone(Team team, out ObjectiveZoneData zone)
    {
        return objectiveZones.TryGetValue(team, out zone);
    }

    // --- AGENT & TEAM RESOLUTION ---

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

    public static int GetAliveTeamCount(Team team)
    {
        int count = 0;
        for (int i = allAgents.Count - 1; i >= 0; i--)
        {
            AiTargetingSystem ally = allAgents[i];
            if (ally == null)
            {
                allAgents.RemoveAt(i);
                continue;
            }

            if (ally.isActiveAndEnabled && ally.MyTeam != null && ally.MyTeam.team == team)
            {
                count++;
            }
        }
        return count;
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

    // --- ANTI-DOGPILE TARGET TRACKING ---

    public static void SetAgentTarget(Team team, int agentId, GameObject targetObj)
    {
        TeamData data = GetTeamData(team);
        if (targetObj == null)
        {
            data.agentTargets.Remove(agentId);
        }
        else
        {
            data.agentTargets[agentId] = targetObj;
        }
    }

    public static int GetOtherAttackerCount(Team team, GameObject targetObj, int excludeAgentId)
    {
        if (targetObj == null || !teams.TryGetValue(team, out TeamData data)) return 0;

        int count = 0;
        foreach (var kvp in data.agentTargets)
        {
            if (kvp.Key == excludeAgentId) continue;
            if (kvp.Value == targetObj)
            {
                count++;
            }
        }
        return count;
    }

    // --- SENSORY SHARING ---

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

    public static void NotifyDamage(GameObject victimObj, GameObject attackerObj, Vector3 threatOrigin, bool isDirectHit = true)
    {
        if (victimObj == null || attackerObj == null) return;

        GameObject victimRoot = ResolveCharacterRoot(victimObj.transform);
        GameObject attackerRoot = ResolveCharacterRoot(attackerObj.transform);
        if (victimRoot == null || attackerRoot == null) return;

        if (agentsByRoot.TryGetValue(victimRoot, out AiTargetingSystem targeting) && targeting != null)
        {
            targeting.NotifyDamage(attackerRoot, threatOrigin, isDirectHit);
        }
    }

    // --- TACTICAL SLOTS ---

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

    public static bool TryClaimCoverSlot(Team team, int agentId, float maxTeamRatio = 0.5f)
    {
        TeamData data = GetTeamData(team);
        if (data.activeCoverUsers.Contains(agentId)) return true;

        int aliveCount = Mathf.Max(1, GetAliveTeamCount(team));
        int maxAllowed = Mathf.Max(1, Mathf.RoundToInt(aliveCount * Mathf.Clamp01(maxTeamRatio)));

        if (data.activeCoverUsers.Count >= maxAllowed) return false;
        data.activeCoverUsers.Add(agentId);
        return true;
    }

    public static void ReleaseCoverSlot(Team team, int agentId)
    {
        if (teams.TryGetValue(team, out TeamData data))
        {
            data.activeCoverUsers.Remove(agentId);
        }
    }

    public static bool TryClaimPinSlot(Team team, int agentId, Vector3 targetPos, float clusterRadius = 4.5f, int maxPinnersNearPos = 1)
    {
        TeamData data = GetTeamData(team);
        if (data.activePinners.ContainsKey(agentId))
        {
            data.activePinners[agentId] = targetPos;
            return true;
        }

        float radiusSqr = clusterRadius * clusterRadius;
        int nearbyPinners = 0;
        foreach (var kvp in data.activePinners)
        {
            if ((kvp.Value - targetPos).sqrMagnitude <= radiusSqr)
            {
                nearbyPinners++;
            }
        }

        if (nearbyPinners >= maxPinnersNearPos) return false;
        data.activePinners[agentId] = targetPos;
        return true;
    }

    public static void ReleasePinSlot(Team team, int agentId)
    {
        if (teams.TryGetValue(team, out TeamData data))
        {
            data.activePinners.Remove(agentId);
        }
    }

    public static bool IsPositionBeingPinned(Team team, Vector3 targetPos, int excludeAgentId = -1, float clusterRadius = 4.5f)
    {
        if (!teams.TryGetValue(team, out TeamData data)) return false;

        float radiusSqr = clusterRadius * clusterRadius;
        foreach (var kvp in data.activePinners)
        {
            if (kvp.Key == excludeAgentId) continue;
            if ((kvp.Value - targetPos).sqrMagnitude <= radiusSqr) return true;
        }
        return false;
    }

    // --- PULL-BASED BUDDY COVER REQUESTS ---

    public static void PostCoverRequest(Team team, Vector3 enemyPos, float duration = 2.5f)
    {
        TeamData data = GetTeamData(team);
        float now = Time.time;
        float expire = now + duration;

        for (int i = data.coverRequests.Count - 1; i >= 0; i--)
        {
            if (data.coverRequests[i].expireTime <= now)
            {
                data.coverRequests.RemoveAt(i);
                continue;
            }
            if ((data.coverRequests[i].position - enemyPos).sqrMagnitude <= 16f)
            {
                TimedZone z = data.coverRequests[i];
                z.position = enemyPos;
                z.expireTime = Mathf.Max(z.expireTime, expire);
                data.coverRequests[i] = z;
                return;
            }
        }

        data.coverRequests.Add(new TimedZone { position = enemyPos, expireTime = expire });
    }

    public static bool HasCoverRequestNear(Team team, Vector3 enemyPos, float radius = 5.0f)
    {
        if (!teams.TryGetValue(team, out TeamData data)) return false;

        float now = Time.time;
        float radiusSqr = radius * radius;
        for (int i = data.coverRequests.Count - 1; i >= 0; i--)
        {
            if (data.coverRequests[i].expireTime <= now)
            {
                data.coverRequests.RemoveAt(i);
                continue;
            }
            if ((data.coverRequests[i].position - enemyPos).sqrMagnitude <= radiusSqr)
            {
                return true;
            }
        }
        return false;
    }

    // --- FATAL FUNNEL / DEATH-SPOT MEMORY & REVENGE SNAP ---

    public static void ReportAllyDeath(Team team, Vector3 deathPos, GameObject killerObj = null, float alertRadius = 12f, float dangerDuration = 15f)
    {
        TeamData data = GetTeamData(team);
        data.dangerZones.Add(new TimedZone { position = deathPos, expireTime = Time.time + dangerDuration });

        if (killerObj == null) return;

        GameObject killerRoot = ResolveCharacterRoot(killerObj.transform);
        if (killerRoot == null) return;

        float radiusSqr = alertRadius * alertRadius;
        for (int i = allAgents.Count - 1; i >= 0; i--)
        {
            AiTargetingSystem ally = allAgents[i];
            if (ally == null)
            {
                allAgents.RemoveAt(i);
                continue;
            }
            if (ally.MyTeam == null || ally.MyTeam.team != team) continue;
            if ((ally.transform.position - deathPos).sqrMagnitude <= radiusSqr)
            {
                ally.ReceiveAllyDownAlert(killerRoot, killerRoot.transform.position);
            }
        }
    }

    public static bool IsNearDangerZone(Team team, Vector3 pos, float radius = 3.5f)
    {
        if (!teams.TryGetValue(team, out TeamData data)) return false;

        float now = Time.time;
        float radiusSqr = radius * radius;
        for (int i = data.dangerZones.Count - 1; i >= 0; i--)
        {
            if (data.dangerZones[i].expireTime <= now)
            {
                data.dangerZones.RemoveAt(i);
                continue;
            }
            if ((data.dangerZones[i].position - pos).sqrMagnitude <= radiusSqr)
            {
                return true;
            }
        }
        return false;
    }

    // Pure-math multi-threat check: counts other recent enemies flanking/behind a candidate cover
    public static int GetSecondaryThreatExposure(
        Team team,
        Vector3 coverPos,
        Vector3 safeSideForward,
        Vector3 primaryTargetPos,
        float maxThreatDist = 20f,
        float maxReportAge = 6f)
    {
        if (!teams.TryGetValue(team, out TeamData data)) return 0;

        float now = Time.time;
        float maxDistSqr = maxThreatDist * maxThreatDist;
        int exposedCount = 0;

        for (int i = data.reports.Count - 1; i >= 0; i--)
        {
            SharedEnemyReport report = data.reports[i];
            if (report.enemy == null)
            {
                data.reports.RemoveAt(i);
                continue;
            }

            if ((now - report.lastConfirmedTime) > maxReportAge) continue;

            if ((report.lastKnownPosition - primaryTargetPos).sqrMagnitude <= 4.0f) continue;

            Vector3 toThreat = report.lastKnownPosition - coverPos;
            toThreat.y = 0f;
            float distSqr = toThreat.sqrMagnitude;
            if (distSqr < 0.25f || distSqr > maxDistSqr) continue;

            float dot = Vector3.Dot(safeSideForward, toThreat / Mathf.Sqrt(distSqr));
            if (dot > 0.15f)
            {
                exposedCount++;
            }
        }

        return exposedCount;
    }

    public static void ReleaseAllSlots(Team team, int agentId)
    {
        if (teams.TryGetValue(team, out TeamData data))
        {
            data.activeFlankers.Remove(agentId);
            data.activeAmbushers.Remove(agentId);
            data.activeCoverUsers.Remove(agentId);
            data.activePinners.Remove(agentId);
            data.agentTargets.Remove(agentId);
        }
    }
}