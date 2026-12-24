using System.Collections.Generic;
using UnityEngine;

public class AiEngageSubStateMachine
{
    private readonly Dog dog;
    private readonly Dictionary<AiEngageSubStateId, AiEngageSubState> states;
    private AiEngageSubState currentState;
    private AiEngageSubStateId currentId;

    private bool isStopped;
    private bool isThinking;
    private float thinkingDelay;
    private float pressureTriggerThreshold;
    private float pressureBreakCooldown;
    private float nextCoverCheckTime;

    public AiEngageSubStateId CurrentId => currentId;
    public bool PressureBreakJustEnded { get; private set; }
    public void ClearPressureBreakFlag() => PressureBreakJustEnded = false;

    public AiEngageSubStateMachine(Dog dog)
    {
        this.dog = dog;
        states = new Dictionary<AiEngageSubStateId, AiEngageSubState>
        {
            { AiEngageSubStateId.Skirmish, new AiSkirmishSubState() },
            { AiEngageSubStateId.HoldCover, new AiHoldCoverSubState() },
            { AiEngageSubStateId.WideFlank, new AiWideFlankSubState() },
            { AiEngageSubStateId.AggressiveRush, new AiRushSubState() },
            { AiEngageSubStateId.PressureBreak, new AiPressureBreakSubState() }
        };

        dog.npc.OnTaskComplete += OnTaskCompleteReceived;
        isStopped = false;
        nextCoverCheckTime = Time.time + Random.Range(0.6f, 1.5f);
        RollPressureThreshold();

        ChangeState(AiEngageSubStateId.Skirmish);
    }

    private void RollPressureThreshold()
    {
        pressureTriggerThreshold = Random.Range(0.55f, 0.85f);
    }

    public void Update()
    {
        if (isStopped || !dog.targeting.HasTarget)
        {
            Stop();
            return;
        }

        if (pressureBreakCooldown > 0f)
        {
            pressureBreakCooldown -= Time.deltaTime;
        }

        // Never interrupt HoldCover with PressureBreak (already behind cover)
        if (pressureBreakCooldown <= 0f
            && !dog.npc.isRelocating
            && currentId != AiEngageSubStateId.PressureBreak
            && currentId != AiEngageSubStateId.HoldCover
            && dog.npc.combatPressure >= pressureTriggerThreshold)
        {
            isThinking = false;
            pressureBreakCooldown = Random.Range(4.5f, 7.5f);
            RollPressureThreshold();

            if (!TryEnterCover())
            {
                ChangeState(AiEngageSubStateId.PressureBreak);
            }
            return;
        }

        if (isThinking)
        {
            thinkingDelay -= Time.deltaTime;
            if (thinkingDelay <= 0f)
            {
                isThinking = false;
                ChangeState(GetNextState());
            }
            return;
        }

        currentState?.Update(dog);
    }

    public bool TryEnterCoverIfEarned(bool emergencyOnly = false)
    {
        if (isStopped || currentId == AiEngageSubStateId.HoldCover || dog.npc.isRelocating)
            return false;

        if (dog.coverMovement == null || dog.coverMovement.IsOnCoverCooldown)
            return false;

        if (Time.time < nextCoverCheckTime)
            return false;

        nextCoverCheckTime = Time.time + Random.Range(0.8f, 1.4f);

        AiConfig cfg = dog.config;
        float reloadChance = cfg != null ? cfg.reloadCoverChance : 0.85f;
        float pressureChance = cfg != null ? cfg.pressureCoverChance : 0.50f;
        float calmChance = cfg != null ? cfg.calmCoverChance : 0.18f;

        bool reloadingOrLow = IsReloadingOrLowAmmo();
        bool heavyPressure = dog.npc.combatPressure >= 0.55f;

        Shooter shooter = dog.npc.weapon != null ? dog.npc.weapon.shooter : null;
        float calmCoverMinDist = shooter != null ? (shooter.GetAiPersonalSpace() + 2.5f) : 6.5f;

        bool wantsCover = false;
        if (reloadingOrLow)
        {
            wantsCover = Random.value < reloadChance;
        }
        else if (heavyPressure)
        {
            wantsCover = Random.value < pressureChance;
        }
        else if (!emergencyOnly && dog.targeting.TargetDistance >= calmCoverMinDist)
        {
            wantsCover = Random.value < calmChance;
        }

        if (!wantsCover) return false;
        return TryEnterCover();
    }

