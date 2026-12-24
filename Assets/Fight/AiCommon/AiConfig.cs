using UnityEngine;

[CreateAssetMenu(fileName = "NewAiProfile", menuName = "Apradh/AI Battle Profile")]
public class AiConfig : ScriptableObject
{
    [Header("Movement & Legacy Defaults")]
    public float maxTime = 1.0f;
    public float maxDistance = 1.0f;
    public float dieForce = 10.0f;
    public float maxSightDistance = 25.0f;
    public float findWeaponSpeed = 5.0f;
    public float findTargetSpeed = 5.0f;
    public float walkSpeed = 3.5f;
    public float runSpeed = 7.0f;

    [Header("Legacy Attack State")]
    public float attackSpeed = 3.0f;
    public float attackStoppingDistance = 5.0f;
    public float attackCloseRange = 7.0f;

    [Header("Cover Doctrine")]
    [Range(0.1f, 1.0f)] public float maxCoverTeamRatio = 0.50f;
    [Range(0f, 1f)] public float calmCoverChance = 0.18f;
    [Range(0f, 1f)] public float pressureCoverChance = 0.50f;
    [Range(0f, 1f)] public float reloadCoverChance = 0.85f;
    public float coverStayMin = 7.5f;
    public float coverStayMax = 13.0f;
    public float coverCooldownMin = 5.5f;
    public float coverCooldownMax = 9.5f;

    [Header("Leapfrog & Breakouts")]
    [Range(0f, 1f)] public float compromisedLeapfrogCalm = 0.45f;
    [Range(0f, 1f)] public float compromisedLeapfrogPressured = 0.65f;
    [Range(0f, 1f)] public float dryPeekLeapfrogChance = 0.40f;
    [Range(0f, 1f)] public float patienceLeapfrogChance = 0.45f;
    [Range(0f, 1f)] public float offensiveLeapfrogChance = 0.50f;
    public int maxLeapfrogsPerVisit = 1;

    [Header("Open Maneuver Weights")]
    [Min(0f)] public float skirmishWeight = 0.45f;
    [Min(0f)] public float wideFlankWeight = 0.31f;
    [Min(0f)] public float rushWeight = 0.14f;
    [Min(0f)] public float pressureBreakWeight = 0.10f;

    [Header("Occlusion, Suppression & Pursuit")]
    [Range(0f, 1f)] public float suppressChance = 0.55f;
    [Range(0f, 1f)] public float ambushChance = 0.30f;
    [Range(0f, 1f)] public float aggressiveSprintInvestigateChance = 0.60f;
    [Range(0f, 1f)] public float combatJogInvestigateChance = 0.25f;
}