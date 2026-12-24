using UnityEngine;
using UnityEngine.AI;

public class AiInvestigateState : AiState
{
    private enum PursuitStyle
    {
        AggressiveSprint,
        CombatJog,
        CautiousWalk
    }

    private const float DefenderSoftLeashDistance = 7.5f;

    private Vector3 investigateCenter;
    private int searchPointsLeft;
    private float searchRadius;
    private float stateTimeout;
    private float moveElapsed;
    private float nextLeashCheckTime;
    private int lkpRefreshes;
    private bool checkingInitialSpot;
    private bool isScanning;
    private float scanTimer;
    private float scanDuration;
    private float scanSide;
    private Vector3 scanBaseDir;
    private PursuitStyle pursuitStyle;

    private bool hasObjectiveZone;
    private bool isHoldingDefender;
    private bool isInteriorLeashedDefender;
    private TeamBlackboard.ObjectiveZoneData objectiveZone;

    public AiStateId GetId() => AiStateId.Investigate;

    public void Enter(Dog dog)
    {
        dog.npc.isCrouching = false;
        dog.npc.canMove = true;

        TeamIdentifier myTeam = dog.targeting.MyTeam;
        hasObjectiveZone = myTeam != null && TeamBlackboard.TryGetTeamObjectiveZone(myTeam.team, out objectiveZone);
        isHoldingDefender = hasObjectiveZone && objectiveZone.isHoldingZone;
        isInteriorLeashedDefender = isHoldingDefender && objectiveZone.useInteriorMask && TeamBlackboard.HasInteriorArea;

        searchRadius = isHoldingDefender ? 7.5f : 11.5f;
        searchPointsLeft = isHoldingDefender ? 2 : 3;
        stateTimeout = isHoldingDefender ? 16f : 22f;
        moveElapsed = 0f;
        nextLeashCheckTime = Time.time + 0.35f;
        lkpRefreshes = 0;
        isScanning = false;

        if (dog.targeting.HasTarget)
        {
            investigateCenter = ApplySoftLeashToTargetPoint(dog.targeting.TargetPosition);
            checkingInitialSpot = true;
        }
        else
        {
            investigateCenter = dog.transform.position;
            checkingInitialSpot = false;
        }

        if (dog.npc.combatPressure >= 0.45f)
        {
            pursuitStyle = PursuitStyle.CautiousWalk;
        }
        else
        {
            AiConfig cfg = dog.config;
            float sprintChance = cfg != null
                ? cfg.aggressiveSprintInvestigateChance
                : (isHoldingDefender ? 0.20f : 0.60f);
            float jogChance = cfg != null
                ? cfg.combatJogInvestigateChance
                : 0.25f;

            float roll = Random.value;
            if (roll < sprintChance) pursuitStyle = PursuitStyle.AggressiveSprint;
            else if (roll < sprintChance + jogChance) pursuitStyle = PursuitStyle.CombatJog;
            else pursuitStyle = PursuitStyle.CautiousWalk;
        }

        if (checkingInitialSpot)
        {
            dog.npc.SetDestination?.Invoke(investigateCenter);
            ApplyPursuitSpeed(dog);
        }
        else if (!TryMoveToNextSearchPoint(dog))
        {
            dog.stateMachine.ChangeState(AiStateId.FindTarget);
        }
    }

