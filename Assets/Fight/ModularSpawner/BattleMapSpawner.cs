using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

public class BattleMapSpawner : MonoBehaviour
{
    [Serializable]
    public class QuickTeamTestSetup
    {
        public int unitCount = 4;
        public AiConfig aiProfile;
        [Tooltip("Optional General card to test General spawning on playerTeam.")]
        public GangsterCard testGeneralCard;
        [Tooltip("GangsterCards to pick from (can be minimal weapon-only cards while cosmetics are off).")]
        public List<GangsterCard> cardPool = new List<GangsterCard>();
        public bool randomizeFromPool = true;
    }

    [Header("Core Prefabs & Battle Mode")]
    public GameObject baseNpcPrefab;
    [Tooltip("Assign MNPC_Naked here.")]
    public GameObject playerPrefab;
    public bool spawnPlayer = true;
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

    public event Action<BattleLaunchData> OnBattleSpawned;
    public event Action<Npc, GangsterCard> OnPlayerSpawned;
    public event Action<GangsterCard, int> OnPlayerDied;
    public event Action<Team, int> OnTeamAliveCountChanged;
    public event Action<Team> OnTeamEliminated;

    public BattleLaunchData CurrentLaunchData { get; private set; }
    public Team PlayerTeam => CurrentLaunchData != null ? CurrentLaunchData.playerTeam : defaultPlayerTeam;
    public Npc ActivePlayerNpc { get; private set; }
    public PlayerController ActivePlayerController { get; private set; }
    public GangsterCard ActivePlayerCard { get; private set; }

    private readonly Dictionary<Team, List<Npc>> aliveUnitsByTeam = new Dictionary<Team, List<Npc>>();
    private readonly Dictionary<Npc, GangsterCard> unitCardMap = new Dictionary<Npc, GangsterCard>();
    private readonly Dictionary<Npc, UnityAction> deathHandlerMap = new Dictionary<Npc, UnityAction>();
    private readonly Dictionary<Team, List<GangsterCard>> deadCardsByTeam = new Dictionary<Team, List<GangsterCard>>();
    private readonly List<SpawnPose> poseBuffer = new List<SpawnPose>(32);

    public int GetAliveCount(Team team)
    {
        return aliveUnitsByTeam.TryGetValue(team, out List<Npc> list) ? list.Count : 0;
    }