    private bool TryEnterCover()
    {
        if (dog.coverMovement == null || dog.coverMovement.IsOnCoverCooldown)
            return false;

        if (!dog.coverMovement.HasAnyCover(dog.targeting.TargetPosition, dog.gameObject))
            return false;

        isThinking = false;
        thinkingDelay = 0f;
        ChangeState(AiEngageSubStateId.HoldCover);
        return true;
    }

    public void OnTargetOccluded(bool targetSprintedAway)
    {
        if (isStopped || dog.npc.isRelocating || currentId == AiEngageSubStateId.HoldCover)
            return;

        if (targetSprintedAway)
        {
            StartFlush();
            return;
        }

        if (dog.fireDirector != null && dog.fireDirector.IsSuppressing)
            return;

        TeamIdentifier myTeam = dog.targeting.MyTeam;
        bool allyPinning = myTeam != null
            && TeamBlackboard.IsPositionBeingPinned(myTeam.team, dog.targeting.TargetPosition, dog.targeting.GetInstanceID());

        // High-ambush defender profiles favor holding their room instead of charging out
        AiConfig cfg = dog.config;
        bool defensiveProfile = cfg != null && cfg.ambushChance >= 0.55f;
        float baseFlush = defensiveProfile ? 0.25f : 0.45f;
        float flushChance = allyPinning ? (defensiveProfile ? 0.60f : 0.82f) : baseFlush;

        if (Random.value < flushChance)
        {
            StartFlush();
        }
    }

    private void StartFlush()
    {
        isThinking = false;
        thinkingDelay = 0f;

        Shooter shooter = dog.npc.weapon != null ? dog.npc.weapon.shooter : null;
        float rushTriggerMax = shooter != null ? shooter.GetAiRushTriggerMaxDistance() : 10.5f;
        float rushStopDist = shooter != null ? shooter.GetAiRushStopDistance() : 4.5f;
        bool isCqbWeapon = shooter != null && shooter.GetAiPreferredRange() <= 9.5f;
        bool profileAllowsRush = dog.config == null || dog.config.rushWeight > 0.02f;

        float dist = dog.targeting.TargetDistance;
        float rushChance = isCqbWeapon ? 0.68f : 0.48f;

        if (profileAllowsRush && dist > rushStopDist + 1.0f && dist <= rushTriggerMax && Random.value < rushChance)
        {
            ChangeState(AiEngageSubStateId.AggressiveRush);
        }
        else
        {
            ChangeState(AiEngageSubStateId.WideFlank);
        }
    }

    public void ChangeState(AiEngageSubStateId newState)
    {
        currentState?.Exit(dog);
        currentId = newState;
        dog.debugSubState = newState.ToString();
        currentState = states[newState];
        currentState.Enter(dog);
    }

