#region previous logic
// using System.Collections;
// using UnityEngine;
// using UnityEngine.AI;
// using System.Collections.Generic;

// public class AiCoverMovement : MonoBehaviour
// {
//     public LayerMask HidableLayers;
//     public EnemyLineOfSightChecker LineOfSightChecker;

//     [Range(-1, 1)]
//     [Tooltip("Lower is a better hiding spot")]
//     public float HideSensitivity = 0;

//     [Range(1, 10)]
//     public float MinTargetDistance = 5f;

//     [Range(0, 5f)]
//     public float MinObstacleHeight = 1.25f;

//     [Range(0, 5f)]
//     public float Updatefrequency = 5f; // seconds
//     [Range(5f, 50f)]
//     public float MaxTargetDistance = 15f; // if target moves beyond this, stop hiding

//     private Coroutine peekCoroutine = null;
//     private Coroutine movementCoroutine = null;
//     private Collider[] Colliders = new Collider[10]; // more is less performant, but more options

//     [Header("Peeking Settings")]
//     public float PeekOffsetDistance = 1f;
//     public float TimeBetweenPeeks = 3f;
//     public float PeekDuration = 1f;

//     private Vector3 lastHidePosition;
//     public bool isPeeking = false;


//     public void StartHiding(Dog dog)
//     {
//         StopHiding(dog);
//         movementCoroutine = StartCoroutine(Hide(dog));
//         peekCoroutine = StartCoroutine(PeekAtTargetRoutine(dog));

//     }


//     public void StopHiding(Dog dog)
//     {
//         if (movementCoroutine != null)
//         {
//             StopCoroutine(movementCoroutine);
//             movementCoroutine = null;
//         }
//         if (peekCoroutine != null)
//         {
//             StopCoroutine(peekCoroutine);
//             peekCoroutine = null;
//         }
//         isPeeking = false;
//         dog.npc.inCover = false;

//     }

//     public bool HasAnyCover(Vector3 TargetPosition)
//     {
//         int hits = Physics.OverlapSphereNonAlloc(transform.position, LineOfSightChecker.Collider.radius, Colliders, HidableLayers);

//         int validHits = 0;

//         for (int i = 0; i < hits; i++)
//         {
//             if (Vector3.Distance(Colliders[i].transform.position, TargetPosition) >= MinTargetDistance &&
//                 Colliders[i].bounds.size.y >= MinObstacleHeight)
//             {
//                 validHits++;
//             }
//         }

//         return validHits > 0;
//     }


//     private IEnumerator Hide(Dog dog)
//     {
//         if (peekCoroutine != null)
//         {
//             StopCoroutine(peekCoroutine);
//             peekCoroutine = null;
//         }
//         WaitForSeconds Wait = new WaitForSeconds(Updatefrequency);


//         while (true)
//         {
//             Vector3 TargetPosition = dog.targeting.TargetPosition;
//             for (int i = 0; i < Colliders.Length; i++)
//             {
//                 Colliders[i] = null;
//             }

//             int hits = Physics.OverlapSphereNonAlloc(dog.transform.position, LineOfSightChecker.Collider.radius, Colliders, HidableLayers);

//             int hitReduction = 0;
//             for (int i = 0; i < hits; i++)
//             {
//                 if (Vector3.Distance(Colliders[i].transform.position, TargetPosition) < MinTargetDistance || Colliders[i].bounds.size.y < MinObstacleHeight)
//                 {
//                     Colliders[i] = null;
//                     hitReduction++;
//                 }
//             }

//             hits -= hitReduction;

//             System.Array.Sort(Colliders, ColliderArraySortComparer);

//             for (int i = 0; i < hits; i++)
//             {
//                 if (Colliders[i].bounds.size.y >= 3)
//                 {
//                     List<Vector3> candidatePoints = GenerateCoverPoints(Colliders[i]);

//                     foreach (var point in candidatePoints)
//                     {
//                         if (NavMesh.SamplePosition(point, out NavMeshHit hit, 5f, dog.agent.areaMask))
//                         {
//                             if (!NavMesh.FindClosestEdge(hit.position, out hit, dog.agent.areaMask))
//                             {
//                                 Debug.LogError($"Unable to find edge close to (hit.position)");
//                             }
//                             // Vector3 rotated = Quaternion.Euler(0, -90, 0) * hit.normal;
//                             // Vector3 a = hit.normal.normalized;
//                             // Vector3 b = (TargetPosition - hit.position).normalized;

//                             // float sinTheta = Vector3.Cross(a, b).magnitude;
//                             // float cosTheta = Vector3.Dot(a, b);
//                             // float tanTheta = sinTheta / cosTheta;
//                             if (Vector3.Dot(hit.normal, (TargetPosition - hit.position).normalized) < HideSensitivity)
//                             {

//                                 dog.npc.inCover = false;
//                                 lastHidePosition = hit.position;



//                                 dog.npc.SetDestination?.Invoke(lastHidePosition);

//                                 yield return new WaitUntil(() =>!dog.agent.pathPending && dog.agent.remainingDistance < 0.2f);

//                                 dog.npc.SetAim(false);
//                                 dog.npc.inCover = true;
//                                 Vector3 pos = dog.transform.position;
//                                 pos += hit.normal * 1000.0f;
//                                 pos += Vector3.up * 1.5f;
//                                 dog.npc.LookAt(pos);

//                                 break;

//                             }
//                         }
//                         else
//                         {
//                             Debug.LogError($"Unable to find NavMesh near object (Colliders[{i}].name) at {Colliders[i].transform.position}");
//                         }
//                     }
//                 }
//                 else
//                 {
//                     if (NavMesh.SamplePosition(Colliders[i].transform.position, out NavMeshHit hit1, 20f, dog.agent.areaMask))
//                     {
//                         if (!NavMesh.FindClosestEdge(hit1.position, out hit1, dog.agent.areaMask))
//                         {
//                             Debug.LogError($"Unable to find edge close to {hit1.position}");
//                         }

//                         if (Vector3.Dot(hit1.normal, (TargetPosition - hit1.position).normalized) < HideSensitivity)
//                         {
//                             dog.npc.SetDestination?.Invoke(hit1.position);
//                             break;
//                         }
//                         else
//                         {
//                             if (NavMesh.SamplePosition(Colliders[i].transform.position - (TargetPosition - hit1.position).normalized * 2, out NavMeshHit hit2, 20f, dog.agent.areaMask))
//                             {
//                                 if (!NavMesh.FindClosestEdge(hit2.position, out hit2, dog.agent.areaMask))
//                                 {
//                                     Debug.LogError($"Unable to find edge close to {hit2.position} (second attempt)");
//                                 }

//                                 if (Vector3.Dot(hit2.normal, (TargetPosition - hit2.position).normalized) < HideSensitivity)
//                                 {
//                                     dog.npc.SetDestination?.Invoke(hit2.position);
//                                     break;
//                                 }
//                             }
//                         }
//                     }
//                     else
//                     {
//                         Debug.LogError($"Unable to find NavMesh near object {Colliders[i].name} at {Colliders[i].transform.position}");
//                     }

//                 }

//             }
//             yield return Wait;

//         }
//     }

