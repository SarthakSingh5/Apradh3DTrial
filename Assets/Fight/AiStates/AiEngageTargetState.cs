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
                    dog.stateMachine.ChangeState(AiStateId.Investigate);
                    return;
                }
            }
        }
        else
        {
            lostSightTimer = 0f;
        }

        subFSM.Update();
    }
}