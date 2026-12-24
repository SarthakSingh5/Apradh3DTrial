using UnityEngine;

public class AiIdleState : AiState
{
    private Vector3 standbyDir;
    private float scanPhase;
    private float soundAlertTimer;
    private float soundHoldLimit;

    public AiStateId GetId() => AiStateId.Idle;

    public void Enter(Dog dog)
    {
        soundAlertTimer = 0f;
        float ambush = dog.config != null ? dog.config.ambushChance : 0.30f;
        soundHoldLimit = Mathf.Lerp(1.5f, 6.5f, ambush) * Random.Range(0.8f, 1.2f);

        Transform body = dog.npc != null ? dog.npc.transform : dog.transform;
        standbyDir = body.forward;
        standbyDir.y = 0f;
        if (standbyDir.sqrMagnitude < 0.01f) standbyDir = Vector3.forward;
        standbyDir.Normalize();
        scanPhase = Random.Range(0f, Mathf.PI * 2f);

        if (dog.agent != null && dog.agent.enabled && dog.agent.isOnNavMesh)
        {
            dog.agent.ResetPath();
        }

        dog.npc.canMove = false;
        dog.npc.isRelocating = false;
        dog.npc.canTurn = false;

        bool wallInFront = IsWallRightInFront(dog, body.position, standbyDir);
        dog.npc.currentAimMode = (dog.npc.isCrouching || wallInFront)
            ? AimMode.ForceLower
            : AimMode.ForceAim;
    }

    public void Update(Dog dog)
    {
        // 1. Direct sight -> instant combat
        if (dog.targeting.HasTarget && dog.targeting.TargetInSight)
        {
            dog.stateMachine.ChangeState(AiStateId.EngageTarget);
            return;
        }

        // 2. Taking fire / whiz pressure -> react immediately
        if (dog.npc.combatPressure > 0.05f)
        {
            dog.stateMachine.ChangeState(dog.targeting.HasTarget ? AiStateId.Investigate : AiStateId.FindTarget);
            return;
        }

        Transform body = dog.npc != null ? dog.npc.transform : dog.transform;

        // 3. Heard gunfire or ally callout -> face sound (keep gun lowered if a wall is right in front), then investigate
        if (dog.targeting.HasTarget)
        {
            dog.npc.isCrouching = false;

            Vector3 toSound = dog.targeting.TargetPosition - body.position;
            toSound.y = 0f;
            Vector3 soundDir = toSound.sqrMagnitude > 0.01f ? toSound.normalized : standbyDir;

            dog.npc.currentAimMode = IsWallRightInFront(dog, body.position, soundDir)
                ? AimMode.ForceLower
                : AimMode.ForceAim;

            dog.npc.LookAt?.Invoke(dog.targeting.TargetPosition + Vector3.up * 1.45f);

            soundAlertTimer += Time.deltaTime;
            if (dog.targeting.TargetDistance < 7.5f || soundAlertTimer >= soundHoldLimit)
            {
                dog.stateMachine.ChangeState(AiStateId.Investigate);
            }
            return;
        }

        // 4. Quiet standby: subtle slow scan across assigned breach lane
        float yaw = Mathf.Sin(Time.time * 0.55f + scanPhase) * 22f;
        Vector3 lookDir = Quaternion.Euler(0f, yaw, 0f) * standbyDir;
        dog.npc.LookAt?.Invoke(body.position + lookDir * 6f + Vector3.up * 1.4f);
    }

    public void Exit(Dog dog)
    {
        dog.npc.isCrouching = false;
        dog.npc.canTurn = true;
        dog.npc.currentAimMode = AimMode.AutoCombat;
    }

    private static bool IsWallRightInFront(Dog dog, Vector3 originPos, Vector3 dir)
    {
        int wallMask = Physics.DefaultRaycastLayers;
        if (dog.coverMovement != null && dog.coverMovement.VisionBlockingLayers.value != 0)
        {
            wallMask = dog.coverMovement.VisionBlockingLayers.value;
        }
        else if (dog.sensor != null && dog.sensor.occlusionLayers.value != 0)
        {
            wallMask = dog.sensor.occlusionLayers.value;
        }

        return Physics.Raycast(
            originPos + Vector3.up * 1.45f,
            dir,
            1.3f,
            wallMask,
            QueryTriggerInteraction.Ignore
        );
    }
}