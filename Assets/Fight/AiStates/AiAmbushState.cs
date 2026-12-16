using UnityEngine;
using UnityEngine.AI;

public class AiAmbushState : AiState
{
    private enum AmbushMode
    {
        None,
        CornerHold,   // High cover edges, doorways, pillars, blind corners
        LowPopUp      // Cars, desks, waist-high walls
    }

    private readonly NavMeshPath ambushPath = new NavMeshPath();

    private AmbushMode mode;
    private bool claimedSlot;
    private bool isMovingToStaging;
    private bool prefersCrouch;

    private Vector3 watchPoint;
    private float patienceTimer;
    private float stagingElapsed;
    private float popUpDistance;

    public AiStateId GetId() => AiStateId.Ambush;

    public void Enter(Dog dog)
    {
        mode = AmbushMode.None;
        claimedSlot = false;
        isMovingToStaging = false;
        stagingElapsed = 0f;
        patienceTimer = Random.Range(4.0f, 8.5f);
        popUpDistance = Random.Range(6.5f, 8.5f);
        prefersCrouch = Random.value < 0.35f;

        if (!dog.targeting.HasTarget || !IsAgentReady(dog))
        {
            dog.stateMachine.ChangeState(AiStateId.Investigate);
            return;
        }

        TeamIdentifier teamId = dog.targeting.MyTeam;
        if (teamId != null)
        {
            if (!TeamBlackboard.TryClaimAmbushSlot(teamId.team, dog.targeting.GetInstanceID(), 2))
            {
                dog.stateMachine.ChangeState(AiStateId.Investigate);
                return;
            }
            claimedSlot = true;
        }

        if (!TrySetupAmbush(dog))
        {
            dog.stateMachine.ChangeState(AiStateId.Investigate);
            return;
        }

        dog.npc.isRelocating = false;
        dog.debugSubState = mode == AmbushMode.LowPopUp ? "LowPopUp" : "CornerHold";
    }

    public void Update(Dog dog)
    {
        if (!dog.targeting.HasTarget)
        {
            dog.stateMachine.ChangeState(AiStateId.FindTarget);
            return;
        }

        // 1. Target walked into the trap -> instant engagement
        if (dog.targeting.TargetInSight)
        {
            dog.stateMachine.ChangeState(AiStateId.EngageTarget);
            return;
        }

        // 2. Flanked or suppressed while waiting -> break ambush immediately
        if (dog.npc.combatPressure >= 0.55f)
        {
            dog.stateMachine.ChangeState(AiStateId.EngageTarget);
            return;
        }

        // 3. Patience timer prevents hide-and-seek stalemates
        patienceTimer -= Time.deltaTime;
        if (patienceTimer <= 0f)
        {
            dog.stateMachine.ChangeState(AiStateId.Investigate);
            return;
        }

        if (mode == AmbushMode.LowPopUp)
        {
            dog.npc.canMove = false;
            dog.npc.isCrouching = true;
            dog.npc.currentAimMode = AimMode.ForceLower;

            if (dog.targeting.TargetDistance <= popUpDistance)
            {
                dog.npc.isCrouching = false;
                dog.npc.currentAimMode = AimMode.AutoCombat;
                dog.stateMachine.ChangeState(AiStateId.EngageTarget);
            }
            return;
        }

        // --- CORNER / HIGH-COVER / DOORWAY HOLD ---
        if (isMovingToStaging)
        {
            stagingElapsed += Time.deltaTime;
            bool arrived = !dog.agent.pathPending
                && dog.agent.remainingDistance <= dog.agent.stoppingDistance + 0.35f;

            if (arrived || stagingElapsed >= 2.2f)
            {
                SafeResetPath(dog);
                dog.npc.canMove = false;
                isMovingToStaging = false;
            }
            else
            {
                dog.npc.currentAimMode = AimMode.ForceAim;
                return;
            }
        }

        dog.npc.canMove = false;
        dog.npc.isCrouching = prefersCrouch;
        dog.npc.currentAimMode = AimMode.ForceAim;
        dog.npc.LookAt?.Invoke(watchPoint);
    }

    public void Exit(Dog dog)
    {
        SafeResetPath(dog);
        dog.npc.canMove = false;
        dog.npc.currentAimMode = AimMode.AutoCombat;
        if (!dog.npc.inCover) dog.npc.isCrouching = false;
        dog.debugSubState = "";

        if (claimedSlot && dog.targeting.MyTeam != null)
        {
            TeamBlackboard.ReleaseAmbushSlot(dog.targeting.MyTeam.team, dog.targeting.GetInstanceID());
            claimedSlot = false;
        }
    }

