using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI; // Required for NavMesh logic

public class BattleMapSpawner : MonoBehaviour
{
    [Header("Spawn Configuration")]
    public GameObject baseNpcPrefab;
    public List<Transform> spawnPoints;

    [Header("Active Roster (Cards to Spawn)")]
    public List<GangsterCard> squadCards;

    void Start()
    {
        SpawnSquad();
    }

    public void SpawnSquad()
    {
        for (int i = 0; i < squadCards.Count; i++)
        {
            if (i >= spawnPoints.Count) 
            {
                Debug.LogWarning("Not enough spawn points for the squad!");
                break;
            }

            // 1. Get the sloppy, manual position placed by the designer
            Vector3 rawPosition = spawnPoints[i].position;
            Vector3 safePosition = rawPosition; // Fallback

            // 2. AAA SNAPPING LOGIC
            // Cast a 5-meter invisible sphere around the raw position to find the exact NavMesh floor
            NavMeshHit hit;
            if (NavMesh.SamplePosition(rawPosition, out hit, 5f, NavMesh.AllAreas))
            {
                // We found the exact mathematical floor
                safePosition = hit.position; 
            }
            else
            {
                Debug.LogError($"Spawn point {spawnPoints[i].name} is too far from a baked NavMesh!");
            }

            // 3. Spawn the NPC at the mathematically safe position
            GameObject spawnedNpc = Instantiate(baseNpcPrefab, safePosition, spawnPoints[i].rotation);

            // 4. Dress the NPC
            GangsterModularSetup setup = spawnedNpc.GetComponent<GangsterModularSetup>();
            if (setup != null)
            {
                setup.ApplyCard(squadCards[i]);
            }
        }
    }
}