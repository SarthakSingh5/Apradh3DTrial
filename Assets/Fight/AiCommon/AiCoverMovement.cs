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
    public EnemyLineOfSightChecker LineOfSightChecker;

    [Range(1, 10)]
    public float MinTargetDistance = 5f;

    [Range(-1, 1)]
    [Tooltip("Requires the target to be on the opposite side of the wall. Lower = stricter.")]
    public float HideSensitivity = -0.6f;

    [Range(0, 5f)]
    public float Updatefrequency = 5f;

    [Header("Peeking Settings")]
    public float PeekOffsetDistance = 1f;
    public float TimeBetweenPeeks = 3f;
    public float PeekDuration = 3f;

    [Header("Tactical Memory")]
    public float BlacklistResetDistance = 4.0f; // Target must move this far to un-blacklist a cover

    private Coroutine peekCoroutine = null;
    private Coroutine movementCoroutine = null;
    private Collider[] Colliders = new Collider[200];

    private Vector3 safeHidePosition;
    public bool isPeeking = false;
    private CoverSpline currentCover;
    public bool failedToFindCover = false;

    // THE BLACKLIST: Stores a failed cover and the exact TargetPosition when it failed
    private Dictionary<CoverSpline, Vector3> blacklistedCovers = new Dictionary<CoverSpline, Vector3>();

    [Tooltip("Layers that block bullets/vision (e.g., Default, Environment, Obstacles)")]
    public LayerMask VisionBlockingLayers;

    [Header("Tactical Movement")]
    [Tooltip("How many times the AI will shoot before moving to flank")]
    public int MaxPeeksBeforeMoving = 3;

    [Header("Flank Reaction")]
    [Tooltip("How often (seconds) to check if our current cover has been flanked.")]
    public float FlankCheckInterval = 0.4f;
    [Range(-1, 1)]
    [Tooltip("Keep slightly higher than HideSensitivity (e.g. -0.2 vs -0.6) so minor strafing doesn't cause jitter.")]
    public float FlankBreakSensitivity = -0.2f;

    [Header("Low Cover Settings")]
    [Tooltip("Height above ground to probe. Hit = High Cover, Miss = Low Cover.")]
    public float HighCoverCheckHeight = 1.4f;
    [Tooltip("How far into the obstacle to probe from the cover midpoint.")]
    public float CoverProbeDistance = 2.0f;
    public float LowCoverStandingEyeHeight = 1.5f;
    [Range(0.5f, 0.95f)] public float MinPostureToShoot = 0.75f;

    private bool isCurrentCoverLow = false;
    private bool isRisingToPeek = false;
    private bool forceReevaluateCover = false;
    private int currentPeekCount = 0;

    private Dog myDog;
    private AiFireDirector fireDirector;

    public void StartHiding(Dog dog)
    {
        myDog = dog;
        fireDirector = dog.GetComponent<AiFireDirector>() ?? GetComponent<AiFireDirector>();
        myDog.agent.updateRotation = false; // PERMANENTLY LOCK NAVMESH ROTATION

        StopHiding(dog);
        currentPeekCount = 0;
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
        dog.npc.inCover = false;
        dog.npc.isCrouching = false;

        if (dog.npc.currentAimMode == AimMode.ForceLower)
        {
            dog.npc.currentAimMode = AimMode.AutoCombat;
        }

        // --- FREE THE COVER WHEN LEAVING STATE ---
        if (currentCover != null && currentCover.Occupant == dog.gameObject)
        {
            currentCover.Occupant = null;
        }

        currentCover = null;
    }

    private void OnDisable()
    {
        // Safety guard: always release reserved cover if NPC dies or gets disabled
        if (currentCover != null && myDog != null && currentCover.Occupant == myDog.gameObject)
        {
            currentCover.Occupant = null;
        }
        currentCover = null;
    }

    public bool HasAnyCover(Vector3 TargetPosition)
    {
        int hits = Physics.OverlapSphereNonAlloc(transform.position, LineOfSightChecker.Collider.radius, Colliders, HidableLayers);
        int validHits = 0;

        for (int i = 0; i < hits; i++)
        {
            if (Colliders[i] != null && Colliders[i].TryGetComponent<CoverSpline>(out var spline))
            {
                // --- RESERVATION CHECK ---
                if (spline.Occupant != null && spline.Occupant != gameObject)
                {
                    continue;
                }

                // --- TACTICAL MEMORY SYNC ---
                if (blacklistedCovers.TryGetValue(spline, out Vector3 failedPlayerPos))
                {
                    if (Vector3.Distance(TargetPosition, failedPlayerPos) < BlacklistResetDistance)
                    {
                        continue;
                    }
                }

                // --- STANDARD COVER MATH ---
                if (Vector3.Distance(spline.transform.position, TargetPosition) >= MinTargetDistance)
                {
                    Vector3 dirToTarget = (TargetPosition - spline.transform.position).normalized;
                    float coverAngle = Vector3.Dot(spline.transform.forward, dirToTarget);

                    if (coverAngle <= HideSensitivity)
                    {
                        validHits++;
                    }
                }
            }
        }
        return validHits > 0;
    }

    private void Update()
    {
        if (myDog == null) return;

        if (myDog.npc.inCover)
        {
            if ((isPeeking || isRisingToPeek) && myDog.targeting.HasTarget)
            {
                Vector3 dirToTarget = myDog.targeting.TargetPosition - myDog.npc.transform.position;
                dirToTarget.y = 0;
                if (dirToTarget.sqrMagnitude > 0.01f)
                {
                    myDog.npc.LookAt?.Invoke(myDog.targeting.TargetPosition);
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

            Vector3 TargetPosition = dog.targeting.TargetPosition;
            int hits = Physics.OverlapSphereNonAlloc(dog.npc.transform.position, LineOfSightChecker.Collider.radius, Colliders, HidableLayers);

            CoverSpline bestSpline = null;
            float shortestDist = Mathf.Infinity;
            Vector3 bestSafePoint = Vector3.zero;

            for (int i = 0; i < hits; i++)
            {
                if (Colliders[i] != null && Colliders[i].TryGetComponent<CoverSpline>(out var spline))
                {
                    // --- RESERVATION CHECK ---
                    if (spline.Occupant != null && spline.Occupant != dog.gameObject)
                    {
                        continue;
                    }

                    // --- 1. TACTICAL MEMORY CHECK ---
                    if (blacklistedCovers.TryGetValue(spline, out Vector3 failedPlayerPos))
                    {
                        if (Vector3.Distance(TargetPosition, failedPlayerPos) < BlacklistResetDistance)
                        {
                            continue;
                        }
                        else
                        {
                            blacklistedCovers.Remove(spline);
                        }
                    }

                    // --- 2. STANDARD COVER MATH ---
                    if (Vector3.Distance(spline.transform.position, TargetPosition) < MinTargetDistance) continue;

                    Vector3 dirToTarget = (TargetPosition - spline.transform.position).normalized;
                    float coverAngle = Vector3.Dot(spline.transform.forward, dirToTarget);

                    if (coverAngle > HideSensitivity) continue;

                    Vector3 optimalPt = GetOptimalAnchorPoint(spline, TargetPosition, dog.npc.transform.position);

                    if (NavMesh.SamplePosition(optimalPt, out NavMeshHit navHit, 2f, dog.agent.areaMask))
                    {
                        optimalPt = navHit.position;
                    }

                    float distToWall = Vector3.Distance(dog.npc.transform.position, optimalPt);

                    if (distToWall < shortestDist)
                    {
                        shortestDist = distToWall;
                        bestSpline = spline;
                        bestSafePoint = optimalPt;
                    }
                }
            }

            if (bestSpline != null)
            {
                bool isNewCover = (currentCover != bestSpline);

                // --- RELEASE OLD COVER ---
                if (isNewCover && currentCover != null && currentCover.Occupant == dog.gameObject)
                {
                    currentCover.Occupant = null;
                }

                currentCover = bestSpline;

                // --- CLAIM NEW COVER ---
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

                    dog.npc.SetDestination?.Invoke(safeHidePosition);

                    // --- DYNAMIC DANGER ZONE RUNNING LOOP ---
                    float dangerZoneRadius = 6.0f;

                    while (!AgentReachedDestination(dog.agent))
                    {
                        float distToPlayer = Vector3.Distance(dog.npc.transform.position, dog.targeting.TargetPosition);

                        if (distToPlayer <= dangerZoneRadius)
                        {
                            dog.agent.speed = dog.config.walkSpeed;
                            dog.agent.updateRotation = false;
                        }
                        else
                        {
                            dog.agent.speed = dog.config.runSpeed;
                            dog.agent.updateRotation = true;
                        }

                        yield return null;
                    }
                    // -----------------------------------------

                    dog.npc.inCover = true;
                    dog.agent.updateRotation = false;

                    isCurrentCoverLow = IsLowCover(currentCover, drawDebug: true);
                    dog.npc.isCrouching = isCurrentCoverLow;
                    if (isCurrentCoverLow)
                    {
                        dog.npc.currentAimMode = AimMode.ForceLower;
                    }

                    TryTacticalReloadBehindCover(dog);
                }
                else if (!isPeeking && !isRisingToPeek)
                {
                    isCurrentCoverLow = IsLowCover(currentCover, drawDebug: true);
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
                isCurrentCoverLow = false;
                failedToFindCover = true;
                dog.npc.inCover = false;
                dog.npc.isCrouching = false;
                if (dog.npc.currentAimMode == AimMode.ForceLower)
                {
                    dog.npc.currentAimMode = AimMode.AutoCombat;
                }
            }

            // --- LIGHTWEIGHT FLANK CHECK LOOP ---
            float elapsed = 0f;
            while (elapsed < Updatefrequency)
            {
                yield return flankWait;
                elapsed += checkStep;

                if (forceReevaluateCover || IsCoverFlanked(dog))
                {
                    forceReevaluateCover = false;
                    break;
                }
            }
        }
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

            if (currentCover == null || !dog.npc.inCover || failedToFindCover || !dog.targeting.HasTarget || IsWeaponReloadingOrEmpty(dog)) continue;

            // --- LOW COVER POP-UP PEEK (Completely isolated from High Cover) ---
            if (isCurrentCoverLow)
            {
                yield return HandleLowCoverPeek(dog);
                continue;
            }

            // --- HIGH COVER SIDE-STEP PEEK (Original Untouched Math + Working-Node Re-Anchor) ---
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
                // Both nodes failed -> blacklist entire spline
                blacklistedCovers[currentCover] = TargetPosition;
                failedToFindCover = true;

                yield return null;
                continue;
            }

            // Re-anchor safeHidePosition to the valid corner so the AI stays at the good end after peeking
            if (NavMesh.SamplePosition(chosenAnchor, out NavMeshHit anchorHit, 2.0f, dog.agent.areaMask))
            {
                safeHidePosition = anchorHit.position;
            }

            if (NavMesh.SamplePosition(finalPeekPosition, out NavMeshHit peekHit, 2.0f, dog.agent.areaMask))
            {
                isPeeking = true;
                dog.npc.SetDestination?.Invoke(peekHit.position);
                yield return new WaitUntil(() => AgentReachedDestination(dog.agent));

                fireDirector?.NotifyPeekStarted();
                Debug.DrawLine(dog.transform.position + Vector3.up * 1.5f, dog.targeting.TargetPosition, Color.red, 2.0f);

                yield return WaitPeekWindow(dog, PeekDuration);

                if (!dog.targeting.TargetInSight && !IsWeaponReloadingOrEmpty(dog))
                {
                    failedToFindCover = true;
                }

                dog.npc.SetDestination?.Invoke(safeHidePosition);
                yield return new WaitUntil(() => AgentReachedDestination(dog.agent));

                isPeeking = false;
                TryTacticalReloadBehindCover(dog);

                currentPeekCount++;
                if (currentPeekCount >= MaxPeeksBeforeMoving)
                {
                    blacklistedCovers[currentCover] = TargetPosition;
                    failedToFindCover = true;
                    currentPeekCount = 0;
                }
            }
            else
            {
                yield return null;
            }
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

        // Stand up and turn toward target before firing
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

        // Open fire window
        isPeeking = true;
        fireDirector?.NotifyPeekStarted();
        Debug.DrawLine(standingEyePos, targetEyeLevel, Color.yellow, 2.0f);
        yield return WaitPeekWindow(dog, PeekDuration);

        if (!dog.targeting.TargetInSight && !IsWeaponReloadingOrEmpty(dog))
        {
            failedToFindCover = true;
        }

        // Duck back down behind low cover and reload if low on ammo
        isPeeking = false;
        dog.npc.isCrouching = true;
        dog.npc.currentAimMode = AimMode.ForceLower;
        TryTacticalReloadBehindCover(dog);

        currentPeekCount++;
        if (currentPeekCount >= MaxPeeksBeforeMoving)
        {
            blacklistedCovers[currentCover] = targetPosition;
            failedToFindCover = true;
            currentPeekCount = 0;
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
        float timer = 0f;
        while (timer < duration)
        {
            // Cut peek short and duck back into cover immediately if gun runs dry
            if (!dog.npc.inCover || !dog.targeting.HasTarget || IsWeaponReloadingOrEmpty(dog))
            {
                yield break;
            }
            timer += Time.deltaTime;
            yield return null;
        }
    }

    // Optional: call this from your NPC health/damage script when hit behind cover
    public void OnTakeDamageInCover()
    {
        if (myDog != null && myDog.npc.inCover && !isPeeking && !isRisingToPeek)
        {
            if (currentCover != null && myDog.targeting.HasTarget)
            {
                blacklistedCovers[currentCover] = myDog.targeting.TargetPosition;
            }
            forceReevaluateCover = true;
        }
    }

    private bool IsCoverFlanked(Dog dog)
    {
        if (currentCover == null || !dog.npc.inCover || !dog.targeting.HasTarget)
        {
            return false;
        }

        Vector3 targetPos = dog.targeting.TargetPosition;

        // 1. Enemy rushed inside minimum safe distance
        if (Vector3.Distance(currentCover.transform.position, targetPos) < MinTargetDistance)
        {
            return true;
        }

        // 2. Enemy moved around to the side or behind our wall
        Vector3 dirToTarget = (targetPos - currentCover.transform.position).normalized;
        float coverAngle = Vector3.Dot(currentCover.transform.forward, dirToTarget);

        return coverAngle > FlankBreakSensitivity;
    }

    private bool IsLowCover(CoverSpline spline, bool drawDebug = false)
    {
        // Hide() guarantees spline.transform.forward points away from the enemy (safe side)
        Vector3 safeSideDir = spline.transform.forward;
        safeSideDir.y = 0f;
        if (safeSideDir.sqrMagnitude < 0.001f) return false;
        safeSideDir.Normalize();

        Vector3 intoWallDir = -safeSideDir;
        Vector3 midPoint = Vector3.Lerp(spline.GetWorldPoint(0), spline.GetWorldPoint(1), 0.5f);

        // Start 0.4m out on the safe side and probe straight into the obstacle at 1.4m height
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
            // Red = High Cover detected, Green = Low Cover detected
            Debug.DrawRay(rayOrigin, intoWallDir * CoverProbeDistance, blockedAtHighHeight ? Color.red : Color.green, 2.0f);
        }

        return !blockedAtHighHeight;
    }

    private Vector3 GetOptimalAnchorPoint(CoverSpline spline, Vector3 targetPos, Vector3 npcPos)
    {
        Vector3 node0 = spline.GetWorldPoint(0);
        Vector3 node1 = spline.GetWorldPoint(1);
        Vector3 wallVec = node1 - node0;
        float wallLength = wallVec.magnitude;
        if (wallLength < 0.01f) return node0;

        Vector3 coverDirection = wallVec / wallLength;

        if (IsLowCover(spline))
        {
            float margin = Mathf.Min(0.5f, wallLength * 0.4f);
            float proj = Mathf.Clamp(Vector3.Dot(npcPos - node0, coverDirection), margin, wallLength - margin);
            return node0 + (coverDirection * proj);
        }

        // Original High Cover corner anchor
        float dist0 = Vector3.Distance(node0, targetPos);
        float dist1 = Vector3.Distance(node1, targetPos);
        float insetBuffer = Mathf.Min(0.2f, wallLength * 0.25f);

        if (dist0 < dist1)
        {
            return node0 + (coverDirection * insetBuffer);
        }
        else
        {
            return node1 - (coverDirection * insetBuffer);
        }
    }

    private bool AgentReachedDestination(NavMeshAgent agent)
    {
        if (agent.pathPending) return false;
        if (agent.remainingDistance <= agent.stoppingDistance + 1.0f) return true;
        if (!agent.hasPath || agent.pathStatus == NavMeshPathStatus.PathInvalid) return true;

        return false;
    }
}