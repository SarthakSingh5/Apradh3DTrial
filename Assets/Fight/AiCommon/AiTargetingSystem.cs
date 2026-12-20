using System.Collections.Generic;
using UnityEngine;

[ExecuteInEditMode]
public class AiTargetingSystem : MonoBehaviour
{
    [Header("Memory & Scoring")]
    public float memorySpan = 6.0f;
    public float sightGraceSeconds = 0.35f;
    public float distanceWeight = 1.0f;
    public float angleWeight = 1.0f;
    public float ageWeight = 1.0f;
    [Tooltip("Small bonus for current target to stop frame-to-frame target flipping.")]
    public float currentTargetStickiness = 0.25f;
    [Tooltip("Minimum time (seconds) to stay committed to a visible target before switching.")]
    public float targetLockDuration = 1.6f;
    [Tooltip("Score advantage required to break target lock early (e.g. heavy flank damage).")]
    public float lockBreakScoreMargin = 1.8f;

    [Header("Threat Tuning")]
    [Tooltip("Threat added when an enemy lands a direct hit on this NPC.")]
    public float directHitThreat = 2.2f;
    [Tooltip("Threat added per stray whiz or near-wall bullet impact.")]
    public float whizThreat = 0.4f;
    [Tooltip("Maximum threat stray whizzes can build (keeps missed rounds from tying with direct hits).")]
    public float whizThreatCap = 1.0f;

    [Header("Squad Blackboard")]
    public float calloutRadius = 25f;
    public float calloutShareInterval = 0.5f;
    [Tooltip("Revenge threat boost when a nearby ally is killed.")]
    public float allyDownRevengeThreat = 2.2f;

    [Header("Anti-Dogpile")]
    [Tooltip("Teammates allowed on one target before extra allies start preferring other enemies.")]
    public int maxAttackersPerTarget = 2;
    public float dogpilePenaltyPerExtraAttacker = 0.65f;

    public TeamIdentifier MyTeam => myTeam;
    public bool HasTarget => bestMemory != null && bestMemory.gameObject != null;
    public GameObject Target => bestMemory != null ? bestMemory.gameObject : null;
    public Vector3 TargetPosition => bestMemory != null ? bestMemory.lastKnownPosition : transform.position;
    public bool TargetInSight => bestMemory != null && bestMemory.SightAge <= sightGraceSeconds;

    public float TargetDistance => bestMemory != null
        ? Vector3.Distance(transform.position, bestMemory.lastKnownPosition)
        : float.MaxValue;

    private struct PendingCallout
    {
        public GameObject enemy;
        public Vector3 position;
        public float deliverTime;
        public float threatBonus;
        public bool forceThreatRefresh;
    }

    private readonly AiSensoryMemory memory = new AiSensoryMemory(32);
    private readonly GameObject[] spottedBuffer = new GameObject[16];
    private readonly List<PendingCallout> pendingCallouts = new List<PendingCallout>(8);

    private AiSensor sensor;
    private AiMemory bestMemory;
    private TeamIdentifier myTeam;
    private Npc ownerNpc;
    private GameObject selfRoot;
    private GameObject lastRegisteredTarget;
    private float nextCalloutShareTime;
    private float targetLockUntil;

