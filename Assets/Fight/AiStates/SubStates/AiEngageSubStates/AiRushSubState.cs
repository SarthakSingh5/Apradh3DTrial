using UnityEngine;
using UnityEngine.AI;

public class AiRushSubState : AiEngageSubState
{
    private float elapsed;
    private float maxDuration;
    private bool launched;

    public void Enter(Dog dog)
    {
        elapsed = 0f;
        maxDuration = Random.Range(2.0f, 3.0f);
        launched = false;

        if (dog.targeting.TargetDistance <= 5.2f)
        {
            dog.npc.OnTaskComplete?.Invoke();
            return;
        }

        Vector3 targetPos = dog.targeting.TargetPosition;
        Vector3 fromTarget = dog.transform.position - targetPos;
        fromTarget.y = 0f;
        if (fromTarget.sqrMagnitude < 0.01f) fromTarget = -dog.transform.forward;
        fromTarget.Normalize();

        Vector3 offsetDir = Quaternion.Euler(0f, Random.Range(-30f, 30f), 0f) * fromTarget;
        Vector3 rushPoint = targetPos + offsetDir * Random.Range(4.0f, 5.5f);

        if (NavMesh.SamplePosition(rushPoint, out NavMeshHit hit, 3.0f, dog.agent.areaMask)
            && Vector3.Distance(hit.position, targetPos) >= 3.5f)
        {
            float runSpeed = dog.config != null ? dog.config.runSpeed : dog.npc.RunSpeed;
            dog.npc.isCrouching = false;
            dog.npc.isRelocating = true;
            dog.agent.speed = runSpeed;
            dog.npc.canMove = true;
            dog.npc.SetDestination?.Invoke(hit.position);
            launched = true;
        }
        else
        {
            dog.npc.OnTaskComplete?.Invoke();
        }
    }

    public void Update(Dog dog)
    {
        if (!launched) return;

        elapsed += Time.deltaTime;
        float dist = dog.targeting.TargetDistance;

        bool closeEnough = dist <= 4.5f;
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