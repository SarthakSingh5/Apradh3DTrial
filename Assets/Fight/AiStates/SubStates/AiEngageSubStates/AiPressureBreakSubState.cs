using UnityEngine;
using UnityEngine.AI;

public class AiPressureBreakSubState : AiEngageSubState
{
    private float elapsed;
    private float maxDuration;
    private bool launched;

    public void Enter(Dog dog)
    {
        elapsed = 0f;
        maxDuration = Random.Range(1.8f, 2.8f);
        launched = false;

        Vector3 away = dog.transform.position - dog.targeting.TargetPosition;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = -dog.transform.forward;
        away.Normalize();

        float side = Random.value > 0.5f ? 1f : -1f;
        Vector3 diagAway = Quaternion.Euler(0f, side * Random.Range(28f, 58f), 0f) * away;
        Vector3 fallbackPoint = dog.transform.position + diagAway * Random.Range(6f, 10f);

        if (NavMesh.SamplePosition(fallbackPoint, out NavMeshHit hit, 4f, dog.agent.areaMask)
            && Vector3.Distance(hit.position, dog.targeting.TargetPosition) >= 4.0f)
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

        bool arrived = elapsed > 0.35f
            && !dog.agent.pathPending
            && dog.agent.remainingDistance <= dog.agent.stoppingDistance + 0.6f;

        if (arrived || elapsed >= maxDuration)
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