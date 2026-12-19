using UnityEngine;
using UnityEngine.AI;

public class AiSkirmishSubState : AiEngageSubState
{
    private const float MaxRingDistance = 18f;
    private const float PersonalSpaceDistance = 3.5f;
    private const float LungeAcceleration = 30f;
    private const float StepBackAcceleration = 18f;

    private float duration;
    private float moveTimer;
    private float stepElapsed;
    private float stepBackCooldown;
    private float baseAcceleration = 8f;
    private bool prefersCrouch;
    private bool isRepositioningStep;
    private bool isBackingOff;
    private bool lastStepWasLunge;

    public void Enter(Dog dog)
    {
        dog.npc.isRelocating = false;
        SafeResetPath(dog);
        dog.npc.canMove = false;

        if (dog.agent != null)
        {
            baseAcceleration = dog.agent.acceleration;
        }

        isRepositioningStep = false;
        isBackingOff = false;
        lastStepWasLunge = false;
        stepElapsed = 0f;
        stepBackCooldown = 0f;
        duration = Random.Range(3.2f, 5.5f);
        moveTimer = Random.Range(0.25f, 1.0f);
        prefersCrouch = Random.value < 0.3f;
    }

    public void Update(Dog dog)
    {
        float walkSpeed = dog.config != null ? dog.config.walkSpeed : dog.npc.WalkSpeed;
        float dist = dog.targeting.TargetDistance;
        dog.npc.isPanicking = dist <= 5.5f;

        if (stepBackCooldown > 0f) stepBackCooldown -= Time.deltaTime;

        if (dist < PersonalSpaceDistance)
        {
            if (!isBackingOff)
            {
                SafeResetPath(dog);
                dog.npc.canMove = false;
                isRepositioningStep = false;

                if (stepBackCooldown <= 0f)
                {
                    TryStepBack(dog, walkSpeed);
                    stepBackCooldown = 0.85f;
                }
            }
            else if (HasArrived(dog) || stepElapsed >= 1.8f)
            {
                FinishStep(dog);
            }
            else
            {
                stepElapsed += Time.deltaTime;
            }
        }
        else if (dist > MaxRingDistance)
        {
            isRepositioningStep = false;
            isBackingOff = false;
            dog.npc.isCrouching = false;
            dog.agent.acceleration = baseAcceleration;
            dog.agent.speed = walkSpeed;
            dog.npc.canMove = true;
            dog.npc.SetDestination?.Invoke(dog.targeting.TargetPosition);
        }
        else
        {
            if (isRepositioningStep)
            {
                stepElapsed += Time.deltaTime;
                float timeout = lastStepWasLunge ? 1.6f : 3.5f;
                if (HasArrived(dog) || stepElapsed >= timeout)
                {
                    FinishStep(dog);
                }
            }
            else
            {
                if (dog.npc.canMove)
                {
                    SafeResetPath(dog);
                    dog.npc.canMove = false;
                }

                dog.npc.isCrouching = prefersCrouch;
                moveTimer -= Time.deltaTime;

                if (moveTimer <= 0f)
                {
                    // Close range or pressured -> favor snappy micro-lunges; mid range -> mix macro & micro
                    float macroChance = (dog.npc.isPanicking || dog.npc.combatPressure > 0.3f) ? 0.35f : 0.50f;
                    bool moved = Random.value < macroChance
                        ? TryMacroStep(dog, walkSpeed)
                        : TryMicroStep(dog, walkSpeed);

                    if (!moved)
                    {
                        TryMicroStep(dog, walkSpeed);
                    }

                    moveTimer = Random.Range(0.55f, 1.45f);
                }
            }
        }

        duration -= Time.deltaTime;
        if (duration <= 0f)
        {
            dog.npc.OnTaskComplete?.Invoke();
        }
    }

    private void FinishStep(Dog dog)
    {
        SafeResetPath(dog);
        if (dog.agent != null)
        {
            dog.agent.acceleration = baseAcceleration;
        }

        dog.npc.canMove = false;
        isRepositioningStep = false;
        isBackingOff = false;
        stepElapsed = 0f;
        prefersCrouch = Random.value < 0.35f;

        // Shorter plant-and-fire pause after an explosive lunge
        moveTimer = lastStepWasLunge
            ? Random.Range(0.35f, 0.95f)
            : Random.Range(0.6f, 1.5f);
    }

    private bool HasArrived(Dog dog)
    {
        return !dog.agent.pathPending
            && dog.agent.remainingDistance <= dog.agent.stoppingDistance + 0.35f;
    }

    private void TryStepBack(Dog dog, float walkSpeed)
    {
        Vector3 targetPos = dog.targeting.TargetPosition;
        Vector3 away = dog.transform.position - targetPos;
        away.y = 0f;
        if (away.sqrMagnitude < 0.001f) away = -dog.transform.forward;
        away.Normalize();

        Vector3 angledAway = Quaternion.Euler(0f, Random.Range(-30f, 30f), 0f) * away;
        Vector3 dest = dog.transform.position + angledAway * Random.Range(2.2f, 3.6f);

        if (NavMesh.SamplePosition(dest, out NavMeshHit hit, 2.5f, dog.agent.areaMask)
            && Vector3.Distance(hit.position, targetPos) >= PersonalSpaceDistance)
        {
            float backSpeed = Mathf.Min(walkSpeed * 1.05f, walkSpeed + 0.45f);
            StartStep(dog, hit.position, backSpeed, StepBackAcceleration, backingOff: true, isLunge: true);
        }
    }

