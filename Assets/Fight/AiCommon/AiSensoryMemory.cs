using System.Collections.Generic;
using UnityEngine;

public class AiMemory
{
    public float Age => Time.time - lastSeen;
    public float SightAge => Time.time - lastDirectSightTime;

    public GameObject gameObject;
    public Npc npcRef;
    public Vector3 lastKnownPosition;
    public Vector3 direction;
    public float distance;
    public float angle;
    public float lastSeen;
    public float lastDirectSightTime = -999f;
    public float threatBonus;
    public float score;
}

public class AiSensoryMemory
{
    public readonly List<AiMemory> memories = new List<AiMemory>(16);
    private readonly GameObject[] enemies;

    public AiSensoryMemory(int maxEnemies)
    {
        enemies = new GameObject[maxEnemies];
    }

    public int UpdateVisualSenses(AiSensor sensor, TeamIdentifier myTeam, GameObject[] newlySpottedBuffer)
    {
        int count = sensor.FilterEnemies(enemies, myTeam);
        int reportedCount = 0;

        for (int i = 0; i < count; ++i)
        {
            GameObject target = enemies[i];
            if (target == null) continue;

            RefreshMemory(sensor.gameObject, target, target.transform.position, isDirectSight: true);

            if (newlySpottedBuffer != null && reportedCount < newlySpottedBuffer.Length)
            {
                newlySpottedBuffer[reportedCount++] = target;
            }
        }

        return reportedCount;
    }

    public AiMemory RefreshMemory(GameObject self, GameObject target, Vector3 position, bool isDirectSight, float addThreat = 0f)
    {
        AiMemory mem = FetchMemory(target);
        mem.gameObject = target;
        if (mem.npcRef == null && target != null)
        {
            target.TryGetComponent(out mem.npcRef);
        }

        mem.lastKnownPosition = position;
        mem.direction = position - self.transform.position;
        mem.distance = mem.direction.magnitude;
        mem.angle = Vector3.Angle(self.transform.forward, mem.direction);
        mem.lastSeen = Time.time;

        if (isDirectSight)
        {
            mem.lastDirectSightTime = Time.time;
        }

        if (addThreat > 0f)
        {
            mem.threatBonus = Mathf.Min(mem.threatBonus + addThreat, 3.0f);
        }

        return mem;
    }

    public AiMemory FetchMemory(GameObject target)
    {
        for (int i = 0; i < memories.Count; i++)
        {
            if (memories[i].gameObject == target)
            {
                return memories[i];
            }
        }

        AiMemory mem = new AiMemory { gameObject = target };
        memories.Add(mem);
        return mem;
    }

    public void DecayThreats(float deltaTime)
    {
        for (int i = 0; i < memories.Count; i++)
        {
            if (memories[i].threatBonus > 0f)
            {
                memories[i].threatBonus = Mathf.Max(0f, memories[i].threatBonus - deltaTime * 0.6f);
            }
        }
    }

    public void ForgetMemories(float olderThan)
    {
        for (int i = memories.Count - 1; i >= 0; i--)
        {
            AiMemory m = memories[i];
            bool dead = m.npcRef != null && !m.npcRef.Alive;
            if (m.gameObject == null || dead || m.Age > olderThan)
            {
                memories.RemoveAt(i);
            }
        }
    }
}