//     private int ColliderArraySortComparer(Collider A, Collider B)
//     {
//         if (A == null && B != null)
//         {
//             return 1;
//         }
//         else if (A != null && B == null)
//         {
//             return -1;
//         }
//         else if (A == null && B == null)
//         {
//             return 0;
//         }
//         else
//         {
//             return Vector3.Distance(transform.position, A.transform.position).CompareTo(Vector3.Distance(transform.position, B.transform.position));
//         }
//     }

//     List<Vector3> GenerateCoverPoints(Collider collider)
//     {
//         List<Vector3> points = new List<Vector3>();
//         Bounds bounds = collider.bounds;
//         Vector3 center = bounds.center;
//         Vector3 extents = bounds.extents;

//         float inset = 0.2f; // distance to move inward from the actual corner

//         // X and Z directions
//         float x = extents.x;
//         float z = extents.z;

//         // 8 face-near-corner points (slightly inward from corners)
//         points.Add(center + new Vector3(-x + inset, 0, z)); // front-left (inward on x)
//         points.Add(center + new Vector3(-x, 0, z - inset)); // front-left (inward on z)

//         points.Add(center + new Vector3(x - inset, 0, z)); // front-right
//         points.Add(center + new Vector3(x, 0, z - inset)); // front-right

//         points.Add(center + new Vector3(-x + inset, 0, -z)); // back-left
//         points.Add(center + new Vector3(-x, 0, -z + inset)); // back-left

//         points.Add(center + new Vector3(x - inset, 0, -z)); // back-right
//         points.Add(center + new Vector3(x, 0, -z + inset)); // back-right

//         return points;
//     }


//     private IEnumerator PeekAtTargetRoutine(Dog dog)
//     {
//         WaitForSeconds waitBetweenPeeks = new WaitForSeconds(TimeBetweenPeeks);
//         WaitForSeconds peekDuration = new WaitForSeconds(PeekDuration);

//         while (true)
//         {
//             Vector3 TargetPosition = dog.targeting.TargetPosition;

//             // Wait until agent is in cover and not moving
//             if (dog.agent.pathPending || Vector3.Distance(transform.position, lastHidePosition) > 0.5f)
//             {
//                 yield return null;
//                 continue;
//             }

//             // Ensure no peeking if state is about to change
//             if (!dog.npc.inCover)
//             {
//                 yield return null;
//                 continue;
//             }


//             Vector3 directionToTarget = (TargetPosition - lastHidePosition).normalized;
//             Vector3 peekPosition = lastHidePosition + directionToTarget * PeekOffsetDistance;

//             if (NavMesh.SamplePosition(peekPosition, out NavMeshHit peekHit, 2f, dog.agent.areaMask))
//             {
//                 dog.npc.SetDestination?.Invoke(peekHit.position);
//                 yield return new WaitUntil(() => !dog.agent.pathPending && dog.agent.remainingDistance <= 0.2f);
//                 isPeeking = true;

//                 // Ensure agent stays at peek position for the full duration
//                 yield return peekDuration;
//                 isPeeking = false;

//                 // Return to cover position
//                 dog.npc.SetDestination?.Invoke(lastHidePosition);
//                 yield return new WaitUntil(() => !dog.agent.pathPending && dog.agent.remainingDistance <= 0.2f);
//             }
//             else
//             {
//                 Debug.LogWarning($"No valid NavMesh position for peek at {peekPosition}");
//             }

//             // Wait before next peek
//             yield return waitBetweenPeeks;
//         }
//     }

// }

#endregion








