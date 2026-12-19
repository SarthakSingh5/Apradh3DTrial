using UnityEngine;
using UnityEngine.AI;

public class AiInvestigateState : AiState
{
    private Vector3 investigateCenter;
    private int searchPointsLeft = 3;
    private float searchRadius = 12f;
    private float stateTimeout = 15f;
    private bool checkingInitialSpot;

    public AiStateId GetId() => AiStateId.Investigate;

    public void Enter(Dog dog)
    {
        dog.npc.isRelocating = false;
        dog.npc.isCrouching = false;
        dog.npc.canMove = true;
        dog.npc.currentAimMode = AimMode.ForceAim;

        dog.agent.speed = dog.config != null ? dog.config.walkSpeed : dog.npc.WalkSpeed;

        investigateCenter = dog.targeting.TargetPosition;
        searchPointsLeft = 3;
        stateTimeout = 15f;
        checkingInitialSpot = true;

        dog.npc.SetDestination?.Invoke(investigateCenter);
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

        // 2. Timeout fail-safe
        if (stateTimeout <= 0f)
        {
            dog.stateMachine.ChangeState(AiStateId.FindTarget);
            return;
        }

        // 3. Aim down the ACTUAL NavMesh travel path (steeringTarget), not transform.forward
        Vector3 lookDir = GetPathLookDirection(dog);
        Vector3 lookAheadPoint = dog.transform.position + lookDir * 6f + Vector3.up * 1.45f;
        dog.npc.LookAt?.Invoke(lookAheadPoint);

        // 4. Arrival check (stop 2.5m short on the initial LKP so we don't walk into the enemy)
        float arrivalBuffer = checkingInitialSpot ? 2.5f : 0.6f;
        if (!dog.agent.pathPending && dog.agent.remainingDistance <= dog.agent.stoppingDistance + arrivalBuffer)
        {
            checkingInitialSpot = false;
            searchPointsLeft--;

            if (searchPointsLeft > 0)
            {
                Vector3 randomDir = Random.insideUnitSphere * searchRadius;
                randomDir.y = 0f;
                Vector3 nextSpot = investigateCenter + randomDir;

                if (NavMesh.SamplePosition(nextSpot, out NavMeshHit hit, 4f, dog.agent.areaMask))
                {
                    dog.npc.SetDestination?.Invoke(hit.position);
                }
            }
            else
            {
                dog.stateMachine.ChangeState(AiStateId.FindTarget);
            }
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
        if (dog.agent != null && dog.agent.enabled && dog.agent.isOnNavMesh)
        {
            dog.agent.ResetPath();
        }

        dog.npc.canMove = false;
        dog.npc.currentAimMode = AimMode.AutoCombat;
        dog.agent.speed = dog.config != null ? dog.config.walkSpeed : dog.npc.WalkSpeed;
    }
}