    private void Awake()
    {
        sensor = GetComponent<AiSensor>();
        selfRoot = TeamBlackboard.ResolveCharacterRoot(transform);
        myTeam = TeamBlackboard.ResolveTeam(gameObject);
        ownerNpc = GetComponentInParent<Npc>();
    }

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        lastRegisteredTarget = null;
        targetLockUntil = 0f;
        TeamBlackboard.RegisterAgent(this);
        if (ownerNpc != null) ownerNpc.Died += OnOwnerDied;
    }

    private void OnDisable()
    {
        if (!Application.isPlaying) return;
        if (ownerNpc != null) ownerNpc.Died -= OnOwnerDied;
        lastRegisteredTarget = null;
        targetLockUntil = 0f;
        TeamBlackboard.UnregisterAgent(this);
    }

    private void OnOwnerDied()
    {
        TeamBlackboard.UnregisterAgent(this);
        bestMemory = null;
        lastRegisteredTarget = null;
        targetLockUntil = 0f;
        pendingCallouts.Clear();
    }

    private void Update()
    {
        if (!Application.isPlaying || sensor == null) return;
        if (ownerNpc != null && !ownerNpc.Alive) return;

        int spottedCount = memory.UpdateVisualSenses(sensor, myTeam, spottedBuffer);

        if (spottedCount > 0 && myTeam != null && Time.time >= nextCalloutShareTime)
        {
            nextCalloutShareTime = Time.time + calloutShareInterval;
            for (int i = 0; i < spottedCount; i++)
            {
                GameObject enemy = spottedBuffer[i];
                if (enemy != null)
                {
                    TeamBlackboard.ReportSighting(myTeam.team, this, enemy, enemy.transform.position, calloutRadius);
                }
            }
        }

        ProcessPendingCallouts();
        memory.DecayThreats(Time.deltaTime);
        memory.ForgetMemories(memorySpan);
        EvaluateScores();
    }

    public void ReceiveTeamCallout(GameObject enemy, Vector3 enemyPos)
    {
        QueueCallout(enemy, enemyPos, Random.Range(0.25f, 0.55f), threatBonus: 0.4f, forceThreatRefresh: false);
    }

    public void ReceiveAllyDownAlert(GameObject killer, Vector3 killerPos)
    {
        QueueCallout(killer, killerPos, Random.Range(0.10f, 0.25f), threatBonus: allyDownRevengeThreat, forceThreatRefresh: true);
    }

    private void QueueCallout(GameObject enemy, Vector3 enemyPos, float delay, float threatBonus, bool forceThreatRefresh)
    {
        if (enemy == null || (ownerNpc != null && !ownerNpc.Alive)) return;

        GameObject resolvedEnemy = TeamBlackboard.ResolveCharacterRoot(enemy.transform);
        if (resolvedEnemy == null || resolvedEnemy == selfRoot) return;

        if (myTeam != null)
        {
            TeamIdentifier enemyTeam = TeamBlackboard.ResolveTeam(resolvedEnemy);
            if (enemyTeam != null && enemyTeam.team == myTeam.team) return;
        }

        float deliverAt = Time.time + delay;

        for (int i = 0; i < pendingCallouts.Count; i++)
        {
            if (pendingCallouts[i].enemy == resolvedEnemy)
            {
                PendingCallout existing = pendingCallouts[i];
                pendingCallouts[i] = new PendingCallout
                {
                    enemy = resolvedEnemy,
                    position = enemyPos,
                    deliverTime = Mathf.Min(existing.deliverTime, deliverAt),
                    threatBonus = Mathf.Max(existing.threatBonus, threatBonus),
                    forceThreatRefresh = existing.forceThreatRefresh || forceThreatRefresh
                };
                return;
            }
        }

        if (pendingCallouts.Count < 8)
        {
            pendingCallouts.Add(new PendingCallout
            {
                enemy = resolvedEnemy,
                position = enemyPos,
                deliverTime = deliverAt,
                threatBonus = threatBonus,
                forceThreatRefresh = forceThreatRefresh
            });
        }
    }

    private void ProcessPendingCallouts()
    {
        for (int i = pendingCallouts.Count - 1; i >= 0; i--)
        {
            if (Time.time < pendingCallouts[i].deliverTime) continue;

            PendingCallout callout = pendingCallouts[i];
            pendingCallouts.RemoveAt(i);

            if (callout.enemy == null) continue;
            if (callout.enemy.TryGetComponent(out Npc enemyNpc) && !enemyNpc.Alive) continue;

            AiMemory existing = memory.FetchMemory(callout.enemy);
            if (existing.SightAge > 0.5f)
            {
                memory.RefreshMemory(gameObject, callout.enemy, callout.position, isDirectSight: false, addThreat: callout.threatBonus);
            }
            else if (callout.forceThreatRefresh)
            {
                // Already seeing this killer -> apply revenge aggro snap without overwriting fresh sight data
                existing.threatBonus = Mathf.Min(existing.threatBonus + callout.threatBonus, 3.0f);
            }
        }
    }

    public void NotifySound(Vector3 soundPos, GameObject sourceObj)
    {
        if (sourceObj == null || (ownerNpc != null && !ownerNpc.Alive)) return;

        GameObject resolvedSource = TeamBlackboard.ResolveCharacterRoot(sourceObj.transform);
        if (resolvedSource == null || resolvedSource == selfRoot) return;

        if (myTeam != null)
        {
            TeamIdentifier sourceTeam = TeamBlackboard.ResolveTeam(resolvedSource);
            if (sourceTeam != null && sourceTeam.team == myTeam.team) return;
        }

        AiMemory existing = memory.FetchMemory(resolvedSource);
        if (existing.SightAge > 0.5f)
        {
            memory.RefreshMemory(gameObject, resolvedSource, soundPos, isDirectSight: false, addThreat: 0.6f);
        }
    }

    public void NotifyDamage(GameObject attackerObj, Vector3 threatOrigin, bool isDirectHit = true)
    {
        if (attackerObj == null || (ownerNpc != null && !ownerNpc.Alive)) return;

        GameObject resolvedAttacker = TeamBlackboard.ResolveCharacterRoot(attackerObj.transform);
        if (resolvedAttacker == null || resolvedAttacker == selfRoot) return;

        if (myTeam != null)
        {
            TeamIdentifier attackerTeam = TeamBlackboard.ResolveTeam(resolvedAttacker);
            if (attackerTeam != null && attackerTeam.team == myTeam.team) return;
        }

        AiMemory existing = memory.FetchMemory(resolvedAttacker);
        float threatToAdd = isDirectHit
            ? directHitThreat
            : Mathf.Max(0f, Mathf.Min(whizThreat, whizThreatCap - existing.threatBonus));

        bool shouldShareCallout = isDirectHit || existing.Age > 1.0f;
        Vector3 knownPos = resolvedAttacker.transform.position;
        memory.RefreshMemory(gameObject, resolvedAttacker, knownPos, isDirectSight: false, addThreat: threatToAdd);

        if (myTeam != null && shouldShareCallout)
        {
            TeamBlackboard.ReportSighting(myTeam.team, this, resolvedAttacker, knownPos, calloutRadius * 0.75f);
        }
    }

    private void EvaluateScores()
    {
        AiMemory previousBest = bestMemory;
        AiMemory previousStillValid = null;
        AiMemory highestMemory = null;
        int myAgentId = GetInstanceID();

        for (int i = 0; i < memory.memories.Count; i++)
        {
            AiMemory mem = memory.memories[i];
            if (mem.gameObject == null) continue;

            mem.direction = mem.lastKnownPosition - transform.position;
            mem.distance = mem.direction.magnitude;
            mem.angle = Vector3.Angle(transform.forward, mem.direction);

            mem.score = CalculateScore(mem, previousBest, myAgentId);

            if (mem == previousBest)
            {
                previousStillValid = mem;
            }

            if (highestMemory == null || mem.score > highestMemory.score)
            {
                highestMemory = mem;
            }
        }

        // Target-switch lock: commit for a full burst while target stays visible, unless a major threat overrides
        if (previousStillValid != null
            && highestMemory != null
            && highestMemory != previousStillValid
            && Time.time < targetLockUntil
            && previousStillValid.SightAge <= sightGraceSeconds
            && (highestMemory.score - previousStillValid.score) < lockBreakScoreMargin)
        {
            bestMemory = previousStillValid;
        }
        else
        {
            bestMemory = highestMemory;
        }

        GameObject newTarget = bestMemory != null ? bestMemory.gameObject : null;
        if (newTarget != lastRegisteredTarget)
        {
            lastRegisteredTarget = newTarget;
            targetLockUntil = newTarget != null
                ? Time.time + Random.Range(targetLockDuration * 0.85f, targetLockDuration * 1.15f)
                : 0f;

            if (myTeam != null)
            {
                TeamBlackboard.SetAgentTarget(myTeam.team, myAgentId, newTarget);
            }
        }
    }

    private float Normalize(float value, float maxValue)
    {
        return Mathf.Clamp01(1.0f - (value / Mathf.Max(0.01f, maxValue)));
    }

    private float CalculateScore(AiMemory mem, AiMemory previousBest, int myAgentId)
    {
        float distanceScore = Normalize(mem.distance, sensor.distance) * distanceWeight;
        float angleScore = Normalize(mem.angle, 180f) * angleWeight;
        float ageScore = Normalize(mem.Age, memorySpan) * ageWeight;
        float sightBonus = mem.SightAge <= sightGraceSeconds ? 1.0f : 0f;
        float stickyBonus = (mem == previousBest) ? currentTargetStickiness : 0f;

        float dogpilePenalty = 0f;
        if (myTeam != null && maxAttackersPerTarget > 0)
        {
            int otherAttackers = TeamBlackboard.GetOtherAttackerCount(myTeam.team, mem.gameObject, myAgentId);
            if (otherAttackers >= maxAttackersPerTarget)
            {
                dogpilePenalty = (otherAttackers - maxAttackersPerTarget + 1) * dogpilePenaltyPerExtraAttacker;
            }
        }

        return distanceScore + angleScore + ageScore + sightBonus + stickyBonus + mem.threatBonus - dogpilePenalty;
    }

    private void OnDrawGizmos()
    {
        if (!Application.isPlaying || memory.memories.Count == 0) return;

        float maxScore = 0.01f;
        for (int i = 0; i < memory.memories.Count; i++)
        {
            maxScore = Mathf.Max(maxScore, memory.memories[i].score);
        }

        for (int i = 0; i < memory.memories.Count; i++)
        {
            AiMemory mem = memory.memories[i];
            Color color = (mem == bestMemory) ? Color.yellow : Color.red;
            color.a = Mathf.Clamp01(mem.score / maxScore);
            Gizmos.color = color;
            Gizmos.DrawSphere(mem.lastKnownPosition, 0.2f);
        }
    }
}