    private AiEngageSubStateId GetNextState()
    {
        Shooter shooter = dog.npc.weapon != null ? dog.npc.weapon.shooter : null;
        float rushStopDist = shooter != null ? shooter.GetAiRushStopDistance() : 4.5f;
        float rushTriggerMax = shooter != null ? shooter.GetAiRushTriggerMaxDistance() : 11.5f;
        float preferredRange = shooter != null ? shooter.GetAiPreferredRange() : 12.0f;
        bool isCqbWeapon = preferredRange <= 9.5f;

        AiConfig cfg = dog.config;
        bool profileAllowsRush = cfg == null || cfg.rushWeight > 0.02f;

        float targetDist = dog.targeting.TargetDistance;
        bool canRush = profileAllowsRush && targetDist > (rushStopDist + 1.0f) && targetDist <= rushTriggerMax;

        if (currentId == AiEngageSubStateId.HoldCover)
        {
            if (!dog.targeting.TargetInSight)
            {
                float hiddenRoll = Random.value;
                float rushBias = isCqbWeapon ? 0.60f : 0.45f;
                if (canRush && hiddenRoll < rushBias) return AiEngageSubStateId.AggressiveRush;
                if (hiddenRoll < 0.88f) return AiEngageSubStateId.WideFlank;
                return AiEngageSubStateId.Skirmish;
            }

            float pressure = dog.npc.combatPressure;
            float breakoutRoll = Random.value;

            if (pressure >= 0.55f)
            {
                if (breakoutRoll < 0.48f) return AiEngageSubStateId.PressureBreak;
                if (breakoutRoll < 0.74f) return AiEngageSubStateId.Skirmish;
                if (breakoutRoll < 0.90f) return AiEngageSubStateId.WideFlank;
                return canRush ? AiEngageSubStateId.AggressiveRush : AiEngageSubStateId.WideFlank;
            }
            else
            {
                if (breakoutRoll < 0.35f) return AiEngageSubStateId.Skirmish;
                if (breakoutRoll < 0.60f) return AiEngageSubStateId.WideFlank;
                if (breakoutRoll < 0.85f) return AiEngageSubStateId.PressureBreak;
                return canRush ? AiEngageSubStateId.AggressiveRush : AiEngageSubStateId.WideFlank;
            }
        }

        if (currentId != AiEngageSubStateId.Skirmish)
        {
            return AiEngageSubStateId.Skirmish;
        }

        // Profile-weighted open maneuver roll (CQB weapons lean harder into rushing)
        float wSkirmish = cfg != null ? cfg.skirmishWeight : 0.45f;
        float wFlank = cfg != null ? cfg.wideFlankWeight : 0.31f;
        float wRush = cfg != null ? cfg.rushWeight : 0.14f;
        float wBreak = cfg != null ? cfg.pressureBreakWeight : 0.10f;

        if (isCqbWeapon)
        {
            wSkirmish *= 0.85f;
            wRush *= 1.45f;
        }

        if (!canRush) wRush = 0f;

        float total = wSkirmish + wFlank + wRush + wBreak;
        if (total <= 0.0001f) return AiEngageSubStateId.Skirmish;

        float roll = Random.value * total;
        if (roll < wSkirmish) return AiEngageSubStateId.Skirmish;
        roll -= wSkirmish;
        if (roll < wFlank) return AiEngageSubStateId.WideFlank;
        roll -= wFlank;
        if (roll < wRush) return AiEngageSubStateId.AggressiveRush;

        return AiEngageSubStateId.PressureBreak;
    }

    private bool IsReloadingOrLowAmmo()
    {
        if (dog.npc.weapon == null || dog.npc.weapon.shooter == null) return false;
        FireModeState state = dog.npc.weapon.state;
        Shooter shooter = dog.npc.weapon.shooter;
        if (state.isReloading) return true;
        return shooter.magSize > 0 && (state.currAmmo / shooter.magSize) <= 0.25f;
    }

    private void OnTaskCompleteReceived()
    {
        if (isStopped) return;

        bool cameFromSprint = currentId != AiEngageSubStateId.Skirmish && currentId != AiEngageSubStateId.HoldCover;
        bool cameFromCompromisedCover = currentId == AiEngageSubStateId.HoldCover
            && dog.coverMovement != null
            && dog.coverMovement.WasCoverCompromised;

        PressureBreakJustEnded = (currentId == AiEngageSubStateId.PressureBreak);
        currentState?.Exit(dog);
        currentState = null;

        dog.npc.canMove = false;
        dog.debugSubState = "Thinking";
        isThinking = true;

        if (cameFromCompromisedCover)
        {
            thinkingDelay = Random.Range(0.05f, 0.18f);
        }
        else
        {
            thinkingDelay = cameFromSprint ? Random.Range(0.1f, 0.35f) : Random.Range(0.25f, 0.85f);
        }
    }

    public void Stop()
    {
        if (!isStopped)
        {
            dog.npc.OnTaskComplete -= OnTaskCompleteReceived;
            currentState?.Exit(dog);
            currentState = null;
            dog.npc.isRelocating = false;
            dog.debugSubState = "";
            isStopped = true;
        }
    }
}