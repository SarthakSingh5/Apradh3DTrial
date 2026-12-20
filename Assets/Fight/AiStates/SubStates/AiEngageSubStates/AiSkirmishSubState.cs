using UnityEngine;
using UnityEngine.AI;

public class AiSkirmishSubState : AiEngageSubState
{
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

        Shooter shooter = dog.npc.weapon != null ? dog.npc.weapon.shooter : null;
        float personalSpace = shooter != null ? shooter.GetAiPersonalSpace() : 3.5f;
        float preferredRange = shooter != null ? shooter.GetAiPreferredRange() : 12.0f;
        float maxRingDist = shooter != null ? shooter.GetAiMaxRingDistance() : 18.0f;

        dog.npc.isPanicking = dist <= Mathf.Clamp(personalSpace + 1.5f, 4.0f, 6.0f);

        if (stepBackCooldown > 0f) stepBackCooldown -= Time.deltaTime;

        if (dist < personalSpace)
        {
            if (!isBackingOff)
            {
                SafeResetPath(dog);
                dog.npc.canMove = false;
                isRepositioningStep = false;

                if (stepBackCooldown <= 0f)
                {
                    TryStepBack(dog, walkSpeed, personalSpace);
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
        else if (dist > maxRingDist)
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
                    float macroChance = (dog.npc.isPanicking || dog.npc.combatPressure > 0.3f) ? 0.35f : 0.50f;
                    bool moved = Random.value < macroChance
                        ? TryMacroStep(dog, walkSpeed, personalSpace, preferredRange, maxRingDist)
                        : TryMicroStep(dog, walkSpeed, personalSpace, preferredRange, maxRingDist);

                    if (!moved)
                    {
                        TryMicroStep(dog, walkSpeed, personalSpace, preferredRange, maxRingDist);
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

        moveTimer = lastStepWasLunge
            ? Random.Range(0.35f, 0.95f)
            : Random.Range(0.6f, 1.5f);
    }

    private bool HasArrived(Dog dog)
    {
        return !dog.agent.pathPending
            && dog.agent.remainingDistance <= dog.agent.stoppingDistance + 0.35f;
    }

    private void TryStepBack(Dog dog, float walkSpeed, float personalSpace)
    {
        Vector3 targetPos = dog.targeting.TargetPosition;
        Vector3 away = dog.transform.position - targetPos;
        away.y = 0f;
        if (away.sqrMagnitude < 0.001f) away = -dog.transform.forward;
        away.Normalize();

        TeamIdentifier myTeam = dog.targeting.MyTeam;

        for (int i = 0; i < 2; i++)
        {
            Vector3 angledAway = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * away;
            Vector3 dest = dog.transform.position + angledAway * Random.Range(2.2f, 3.6f);

            if (!NavMesh.SamplePosition(dest, out NavMeshHit hit, 2.5f, dog.agent.areaMask))
                continue;

            if (Vector3.Distance(hit.position, targetPos) < personalSpace)
                continue;

            if (myTeam != null && TeamBlackboard.IsNearDangerZone(myTeam.team, hit.position))
                continue;

            float backSpeed = Mathf.Min(walkSpeed * 1.05f, walkSpeed + 0.45f);
            StartStep(dog, hit.position, backSpeed, StepBackAcceleration, backingOff: true, isLunge: true);
            return;
        }
    }

    private bool TryMicroStep(Dog dog, float walkSpeed, float personalSpace, float preferredRange, float maxRingDist)
    {
        Vector3 targetPos = dog.targeting.TargetPosition;
        Vector3 toTarget = targetPos - dog.transform.position;
        toTarget.y = 0f;
        float currentDist = toTarget.magnitude;
        if (currentDist < 0.1f) return false;

        Vector3 forward = toTarget / currentDist;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        float startSide = Random.value > 0.5f ? 1f : -1f;
        LayerMask occlusion = dog.sensor != null ? dog.sensor.occlusionLayers : 0;
        Vector3 targetChest = targetPos + Vector3.up * 1.25f;
        TeamIdentifier myTeam = dog.targeting.MyTeam;

        // Bias forward/back drift naturally toward this weapon's sweet-spot range
        float rangeError = currentDist - preferredRange;
        float fwdMin = -0.55f;
        float fwdMax = 0.75f;
        if (rangeError > 2.5f)
        {
            fwdMin = 0.25f;
            fwdMax = 1.45f;
        }
        else if (rangeError < -2.5f)
        {
            fwdMin = -1.25f;
            fwdMax = 0.15f;
        }

        // 65% chance of a quick, jerky street lunge; 35% chance of a steadier GTA sidestep
        bool isQuickLunge = Random.value < 0.65f;

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? startSide : -startSide;
            float sideDist = isQuickLunge ? Random.Range(2.2f, 3.4f) : Random.Range(1.7f, 2.8f);
            float fwdOffset = Random.Range(fwdMin, fwdMax);

            Vector3 candidate = dog.transform.position
                + right * (side * sideDist)
                + forward * fwdOffset;

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, dog.agent.areaMask))
                continue;

            float newDist = Vector3.Distance(hit.position, targetPos);
            if (newDist < personalSpace || newDist > maxRingDist)
                continue;

            if (myTeam != null && TeamBlackboard.IsNearDangerZone(myTeam.team, hit.position))
                continue;

            if (occlusion != 0 && Physics.Linecast(targetChest, hit.position + Vector3.up * 1.25f, occlusion))
                continue;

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

    private bool TryMacroStep(Dog dog, float walkSpeed, float personalSpace, float preferredRange, float maxRingDist)
    {
        Vector3 targetPos = dog.targeting.TargetPosition;
        Vector3 fromTarget = dog.transform.position - targetPos;
        fromTarget.y = 0f;
        if (fromTarget.sqrMagnitude < 0.01f) fromTarget = -dog.transform.forward;
        Vector3 baseDir = fromTarget.normalized;

        LayerMask occlusion = dog.sensor != null ? dog.sensor.occlusionLayers : 0;
        Vector3 targetChest = targetPos + Vector3.up * 1.25f;
        TeamIdentifier myTeam = dog.targeting.MyTeam;

        float ringMin = Mathf.Max(personalSpace + 1.0f, preferredRange * 0.68f);
        float ringMax = Mathf.Clamp(preferredRange * 1.22f, ringMin + 2.0f, maxRingDist);

        for (int i = 0; i < 3; i++)
        {
            float side = Random.value > 0.5f ? 1f : -1f;
            float orbitAngle = side * Random.Range(30f, 105f);
            float ringRadius = Random.Range(ringMin, ringMax);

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
            if (newDist < personalSpace || newDist > maxRingDist)
                continue;

            if (myTeam != null && TeamBlackboard.IsNearDangerZone(myTeam.team, hit.position))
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