    public int GetAliveAiTeammateCount()
    {
        if (!aliveUnitsByTeam.TryGetValue(PlayerTeam, out List<Npc> list)) return 0;

        int count = 0;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null && list[i].Alive && list[i] != ActivePlayerNpc)
            {
                count++;
            }
        }
        return count;
    }

    public void GetAliveTeammates(List<Npc> outList)
    {
        outList.Clear();
        if (!aliveUnitsByTeam.TryGetValue(PlayerTeam, out List<Npc> list)) return;

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null && list[i].Alive && list[i] != ActivePlayerNpc)
            {
                outList.Add(list[i]);
            }
        }
    }

    public GangsterCard GetCardForUnit(Npc unit)
    {
        return unit != null && unitCardMap.TryGetValue(unit, out GangsterCard card) ? card : null;
    }

    public List<GangsterCard> GetSurvivingCards(Team team)
    {
        List<GangsterCard> survivors = new List<GangsterCard>();
        if (!aliveUnitsByTeam.TryGetValue(team, out List<Npc> list)) return survivors;

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null && unitCardMap.TryGetValue(list[i], out GangsterCard card) && card != null)
            {
                survivors.Add(card);
            }
        }
        return survivors;
    }

    public List<GangsterCard> GetCasualtyCards(Team team)
    {
        return deadCardsByTeam.TryGetValue(team, out List<GangsterCard> dead)
            ? new List<GangsterCard>(dead)
            : new List<GangsterCard>();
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

        CurrentLaunchData = data;
        ActivePlayerNpc = null;
        ActivePlayerController = null;
        ActivePlayerCard = null;

        aliveUnitsByTeam.Clear();
        unitCardMap.Clear();
        deathHandlerMap.Clear();
        deadCardsByTeam.Clear();

        aliveUnitsByTeam[Team.TeamAlpha] = new List<Npc>();
        aliveUnitsByTeam[Team.TeamBeta] = new List<Npc>();
        deadCardsByTeam[Team.TeamAlpha] = new List<GangsterCard>();
        deadCardsByTeam[Team.TeamBeta] = new List<GangsterCard>();

        bool isClosedRaid = data.battleType == BattleType.ClosedRaid;
        int interiorMask = TeamBlackboard.GetInteriorAreaMask();
        bool useInterior = isClosedRaid && interiorMask != 0;

        int attackerSpawnMask = useInterior ? (NavMesh.AllAreas & ~interiorMask) : NavMesh.AllAreas;
        int defenderSpawnMask = useInterior ? interiorMask : NavMesh.AllAreas;

        // Register Objective Zones using world-scaled sizes before units initialize
        TeamBlackboard.SetTeamObjectiveZone(
            data.teamAlpha.team,
            teamBetaZone.transform.position,
            teamBetaZone.GetWorldSize(),
            teamBetaZone.transform.rotation,
            teamBetaZone.transform.position,
            isHoldingZone: false,
            useInteriorMask: useInterior
        );

        TeamBlackboard.SetTeamObjectiveZone(
            data.teamBeta.team,
            isClosedRaid ? teamBetaZone.transform.position : teamAlphaZone.transform.position,
            isClosedRaid ? teamBetaZone.GetWorldSize() : teamAlphaZone.GetWorldSize(),
            isClosedRaid ? teamBetaZone.transform.rotation : teamAlphaZone.transform.rotation,
            teamAlphaZone.transform.position,
            isHoldingZone: isClosedRaid,
            useInteriorMask: useInterior
        );

        // 1. Spawn Team Alpha (Open: Side A line | Closed: Exterior Breach Attackers)
        SpawnTeam(data.teamAlpha, data.playerTeam, isClosedRaid, isDefenderSide: false, attackerSpawnMask);

        // 2. Spawn Team Beta (Open: Side B line | Closed: Interior Auto-Cover Defenders + Reserves)
        SpawnTeam(data.teamBeta, data.playerTeam, isClosedRaid, isDefenderSide: true, defenderSpawnMask);

        OnTeamAliveCountChanged?.Invoke(Team.TeamAlpha, GetAliveCount(Team.TeamAlpha));
        OnTeamAliveCountChanged?.Invoke(Team.TeamBeta, GetAliveCount(Team.TeamBeta));
        OnBattleSpawned?.Invoke(data);
    }

    private void SpawnTeam(TeamBattleSpec teamSpec, Team playerTeam, bool isClosedRaid, bool isDefenderSide, int areaMask)
    {
        bool shouldSpawnPlayerHere = spawnPlayer && playerPrefab != null && teamSpec.team == playerTeam;
        bool includePlayer = false;
        GangsterCard playerCard = null;
        List<GangsterCard> aiCards = new List<GangsterCard>(teamSpec.cards);

        if (shouldSpawnPlayerHere)
        {
            if (teamSpec.generalCard != null)
            {
                includePlayer = true;
                playerCard = teamSpec.generalCard;
                // Avoid cloning the General as AI if the Campaign also listed them inside cards
                aiCards.Remove(teamSpec.generalCard);
            }
            else if (aiCards.Count > 0)
            {
                includePlayer = true;
                int randomIndex = UnityEngine.Random.Range(0, aiCards.Count);
                playerCard = aiCards[randomIndex];
                aiCards.RemoveAt(randomIndex);
            }
        }

        int totalUnits = aiCards.Count + (includePlayer ? 1 : 0);
        if (totalUnits <= 0) return;

        // Generate poses for the entire side (Player + AI)
        if (!isDefenderSide)
        {
            teamAlphaZone.GenerateFormationPoses(totalUnits, teamBetaZone.transform.position, poseBuffer, areaMask);
        }
        else if (isClosedRaid)
        {
            teamBetaZone.GenerateCoverDefensePoses(
                totalUnits,
                teamAlphaZone.transform.position,
                coverLayers,
                closedDefenderCoverRatio,
                poseBuffer,
                areaMask
            );
        }
        else
        {
            teamBetaZone.GenerateFormationPoses(totalUnits, teamAlphaZone.transform.position, poseBuffer, NavMesh.AllAreas);
        }

        int poseCursor = 0;

        // Spawn Player on Pose[0]
        if (includePlayer && poseCursor < poseBuffer.Count)
        {
            SpawnPose playerPose = poseBuffer[poseCursor++];
            SpawnPlayerAsCard(playerCard, teamSpec.team, playerPose.position, playerPose.rotation);
        }

        // Spawn remaining AI squadmates
        bool isClosedDefenderTeam = isClosedRaid && isDefenderSide;
        for (int i = 0; i < aiCards.Count && poseCursor < poseBuffer.Count; i++)
        {
            SpawnAiUnit(teamSpec, playerTeam, aiCards[i], poseBuffer[poseCursor++], isClosedDefenderTeam, i + 1);
        }
    }

    private void SpawnPlayerAsCard(
        GangsterCard card,
        Team side,
        Vector3 position,
        Quaternion rotation,
        float overrideMaxHp = -1f,
        float overrideCurrentHp = -1f)
    {
        if (playerPrefab == null)
        {
            Debug.LogError("[BattleMapSpawner] playerPrefab is not assigned!");
            return;
        }

        // Release old dead player's input & camera control cleanly before spawning replacement
        if (ActivePlayerController != null)
        {
            ActivePlayerController.ReleaseControlForTakeover();
        }

        GameObject playerObj = Instantiate(playerPrefab, position, rotation);
        string label = (card != null && !string.IsNullOrEmpty(card.gangsterName)) ? card.gangsterName : "Player";
        playerObj.name = $"Player_{side}_{label}";

        TeamIdentifier teamId = playerObj.GetComponentInChildren<TeamIdentifier>(true);
        if (teamId == null) teamId = playerObj.AddComponent<TeamIdentifier>();
        teamId.SetTeam(side, side);

        GangsterModularSetup setup = playerObj.GetComponentInChildren<GangsterModularSetup>(true);
        if (setup == null)
        {
            Debug.LogError($"[BattleMapSpawner] '{playerObj.name}' is missing GangsterModularSetup!");
        }
        else if (card != null)
        {
            if (setup.weaponBone == null)
            {
                Debug.LogError($"[BattleMapSpawner] '{playerObj.name}' has NO weaponBone assigned on GangsterModularSetup!");
            }
            setup.ApplyCard(card);
        }

        Npc npc = playerObj.GetComponent<Npc>();
        PlayerController controller = playerObj.GetComponentInChildren<PlayerController>(true);

        if (overrideMaxHp > 0f && npc != null && npc.health is NpcHealth health)
        {
            health.ResetHealth(overrideMaxHp, overrideCurrentHp);
        }

        ActivePlayerNpc = npc;
        ActivePlayerController = controller;
        ActivePlayerCard = card;

        if (controller != null)
        {
            controller.SnapCameraToFacing(rotation.eulerAngles.y);
        }

        if (npc != null)
        {
            RegisterUnit(side, npc, card, isPlayer: true);
        }

        Debug.Log($"[BattleMapSpawner] Spawned Player on {side} as '{label}' (General: {card != null && CurrentLaunchData != null && GetTeamSpec(side)?.generalCard == card})");
        OnPlayerSpawned?.Invoke(npc, card);
    }

    private void SpawnAiUnit(
        TeamBattleSpec teamSpec,
        Team playerTeam,
        GangsterCard card,
        SpawnPose pose,
        bool isClosedDefenderTeam,
        int index)
    {
        GameObject unitObj = Instantiate(baseNpcPrefab, pose.position, pose.rotation);
        string unitLabel = (card != null && !string.IsNullOrEmpty(card.gangsterName))
            ? card.gangsterName
            : $"Unit_{index}";
        unitObj.name = $"{teamSpec.team}_{unitLabel}_{index}";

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
        GangsterModularSetup setup = unitObj.GetComponentInChildren<GangsterModularSetup>(true);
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

            RegisterUnit(teamSpec.team, npc, card, isPlayer: false);
        }
    }

    // Swap-in-Place Hook for Rewarded Ad Takeover (takes over a random living AI teammate seamlessly)
    public bool TryTakeOverRandomTeammate()
    {
        if (playerPrefab == null) return false;
        if (!aliveUnitsByTeam.TryGetValue(PlayerTeam, out List<Npc> allies)) return false;

        List<Npc> candidates = new List<Npc>();
        for (int i = 0; i < allies.Count; i++)
        {
            Npc candidate = allies[i];
            if (candidate != null && candidate.Alive && candidate != ActivePlayerNpc)
            {
                candidates.Add(candidate);
            }
        }

        if (candidates.Count == 0) return false;

        Npc targetAlly = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        unitCardMap.TryGetValue(targetAlly, out GangsterCard allyCard);

        Vector3 swapPos = targetAlly.transform.position;
        Quaternion swapRot = targetAlly.transform.rotation;
        float inheritedMaxHp = targetAlly.health != null ? targetAlly.health.MaxPoints : 100f;
        float inheritedHp = targetAlly.health != null ? targetAlly.health.Points : inheritedMaxHp;

        // Silently remove AI ally without triggering death/casualty/danger-zone penalties
        UnregisterUnitSilently(PlayerTeam, targetAlly);

        Dog allyDog = targetAlly.GetComponentInChildren<Dog>();
        if (allyDog != null)
        {
            allyDog.fireDirector?.StopDirector();
            allyDog.coverMovement?.StopHiding(allyDog);
            allyDog.enabled = false;
        }

        Destroy(targetAlly.gameObject);

        // Spawn fresh Player in the exact same spot with that teammate's card & remaining HP
        SpawnPlayerAsCard(allyCard, PlayerTeam, swapPos, swapRot, inheritedMaxHp, inheritedHp);
        OnTeamAliveCountChanged?.Invoke(PlayerTeam, GetAliveCount(PlayerTeam));
        return true;
    }

    private void RegisterUnit(Team side, Npc npc, GangsterCard card, bool isPlayer)
    {
        if (!aliveUnitsByTeam.ContainsKey(side))
        {
            aliveUnitsByTeam[side] = new List<Npc>();
        }

        aliveUnitsByTeam[side].Add(npc);
        unitCardMap[npc] = card;

        UnityAction handler = null;
        handler = () =>
        {
            npc.Died -= handler;
            deathHandlerMap.Remove(npc);
            OnUnitDied(side, npc, isPlayer);
        };

        deathHandlerMap[npc] = handler;
        npc.Died += handler;
    }

    private void UnregisterUnitSilently(Team side, Npc npc)
    {
        if (deathHandlerMap.TryGetValue(npc, out UnityAction handler))
        {
            npc.Died -= handler;
            deathHandlerMap.Remove(npc);
        }

        if (aliveUnitsByTeam.TryGetValue(side, out List<Npc> list))
        {
            list.Remove(npc);
        }

        unitCardMap.Remove(npc);
    }

    private void OnUnitDied(Team team, Npc deadUnit, bool wasPlayer)
    {
        if (aliveUnitsByTeam.TryGetValue(team, out List<Npc> list))
        {
            list.Remove(deadUnit);
        }

        unitCardMap.TryGetValue(deadUnit, out GangsterCard deadCard);
        unitCardMap.Remove(deadUnit);

        if (deadCard != null && deadCardsByTeam.TryGetValue(team, out List<GangsterCard> casualties))
        {
            casualties.Add(deadCard);
        }

        int remaining = GetAliveCount(team);
        OnTeamAliveCountChanged?.Invoke(team, remaining);

        if (wasPlayer)
        {
            OnPlayerDied?.Invoke(deadCard, GetAliveAiTeammateCount());
        }

        if (remaining == 0)
        {
            Debug.Log($"[BattleMapSpawner] {team} has been eliminated!");
            OnTeamEliminated?.Invoke(team);
        }
    }

    private TeamBattleSpec GetTeamSpec(Team side)
    {
        if (CurrentLaunchData == null) return null;
        return side == Team.TeamAlpha ? CurrentLaunchData.teamAlpha : CurrentLaunchData.teamBeta;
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
            generalCard = testSetup.testGeneralCard,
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