using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class AiCoverMovement : MonoBehaviour
{
    public LayerMask HidableLayers;

    [Range(1, 10)]
    public float MinTargetDistance = 5f;

    [Range(-1, 1)]
    [Tooltip("Requires the target to be on the opposite side of the wall. Lower = stricter.")]
    public float HideSensitivity = -0.6f;

    [Header("Anti-Magnetism & Search Budget")]
    public float MaxCoverSearchDistance = 12f;
    public int MaxDryPeeksBeforeLeaving = 2;

    [Header("Utility Scoring & Fallback Leapfrog Defaults (Overridden by AiConfig)")]
    [Tooltip("Verifies only the #1/#2 pure-math winners with cheap Linecasts before sprinting (only when target is in sight).")]
    public bool VerifyTopCandidatesWithLinecast = true;
    [Range(0f, 1f)] public float CompromisedLeapfrogChanceCalm = 0.45f;
    [Range(0f, 1f)] public float CompromisedLeapfrogChanceHighPressure = 0.65f;
    [Range(0f, 1f)] public float DryPeekLeapfrogChance = 0.40f;
    [Range(0f, 1f)] public float PatienceLeapfrogChance = 0.45f;
    [Range(0f, 1f)] public float OffensiveLeapfrogChance = 0.50f;
    public int MaxLeapfrogsPerVisit = 1;
    public float AllyCoverSpreadRadius = 4.0f;

    [Header("Peeking Settings")]
    public float PeekOffsetDistance = 1f;
    public float TimeBetweenPeeks = 3f;
    public float PeekDuration = 3f;

    [Header("Tactical Memory")]
    public float BlacklistResetDistance = 4.0f;

    [Header("Stuck Protection")]
    public float MoveToCoverTimeout = 6.0f;
    public float PeekMoveTimeout = 2.5f;

    private Coroutine peekCoroutine = null;
    private Coroutine movementCoroutine = null;
    private Collider[] Colliders = new Collider[200];
    private readonly Vector3[] occupiedCoverPositions = new Vector3[32];

    private Vector3 safeHidePosition;
    public bool isPeeking = false;
    private CoverSpline currentCover;
    public bool failedToFindCover = false;
    public bool WasCoverCompromised { get; private set; }

    private Dictionary<CoverSpline, Vector3> blacklistedCovers = new Dictionary<CoverSpline, Vector3>();

    // Shared static caches across all NPCs (avoids repeated height raycasts + frame-budgeted searches)
    private static readonly Dictionary<CoverSpline, bool> cachedLowCoverMap = new Dictionary<CoverSpline, bool>(128);
    private static int lastSearchFrame = -1;
    private static int searchesThisFrame = 0;
    private const int MaxCoverSearchesPerFrame = 2;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticCaches()
    {
        cachedLowCoverMap.Clear();
        lastSearchFrame = -1;
        searchesThisFrame = 0;
    }

    [Tooltip("Layers that block bullets/vision (e.g., Default, Environment, Obstacles)")]
    public LayerMask VisionBlockingLayers;

    [Header("Flank Reaction")]
    [Tooltip("How often (seconds) to check if our current cover has been flanked.")]
    public float FlankCheckInterval = 0.4f;
    [Range(-1, 1)]
    [Tooltip("Keep slightly higher than HideSensitivity (e.g. -0.2 vs -0.6) so minor strafing doesn't cause jitter.")]
    public float FlankBreakSensitivity = -0.2f;

    [Header("Low Cover Settings")]
    public float HighCoverCheckHeight = 1.4f;
    public float CoverProbeDistance = 2.0f;
    public float LowCoverStandingEyeHeight = 1.5f;
    [Range(0.5f, 0.95f)] public float MinPostureToShoot = 0.75f;

    private bool isCurrentCoverLow = false;
    private bool isRisingToPeek = false;
    private bool forceReevaluateCover = false;
    private bool preferLeapfrogNext = false;
    private bool preferAdvanceNext = false;
    private bool sawTargetDuringCurrentPeek = false;
    private int consecutiveDryPeeks = 0;
    private int leapfrogsUsed = 0;
    private float coverCooldownUntil = 0f;

    private Dog myDog;
    private AiFireDirector fireDirector;

    public bool IsOnCoverCooldown => Time.time < coverCooldownUntil;

    private int GetMaxLeapfrogs(Dog dog) =>
        (dog != null && dog.config != null) ? dog.config.maxLeapfrogsPerVisit : MaxLeapfrogsPerVisit;

    private float GetCompromisedLeapfrogChance(Dog dog, bool highPressure)
    {
        if (dog != null && dog.config != null)
        {
            return highPressure ? dog.config.compromisedLeapfrogPressured : dog.config.compromisedLeapfrogCalm;
        }
        return highPressure ? CompromisedLeapfrogChanceHighPressure : CompromisedLeapfrogChanceCalm;
    }

    private float GetDryPeekLeapfrogChance(Dog dog) =>
        (dog != null && dog.config != null) ? dog.config.dryPeekLeapfrogChance : DryPeekLeapfrogChance;

    private float GetPatienceLeapfrogChance(Dog dog) =>
        (dog != null && dog.config != null) ? dog.config.patienceLeapfrogChance : PatienceLeapfrogChance;

    private float GetOffensiveLeapfrogChance(Dog dog) =>
        (dog != null && dog.config != null) ? dog.config.offensiveLeapfrogChance : OffensiveLeapfrogChance;

    public void StartCoverCooldown(float minSeconds = 5.5f, float maxSeconds = 9.5f)
    {
        coverCooldownUntil = Time.time + Random.Range(minSeconds, Mathf.Max(minSeconds, maxSeconds));
    }

    public void StartHiding(Dog dog)
    {
        myDog = dog;
        fireDirector = dog.GetComponent<AiFireDirector>() ?? GetComponent<AiFireDirector>();

        StopHiding(dog);

        failedToFindCover = false;
        WasCoverCompromised = false;
        consecutiveDryPeeks = 0;
        leapfrogsUsed = 0;
        preferLeapfrogNext = false;
        preferAdvanceNext = false;
        dog.npc.canMove = true;
        dog.agent.isStopped = false;
        dog.agent.updateRotation = false;

        movementCoroutine = StartCoroutine(Hide(dog));
        peekCoroutine = StartCoroutine(PeekAtTargetRoutine(dog));
    }

    public void StopHiding(Dog dog)
    {
        if (movementCoroutine != null) StopCoroutine(movementCoroutine);
        if (peekCoroutine != null) StopCoroutine(peekCoroutine);

        movementCoroutine = null;
        peekCoroutine = null;
        isPeeking = false;
        isRisingToPeek = false;
        isCurrentCoverLow = false;
        forceReevaluateCover = false;
        preferLeapfrogNext = false;
        preferAdvanceNext = false;
        WasCoverCompromised = false;
        dog.npc.inCover = false;
        dog.npc.isCrouching = false;
        dog.npc.isRelocating = false;

        if (dog.npc.currentAimMode == AimMode.ForceLower)
        {
            dog.npc.currentAimMode = AimMode.AutoCombat;
        }

        if (currentCover != null && currentCover.Occupant == dog.gameObject)
        {
            currentCover.Occupant = null;
        }

        currentCover = null;
    }

    // Called by AiHoldCoverSubState when the cover stay timer expires: rolls leapfrog vs open breakout
    public bool TryTriggerPatienceLeapfrog(Dog dog)
    {
        if (currentCover == null || isPeeking || isRisingToPeek || leapfrogsUsed >= GetMaxLeapfrogs(dog))
        {
            return false;
        }

        if (Random.value >= GetPatienceLeapfrogChance(dog))
        {
            return false;
        }

        if (dog != null && dog.targeting != null && dog.targeting.HasTarget)
        {
            blacklistedCovers[currentCover] = dog.targeting.TargetPosition;
        }

        consecutiveDryPeeks = 0;
        preferLeapfrogNext = true;
        preferAdvanceNext = Random.value < GetOffensiveLeapfrogChance(dog);
        forceReevaluateCover = true;
        return true;
    }

    private void OnDisable()
    {
        if (currentCover != null && myDog != null && currentCover.Occupant == myDog.gameObject)
        {
            currentCover.Occupant = null;
        }
        currentCover = null;
    }

    public bool HasAnyCover(Vector3 TargetPosition, GameObject requester = null)
    {
        GameObject ownerObj = requester != null ? requester : (myDog != null ? myDog.gameObject : gameObject);
        TeamIdentifier myTeam = myDog != null && myDog.targeting != null ? myDog.targeting.MyTeam : null;

        int hits = Physics.OverlapSphereNonAlloc(transform.position, MaxCoverSearchDistance, Colliders, HidableLayers);
        float minTargetDistSqr = MinTargetDistance * MinTargetDistance;
        float resetDistSqr = BlacklistResetDistance * BlacklistResetDistance;

        for (int i = 0; i < hits; i++)
        {
            if (Colliders[i] != null && Colliders[i].TryGetComponent<CoverSpline>(out var spline))
            {
                if (spline.Occupant != null && spline.Occupant != ownerObj) continue;

                if (blacklistedCovers.TryGetValue(spline, out Vector3 failedPlayerPos))
                {
                    if ((TargetPosition - failedPlayerPos).sqrMagnitude < resetDistSqr) continue;
                }

                if (myTeam != null && TeamBlackboard.IsNearDangerZone(myTeam.team, spline.transform.position)) continue;

                Vector3 toTarget = TargetPosition - spline.transform.position;
                if (toTarget.sqrMagnitude < minTargetDistSqr) continue;

                if (Vector3.Dot(spline.transform.forward, toTarget.normalized) <= HideSensitivity)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private void Update()
    {
        if (myDog == null || movementCoroutine == null) return;

        if (myDog.npc.inCover)
        {
            if ((isPeeking || isRisingToPeek) && myDog.targeting.HasTarget)
            {
                Vector3 dirToTarget = myDog.targeting.TargetPosition - myDog.npc.transform.position;
                dirToTarget.y = 0;
                if (dirToTarget.sqrMagnitude > 0.01f)
                {
                    myDog.npc.LookAt?.Invoke(myDog.targeting.TargetPosition + Vector3.up * 1.5f);
                }
            }
            else if (currentCover != null)
            {
                Vector3 wallNormal = currentCover.GetSplineNormalWorld(0);
                wallNormal.y = 0f;
                if (wallNormal.sqrMagnitude > 0.01f)
                {
                    Vector3 lookPos = myDog.npc.transform.position + (-wallNormal * 10f);
                    myDog.npc.LookAt?.Invoke(lookPos);
                }
            }
        }
        else if (myDog.agent.hasPath)
        {
            Vector3 moveDir = myDog.agent.desiredVelocity;
            moveDir.y = 0f;
            if (moveDir.sqrMagnitude > 0.1f)
            {
                myDog.npc.LookAt?.Invoke(myDog.npc.transform.position + (moveDir * 10f));
            }
        }
    }

    private IEnumerator Hide(Dog dog)
    {
        float checkStep = Mathf.Max(0.1f, FlankCheckInterval);
        WaitForSeconds flankWait = new WaitForSeconds(checkStep);

        while (true)
        {
            if (isPeeking || isRisingToPeek || !dog.targeting.HasTarget)
            {
                yield return null;
                continue;
            }

            // Frame-budgeted search (prevents herd spikes when 8-10 defenders grab cover at once)
            while (!TryConsumeSearchBudget())
            {
                yield return null;
            }

            if (!dog.targeting.HasTarget) continue;

            bool isLeapfrogging = preferLeapfrogNext && currentCover != null;
            bool isAdvancingLeapfrog = isLeapfrogging && preferAdvanceNext;
            preferLeapfrogNext = false;
            preferAdvanceNext = false;

            Vector3 TargetPosition = dog.targeting.TargetPosition;
            Vector3 npcPos = dog.npc.transform.position;
            TeamIdentifier myTeam = dog.targeting.MyTeam;
            float walkSpeed = dog.config != null ? dog.config.walkSpeed : dog.npc.WalkSpeed;
            float runSpeed = dog.config != null ? dog.config.runSpeed : dog.npc.RunSpeed;

            int hits = Physics.OverlapSphereNonAlloc(npcPos, MaxCoverSearchDistance, Colliders, HidableLayers);

            // Pass 1 (Zero-GC): Collect occupied ally cover positions for squad spread scoring
            int occupiedCount = 0;
            for (int i = 0; i < hits && occupiedCount < occupiedCoverPositions.Length; i++)
            {
                if (Colliders[i] != null && Colliders[i].TryGetComponent<CoverSpline>(out var occSpline))
                {
                    if (occSpline.Occupant != null && occSpline.Occupant != dog.gameObject)
                    {
                        occupiedCoverPositions[occupiedCount++] = occSpline.transform.position;
                    }
                }
            }

            // Compute preferred combat range from weapon stats
            float preferredRange = GetPreferredWeaponRange(dog);
            Vector3 toEnemyFlat = TargetPosition - npcPos;
            toEnemyFlat.y = 0f;
            float distNpcToTarget = toEnemyFlat.magnitude;
            Vector3 dirToEnemy = distNpcToTarget > 0.1f ? (toEnemyFlat / distNpcToTarget) : dog.npc.transform.forward;
            Vector3 lateralAxis = Vector3.Cross(Vector3.up, dirToEnemy);

            // Pass 2 (Pure Math, Zero Raycasts, Zero NavMesh calls): Score & keep Top 2 candidates
            CoverSpline bestSpline = null;
            Vector3 bestRawAnchor = Vector3.zero;
            float bestScore = float.NegativeInfinity;

            CoverSpline secondSpline = null;
            Vector3 secondRawAnchor = Vector3.zero;
            float secondScore = float.NegativeInfinity;

            float minTargetDistSqr = MinTargetDistance * MinTargetDistance;
            float resetDistSqr = BlacklistResetDistance * BlacklistResetDistance;
            float spreadRadiusSqr = AllyCoverSpreadRadius * AllyCoverSpreadRadius;

            for (int i = 0; i < hits; i++)
            {
                if (Colliders[i] == null || !Colliders[i].TryGetComponent<CoverSpline>(out var spline))
                    continue;

                if (isLeapfrogging && spline == currentCover) continue;
                if (spline.Occupant != null && spline.Occupant != dog.gameObject) continue;

                if (blacklistedCovers.TryGetValue(spline, out Vector3 failedPlayerPos))
                {
                    if ((TargetPosition - failedPlayerPos).sqrMagnitude < resetDistSqr) continue;
                    blacklistedCovers.Remove(spline);
                }

                if (myTeam != null && TeamBlackboard.IsNearDangerZone(myTeam.team, spline.transform.position)) continue;

                Vector3 toTarget = TargetPosition - spline.transform.position;
                float distToTargetSqr = toTarget.sqrMagnitude;
                if (distToTargetSqr < minTargetDistSqr) continue;

                float distToTarget = Mathf.Sqrt(distToTargetSqr);
                Vector3 dirCoverToTarget = toTarget / distToTarget;
                float coverAngle = Vector3.Dot(spline.transform.forward, dirCoverToTarget);
                if (coverAngle > HideSensitivity) continue;

                Vector3 rawAnchor = GetOptimalAnchorPoint(spline, TargetPosition, npcPos);

                float score = EvaluateCoverUtility(
                    spline,
                    rawAnchor,
                    npcPos,
                    TargetPosition,
                    dirToEnemy,
                    lateralAxis,
                    coverAngle,
                    distNpcToTarget,
                    distToTarget,
                    preferredRange,
                    myTeam,
                    occupiedCount,
                    spreadRadiusSqr,
                    isLeapfrogging,
                    isAdvancingLeapfrog
                );

                if (score > bestScore)
                {
                    secondScore = bestScore;
                    secondSpline = bestSpline;
                    secondRawAnchor = bestRawAnchor;

                    bestScore = score;
                    bestSpline = spline;
                    bestRawAnchor = rawAnchor;
                }
                else if (score > secondScore)
                {
                    secondScore = score;
                    secondSpline = spline;
                    secondRawAnchor = rawAnchor;
                }
            }

            // Pass 3 (Top-2 Cheap Linecast Verify): Only verify when target is visible (prevents Cover-vs-Cover false blacklists)
            CoverSpline chosenSpline = null;
            Vector3 chosenRawAnchor = Vector3.zero;
            bool verifyLos = VerifyTopCandidatesWithLinecast && dog.targeting.TargetInSight;

            if (bestSpline != null)
            {
                if (!verifyLos || HasQuickLineOfFire(bestSpline, bestRawAnchor, TargetPosition))
                {
                    chosenSpline = bestSpline;
                    chosenRawAnchor = bestRawAnchor;
                }
                else
                {
                    blacklistedCovers[bestSpline] = TargetPosition;

                    if (secondSpline != null)
                    {
                        if (HasQuickLineOfFire(secondSpline, secondRawAnchor, TargetPosition))
                        {
                            chosenSpline = secondSpline;
                            chosenRawAnchor = secondRawAnchor;
                        }
                        else
                        {
                            blacklistedCovers[secondSpline] = TargetPosition;
                        }
                    }
                }
            }

            if (chosenSpline != null)
            {
                // Single NavMesh.SamplePosition on the verified winner only
                Vector3 bestSafePoint = NavMesh.SamplePosition(chosenRawAnchor, out NavMeshHit navHit, 2f, dog.agent.areaMask)
                    ? navHit.position
                    : chosenRawAnchor;

                bool isNewCover = (currentCover != chosenSpline);

                if (isNewCover && currentCover != null && currentCover.Occupant == dog.gameObject)
                {
                    currentCover.Occupant = null;
                }

                if (isLeapfrogging && isNewCover)
                {
                    leapfrogsUsed++;
                }

                currentCover = chosenSpline;
                currentCover.Occupant = dog.gameObject;

                if (isNewCover)
                {
                    safeHidePosition = bestSafePoint;
                }

                float distToSafePoint = Vector3.Distance(dog.npc.transform.position, safeHidePosition);
                failedToFindCover = false;

                if (isNewCover || distToSafePoint > 2.0f)
                {
                    dog.npc.inCover = false;
                    dog.npc.isCrouching = false;
                    if (dog.npc.currentAimMode == AimMode.ForceLower)
                    {
                        dog.npc.currentAimMode = AimMode.AutoCombat;
                    }

                    dog.npc.canMove = true;
                    dog.agent.isStopped = false;
                    dog.npc.SetDestination?.Invoke(safeHidePosition);
                    yield return null;

                    // Tighter danger zone during Cover-to-Cover bounds so leapfrogs visibly stay hunched-sprint
                    float dangerZoneRadius = isLeapfrogging ? 3.5f : 6.0f;
                    float moveElapsed = 0f;
                    bool reachedCover = true;

                    while (!AgentReachedDestination(dog.agent))
                    {
                        if (!dog.targeting.HasTarget)
                        {
                            reachedCover = false;
                            break;
                        }

                        dog.npc.canMove = true;
                        if (dog.agent.isStopped) dog.agent.isStopped = false;

                        moveElapsed += Time.deltaTime;
                        bool partialPath = !dog.agent.pathPending && dog.agent.pathStatus == NavMeshPathStatus.PathPartial;

                        if (moveElapsed >= MoveToCoverTimeout || partialPath)
                        {
                            if (currentCover != null)
                            {
                                blacklistedCovers[currentCover] = dog.targeting.TargetPosition;
                                if (currentCover.Occupant == dog.gameObject)
                                {
                                    currentCover.Occupant = null;
                                }
                                currentCover = null;
                            }

                            failedToFindCover = true;
                            reachedCover = false;
                            break;
                        }

                        float distToPlayer = Vector3.Distance(dog.npc.transform.position, dog.targeting.TargetPosition);

                        if (distToPlayer <= dangerZoneRadius)
                        {
                            dog.npc.isRelocating = false;
                            dog.agent.speed = walkSpeed;
                            dog.agent.updateRotation = false;
                        }
                        else
                        {
                            dog.npc.isRelocating = true;
                            dog.agent.speed = runSpeed;
                            dog.agent.updateRotation = true;
                        }

                        yield return null;
                    }

                    dog.npc.isRelocating = false;

                    if (!reachedCover)
                    {
                        yield return null;
                        continue;
                    }

                    dog.npc.inCover = true;
                    dog.agent.updateRotation = false;

                    isCurrentCoverLow = GetIsLowCover(currentCover, drawDebug: true);
                    dog.npc.isCrouching = isCurrentCoverLow;
                    if (isCurrentCoverLow)
                    {
                        dog.npc.currentAimMode = AimMode.ForceLower;
                    }

                    TryTacticalReloadBehindCover(dog);
                }
                else if (!isPeeking && !isRisingToPeek)
                {
                    isCurrentCoverLow = GetIsLowCover(currentCover, drawDebug: true);
                    dog.npc.isCrouching = isCurrentCoverLow;
                    if (isCurrentCoverLow)
                    {
                        dog.npc.currentAimMode = AimMode.ForceLower;
                    }
                }
            }
            else
            {
                if (currentCover != null && currentCover.Occupant == dog.gameObject)
                {
                    currentCover.Occupant = null;
                }
                currentCover = null;
                isCurrentCoverLow = false;
                failedToFindCover = true;
                dog.npc.inCover = false;
                dog.npc.isCrouching = false;
                dog.npc.isRelocating = false;
                if (dog.npc.currentAimMode == AimMode.ForceLower)
                {
                    dog.npc.currentAimMode = AimMode.AutoCombat;
                }

                yield return flankWait;
                continue;
            }

            // Lightweight monitor loop while safely in cover (no OverlapSphere while safe)
            float timeInCurrentCover = 0f;
            float nextOffensiveCheckTime = Time.time + Random.Range(2.4f, 3.8f);

            while (dog.npc.inCover && currentCover != null && !failedToFindCover)
            {
                yield return flankWait;
                timeInCurrentCover += checkStep;

                // 1. Compromised cover check (Flanked / Rushed)
                bool flanked = IsCoverFlanked(dog);
                if (flanked)
                {
                    forceReevaluateCover = false;
                    blacklistedCovers[currentCover] = dog.targeting.TargetPosition;

                    bool highPressure = dog.npc.combatPressure >= 0.50f || IsWeaponReloadingOrEmpty(dog);
                    float leapChance = GetCompromisedLeapfrogChance(dog, highPressure);

                    if (leapfrogsUsed < GetMaxLeapfrogs(dog) && Random.value < leapChance)
                    {
                        preferLeapfrogNext = true;
                        preferAdvanceNext = false;
                    }
                    else
                    {
                        WasCoverCompromised = true;
                        failedToFindCover = true;
                    }
                    break;
                }

                // 2. External re-evaluation (Damage leapfrog, Dry-peek leapfrog, Patience leapfrog)
                if (forceReevaluateCover)
                {
                    forceReevaluateCover = false;
                    break;
                }

                // 3. Offensive forward leapfrog (Target backed out of weapon range OR ally pinning them)
                float offensiveChance = GetOffensiveLeapfrogChance(dog);
                if (offensiveChance > 0.01f
                    && !isPeeking
                    && !isRisingToPeek
                    && !IsWeaponReloadingOrEmpty(dog)
                    && leapfrogsUsed < GetMaxLeapfrogs(dog)
                    && timeInCurrentCover >= 2.2f
                    && Time.time >= nextOffensiveCheckTime
                    && dog.targeting.HasTarget)
                {
                    nextOffensiveCheckTime = Time.time + Random.Range(2.4f, 3.8f);

                    Vector3 targetPosNow = dog.targeting.TargetPosition;
                    float distNow = Vector3.Distance(dog.npc.transform.position, targetPosNow);
                    float weaponRange = GetPreferredWeaponRange(dog);

                    bool targetBackedOutOfRange = distNow > (weaponRange + 6.0f);
                    bool allyPinningTarget = dog.targeting.MyTeam != null
                        && distNow > (MinTargetDistance + 3.5f)
                        && TeamBlackboard.IsPositionBeingPinned(dog.targeting.MyTeam.team, targetPosNow, dog.targeting.GetInstanceID());

                    if ((targetBackedOutOfRange || allyPinningTarget) && Random.value < offensiveChance)
                    {
                        blacklistedCovers[currentCover] = targetPosNow;
                        preferLeapfrogNext = true;
                        preferAdvanceNext = true;
                        break;
                    }
                }
            }
        }
    }

    private float EvaluateCoverUtility(
        CoverSpline spline,
        Vector3 anchorPos,
        Vector3 npcPos,
        Vector3 targetPos,
        Vector3 dirToEnemy,
        Vector3 lateralAxis,
        float coverAngle,
        float distNpcToTarget,
        float distCoverToTarget,
        float preferredRange,
        TeamIdentifier myTeam,
        int occupiedCount,
        float spreadRadiusSqr,
        bool isLeapfrogging,
        bool isAdvancingLeapfrog)
    {
        float score = 0f;

        // 1. Protection angle (-1.0 is dead-on behind wall, -0.6 is angled edge)
        score += (-coverAngle) * 6.0f;

        // 2. Travel distance & path-safety penalty
        Vector3 toAnchor = anchorPos - npcPos;
        toAnchor.y = 0f;
        float distToAnchor = toAnchor.magnitude;
        score -= distToAnchor * 1.15f;

        if (distToAnchor > 1.5f)
        {
            Vector3 moveDir = toAnchor / distToAnchor;
            float towardEnemyDot = Vector3.Dot(moveDir, dirToEnemy);

            if (isAdvancingLeapfrog)
            {
                // Reward closing ground cover-to-cover while still preferring slight angles over running dead-straight
                float distGain = distNpcToTarget - distCoverToTarget;
                if (distGain > 1.0f)
                {
                    score += Mathf.Min(distGain, 8.0f) * 1.75f;
                }
                if (towardEnemyDot > 0.85f)
                {
                    score -= (towardEnemyDot - 0.85f) * 10.0f;
                }
                if (distToAnchor < 3.0f) score -= 4.0f;
            }
            else
            {
                if (towardEnemyDot > 0.55f)
                {
                    score -= (towardEnemyDot - 0.55f) * 18.0f;
                }

                if (isLeapfrogging)
                {
                    float lateralShift = Mathf.Abs(Vector3.Dot(moveDir, lateralAxis));
                    score += lateralShift * 5.5f;
                    if (distToAnchor < 3.0f) score -= 4.0f;
                }
            }
        }

        // 3. Weapon range fit (SMGs/Shotguns prefer closer cover, Rifles prefer mid-range)
        float rangeDelta = Mathf.Abs(distCoverToTarget - preferredRange);
        score -= rangeDelta * 0.45f;

        // 4. Multi-enemy crossfire protection via TeamBlackboard (pure math, 0 raycasts)
        if (myTeam != null)
        {
            Vector3 safeForward = spline.transform.forward;
            safeForward.y = 0f;
            if (safeForward.sqrMagnitude > 0.001f)
            {
                int flankingThreats = TeamBlackboard.GetSecondaryThreatExposure(
                    myTeam.team,
                    spline.transform.position,
                    safeForward.normalized,
                    targetPos
                );
                score -= flankingThreats * 10.0f;
            }
        }

        // 5. Squad spread (avoid clumping right next to an ally's occupied cover)
        Vector3 splinePos = spline.transform.position;
        for (int j = 0; j < occupiedCount; j++)
        {
            if ((splinePos - occupiedCoverPositions[j]).sqrMagnitude < spreadRadiusSqr)
            {
                score -= 7.0f;
                break;
            }
        }

        return score;
    }

    private float GetPreferredWeaponRange(Dog dog)
    {
        if (dog != null && dog.npc.weapon != null && dog.npc.weapon.shooter != null)
        {
            return dog.npc.weapon.shooter.GetAiPreferredRange();
        }
        return 12f;
    }

    // Cheap Top-2 Linecast pre-check (stops 0.75m short of target so it avoids false-hitting target's own collider)
    private bool HasQuickLineOfFire(CoverSpline spline, Vector3 anchorPos, Vector3 targetPos)
    {
        float eyeHeight = (LowCoverStandingEyeHeight > 0.1f) ? LowCoverStandingEyeHeight : 1.5f;
        Vector3 targetEye = targetPos + Vector3.up * eyeHeight;

        if (GetIsLowCover(spline))
        {
            Vector3 standEye = anchorPos + Vector3.up * eyeHeight;
            return HasClearLineShortOfTarget(standEye, targetEye);
        }

        Vector3 node0 = spline.GetWorldPoint(0);
        Vector3 node1 = spline.GetWorldPoint(1);
        Vector3 coverDir = (node1 - node0).normalized;

        Vector3 normal0 = spline.GetSplineNormalWorld(0);
        normal0.y = 0f;
        normal0.Normalize();

        Vector3 normal1 = spline.GetSplineNormalWorld(1);
        normal1.y = 0f;
        normal1.Normalize();

        float outwardStep = 0.4f;
        Vector3 eye0 = node0 - (coverDir * PeekOffsetDistance) + (normal0 * outwardStep) + Vector3.up * eyeHeight;
        Vector3 nodeEye0 = node0 + Vector3.up * eyeHeight;

        if (!Physics.Linecast(nodeEye0, eye0, VisionBlockingLayers, QueryTriggerInteraction.Ignore)
            && HasClearLineShortOfTarget(eye0, targetEye))
        {
            return true;
        }

        Vector3 eye1 = node1 + (coverDir * PeekOffsetDistance) + (normal1 * outwardStep) + Vector3.up * eyeHeight;
        Vector3 nodeEye1 = node1 + Vector3.up * eyeHeight;

        return !Physics.Linecast(nodeEye1, eye1, VisionBlockingLayers, QueryTriggerInteraction.Ignore)
            && HasClearLineShortOfTarget(eye1, targetEye);
    }

    private bool HasClearLineShortOfTarget(Vector3 fromEye, Vector3 targetEye)
    {
        Vector3 delta = targetEye - fromEye;
        float dist = delta.magnitude;
        if (dist <= 0.85f) return true;

        Vector3 checkEnd = fromEye + (delta / dist) * (dist - 0.75f);
        return !Physics.Linecast(fromEye, checkEnd, VisionBlockingLayers, QueryTriggerInteraction.Ignore);
    }

    private static bool TryConsumeSearchBudget()
    {
        if (Time.frameCount != lastSearchFrame)
        {
            lastSearchFrame = Time.frameCount;
            searchesThisFrame = 0;
        }

        if (searchesThisFrame >= MaxCoverSearchesPerFrame) return false;
        searchesThisFrame++;
        return true;
    }

    private IEnumerator PeekAtTargetRoutine(Dog dog)
    {
        WaitForSeconds waitBetweenPeeks = new WaitForSeconds(TimeBetweenPeeks);

        while (true)
        {
            if (currentCover == null || !dog.npc.inCover || dog.agent.pathPending || failedToFindCover || !dog.targeting.HasTarget || IsWeaponReloadingOrEmpty(dog))
            {
                yield return null;
                continue;
            }

            yield return waitBetweenPeeks;

            // Suppression-aware peeking: stay ducked briefly if bullets are hammering our cover
            float suppressHold = 0f;
            while (dog.npc.inCover && dog.npc.combatPressure >= 0.58f && suppressHold < 2.2f)
            {
                suppressHold += Time.deltaTime;
                yield return null;
            }

            if (currentCover == null || !dog.npc.inCover || failedToFindCover || !dog.targeting.HasTarget || IsWeaponReloadingOrEmpty(dog)) continue;

            if (isCurrentCoverLow)
            {
                yield return HandleLowCoverPeek(dog);
                continue;
            }

            // --- HIGH COVER SIDE-STEP PEEK ---
            Vector3 TargetPosition = dog.targeting.TargetPosition;
            Vector3 targetEyeLevel = TargetPosition + Vector3.up * 1.5f;

            Vector3 node0 = currentCover.GetWorldPoint(0);
            Vector3 node1 = currentCover.GetWorldPoint(1);
            Vector3 coverDirection = (node1 - node0).normalized;

            Vector3 normal0 = currentCover.GetSplineNormalWorld(0);
            normal0.y = 0f;
            normal0.Normalize();

            Vector3 normal1 = currentCover.GetSplineNormalWorld(1);
            normal1.y = 0f;
            normal1.Normalize();

            float outwardStep = 0.4f;
            Vector3 peekPos0 = node0 - (coverDirection * PeekOffsetDistance) + (normal0 * outwardStep);
            Vector3 peekPos1 = node1 + (coverDirection * PeekOffsetDistance) + (normal1 * outwardStep);

            Vector3 eyeLevel0 = peekPos0 + Vector3.up * 1.5f;
            Vector3 eyeLevel1 = peekPos1 + Vector3.up * 1.5f;

            Vector3 nodeEye0 = node0 + Vector3.up * 1.5f;
            Vector3 nodeEye1 = node1 + Vector3.up * 1.5f;

            float checkRadius = 0.25f;

            bool step0IsClear = !Physics.Raycast(nodeEye0, (eyeLevel0 - nodeEye0).normalized, Vector3.Distance(nodeEye0, eyeLevel0), VisionBlockingLayers);
            bool step1IsClear = !Physics.Raycast(nodeEye1, (eyeLevel1 - nodeEye1).normalized, Vector3.Distance(nodeEye1, eyeLevel1), VisionBlockingLayers);

            bool pos0IsPhysicallyClear = step0IsClear && !Physics.CheckSphere(eyeLevel0, checkRadius, VisionBlockingLayers);
            bool pos1IsPhysicallyClear = step1IsClear && !Physics.CheckSphere(eyeLevel1, checkRadius, VisionBlockingLayers);

            bool canSeeFrom0 = pos0IsPhysicallyClear && !Physics.SphereCast(eyeLevel0, checkRadius, (targetEyeLevel - eyeLevel0).normalized, out _, Vector3.Distance(eyeLevel0, targetEyeLevel), VisionBlockingLayers);
            bool canSeeFrom1 = pos1IsPhysicallyClear && !Physics.SphereCast(eyeLevel1, checkRadius, (targetEyeLevel - eyeLevel1).normalized, out _, Vector3.Distance(eyeLevel1, targetEyeLevel), VisionBlockingLayers);

            Vector3 finalPeekPosition = Vector3.zero;
            float wallLength = Vector3.Distance(node0, node1);
            float insetBuffer = Mathf.Min(0.2f, wallLength * 0.25f);
            Vector3 chosenAnchor = safeHidePosition;

            if (canSeeFrom0 && canSeeFrom1)
            {
                float dist0 = Vector3.Distance(node0, TargetPosition);
                float dist1 = Vector3.Distance(node1, TargetPosition);
                bool useNode0 = (dist0 < dist1);
                finalPeekPosition = useNode0 ? peekPos0 : peekPos1;
                chosenAnchor = useNode0 ? node0 + (coverDirection * insetBuffer) : node1 - (coverDirection * insetBuffer);
            }
            else if (canSeeFrom0)
            {
                finalPeekPosition = peekPos0;
                chosenAnchor = node0 + (coverDirection * insetBuffer);
            }
            else if (canSeeFrom1)
            {
                finalPeekPosition = peekPos1;
                chosenAnchor = node1 - (coverDirection * insetBuffer);
            }
            else
            {
                blacklistedCovers[currentCover] = TargetPosition;
                failedToFindCover = true;
                yield return null;
                continue;
            }

            if (NavMesh.SamplePosition(chosenAnchor, out NavMeshHit anchorHit, 2.0f, dog.agent.areaMask))
            {
                safeHidePosition = anchorHit.position;
            }

            if (NavMesh.SamplePosition(finalPeekPosition, out NavMeshHit peekHit, 2.0f, dog.agent.areaMask))
            {
                isPeeking = true;
                dog.npc.canMove = true;
                dog.agent.isStopped = false;
                dog.npc.SetDestination?.Invoke(peekHit.position);
                yield return WaitUntilArrivedOrTimeout(dog, PeekMoveTimeout);

                fireDirector?.NotifyPeekStarted();
                Debug.DrawLine(dog.transform.position + Vector3.up * 1.5f, dog.targeting.TargetPosition, Color.red, 2.0f);

                yield return WaitPeekWindow(dog, PeekDuration);

                dog.npc.canMove = true;
                dog.agent.isStopped = false;
                dog.npc.SetDestination?.Invoke(safeHidePosition);
                yield return WaitUntilArrivedOrTimeout(dog, PeekMoveTimeout);

                isPeeking = false;
                TryTacticalReloadBehindCover(dog);
                EvaluateDryPeek(dog, sawTargetDuringCurrentPeek);
            }
            else
            {
                yield return null;
            }
        }
    }

    private IEnumerator WaitUntilArrivedOrTimeout(Dog dog, float timeout)
    {
        yield return null;
        float elapsed = 0f;

        while (!AgentReachedDestination(dog.agent) && elapsed < timeout)
        {
            if (!dog.targeting.HasTarget) yield break;

            dog.npc.canMove = true;
            if (dog.agent.isStopped) dog.agent.isStopped = false;

            elapsed += Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator HandleLowCoverPeek(Dog dog)
    {
        float eyeHeight = (LowCoverStandingEyeHeight > 0.1f) ? LowCoverStandingEyeHeight : 1.5f;
        Vector3 targetPosition = dog.targeting.TargetPosition;
        Vector3 targetEyeLevel = targetPosition + Vector3.up * eyeHeight;
        Vector3 standingEyePos = dog.npc.transform.position + Vector3.up * eyeHeight;

        float checkRadius = 0.2f;
        Vector3 dirToTarget = targetEyeLevel - standingEyePos;
        float distToTarget = dirToTarget.magnitude;
        float losDist = Mathf.Max(0.1f, distToTarget - 0.75f);

        bool canSeeOverCover = !Physics.SphereCast(
            standingEyePos,
            checkRadius,
            dirToTarget / Mathf.Max(distToTarget, 0.001f),
            out _,
            losDist,
            VisionBlockingLayers,
            QueryTriggerInteraction.Ignore
        );

        if (!canSeeOverCover)
        {
            blacklistedCovers[currentCover] = targetPosition;
            failedToFindCover = true;
            yield return null;
            yield break;
        }

        isRisingToPeek = true;
        dog.npc.isCrouching = false;
        dog.npc.currentAimMode = AimMode.AutoCombat;

        float riseTimer = 0f;
        while (dog.npc.currentPosture < MinPostureToShoot && riseTimer < 1.0f)
        {
            if (!dog.npc.inCover || !dog.targeting.HasTarget || IsWeaponReloadingOrEmpty(dog))
            {
                isRisingToPeek = false;
                dog.npc.isCrouching = true;
                dog.npc.currentAimMode = AimMode.ForceLower;
                yield break;
            }
            riseTimer += Time.deltaTime;
            yield return null;
        }

        isRisingToPeek = false;

        if (!dog.npc.inCover || !dog.targeting.HasTarget)
        {
            yield break;
        }

        isPeeking = true;
        fireDirector?.NotifyPeekStarted();
        Debug.DrawLine(standingEyePos, targetEyeLevel, Color.yellow, 2.0f);
        yield return WaitPeekWindow(dog, PeekDuration);

        isPeeking = false;
        dog.npc.isCrouching = true;
        dog.npc.currentAimMode = AimMode.ForceLower;
        TryTacticalReloadBehindCover(dog);
        EvaluateDryPeek(dog, sawTargetDuringCurrentPeek);
    }

    private void EvaluateDryPeek(Dog dog, bool sawTarget)
    {
        if (sawTarget)
        {
            consecutiveDryPeeks = 0;
            return;
        }

        if (IsWeaponReloadingOrEmpty(dog)) return;

        consecutiveDryPeeks++;
        if (consecutiveDryPeeks < MaxDryPeeksBeforeLeaving) return;

        consecutiveDryPeeks = 0;
        if (currentCover != null && dog.targeting.HasTarget)
        {
            blacklistedCovers[currentCover] = dog.targeting.TargetPosition;
        }

        // Roll between leapfrogging to a better angle vs breaking out to flank/rush
        if (leapfrogsUsed < GetMaxLeapfrogs(dog) && Random.value < GetDryPeekLeapfrogChance(dog))
        {
            preferLeapfrogNext = true;
            preferAdvanceNext = Random.value < GetOffensiveLeapfrogChance(dog);
            forceReevaluateCover = true;
        }
        else
        {
            failedToFindCover = true;
        }
    }

    private bool IsWeaponReloadingOrEmpty(Dog dog)
    {
        if (dog.npc.weapon == null) return false;
        return dog.npc.weapon.state.isReloading || dog.npc.weapon.state.currAmmo <= 0f;
    }

    private void TryTacticalReloadBehindCover(Dog dog)
    {
        if (dog.npc.weapon == null || dog.npc.weapon.shooter == null) return;

        FireModeState state = dog.npc.weapon.state;
        Shooter shooter = dog.npc.weapon.shooter;

        if (state.isReloading || shooter.magSize <= 0) return;

        float ammoRatio = state.currAmmo / shooter.magSize;
        if (ammoRatio <= shooter.aiTacticalReloadThreshold)
        {
            dog.npc.TryReload?.Invoke();
        }
    }

    private IEnumerator WaitPeekWindow(Dog dog, float duration)
    {
        sawTargetDuringCurrentPeek = false;
        float startPressure = dog.npc.combatPressure;
        float timer = 0f;

        while (timer < duration)
        {
            if (!dog.npc.inCover || !dog.targeting.HasTarget || IsWeaponReloadingOrEmpty(dog))
            {
                yield break;
            }

            if (dog.targeting.TargetInSight)
            {
                sawTargetDuringCurrentPeek = true;
            }

            if (timer > 0.45f && (dog.npc.combatPressure - startPressure) >= 0.35f)
            {
                yield break;
            }

            timer += Time.deltaTime;
            yield return null;
        }
    }

    // Call from your health/damage script when hit while tucked behind cover
    public void OnTakeDamageInCover()
    {
        if (myDog == null || !myDog.npc.inCover || isPeeking || isRisingToPeek) return;

        if (currentCover != null && myDog.targeting.HasTarget)
        {
            blacklistedCovers[currentCover] = myDog.targeting.TargetPosition;
        }

        bool highPressure = myDog.npc.combatPressure >= 0.50f || IsWeaponReloadingOrEmpty(myDog);
        float leapChance = GetCompromisedLeapfrogChance(myDog, highPressure);

        if (leapfrogsUsed < GetMaxLeapfrogs(myDog) && Random.value < leapChance)
        {
            preferLeapfrogNext = true;
            preferAdvanceNext = false;
            forceReevaluateCover = true;
        }
        else
        {
            WasCoverCompromised = true;
            failedToFindCover = true;
        }
    }

    private bool IsCoverFlanked(Dog dog)
    {
        if (currentCover == null || !dog.npc.inCover || !dog.targeting.HasTarget)
        {
            return false;
        }

        Vector3 targetPos = dog.targeting.TargetPosition;

        if (Vector3.Distance(currentCover.transform.position, targetPos) < MinTargetDistance)
        {
            return true;
        }

        Vector3 dirToTarget = (targetPos - currentCover.transform.position).normalized;
        float coverAngle = Vector3.Dot(currentCover.transform.forward, dirToTarget);

        return coverAngle > FlankBreakSensitivity;
    }

    private bool GetIsLowCover(CoverSpline spline, bool drawDebug = false)
    {
        if (spline == null) return false;

        if (!spline.autoDetectHeight)
        {
            return spline.heightType == CoverHeight.Low;
        }

        if (cachedLowCoverMap.TryGetValue(spline, out bool cachedResult))
        {
            return cachedResult;
        }

        Vector3 safeSideDir = spline.transform.forward;
        safeSideDir.y = 0f;
        if (safeSideDir.sqrMagnitude < 0.001f) return false;
        safeSideDir.Normalize();

        Vector3 intoWallDir = -safeSideDir;
        Vector3 midPoint = Vector3.Lerp(spline.GetWorldPoint(0), spline.GetWorldPoint(1), 0.5f);
        Vector3 rayOrigin = midPoint + (Vector3.up * HighCoverCheckHeight) + (safeSideDir * 0.4f);

        bool blockedAtHighHeight = Physics.Raycast(
            rayOrigin,
            intoWallDir,
            CoverProbeDistance,
            VisionBlockingLayers,
            QueryTriggerInteraction.Ignore
        );

        if (drawDebug)
        {
            Debug.DrawRay(rayOrigin, intoWallDir * CoverProbeDistance, blockedAtHighHeight ? Color.red : Color.green, 2.0f);
        }

        bool isLow = !blockedAtHighHeight;
        cachedLowCoverMap[spline] = isLow;
        return isLow;
    }

    private Vector3 GetOptimalAnchorPoint(CoverSpline spline, Vector3 targetPos, Vector3 npcPos)
    {
        Vector3 node0 = spline.GetWorldPoint(0);
        Vector3 node1 = spline.GetWorldPoint(1);
        Vector3 wallVec = node1 - node0;
        float wallLength = wallVec.magnitude;
        if (wallLength < 0.01f) return node0;

        Vector3 coverDirection = wallVec / wallLength;

        if (GetIsLowCover(spline))
        {
            float margin = Mathf.Min(0.5f, wallLength * 0.4f);
            float proj = Mathf.Clamp(Vector3.Dot(npcPos - node0, coverDirection), margin, wallLength - margin);
            return node0 + (coverDirection * proj);
        }

        float dist0 = Vector3.Distance(node0, targetPos);
        float dist1 = Vector3.Distance(node1, targetPos);
        float insetBuffer = Mathf.Min(0.2f, wallLength * 0.25f);

        return (dist0 < dist1)
            ? node0 + (coverDirection * insetBuffer)
            : node1 - (coverDirection * insetBuffer);
    }

    private bool AgentReachedDestination(NavMeshAgent agent)
    {
        if (agent.pathPending) return false;
        if (agent.remainingDistance <= agent.stoppingDistance + 1.0f) return true;
        if (!agent.hasPath || agent.pathStatus == NavMeshPathStatus.PathInvalid) return true;

        return false;
    }
}