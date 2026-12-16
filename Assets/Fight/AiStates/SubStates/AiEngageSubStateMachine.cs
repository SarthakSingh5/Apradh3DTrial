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

    public bool PressureBreakJustEnded { get; private set; }
    public void ClearPressureBreakFlag() => PressureBreakJustEnded = false;

    public AiEngageSubStateMachine(Dog dog)
    {
        this.dog = dog;
        states = new Dictionary<AiEngageSubStateId, AiEngageSubState>
        {
            { AiEngageSubStateId.Skirmish, new AiSkirmishSubState() },
            { AiEngageSubStateId.WideFlank, new AiWideFlankSubState() },
            { AiEngageSubStateId.AggressiveRush, new AiRushSubState() },
            { AiEngageSubStateId.PressureBreak, new AiPressureBreakSubState() }
        };

        dog.npc.OnTaskComplete += OnTaskCompleteReceived;
        isStopped = false;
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

        if (pressureBreakCooldown <= 0f
            && !dog.npc.isRelocating
            && currentId != AiEngageSubStateId.PressureBreak
            && dog.npc.combatPressure >= pressureTriggerThreshold)
        {
            isThinking = false;
            pressureBreakCooldown = Random.Range(4.5f, 7.5f);
            RollPressureThreshold();
            ChangeState(AiEngageSubStateId.PressureBreak);
            return;
        }

        if (isThinking)
        {
            thinkingDelay -= Time.deltaTime;
            if (thinkingDelay <= 0f)
            {
                isThinking = false;
                ChangeState(GetRandomState());
            }
            return;
        }

        currentState?.Update(dog);
    }

    public void ChangeState(AiEngageSubStateId newState)
    {
        currentState?.Exit(dog);
        currentId = newState;
        dog.debugSubState = newState.ToString();
        currentState = states[newState];
        currentState.Enter(dog);
    }

    private AiEngageSubStateId GetRandomState()
    {
        if (currentId != AiEngageSubStateId.Skirmish)
        {
            return AiEngageSubStateId.Skirmish;
        }

        float dist = dog.targeting.TargetDistance;
        float roll = Random.value;

        if (roll < 0.45f) return AiEngageSubStateId.Skirmish;
        if (roll < 0.76f) return AiEngageSubStateId.WideFlank;
        if (roll < 0.90f && dist > 5.5f) return AiEngageSubStateId.AggressiveRush;

        return AiEngageSubStateId.PressureBreak;
    }

    private void OnTaskCompleteReceived()
    {
        if (isStopped) return;

        bool cameFromSprint = currentId != AiEngageSubStateId.Skirmish;
        PressureBreakJustEnded = (currentId == AiEngageSubStateId.PressureBreak);
        currentState?.Exit(dog);
        currentState = null;

        dog.npc.canMove = false;
        dog.debugSubState = "Thinking";
        isThinking = true;
        thinkingDelay = cameFromSprint ? Random.Range(0.1f, 0.35f) : Random.Range(0.25f, 0.9f);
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