    public void Update(Dog dog)
    {
        stateTimeout -= Time.deltaTime;

        // 1. Instant override if target is spotted again
        if (dog.targeting.HasTarget && dog.targeting.TargetInSight)
        {
            dog.stateMachine.ChangeState(AiStateId.EngageTarget);
            return;
        }

        // 2. Timeout fail-safe -> hand off to broader Objective-Area Sweep
        if (stateTimeout <= 0f)
        {
            dog.stateMachine.ChangeState(AiStateId.FindTarget);
            return;
        }

        // 3. Defender Soft Leash: if baited > 7.5m outside Interior, break chase and pull back inside
        if (isInteriorLeashedDefender && Time.time >= nextLeashCheckTime)
        {
            nextLeashCheckTime = Time.time + 0.30f;
            float distOutside = TeamBlackboard.GetDistanceOutsideInterior(dog.transform.position, DefenderSoftLeashDistance + 1.0f);
            if (distOutside > DefenderSoftLeashDistance)
            {
                dog.stateMachine.ChangeState(AiStateId.FindTarget);
                return;
            }
        }

        // 4. Fresh unseen callout/gunshot shifted far from old LKP -> redirect up to 2 times (clamped by leash)
        if (dog.targeting.HasTarget && lkpRefreshes < 2)
        {
            Vector3 clampedNewLkp = ApplySoftLeashToTargetPoint(dog.targeting.TargetPosition);
            if (Vector3.Distance(clampedNewLkp, investigateCenter) > 4.0f)
            {
                lkpRefreshes++;
                investigateCenter = clampedNewLkp;
                checkingInitialSpot = true;
                isScanning = false;
                moveElapsed = 0f;
                dog.npc.canMove = true;
                dog.npc.SetDestination?.Invoke(investigateCenter);
            }
        }

        // 5. Brief gun-up corner scan upon reaching LKP or surrounding search point
        if (isScanning)
        {
            scanTimer -= Time.deltaTime;
            float progress = scanDuration > 0.01f ? 1f - (scanTimer / scanDuration) : 1f;
            float yaw = Mathf.Sin(progress * Mathf.PI * 2f) * 48f * scanSide;
            Vector3 lookDir = Quaternion.Euler(0f, yaw, 0f) * scanBaseDir;
            dog.npc.LookAt?.Invoke(dog.transform.position + lookDir * 6f + Vector3.up * 1.45f);

            if (scanTimer <= 0f)
            {
                isScanning = false;
                if (!TryMoveToNextSearchPoint(dog))
                {
                    dog.stateMachine.ChangeState(AiStateId.FindTarget);
                }
            }
            return;
        }

        ApplyPursuitSpeed(dog);

        if (!dog.npc.isRelocating)
        {
            Vector3 lookDir = GetPathLookDirection(dog);
            dog.npc.LookAt?.Invoke(dog.transform.position + lookDir * 6f + Vector3.up * 1.45f);
        }

        if (dog.agent == null || !dog.agent.enabled || !dog.agent.isOnNavMesh) return;

        moveElapsed += Time.deltaTime;
        float arrivalBuffer = checkingInitialSpot ? 2.5f : 0.7f;
        bool arrived = !dog.agent.pathPending && dog.agent.remainingDistance <= dog.agent.stoppingDistance + arrivalBuffer;
        bool stuckOrPartial = !dog.agent.pathPending
            && (moveElapsed >= 8.0f || !dog.agent.hasPath || dog.agent.pathStatus == NavMeshPathStatus.PathPartial);

        if (arrived || stuckOrPartial)
        {
            StartScanPause(dog, checkingInitialSpot);
            checkingInitialSpot = false;
        }
    }

    // Allows short doorway counter-pushes (<= 7.5m outside), clamps far street-bait back to nearest Interior edge
    private Vector3 ApplySoftLeashToTargetPoint(Vector3 rawTargetPos)
    {
        if (!isInteriorLeashedDefender) return rawTargetPos;

        float lkpOutsideDist = TeamBlackboard.GetDistanceOutsideInterior(rawTargetPos, DefenderSoftLeashDistance + 1.0f);
        if (lkpOutsideDist <= DefenderSoftLeashDistance)
        {
            return rawTargetPos;
        }

        if (TeamBlackboard.TryGetNearestInteriorPoint(rawTargetPos, 28f, out Vector3 interiorEdge))
        {
            return interiorEdge;
        }

        return objectiveZone.center;
    }

    private void StartScanPause(Dog dog, bool wasInitialLkp)
    {
        SafeResetPath(dog);
        dog.npc.canMove = false;
        dog.npc.isRelocating = false;
        dog.npc.currentAimMode = AimMode.ForceAim;
        dog.npc.canTurn = false;
        dog.agent.updateRotation = false;
        dog.agent.speed = dog.config != null ? dog.config.walkSpeed : dog.npc.WalkSpeed;

        Vector3 baseDir = wasInitialLkp
            ? ((dog.targeting.HasTarget ? dog.targeting.TargetPosition : investigateCenter) - dog.transform.position)
            : GetPathLookDirection(dog);
        baseDir.y = 0f;
        scanBaseDir = baseDir.sqrMagnitude > 0.05f ? baseDir.normalized : dog.transform.forward;

        scanDuration = wasInitialLkp ? Random.Range(1.2f, 1.8f) : Random.Range(0.9f, 1.5f);
        scanTimer = scanDuration;
        scanSide = Random.value > 0.5f ? 1f : -1f;
        isScanning = true;
    }