    private bool TrySetupAmbush(Dog dog)
    {
        Vector3 aiPos = dog.transform.position;
        Vector3 targetPos = dog.targeting.TargetPosition;
        LayerMask occlusion = dog.sensor != null ? dog.sensor.occlusionLayers : 0;

        bool canLowCoverPopUp = HasLowCoverBetween(aiPos, targetPos, occlusion);

        bool hasPath = NavMesh.CalculatePath(aiPos, targetPos, dog.agent.areaMask, ambushPath)
            && ambushPath.status == NavMeshPathStatus.PathComplete;

        bool hasCorner = hasPath && ambushPath.corners.Length >= 3;

        // Behind waist-high cover: 50% chance to crouch-hide if a side corner also exists, 100% if no corner
        if (canLowCoverPopUp && (!hasCorner || Random.value < 0.5f))
        {
            mode = AmbushMode.LowPopUp;
            SafeResetPath(dog);
            dog.npc.canMove = false;
            dog.npc.isCrouching = true;
            dog.npc.currentAimMode = AimMode.ForceLower;
            return true;
        }

        if (!hasCorner) return false;

        // path.corners[1] is the exact doorway frame, high-cover side edge, or blind corner
        Vector3 chokePoint = ambushPath.corners[1];
        watchPoint = chokePoint + Vector3.up * 1.4f;
        mode = AmbushMode.CornerHold;

        float distToChoke = Vector3.Distance(aiPos, chokePoint);

        // Already at a solid holding distance behind the corner/high cover
        if (distToChoke >= 2.2f && distToChoke <= 6.5f)
        {
            SafeResetPath(dog);
            dog.npc.canMove = false;
            isMovingToStaging = false;
            return true;
        }

        // Step back or close slightly to an offset angle 2.5–4.5m off the edge
        Vector3 fromChoke = aiPos - chokePoint;
        fromChoke.y = 0f;
        if (fromChoke.sqrMagnitude < 0.01f) fromChoke = -dog.transform.forward;
        fromChoke.Normalize();

        float offsetAngle = (Random.value > 0.5f ? 1f : -1f) * Random.Range(12f, 26f);
        Vector3 offsetDir = Quaternion.Euler(0f, offsetAngle, 0f) * fromChoke;
        Vector3 desiredSpot = chokePoint + offsetDir * Random.Range(2.5f, 4.5f);

        if (NavMesh.SamplePosition(desiredSpot, out NavMeshHit hit, 2.5f, dog.agent.areaMask))
        {
            bool spotHidden = occlusion == 0
                || Physics.Linecast(targetPos + Vector3.up * 1.25f, hit.position + Vector3.up * 1.25f, occlusion);

            if (spotHidden)
            {
                float walkSpeed = dog.config != null ? dog.config.walkSpeed : dog.npc.WalkSpeed;
                dog.npc.isCrouching = false;
                dog.npc.currentAimMode = AimMode.ForceAim;
                dog.agent.speed = walkSpeed;
                dog.npc.canMove = true;
                dog.npc.SetDestination?.Invoke(hit.position);
                isMovingToStaging = true;
                return true;
            }
        }

        // Fallback: hold current spot if still reasonably close to the edge
        if (distToChoke <= 9.0f)
        {
            SafeResetPath(dog);
            dog.npc.canMove = false;
            isMovingToStaging = false;
            return true;
        }

        return false;
    }

    private static bool HasLowCoverBetween(Vector3 aiPos, Vector3 targetPos, LayerMask occlusion)
    {
        if (occlusion == 0) return false;

        Vector3 targetChest = targetPos + Vector3.up * 1.25f;
        bool hiddenWhenCrouched = Physics.Linecast(aiPos + Vector3.up * 0.75f, targetChest, occlusion);
        bool clearWhenStanding = !Physics.Linecast(aiPos + Vector3.up * 1.45f, targetChest, occlusion);
        return hiddenWhenCrouched && clearWhenStanding;
    }

    private static bool IsAgentReady(Dog dog)
    {
        return dog != null && dog.agent != null && dog.agent.enabled && dog.agent.isOnNavMesh;
    }

    private static void SafeResetPath(Dog dog)
    {
        if (IsAgentReady(dog))
        {
            dog.agent.ResetPath();
        }
    }
}