using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class BattleMapSpawner : MonoBehaviour
{
    [Serializable]
    public class QuickTeamTestSetup
    {
        public int unitCount = 4;
        public AiConfig aiProfile;
        [Tooltip("GangsterCards to pick from (can be minimal weapon-only cards while cosmetics are off).")]
        public List<GangsterCard> cardPool = new List<GangsterCard>();
        public bool randomizeFromPool = true;
    }

    [Header("Core Prefab & Battle Mode")]
    public GameObject baseNpcPrefab;
    public BattleType defaultBattleType = BattleType.OpenStreet;
    public Team defaultPlayerTeam = Team.TeamAlpha;

    [Header("Map Spawn Zones (Just 2 Boxes Per Map)")]
    [Tooltip("Open Battle: Side A staging. Closed Raid: Exterior Attacker breach zone.")]
    public BattleSpawnZone teamAlphaZone;
    [Tooltip("Open Battle: Side B staging. Closed Raid: Rough box covering the Interior building.")]
    public BattleSpawnZone teamBetaZone;

    [Header("Closed Battle Defender Cover Auto-Slot")]
    public LayerMask coverLayers;
    [Range(0f, 1f)] public float closedDefenderCoverRatio = 0.65f;

    [Header("Quick-Test Fallback (Used When No Campaign BattleSession Is Pending)")]
    public QuickTeamTestSetup teamAlphaTest = new QuickTeamTestSetup { unitCount = 4 };
    public QuickTeamTestSetup teamBetaTest = new QuickTeamTestSetup { unitCount = 4 };

    public event Action<Team> OnTeamEliminated;

    private readonly Dictionary<Team, List<Npc>> aliveUnitsByTeam = new Dictionary<Team, List<Npc>>();
    private readonly List<SpawnPose> poseBuffer = new List<SpawnPose>(32);

    public int GetAliveCount(Team team)
    {
        return aliveUnitsByTeam.TryGetValue(team, out List<Npc> list) ? list.Count : 0;
    }

    private void Start()
    {
        BattleLaunchData launchData = BattleSession.PendingBattle != null
            ? BattleSession.PendingBattle
            : BuildQuickTestLaunchData();

        BattleSession.PendingBattle = null;
        SpawnBattle(launchData);
    }

    public void SpawnBattle(BattleLaunchData data)
    {
        if (baseNpcPrefab == null || data == null)
        {
            Debug.LogError("BattleMapSpawner: Missing baseNpcPrefab or BattleLaunchData!");
            return;
        }

        if (teamAlphaZone == null || teamBetaZone == null)
        {
            Debug.LogError("BattleMapSpawner: Assign both teamAlphaZone and teamBetaZone!");
            return;
        }

        aliveUnitsByTeam.Clear();

        bool isClosedRaid = data.battleType == BattleType.ClosedRaid;
        int interiorMask = TeamBlackboard.GetInteriorAreaMask();
        bool useInterior = isClosedRaid && interiorMask != 0;

        int attackerSpawnMask = useInterior ? (NavMesh.AllAreas & ~interiorMask) : NavMesh.AllAreas;
        int defenderSpawnMask = useInterior ? interiorMask : NavMesh.AllAreas;

        // Register Objective Zones before units initialize
        TeamBlackboard.SetTeamObjectiveZone(
            data.teamAlpha.team,
            teamBetaZone.transform.position,
            teamBetaZone.zoneSize,
            teamBetaZone.transform.rotation,
            teamBetaZone.transform.position,
            isHoldingZone: false,
            useInteriorMask: useInterior
        );

        TeamBlackboard.SetTeamObjectiveZone(
            data.teamBeta.team,
            isClosedRaid ? teamBetaZone.transform.position : teamAlphaZone.transform.position,
            isClosedRaid ? teamBetaZone.zoneSize : teamAlphaZone.zoneSize,
            isClosedRaid ? teamBetaZone.transform.rotation : teamAlphaZone.transform.rotation,
            teamAlphaZone.transform.position,
            isHoldingZone: isClosedRaid,
            useInteriorMask: useInterior
        );

        // 1. Spawn Team Alpha (Open: Side A line | Closed: Exterior Breach Attackers)
        teamAlphaZone.GenerateFormationPoses(
            data.teamAlpha.cards.Count,
            teamBetaZone.transform.position,
            poseBuffer,
            attackerSpawnMask
        );
        SpawnTeamUnits(data.teamAlpha, data.playerTeam, poseBuffer, isClosedDefenderTeam: false);

        // 2. Spawn Team Beta (Open: Side B line | Closed: Interior Auto-Cover Defenders + Interior Reserves)
        if (isClosedRaid)
        {
            teamBetaZone.GenerateCoverDefensePoses(
                data.teamBeta.cards.Count,
                teamAlphaZone.transform.position,
                coverLayers,
                closedDefenderCoverRatio,
                poseBuffer,
                defenderSpawnMask
            );
        }
        else
        {
            teamBetaZone.GenerateFormationPoses(
                data.teamBeta.cards.Count,
                teamAlphaZone.transform.position,
                poseBuffer,
                NavMesh.AllAreas
            );
        }
        SpawnTeamUnits(data.teamBeta, data.playerTeam, poseBuffer, isClosedDefenderTeam: isClosedRaid);
    }

    private void SpawnTeamUnits(TeamBattleSpec teamSpec, Team playerTeam, List<SpawnPose> poses, bool isClosedDefenderTeam)
    {
        if (!aliveUnitsByTeam.ContainsKey(teamSpec.team))
        {
            aliveUnitsByTeam[teamSpec.team] = new List<Npc>(teamSpec.cards.Count);
        }

        int spawnCount = Mathf.Min(teamSpec.cards.Count, poses.Count);

        for (int i = 0; i < spawnCount; i++)
        {
            SpawnPose pose = poses[i];
            GangsterCard card = teamSpec.cards[i];

            GameObject unitObj = Instantiate(baseNpcPrefab, pose.position, pose.rotation);
            string unitLabel = (card != null && !string.IsNullOrEmpty(card.gangsterName))
                ? card.gangsterName
                : $"Unit_{i + 1}";
            unitObj.name = $"{teamSpec.team}_{unitLabel}_{i + 1}";

            // 1. Set Team & Overhead Runtime Icon FIRST
            TeamIdentifier teamId = unitObj.GetComponentInChildren<TeamIdentifier>(true);
            if (teamId == null) teamId = unitObj.AddComponent<TeamIdentifier>();
            teamId.SetTeam(teamSpec.team, playerTeam);

            // Re-sync AiTargetingSystem registration with TeamBlackboard under assigned team
            AiTargetingSystem targeting = unitObj.GetComponentInChildren<AiTargetingSystem>(true);
            if (targeting != null)
            {
                targeting.enabled = false;
                targeting.enabled = true;
            }

            // 2. Assign Profile & Initial State (pre-slotted defenders hold cover in Idle; everyone else sweeps)
            Dog dog = unitObj.GetComponentInChildren<Dog>();
            if (dog != null)
            {
                if (teamSpec.aiProfile != null) dog.config = teamSpec.aiProfile;
                dog.initialState = (isClosedDefenderTeam && pose.startedInCover)
                    ? AiStateId.Idle
                    : AiStateId.FindTarget;
            }

            // 3. Apply GangsterCard (equips weapon; cosmetics stay skipped while applyCosmetics == false)
            GangsterModularSetup setup = unitObj.GetComponent<GangsterModularSetup>();
            if (setup != null && card != null)
            {
                setup.ApplyCard(card);
            }

            // 4. NavMesh warp + Doorway anti-deadlock priority + subtle speed variance
            NavMeshAgent agent = unitObj.GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled)
            {
                agent.Warp(pose.position);
                agent.avoidancePriority = UnityEngine.Random.Range(35, 66);
                agent.speed *= UnityEngine.Random.Range(0.96f, 1.04f);
            }

            // 5. Track live roster + Closed Raid starting crouch on low cover
            Npc npc = unitObj.GetComponent<Npc>();
            if (npc != null)
            {
                if (pose.startedInCover && pose.isLowCover)
                {
                    npc.isCrouching = true;
                }

                aliveUnitsByTeam[teamSpec.team].Add(npc);

                Team capturedTeam = teamSpec.team;
                Npc capturedNpc = npc;
                void HandleUnitDied()
                {
                    capturedNpc.Died -= HandleUnitDied;
                    OnUnitDied(capturedTeam, capturedNpc);
                }
                npc.Died += HandleUnitDied;
            }
        }
    }

    private void OnUnitDied(Team team, Npc deadUnit)
    {
        if (!aliveUnitsByTeam.TryGetValue(team, out List<Npc> list)) return;

        list.Remove(deadUnit);
        if (list.Count == 0)
        {
            Debug.Log($"[BattleMapSpawner] {team} has been eliminated!");
            OnTeamEliminated?.Invoke(team);
        }
    }

    private BattleLaunchData BuildQuickTestLaunchData()
    {
        return new BattleLaunchData
        {
            battleType = defaultBattleType,
            playerTeam = defaultPlayerTeam,
            teamAlpha = BuildQuickTeamSpec(Team.TeamAlpha, teamAlphaTest),
            teamBeta = BuildQuickTeamSpec(Team.TeamBeta, teamBetaTest)
        };
    }

    private static TeamBattleSpec BuildQuickTeamSpec(Team side, QuickTeamTestSetup testSetup)
    {
        TeamBattleSpec spec = new TeamBattleSpec
        {
            team = side,
            aiProfile = testSetup.aiProfile,
            cards = new List<GangsterCard>(testSetup.unitCount)
        };

        bool hasPool = testSetup.cardPool != null && testSetup.cardPool.Count > 0;

        for (int i = 0; i < testSetup.unitCount; i++)
        {
            GangsterCard chosenCard = null;
            if (hasPool)
            {
                chosenCard = testSetup.randomizeFromPool
                    ? testSetup.cardPool[UnityEngine.Random.Range(0, testSetup.cardPool.Count)]
                    : testSetup.cardPool[i % testSetup.cardPool.Count];
            }

            spec.cards.Add(chosenCard);
        }

        return spec;
    }
}