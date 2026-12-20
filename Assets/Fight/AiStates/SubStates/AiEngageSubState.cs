using UnityEngine;

public enum AiEngageSubStateId
{
    Skirmish,
    HoldCover,
    WideFlank,
    AggressiveRush,
    PressureBreak
} 

public interface AiEngageSubState
{
    void Enter(Dog dog);
    void Update(Dog dog);
    void Exit(Dog dog);
}