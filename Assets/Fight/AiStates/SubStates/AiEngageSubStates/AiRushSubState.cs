using UnityEngine;
using UnityEngine.AI;

public class AiRushSubState : AiEngageSubState
{
    private float elapsed;
    private float maxDuration;
    private float rushStopDist;
    private bool launched;

    public void Enter(Dog dog)
    {
        elapsed = 0f;
        maxDuration = Random.Range(2.0f, 3.0f);
        launched = false;

        Shooter shooter = dog.npc.weapon != null ? dog.npc.weapon.shooter : null;
        rushStopDist = shooter != null ? shooter.GetAiRushStopDistance() : 4.5f;

        if (dog.targeting.TargetDistance <= rushStopDist + 0.7f)
        {
            dog.npc.OnTaskComplete?.Invoke();
            return;
        }

        Vector3 targetPos = dog.targeting.TargetPosition;
        Vector3 fromTarget = dog.transform.position - targetPos;
        fromTarget.y = 0f;
        if (fromTarget.sqrMagnitude < 0.01f) fromTarget = -dog.transform.forward;
        fromTarget.Normalize();

        TeamIdentifier myTeam = dog.targeting.MyTeam;
        float minAllowedDist = Mathf.Max(2.5f, rushStopDist * 0.78f);

        for (int i = 0; i < 3; i++)
        {
            Vector3 offsetDir = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * fromTarget;
            Vector3 rushPoint = targetPos + offsetDir * Random.Range(rushStopDist * 0.9f, rushStopDist * 1.25f);

            if (!NavMesh.SamplePosition(rushPoint, out NavMeshHit hit, 3.0f, dog.agent.areaMask))
                continue;

            if (Vector3.Distance(hit.position, targetPos) < minAllowedDist)
                continue;

            if (myTeam != null && TeamBlackboard.IsNearDangerZone(myTeam.team, hit.position))
                continue;

            float runSpeed = dog.config != null ? dog.config.runSpeed : dog.npc.RunSpeed;
            dog.npc.isCrouching = false;
            dog.npc.isRelocating = true;
            dog.agent.speed = runSpeed;
            dog.npc.canMove = true;
            dog.npc.SetDestination?.Invoke(hit.position);
            launched = true;
            return;
        }

        dog.npc.OnTaskComplete?.Invoke();
    }

    public void Update(Dog dog)
    {
        if (!launched) return;

        elapsed += Time.deltaTime;
        float dist = dog.targeting.TargetDistance;

        bool closeEnough = dist <= rushStopDist;
        bool arrived = elapsed > 0.3f
            && !dog.agent.pathPending
            && dog.agent.remainingDistance <= dog.agent.stoppingDistance + 0.5f;

        if (closeEnough || arrived || elapsed >= maxDuration)
        {
            dog.npc.OnTaskComplete?.Invoke();
        }
    }

    public void Exit(Dog dog)
    {
        SafeResetPath(dog);
        dog.npc.canMove = false;
        dog.npc.isRelocating = false;
    }

    private static void SafeResetPath(Dog dog)
    {
        if (dog != null && dog.agent != null && dog.agent.enabled && dog.agent.isOnNavMesh)
        {
            dog.agent.ResetPath();
        }
    }
}