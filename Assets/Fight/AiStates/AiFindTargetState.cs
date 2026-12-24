using UnityEngine;
using UnityEngine.AI;

public class AiFindTargetState : AiState
{
    private bool hasObjectiveZone;
    private TeamBlackboard.ObjectiveZoneData objectiveZone;
    private Vector3 fallbackCenter;
    private Vector3 currentDestination;

    private bool ignoringStaleLkp;
    private Vector3 ignoredStaleLkp;
    private float staleIgnoreUntil;

    private bool isScanning;
    private float scanTimer;
    private float scanDuration;
    private float scanSide;
    private Vector3 scanBaseDir;
    private float moveElapsed;

    public AiStateId GetId() => AiStateId.FindTarget;

    public void Enter(Dog dog)
    {
        dog.npc.isCrouching = false;
        dog.npc.isRelocating = false;
        dog.npc.canMove = true;

        fallbackCenter = dog.transform.position;
        TeamIdentifier myTeam = dog.targeting.MyTeam;
        hasObjectiveZone = myTeam != null && TeamBlackboard.TryGetTeamObjectiveZone(myTeam.team, out objectiveZone);

        // Prevent ping-ponging straight back to Investigate on the exact same expired LKP
        if (dog.targeting.HasTarget && !dog.targeting.TargetInSight)
        {
            ignoringStaleLkp = true;
            ignoredStaleLkp = dog.targeting.TargetPosition;
            staleIgnoreUntil = Time.time + 6.0f;
        }
        else
        {
            ignoringStaleLkp = false;
        }

        isScanning = false;
        moveElapsed = 0f;
        PickNextSweepPoint(dog);
        ApplyMoveMode(dog);
    }

    public void Update(Dog dog)
    {
        // 1. Direct sight -> instant combat
        if (dog.targeting.HasTarget && dog.targeting.TargetInSight)
        {
            dog.stateMachine.ChangeState(AiStateId.EngageTarget);
            return;
        }

        // 2. Fresh sound / callout / pressure -> sweep that LKP via Investigate
        if (dog.targeting.HasTarget)
        {
            bool sameStaleSpot = ignoringStaleLkp
                && Time.time < staleIgnoreUntil
                && (dog.targeting.TargetPosition - ignoredStaleLkp).sqrMagnitude < 16f;

            if (!sameStaleSpot || dog.npc.combatPressure > 0.05f)
            {
                dog.stateMachine.ChangeState(AiStateId.Investigate);
                return;
            }
        }
        else
        {
            ignoringStaleLkp = false;
        }

        // 3. Brief left/right gun-up scan at each room/corner waypoint
        if (isScanning)
        {
            scanTimer -= Time.deltaTime;
            float progress = scanDuration > 0.01f ? 1f - (scanTimer / scanDuration) : 1f;
            float yaw = Mathf.Sin(progress * Mathf.PI * 2f) * 55f * scanSide;
            Vector3 lookDir = Quaternion.Euler(0f, yaw, 0f) * scanBaseDir;
            dog.npc.LookAt?.Invoke(dog.transform.position + lookDir * 6f + Vector3.up * 1.45f);

            if (scanTimer <= 0f)
            {
                isScanning = false;
                PickNextSweepPoint(dog);
            }
            return;
        }

        ApplyMoveMode(dog);

        if (!dog.npc.isRelocating)
        {
            Vector3 lookDir = GetPathLookDirection(dog);
            dog.npc.LookAt?.Invoke(dog.transform.position + lookDir * 6f + Vector3.up * 1.45f);
        }

        if (dog.agent == null || !dog.agent.enabled || !dog.agent.isOnNavMesh) return;

        moveElapsed += Time.deltaTime;
        bool arrived = !dog.agent.pathPending && dog.agent.remainingDistance <= dog.agent.stoppingDistance + 0.8f;
        bool failed = !dog.agent.pathPending
            && (moveElapsed >= 9.0f || !dog.agent.hasPath || dog.agent.pathStatus == NavMeshPathStatus.PathPartial);

        if (arrived)
        {
            StartScanPause(dog);
        }
        else if (failed)
        {
            PickNextSweepPoint(dog);
        }
    }

