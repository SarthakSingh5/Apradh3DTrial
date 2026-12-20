using UnityEngine;
using UnityEngine.AI;

public class AiWideFlankSubState : AiEngageSubState
{
    private static int lastFlankSearchFrame = -1;

    private NavMeshPath testPath = new NavMeshPath();
    private NavMeshPath bestPath = new NavMeshPath();

    private bool hasStartedMove;
    private bool claimedSlot;
    private float elapsed;
    private float maxDuration;

    public void Enter(Dog dog)
    {
        hasStartedMove = false;
        claimedSlot = false;
        elapsed = 0f;
        maxDuration = Random.Range(3.5f, 5.0f);

        TeamIdentifier teamId = dog.targeting.MyTeam;
        if (teamId != null)
        {
            if (!TeamBlackboard.TryClaimFlankSlot(teamId.team, dog.targeting.GetInstanceID(), 2))
            {
                dog.npc.OnTaskComplete?.Invoke();
                return;
            }
            claimedSlot = true;
        }
    }

    public void Update(Dog dog)
    {
        if (!hasStartedMove)
        {
            if (lastFlankSearchFrame == Time.frameCount) return;
            lastFlankSearchFrame = Time.frameCount;

            if (!TryLaunchDynamicFlank(dog))
            {
                dog.npc.OnTaskComplete?.Invoke();
                return;
            }

            hasStartedMove = true;
            return;
        }

        elapsed += Time.deltaTime;

        bool arrived = elapsed > 0.35f
            && !dog.agent.pathPending
            && dog.agent.remainingDistance <= dog.agent.stoppingDistance + 0.65f;

        if (arrived || elapsed >= maxDuration)
        {
            dog.npc.OnTaskComplete?.Invoke();
        }
    }

    private bool TryLaunchDynamicFlank(Dog dog)
    {
        if (dog.agent == null || !dog.agent.enabled || !dog.agent.isOnNavMesh) return false;

        Vector3 targetPos = dog.targeting.TargetPosition;
        Vector3 targetForward = dog.targeting.Target != null
            ? dog.targeting.Target.transform.forward
            : (targetPos - dog.transform.position).normalized;
        targetForward.y = 0f;
        if (targetForward.sqrMagnitude < 0.001f) targetForward = Vector3.forward;
        targetForward.Normalize();

        Vector3 targetChest = targetPos + Vector3.up * 1.25f;
        LayerMask occlusion = dog.sensor != null ? dog.sensor.occlusionLayers : 0;
        TeamIdentifier myTeam = dog.targeting.MyTeam;

        Shooter shooter = dog.npc.weapon != null ? dog.npc.weapon.shooter : null;
        float preferredRange = shooter != null ? shooter.GetAiPreferredRange() : 12.0f;
        float personalSpace = shooter != null ? shooter.GetAiPersonalSpace() : 3.8f;

        float minFlankRadius = Mathf.Max(personalSpace + 1.2f, preferredRange * 0.58f);
        float maxFlankRadius = Mathf.Clamp(preferredRange * 1.15f, minFlankRadius + 2.5f, 18.0f);

        float sideSign = Random.value > 0.5f ? 1f : -1f;
        float bestScore = float.NegativeInfinity;
        bool foundValid = false;

        for (int i = 0; i < 4; i++)
        {
            float angle = Random.Range(75f, 145f) * sideSign;
            float radius = Random.Range(minFlankRadius, maxFlankRadius);
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * targetForward;
            Vector3 rawPoint = targetPos + dir * radius;

            if (!NavMesh.SamplePosition(rawPoint, out NavMeshHit hit, 4f, dog.agent.areaMask))
                continue;

            if (Vector3.Distance(hit.position, targetPos) < personalSpace + 0.8f)
                continue;

            if (myTeam != null && TeamBlackboard.IsNearDangerZone(myTeam.team, hit.position))
                continue;

            if (occlusion != 0 && Physics.Linecast(targetChest, hit.position + Vector3.up * 1.25f, occlusion))
                continue;

            if (!NavMesh.CalculatePath(dog.transform.position, hit.position, dog.agent.areaMask, testPath))
                continue;

            if (testPath.status != NavMeshPathStatus.PathComplete || testPath.corners.Length < 2)
                continue;

            float pathLength = ComputePathLength(testPath);
            if (pathLength < 4.0f || pathLength > 30f) continue;

            if (CutsAcrossMuzzle(testPath, targetPos, targetForward)) continue;

            float score = Mathf.Abs(angle) * 0.3f - pathLength * 0.85f;

            Vector3 midPoint = testPath.corners[testPath.corners.Length / 2];
            if (occlusion != 0 && Physics.Linecast(targetChest, midPoint + Vector3.up * 1.25f, occlusion))
            {
                score += 40f;
            }

            // Heavily penalize flanking right through a doorway/lane where an ally just died
            if (myTeam != null && TeamBlackboard.IsNearDangerZone(myTeam.team, midPoint, 4.0f))
            {
                score -= 35f;
            }

            if (score > bestScore)
            {
                bestScore = score;
                foundValid = true;
                (bestPath, testPath) = (testPath, bestPath);
            }
        }

        if (!foundValid) return false;

        float runSpeed = dog.config != null ? dog.config.runSpeed : dog.npc.RunSpeed;
        dog.npc.isCrouching = false;
        dog.npc.isRelocating = true;
        dog.agent.speed = runSpeed;
        dog.npc.canMove = true;
        dog.agent.SetPath(bestPath);
        return true;
    }

    private float ComputePathLength(NavMeshPath path)
    {
        float total = 0f;
        Vector3[] corners = path.corners;
        for (int i = 1; i < corners.Length; i++)
        {
            total += Vector3.Distance(corners[i - 1], corners[i]);
        }
        return total;
    }

    private bool CutsAcrossMuzzle(NavMeshPath path, Vector3 targetPos, Vector3 targetForward)
    {
        Vector3[] corners = path.corners;
        for (int i = 1; i < corners.Length; i++)
        {
            Vector3 mid = (corners[i - 1] + corners[i]) * 0.5f;
            Vector3 fromTarget = mid - targetPos;
            fromTarget.y = 0f;
            float dist = fromTarget.magnitude;
            if (dist < 4.5f && dist > 0.1f && Vector3.Angle(targetForward, fromTarget) < 35f)
            {
                return true;
            }
        }
        return false;
    }

    public void Exit(Dog dog)
    {
        SafeResetPath(dog);
        dog.npc.canMove = false;
        dog.npc.isRelocating = false;

        if (claimedSlot && dog.targeting.MyTeam != null)
        {
            TeamBlackboard.ReleaseFlankSlot(dog.targeting.MyTeam.team, dog.targeting.GetInstanceID());
            claimedSlot = false;
        }
    }

    private static void SafeResetPath(Dog dog)
    {
        if (dog != null && dog.agent != null && dog.agent.enabled && dog.agent.isOnNavMesh)
        {
            dog.agent.ResetPath();
        }
    }
}