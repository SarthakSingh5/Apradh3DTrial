using UnityEngine;

public class AiEngageTargetState : AiState
{
    private AiEngageSubStateMachine subFSM;
    private float lostSightTimer;
    private float duckedTimeout;
    private float runnerTimeout;
    private bool occludedReacted;
    private float nextBuddyRequestTime;

    public AiStateId GetId() => AiStateId.EngageTarget;

    public void Enter(Dog dog)
    {
        lostSightTimer = 0f;
        duckedTimeout = Random.Range(5.0f, 6.8f);
        runnerTimeout = Random.Range(2.0f, 3.0f);
        occludedReacted = false;
        nextBuddyRequestTime = 0f;

        dog.npc.isRelocating = false;
        dog.fireDirector?.SetCombatEngagement(dog, true);
        subFSM = new AiEngageSubStateMachine(dog);
    }

    public void Exit(Dog dog)
    {
        dog.fireDirector?.SetCombatEngagement(dog, false);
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

        // Pull-based buddy cover request when reloading or heavily pinned
        if (Time.time >= nextBuddyRequestTime && dog.targeting.MyTeam != null)
        {
            bool reloading = dog.npc.weapon != null && dog.npc.weapon.state.isReloading;
            if (reloading || dog.npc.combatPressure >= 0.75f)
            {
                TeamBlackboard.PostCoverRequest(dog.targeting.MyTeam.team, dog.targeting.TargetPosition, 2.5f);
                nextBuddyRequestTime = Time.time + 1.5f;
            }
        }

        float ambushChance = dog.config != null ? dog.config.ambushChance : 0.30f;

        if (!dog.npc.isRelocating)
        {
            if (dog.targeting.TargetInSight)
            {
                lostSightTimer = 0f;
                occludedReacted = false;
                subFSM.TryEnterCoverIfEarned(emergencyOnly: false);
            }
            else
            {
                // Still allow emergency cover while target is hidden if reloading or pinned
                subFSM.TryEnterCoverIfEarned(emergencyOnly: true);

                // Don't tick Investigate timeout while actively holding/peeking from cover
                if (subFSM.CurrentId != AiEngageSubStateId.HoldCover)
                {
                    lostSightTimer += Time.deltaTime;

                    bool targetRanAway = dog.fireDirector != null && dog.fireDirector.TargetSprintedAway;

                    if (!occludedReacted && lostSightTimer >= 0.55f)
                    {
                        occludedReacted = true;
                        subFSM.OnTargetOccluded(targetRanAway);
                    }

                    bool activelySuppressing = dog.fireDirector != null && dog.fireDirector.IsSuppressing;
                    float activeTimeout = targetRanAway ? runnerTimeout : duckedTimeout;

                    if (!activelySuppressing && lostSightTimer >= activeTimeout)
                    {
                        float dist = dog.targeting.TargetDistance;
                        bool rollAmbush = !targetRanAway
                            && dist >= 6.0f && dist <= 26f
                            && dog.npc.combatPressure < 0.55f
                            && Random.value < ambushChance;

                        dog.stateMachine.ChangeState(rollAmbush ? AiStateId.Ambush : AiStateId.Investigate);
                        return;
                    }
                }
            }
        }
        else
        {
            // Pause timeout while sprinting on a WideFlank / Rush around cover
            occludedReacted = false;
        }

        subFSM.Update();

        // Retreat-and-Bait: if PressureBreak just broke LoS around a wall, chance to hold that edge
        if (subFSM.PressureBreakJustEnded)
        {
            subFSM.ClearPressureBreakFlag();

            if (!dog.targeting.TargetInSight && Random.value < ambushChance)
            {
                dog.stateMachine.ChangeState(AiStateId.Ambush);
                return;
            }
        }
    }
}