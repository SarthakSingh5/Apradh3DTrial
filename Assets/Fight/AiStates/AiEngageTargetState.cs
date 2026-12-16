using UnityEngine;

public class AiEngageTargetState : AiState
{
    private AiEngageSubStateMachine subFSM;
    private float lostSightTimer = 0f;

    public AiStateId GetId() => AiStateId.EngageTarget;

    public void Enter(Dog dog)
    {
        lostSightTimer = 0f;
        dog.npc.isRelocating = false;
        subFSM = new AiEngageSubStateMachine(dog);
    }

    public void Exit(Dog dog)
    {
        dog.npc.isRelocating = false;
        if (!dog.npc.inCover) dog.npc.isCrouching = false;
        subFSM?.Stop();
    }

    public void Update(Dog dog)
    {
        if (!dog.targeting.HasTarget)
        {
            dog.stateMachine.ChangeState(AiStateId.FindTarget);
            return;
        }

        if (!dog.npc.isRelocating)
        {
            if (dog.targeting.TargetInSight)
            {
                lostSightTimer = 0f;

                if (dog.coverMovement.HasAnyCover(dog.targeting.TargetPosition))
                {
                    dog.stateMachine.ChangeState(AiStateId.Cover);
                    return;
                }
            }
            else
            {
                lostSightTimer += Time.deltaTime;
                if (lostSightTimer >= 1.2f)
                {
                    float dist = dog.targeting.TargetDistance;
                    bool rollAmbush = dist >= 4.5f && dist <= 26f
                        && dog.npc.combatPressure < 0.65f
                        && Random.value < 0.9f;

                    dog.stateMachine.ChangeState(rollAmbush ? AiStateId.Ambush : AiStateId.Investigate);
                    return;
                }
            }
        }
        else
        {
            lostSightTimer = 0f;
        }

        subFSM.Update();

        // Retreat-and-Bait: if PressureBreak just broke LoS around a wall/high cover, 32% chance to hold that edge
        if (subFSM.PressureBreakJustEnded)
        {
            subFSM.ClearPressureBreakFlag();

            if (!dog.targeting.TargetInSight && Random.value < 0.32f)
            {
                dog.stateMachine.ChangeState(AiStateId.Ambush);
                return;
            }
        }
    }
}