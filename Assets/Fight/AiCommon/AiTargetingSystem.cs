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

    [Header("Squad Blackboard")]
    public float calloutRadius = 25f;
    public float calloutShareInterval = 0.5f;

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
    }

    private readonly AiSensoryMemory memory = new AiSensoryMemory(32);
    private readonly GameObject[] spottedBuffer = new GameObject[16];
    private readonly List<PendingCallout> pendingCallouts = new List<PendingCallout>(8);

    private AiSensor sensor;
    private AiMemory bestMemory;
    private TeamIdentifier myTeam;
    private Npc ownerNpc;
    private GameObject selfRoot;
    private float nextCalloutShareTime;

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
        TeamBlackboard.RegisterAgent(this);
        if (ownerNpc != null) ownerNpc.Died += OnOwnerDied;
    }

    private void OnDisable()
    {
        if (!Application.isPlaying) return;
        if (ownerNpc != null) ownerNpc.Died -= OnOwnerDied;
        TeamBlackboard.UnregisterAgent(this);
    }

    private void OnOwnerDied()
    {
        TeamBlackboard.UnregisterAgent(this);
        bestMemory = null;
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
        if (enemy == null || (ownerNpc != null && !ownerNpc.Alive)) return;

        GameObject resolvedEnemy = TeamBlackboard.ResolveCharacterRoot(enemy.transform);
        if (resolvedEnemy == null || resolvedEnemy == selfRoot) return;

        float deliverAt = Time.time + Random.Range(0.25f, 0.55f);

        for (int i = 0; i < pendingCallouts.Count; i++)
        {
            if (pendingCallouts[i].enemy == resolvedEnemy)
            {
                pendingCallouts[i] = new PendingCallout
                {
                    enemy = resolvedEnemy,
                    position = enemyPos,
                    deliverTime = Mathf.Min(pendingCallouts[i].deliverTime, deliverAt)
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
                deliverTime = deliverAt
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
                memory.RefreshMemory(gameObject, callout.enemy, callout.position, isDirectSight: false, addThreat: 0.4f);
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

    public void NotifyDamage(GameObject attackerObj, Vector3 threatOrigin)
    {
        if (attackerObj == null || (ownerNpc != null && !ownerNpc.Alive)) return;

        GameObject resolvedAttacker = TeamBlackboard.ResolveCharacterRoot(attackerObj.transform);
        if (resolvedAttacker == null || resolvedAttacker == selfRoot) return;

        if (myTeam != null)
        {
            TeamIdentifier attackerTeam = TeamBlackboard.ResolveTeam(resolvedAttacker);
            if (attackerTeam != null && attackerTeam.team == myTeam.team) return;
        }

        Vector3 knownPos = resolvedAttacker.transform.position;
        memory.RefreshMemory(gameObject, resolvedAttacker, knownPos, isDirectSight: false, addThreat: 2.5f);

        if (myTeam != null)
        {
            TeamBlackboard.ReportSighting(myTeam.team, this, resolvedAttacker, knownPos, calloutRadius * 0.75f);
        }
    }

    private void EvaluateScores()
    {
        bestMemory = null;
        for (int i = 0; i < memory.memories.Count; i++)
        {
            AiMemory mem = memory.memories[i];
            if (mem.gameObject == null) continue;

            mem.direction = mem.lastKnownPosition - transform.position;
            mem.distance = mem.direction.magnitude;
            mem.angle = Vector3.Angle(transform.forward, mem.direction);

            mem.score = CalculateScore(mem);
            if (bestMemory == null || mem.score > bestMemory.score)
            {
                bestMemory = mem;
            }
        }
    }

    private float Normalize(float value, float maxValue)
    {
        return Mathf.Clamp01(1.0f - (value / Mathf.Max(0.01f, maxValue)));
    }

    private float CalculateScore(AiMemory mem)
    {
        float distanceScore = Normalize(mem.distance, sensor.distance) * distanceWeight;
        float angleScore = Normalize(mem.angle, 180f) * angleWeight;
        float ageScore = Normalize(mem.Age, memorySpan) * ageWeight;
        float sightBonus = mem.SightAge <= sightGraceSeconds ? 1.0f : 0f;

        return distanceScore + angleScore + ageScore + sightBonus + mem.threatBonus;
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