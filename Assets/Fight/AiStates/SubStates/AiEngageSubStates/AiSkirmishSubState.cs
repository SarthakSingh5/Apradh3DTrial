using UnityEngine;
using UnityEngine.AI;

public class AiSkirmishSubState : AiEngageSubState
{
    private const float MaxRingDistance = 18f;
    private const float PersonalSpaceDistance = 3.5f;

    private float duration;
    private float moveTimer;
    private float stepElapsed;
    private float stepBackCooldown;
    private bool prefersCrouch;
    private bool isRepositioningStep;
    private bool isBackingOff;

    public void Enter(Dog dog)
    {
        dog.npc.isRelocating = false;
        SafeResetPath(dog);
        dog.npc.canMove = false;

        isRepositioningStep = false;
        isBackingOff = false;
        stepElapsed = 0f;
        stepBackCooldown = 0f;
        duration = Random.Range(3.2f, 5.5f);
        moveTimer = Random.Range(0.35f, 1.3f);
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
                    stepBackCooldown = 1.0f;
                }
            }
            else if (HasArrived(dog) || stepElapsed >= 2.2f)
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
            dog.agent.speed = walkSpeed;
            dog.npc.canMove = true;
            dog.npc.SetDestination?.Invoke(dog.targeting.TargetPosition);
        }
        else
        {
            if (isRepositioningStep)
            {
                stepElapsed += Time.deltaTime;
                if (HasArrived(dog) || stepElapsed >= 4.0f)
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
                    bool moved = Random.value < 0.55f
                        ? TryMacroStep(dog, walkSpeed)
                        : TryMicroStep(dog, walkSpeed);

                    if (!moved)
                    {
                        TryMicroStep(dog, walkSpeed);
                    }

                    moveTimer = Random.Range(0.7f, 1.8f);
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
        dog.npc.canMove = false;
        isRepositioningStep = false;
        isBackingOff = false;
        stepElapsed = 0f;
        prefersCrouch = Random.value < 0.35f;
        moveTimer = Random.Range(0.6f, 1.6f);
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
        Vector3 dest = dog.transform.position + angledAway * Random.Range(2.5f, 4.0f);

        if (NavMesh.SamplePosition(dest, out NavMeshHit hit, 2.5f, dog.agent.areaMask)
            && Vector3.Distance(hit.position, targetPos) >= PersonalSpaceDistance)
        {
            StartStep(dog, hit.position, walkSpeed * 0.9f, backingOff: true);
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

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? startSide : -startSide;
            Vector3 candidate = dog.transform.position
                + right * (side * Random.Range(1.5f, 2.6f))
                + forward * Random.Range(-0.7f, 0.7f);

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, dog.agent.areaMask))
                continue;

            float newDist = Vector3.Distance(hit.position, targetPos);
            if (newDist < PersonalSpaceDistance || newDist > MaxRingDistance)
                continue;

            if (occlusion != 0 && Physics.Linecast(targetChest, hit.position + Vector3.up * 1.25f, occlusion))
                continue;

            StartStep(dog, hit.position, walkSpeed * Random.Range(0.65f, 0.85f), backingOff: false);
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

            StartStep(dog, hit.position, walkSpeed * Random.Range(0.85f, 1.0f), backingOff: false);
            return true;
        }

        return false;
    }

    private void StartStep(Dog dog, Vector3 destination, float speed, bool backingOff)
    {
        dog.npc.isCrouching = false;
        dog.agent.speed = speed;
        dog.npc.canMove = true;
        isRepositioningStep = true;
        isBackingOff = backingOff;
        stepElapsed = 0f;
        dog.npc.SetDestination?.Invoke(destination);
    }

    public void Exit(Dog dog)
    {
        SafeResetPath(dog);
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