    private bool TryMoveToNextSearchPoint(Dog dog)
    {
        if (searchPointsLeft <= 0 || dog.agent == null || !dog.agent.enabled || !dog.agent.isOnNavMesh)
        {
            return false;
        }

        TeamIdentifier myTeam = dog.targeting.MyTeam;
        int sampleMask = isInteriorLeashedDefender ? TeamBlackboard.GetInteriorAreaMask() : dog.agent.areaMask;
        float sampleRadius = isInteriorLeashedDefender ? 2.0f : 4.0f;
        int attempts = isInteriorLeashedDefender ? 12 : 6;

        for (int attempt = 0; attempt < attempts; attempt++)
        {
            Vector3 randomDir = Random.insideUnitSphere * searchRadius;
            randomDir.y = 0f;
            Vector3 candidate = investigateCenter + randomDir;

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, sampleRadius, sampleMask))
                continue;

            if (Vector3.Distance(hit.position, dog.transform.position) < 2.5f)
                continue;

            if (myTeam != null && TeamBlackboard.IsNearDangerZone(myTeam.team, hit.position))
                continue;

            searchPointsLeft--;
            moveElapsed = 0f;
            dog.npc.canMove = true;
            dog.npc.SetDestination?.Invoke(hit.position);
            ApplyPursuitSpeed(dog);
            return true;
        }

        return false;
    }

    private void ApplyPursuitSpeed(Dog dog)
    {
        float walkSpeed = dog.config != null ? dog.config.walkSpeed : dog.npc.WalkSpeed;
        float runSpeed = dog.config != null ? dog.config.runSpeed : dog.npc.RunSpeed;
        float jogSpeed = Mathf.Lerp(walkSpeed, runSpeed, 0.68f);

        float distToLkp = Vector3.Distance(dog.transform.position, investigateCenter);

        if (checkingInitialSpot && pursuitStyle == PursuitStyle.AggressiveSprint && distToLkp > 7.5f)
        {
            dog.npc.isRelocating = true;
            dog.npc.currentAimMode = AimMode.AutoCombat;
            dog.npc.canTurn = true;
            dog.agent.speed = runSpeed;
            dog.agent.updateRotation = true;
        }
        else if (checkingInitialSpot && pursuitStyle == PursuitStyle.CombatJog && distToLkp > 4.5f)
        {
            dog.npc.isRelocating = false;
            dog.npc.currentAimMode = AimMode.ForceAim;
            dog.npc.canTurn = false;
            dog.agent.speed = jogSpeed;
            dog.agent.updateRotation = false;
        }
        else
        {
            dog.npc.isRelocating = false;
            dog.npc.currentAimMode = AimMode.ForceAim;
            dog.npc.canTurn = false;
            dog.agent.speed = walkSpeed;
            dog.agent.updateRotation = false;
        }
    }

    private Vector3 GetPathLookDirection(Dog dog)
    {
        if (dog.agent != null && dog.agent.enabled && dog.agent.isOnNavMesh)
        {
            if (dog.agent.hasPath)
            {
                Vector3 toSteer = dog.agent.steeringTarget - dog.transform.position;
                toSteer.y = 0f;
                if (toSteer.sqrMagnitude > 0.15f)
                {
                    return toSteer.normalized;
                }
            }

            Vector3 desired = dog.agent.desiredVelocity;
            desired.y = 0f;
            if (desired.sqrMagnitude > 0.1f)
            {
                return desired.normalized;
            }
        }

        Vector3 toCenter = investigateCenter - dog.transform.position;
        toCenter.y = 0f;
        return toCenter.sqrMagnitude > 0.05f ? toCenter.normalized : dog.transform.forward;
    }

    public void Exit(Dog dog)
    {
        SafeResetPath(dog);
        dog.npc.isRelocating = false;
        dog.npc.canMove = false;
        dog.npc.canTurn = true;
        dog.npc.currentAimMode = AimMode.AutoCombat;
        dog.agent.updateRotation = false;
        dog.agent.speed = dog.config != null ? dog.config.walkSpeed : dog.npc.WalkSpeed;
    }

    private static void SafeResetPath(Dog dog)
    {
        if (dog != null && dog.agent != null && dog.agent.enabled && dog.agent.isOnNavMesh)
        {
            dog.agent.ResetPath();
        }
    }
}