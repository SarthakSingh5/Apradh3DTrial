using UnityEngine;

public class AiHoldCoverSubState : AiEngageSubState
{
    private float stayTimer;
    private float maxStayDuration;
    private bool claimedCoverSlot;

    public void Enter(Dog dog)
    {
        AiConfig cfg = dog.config;
        float stayMin = cfg != null ? cfg.coverStayMin : 7.5f;
        float stayMax = cfg != null ? Mathf.Max(stayMin, cfg.coverStayMax) : 13.0f;
        float coverCapRatio = cfg != null ? cfg.maxCoverTeamRatio : 0.5f;

        stayTimer = 0f;
        maxStayDuration = Random.Range(stayMin, stayMax);
        claimedCoverSlot = false;

        TeamIdentifier myTeam = dog.targeting != null ? dog.targeting.MyTeam : null;
        if (myTeam != null)
        {
            if (!TeamBlackboard.TryClaimCoverSlot(myTeam.team, dog.targeting.GetInstanceID(), coverCapRatio))
            {
                float cdMin = cfg != null ? Mathf.Min(cfg.coverCooldownMin, 2.5f) : 2.5f;
                float cdMax = cfg != null ? Mathf.Max(cdMin, Mathf.Min(cfg.coverCooldownMax, 4.5f)) : 4.5f;
                dog.coverMovement?.StartCoverCooldown(cdMin, cdMax);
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
                    AiConfig cfg = dog.config;
                    float stayMin = (cfg != null ? cfg.coverStayMin : 7.5f) * 0.8f;
                    float stayMax = Mathf.Max(stayMin, (cfg != null ? cfg.coverStayMax : 13.0f) * 0.8f);
                    stayTimer = 0f;
                    maxStayDuration = Random.Range(stayMin, stayMax);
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
            AiConfig cfg = dog.config;
            float cdMin = cfg != null ? cfg.coverCooldownMin : 5.5f;
            float cdMax = cfg != null ? Mathf.Max(cdMin, cfg.coverCooldownMax) : 9.5f;

            dog.coverMovement.StopHiding(dog);
            dog.coverMovement.StartCoverCooldown(cdMin, cdMax);
        }

        if (claimedCoverSlot && dog.targeting != null && dog.targeting.MyTeam != null)
        {
            TeamBlackboard.ReleaseCoverSlot(dog.targeting.MyTeam.team, dog.targeting.GetInstanceID());
        }
        claimedCoverSlot = false;
    }
}