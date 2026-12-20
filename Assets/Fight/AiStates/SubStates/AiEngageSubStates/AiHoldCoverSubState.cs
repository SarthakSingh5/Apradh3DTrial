using UnityEngine;

public class AiHoldCoverSubState : AiEngageSubState
{
    private float stayTimer;
    private float maxStayDuration;
    private bool claimedCoverSlot;

    public void Enter(Dog dog)
    {
        stayTimer = 0f;
        maxStayDuration = Random.Range(7.5f, 13.0f);
        claimedCoverSlot = false;

        TeamIdentifier myTeam = dog.targeting != null ? dog.targeting.MyTeam : null;
        if (myTeam != null)
        {
            if (!TeamBlackboard.TryClaimCoverSlot(myTeam.team, dog.targeting.GetInstanceID(), 0.5f))
            {
                dog.coverMovement?.StartCoverCooldown(2.5f, 4.5f);
                dog.npc.OnTaskComplete?.Invoke();
                return;
            }
            claimedCoverSlot = true;
        }

        dog.coverMovement.StartHiding(dog);
    }

    public void Update(Dog dog)
    {
        if (!dog.targeting.HasTarget) return;

        if (dog.coverMovement.failedToFindCover)
        {
            dog.npc.OnTaskComplete?.Invoke();
            return;
        }

        // Single staleness clock: never cuts off an active peek, reload, or leapfrog sprint
        bool isReloading = dog.npc.weapon != null && dog.npc.weapon.state.isReloading;
        if (dog.npc.inCover && !dog.coverMovement.isPeeking && !dog.npc.isRelocating && !isReloading)
        {
            stayTimer += Time.deltaTime;
            if (stayTimer >= maxStayDuration)
            {
                if (dog.coverMovement.TryTriggerPatienceLeapfrog(dog))
                {
                    stayTimer = 0f;
                    maxStayDuration = Random.Range(6.0f, 10.5f);
                }
                else
                {
                    dog.npc.OnTaskComplete?.Invoke();
                }
                return;
            }
        }
    }

    public void Exit(Dog dog)
    {
        if (dog.coverMovement != null)
        {
            dog.coverMovement.StopHiding(dog);
            dog.coverMovement.StartCoverCooldown(5.5f, 9.5f);
        }

        if (claimedCoverSlot && dog.targeting != null && dog.targeting.MyTeam != null)
        {
            TeamBlackboard.ReleaseCoverSlot(dog.targeting.MyTeam.team, dog.targeting.GetInstanceID());
        }
        claimedCoverSlot = false;
    }
}