    private void StartScanPause(Dog dog)
    {
        SafeResetPath(dog);
        dog.npc.canMove = false;
        dog.npc.isRelocating = false;
        dog.npc.currentAimMode = AimMode.ForceAim;
        dog.npc.canTurn = false;
        dog.agent.updateRotation = false;
        dog.agent.speed = dog.config != null ? dog.config.walkSpeed : dog.npc.WalkSpeed;

        Vector3 baseDir = (hasObjectiveZone && objectiveZone.isHoldingZone)
            ? (objectiveZone.breachOrigin - dog.transform.position)
            : GetPathLookDirection(dog);

        baseDir.y = 0f;
        scanBaseDir = baseDir.sqrMagnitude > 0.05f ? baseDir.normalized : dog.transform.forward;

        scanDuration = Random.Range(0.9f, 1.6f);
        scanTimer = scanDuration;
        scanSide = Random.value > 0.5f ? 1f : -1f;
        isScanning = true;
    }

    private void PickNextSweepPoint(Dog dog)
    {
        if (dog.agent == null || !dog.agent.enabled || !dog.agent.isOnNavMesh) return;

        TeamIdentifier myTeam = dog.targeting.MyTeam;
        int interiorMask = TeamBlackboard.GetInteriorAreaMask();
        bool filterInterior = hasObjectiveZone && objectiveZone.useInteriorMask && interiorMask != 0;

        int sampleMask = filterInterior ? interiorMask : dog.agent.areaMask;
        float sampleRadius = filterInterior ? 2.2f : 4.5f;
        int maxAttempts = filterInterior ? 16 : 8;

        Vector3 chosen = hasObjectiveZone ? objectiveZone.center : fallbackCenter;
        bool foundAny = false;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            Vector3 candidate;
            if (hasObjectiveZone)
            {
                Vector3 half = objectiveZone.size * 0.45f;
                Vector3 local = new Vector3(Random.Range(-half.x, half.x), 0f, Random.Range(-half.z, half.z));
                candidate = objectiveZone.center + objectiveZone.rotation * local;
            }
            else
            {
                Vector3 rand = Random.insideUnitSphere * 16f;
                rand.y = 0f;
                candidate = fallbackCenter + rand;
            }

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, sampleRadius, sampleMask))
                continue;

            chosen = hit.position;
            foundAny = true;

            if (Vector3.Distance(hit.position, dog.transform.position) < 3.5f)
                continue;

            if (myTeam != null && TeamBlackboard.IsNearDangerZone(myTeam.team, hit.position))
                continue;

            break;
        }

        if (!foundAny && filterInterior && TeamBlackboard.TryGetNearestInteriorPoint(objectiveZone.center, 20f, out Vector3 fallbackInterior))
        {
            chosen = fallbackInterior;
        }

        currentDestination = chosen;
        moveElapsed = 0f;
        dog.npc.canMove = true;
        dog.npc.SetDestination?.Invoke(currentDestination);
    }

    private void ApplyMoveMode(Dog dog)
    {
        float walkSpeed = dog.config != null ? dog.config.walkSpeed : dog.npc.WalkSpeed;
        float runSpeed = dog.config != null ? dog.config.runSpeed : dog.npc.RunSpeed;

        bool farOutsideObjective = hasObjectiveZone
            && !objectiveZone.isHoldingZone
            && !IsInsideObjectiveArea(dog.transform.position)
            && Vector3.Distance(dog.transform.position, currentDestination) > 16f;

        if (farOutsideObjective)
        {
            // Close long exterior distance fast, then bring gun up before breaching
            dog.npc.isRelocating = true;
            dog.npc.currentAimMode = AimMode.AutoCombat;
            dog.npc.canTurn = true;
            dog.agent.speed = runSpeed;
            dog.agent.updateRotation = true;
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

    private bool IsInsideObjectiveArea(Vector3 worldPos)
    {
        if (objectiveZone.useInteriorMask && TeamBlackboard.HasInteriorArea)
        {
            return TeamBlackboard.GetDistanceOutsideInterior(worldPos, 1.5f) <= 0.75f;
        }

        Vector3 local = Quaternion.Inverse(objectiveZone.rotation) * (worldPos - objectiveZone.center);
        return Mathf.Abs(local.x) <= objectiveZone.size.x * 0.55f
            && Mathf.Abs(local.z) <= objectiveZone.size.z * 0.55f;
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

        Vector3 toDest = currentDestination - dog.transform.position;
        toDest.y = 0f;
        return toDest.sqrMagnitude > 0.05f ? toDest.normalized : dog.transform.forward;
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