    private bool TryMicroStep(Dog dog, float walkSpeed)
    {
        Vector3 targetPos = dog.targeting.TargetPosition;
        Vector3 toTarget = targetPos - dog.transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.01f) return false;

        Vector3 forward = toTarget.normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        float startSide = Random.value > 0.5f ? 1f : -1f;
        LayerMask occlusion = dog.sensor != null ? dog.sensor.occlusionLayers : 0;
        Vector3 targetChest = targetPos + Vector3.up * 1.25f;

        // 65% chance of a quick, jerky street lunge; 35% chance of a steadier GTA sidestep
        bool isQuickLunge = Random.value < 0.65f;

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? startSide : -startSide;
            float sideDist = isQuickLunge ? Random.Range(2.2f, 3.4f) : Random.Range(1.7f, 2.8f);
            float fwdOffset = isQuickLunge ? Random.Range(-0.45f, 0.85f) : Random.Range(-0.7f, 0.7f);

            Vector3 candidate = dog.transform.position
                + right * (side * sideDist)
                + forward * fwdOffset;

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, dog.agent.areaMask))
                continue;

            float newDist = Vector3.Distance(hit.position, targetPos);
            if (newDist < PersonalSpaceDistance || newDist > MaxRingDistance)
                continue;

            if (occlusion != 0 && Physics.Linecast(targetChest, hit.position + Vector3.up * 1.25f, occlusion))
                continue;

            // Unlock fast combat-jog lunges (~4.8–5.3 m/s) while staying under AiLookAt's sprint cutoff
            float runSpeed = Mathf.Max(dog.npc.RunSpeed, walkSpeed + 2.0f);
            float maxLungeSpeed = Mathf.Lerp(walkSpeed, runSpeed, 0.72f);

            float stepSpeed = isQuickLunge
                ? Mathf.Clamp(walkSpeed * Random.Range(1.38f, 1.55f), walkSpeed + 1.0f, maxLungeSpeed)
                : walkSpeed * Random.Range(0.75f, 0.92f);

            float accel = isQuickLunge ? LungeAcceleration : baseAcceleration;

            StartStep(dog, hit.position, stepSpeed, accel, backingOff: false, isLunge: isQuickLunge);
            return true;
        }

        return false;
    }

    private bool TryMacroStep(Dog dog, float walkSpeed)
    {
        Vector3 targetPos = dog.targeting.TargetPosition;
        Vector3 fromTarget = dog.transform.position - targetPos;
        fromTarget.y = 0f;
        if (fromTarget.sqrMagnitude < 0.01f) fromTarget = -dog.transform.forward;
        Vector3 baseDir = fromTarget.normalized;

        LayerMask occlusion = dog.sensor != null ? dog.sensor.occlusionLayers : 0;
        Vector3 targetChest = targetPos + Vector3.up * 1.25f;

        for (int i = 0; i < 3; i++)
        {
            float side = Random.value > 0.5f ? 1f : -1f;
            float orbitAngle = side * Random.Range(30f, 105f);
            float ringRadius = Random.Range(5.0f, 15.5f);

            Vector3 dir = Quaternion.Euler(0f, orbitAngle, 0f) * baseDir;
            Vector3 rawPos = targetPos + dir * ringRadius;

            Vector3 toRaw = rawPos - dog.transform.position;
            toRaw.y = 0f;
            float stepMag = toRaw.magnitude;
            if (stepMag > 9.5f)
            {
                rawPos = dog.transform.position + toRaw.normalized * Random.Range(5.0f, 9.0f);
            }
            else if (stepMag < 3.5f)
            {
                continue;
            }

            if (!NavMesh.SamplePosition(rawPos, out NavMeshHit hit, 3.0f, dog.agent.areaMask))
                continue;

            float newDist = Vector3.Distance(hit.position, targetPos);
            if (newDist < PersonalSpaceDistance || newDist > MaxRingDistance)
                continue;

            if (occlusion != 0 && Physics.Linecast(targetChest, hit.position + Vector3.up * 1.25f, occlusion))
                continue;

            float macroSpeed = Mathf.Min(walkSpeed * Random.Range(0.95f, 1.1f), walkSpeed + 0.45f);
            StartStep(dog, hit.position, macroSpeed, Mathf.Max(baseAcceleration, 14f), backingOff: false, isLunge: false);
            return true;
        }

        return false;
    }

    private void StartStep(Dog dog, Vector3 destination, float speed, float acceleration, bool backingOff, bool isLunge)
    {
        dog.npc.isCrouching = false;
        dog.agent.acceleration = acceleration;
        dog.agent.speed = speed;
        dog.npc.canMove = true;
        isRepositioningStep = true;
        isBackingOff = backingOff;
        lastStepWasLunge = isLunge;
        stepElapsed = 0f;
        dog.npc.SetDestination?.Invoke(destination);
    }

    public void Exit(Dog dog)
    {
        SafeResetPath(dog);
        if (dog.agent != null)
        {
            dog.agent.acceleration = baseAcceleration;
        }
        dog.npc.canMove = false;
        if (!dog.npc.inCover) dog.npc.isCrouching = false;
    }

    private static void SafeResetPath(Dog dog)
    {
        if (dog != null && dog.agent != null && dog.agent.enabled && dog.agent.isOnNavMesh)
        {
            dog.agent.ResetPath();
        }
    }
}