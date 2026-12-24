using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public struct SpawnPose
{
    public Vector3 position;
    public Quaternion rotation;
    public bool startedInCover;
    public bool isLowCover;
}

public class BattleSpawnZone : MonoBehaviour
{
    [Header("Zone Footprint (Width = X, Depth = Z, Height = Y for Cover Scan)")]
    public Vector3 zoneSize = new Vector3(14f, 6f, 6f);
    public float minUnitSpacing = 1.8f;
    public float navMeshSampleRadius = 4.5f;
    public Color gizmoColor = new Color(0.2f, 0.7f, 1.0f, 0.25f);

    private static readonly Collider[] coverScanBuffer = new Collider[512];

    public Vector3 GetWorldSize()
    {
        Vector3 s = transform.lossyScale;
        return new Vector3(
            Mathf.Abs(zoneSize.x * s.x),
            Mathf.Abs(zoneSize.y * s.y),
            Mathf.Abs(zoneSize.z * s.z)
        );
    }

    // Open Battle / Exterior Attacker staging: staggered loose tactical line facing targetFacingPoint
    public void GenerateFormationPoses(int unitCount, Vector3 faceTowardPoint, List<SpawnPose> outPoses, int areaMask = NavMesh.AllAreas)
    {
        outPoses.Clear();
        if (unitCount <= 0) return;

        Vector3 worldSize = GetWorldSize();

        Vector3 toFacing = faceTowardPoint - transform.position;
        toFacing.y = 0f;
        Quaternion baseFacing = toFacing.sqrMagnitude > 0.1f
            ? Quaternion.LookRotation(toFacing.normalized)
            : transform.rotation;

        int maxCols = Mathf.Max(1, Mathf.FloorToInt(worldSize.x / Mathf.Max(1.0f, minUnitSpacing)));
        int cols = Mathf.Min(unitCount, maxCols);
        int rows = Mathf.CeilToInt((float)unitCount / cols);

        float colStep = cols > 1 ? worldSize.x / cols : 0f;
        float rowStep = rows > 1 ? Mathf.Min(worldSize.z / rows, minUnitSpacing * 1.35f) : 0f;

        List<Vector3> usedPositions = new List<Vector3>(unitCount);

        for (int i = 0; i < unitCount; i++)
        {
            int row = i / cols;
            int col = i % cols;
            int unitsInThisRow = (row == rows - 1) ? (unitCount - row * cols) : cols;

            float xOffset = (col - (unitsInThisRow - 1) * 0.5f) * colStep;
            float zOffset = -row * rowStep;

            xOffset += Random.Range(-0.4f, 0.4f);
            zOffset += Random.Range(-0.35f, 0.35f);

            Vector3 worldOffset = new Vector3(
                Mathf.Clamp(xOffset, -worldSize.x * 0.48f, worldSize.x * 0.48f),
                0f,
                Mathf.Clamp(zOffset, -worldSize.z * 0.48f, worldSize.z * 0.48f)
            );

            Vector3 worldCandidate = transform.position + transform.rotation * worldOffset;
            Vector3 safePos = ResolveSpacedNavMeshPosition(worldCandidate, usedPositions, areaMask);
            usedPositions.Add(safePos);

            outPoses.Add(new SpawnPose
            {
                position = safePos,
                rotation = baseFacing,
                startedInCover = false,
                isLowCover = false
            });
        }
    }

    // Closed Battle Defenders: auto-slots ~65% behind Interior CoverSplines facing breach, rest as Interior reserves
    public void GenerateCoverDefensePoses(
        int unitCount,
        Vector3 breachOrigin,
        LayerMask coverLayers,
        float coverFillRatio,
        List<SpawnPose> outPoses,
        int areaMask = NavMesh.AllAreas)
    {
        outPoses.Clear();
        if (unitCount <= 0) return;

        Vector3 worldSize = GetWorldSize();
        bool strictArea = areaMask != NavMesh.AllAreas;
        float reserveSampleRadius = strictArea ? 2.2f : navMeshSampleRadius;

        int desiredCoverCount = Mathf.RoundToInt(unitCount * Mathf.Clamp01(coverFillRatio));
        List<Vector3> usedPositions = new List<Vector3>(unitCount);

        int hitCount = 0;
        int validSplineCount = 0;
        int rejectedNav = 0;
        int rejectedXZ = 0;
        int rejectedSpacing = 0;

        if (desiredCoverCount > 0)
        {
            if (coverLayers.value == 0)
            {
                Debug.LogWarning("[BattleSpawnZone] coverLayers is empty on BattleMapSpawner! Assign your CoverSpline layer so OverlapBox doesn't fill with walls.");
            }

            int mask = coverLayers.value != 0 ? coverLayers.value : Physics.AllLayers;
            hitCount = Physics.OverlapBoxNonAlloc(
                transform.position,
                worldSize * 0.5f,
                coverScanBuffer,
                transform.rotation,
                mask,
                QueryTriggerInteraction.Collide
            );

            List<CoverSpline> validSplines = new List<CoverSpline>(32);
            HashSet<CoverSpline> seenSplines = new HashSet<CoverSpline>();

            for (int i = 0; i < hitCount; i++)
            {
                if (coverScanBuffer[i] == null) continue;

                CoverSpline spline = coverScanBuffer[i].GetComponent<CoverSpline>()
                    ?? coverScanBuffer[i].GetComponentInParent<CoverSpline>();
                if (spline == null || !seenSplines.Add(spline)) continue;

                Vector3 toBreach = breachOrigin - spline.transform.position;
                toBreach.y = 0f;
                if (toBreach.sqrMagnitude < 1.0f) continue;

                float dot = Vector3.Dot(spline.transform.forward, toBreach.normalized);
                if (dot <= -0.20f)
                {
                    validSplines.Add(spline);
                }
            }

            validSplineCount = validSplines.Count;

            for (int i = validSplines.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (validSplines[i], validSplines[j]) = (validSplines[j], validSplines[i]);
            }

            int wallCheckMask = coverLayers.value != 0
                ? (Physics.DefaultRaycastLayers & ~coverLayers.value)
                : Physics.DefaultRaycastLayers;

            for (int i = 0; i < validSplines.Count && outPoses.Count < desiredCoverCount; i++)
            {
                CoverSpline spline = validSplines[i];
                Vector3 node0 = spline.GetWorldPoint(0);
                Vector3 node1 = spline.GetWorldPoint(1);
                Vector3 wallVec = node1 - node0;
                float wallLength = wallVec.magnitude;
                if (wallLength < 0.05f) continue;

                Vector3 coverDir = wallVec / wallLength;
                Vector3 coverDirFlat = new Vector3(coverDir.x, 0f, coverDir.z);
                if (coverDirFlat.sqrMagnitude < 0.001f) continue;
                coverDirFlat.Normalize();

                Vector3 mid = (node0 + node1) * 0.5f;
                Vector3 safeForward = spline.transform.forward;
                safeForward.y = 0f;
                if (safeForward.sqrMagnitude < 0.001f) continue;
                safeForward.Normalize();

                // 1. Validate Interior floor at cover midpoint (2.2m vertical reach, tight 0.85m XZ check)
                Vector3 midRawPos = mid + safeForward * 0.45f;
                if (!NavMesh.SamplePosition(midRawPos, out NavMeshHit midHit, 2.2f, areaMask))
                {
                    rejectedNav++;
                    continue;
                }

                if (strictArea)
                {
                    float dx = midHit.position.x - midRawPos.x;
                    float dz = midHit.position.z - midRawPos.z;
                    if ((dx * dx + dz * dz) > 0.85f * 0.85f)
                    {
                        rejectedXZ++;
                        continue;
                    }
                }

                // 2. Detect Low vs High Cover (matches AiCoverMovement's 1.4m height probe)
                bool lowCover;
                if (!spline.autoDetectHeight)
                {
                    lowCover = spline.heightType == CoverHeight.Low;
                }
                else
                {
                    Vector3 probeOrigin = new Vector3(mid.x, midHit.position.y + 1.4f, mid.z) + safeForward * 0.4f;
                    bool blockedHigh = Physics.Raycast(
                        probeOrigin,
                        -safeForward,
                        2.0f,
                        wallCheckMask,
                        QueryTriggerInteraction.Ignore
                    );
                    lowCover = !blockedHigh;
                }

                Vector3 finalPos = midHit.position;
                Quaternion faceDir = Quaternion.LookRotation(-safeForward);

                // 3. High Cover -> tuck near the open corner edge and watch diagonally past it
                if (!lowCover)
                {
                    float inset = Mathf.Min(0.25f, wallLength * 0.25f);
                    bool preferNode0 = Vector3.Distance(node0, breachOrigin) <= Vector3.Distance(node1, breachOrigin);

                    Vector3 anchor0 = node0 + coverDir * inset + safeForward * 0.55f;
                    Vector3 anchor1 = node1 - coverDir * inset + safeForward * 0.55f;

                    Vector3 watch0 = (-coverDirFlat * 0.80f - safeForward * 0.60f).normalized;
                    Vector3 watch1 = (coverDirFlat * 0.80f - safeForward * 0.60f).normalized;

                    Vector3 primaryAnchor = preferNode0 ? anchor0 : anchor1;
                    Vector3 primaryWatch = preferNode0 ? watch0 : watch1;
                    Vector3 altAnchor = preferNode0 ? anchor1 : anchor0;
                    Vector3 altWatch = preferNode0 ? watch1 : watch0;

                    bool primaryClear = !Physics.Raycast(
                        new Vector3(primaryAnchor.x, midHit.position.y + 1.45f, primaryAnchor.z),
                        primaryWatch,
                        1.8f,
                        wallCheckMask,
                        QueryTriggerInteraction.Ignore
                    );

                    Vector3 chosenAnchor = primaryClear ? primaryAnchor : altAnchor;
                    Vector3 chosenWatch = primaryClear ? primaryWatch : altWatch;

                    if (NavMesh.SamplePosition(chosenAnchor, out NavMeshHit edgeHit, 2.2f, areaMask))
                    {
                        float edx = edgeHit.position.x - chosenAnchor.x;
                        float edz = edgeHit.position.z - chosenAnchor.z;
                        if (!strictArea || (edx * edx + edz * edz) <= 0.85f * 0.85f)
                        {
                            finalPos = edgeHit.position;
                        }
                    }

                    faceDir = Quaternion.LookRotation(chosenWatch);
                }

                if (IsTooCloseToExisting(finalPos, usedPositions, minUnitSpacing * 0.85f))
                {
                    rejectedSpacing++;
                    continue;
                }

                usedPositions.Add(finalPos);

                outPoses.Add(new SpawnPose
                {
                    position = finalPos,
                    rotation = faceDir,
                    startedInCover = true,
                    isLowCover = lowCover
                });
            }
        }

        Debug.Log($"[ClosedRaid Defenders] Slotted: {outPoses.Count}/{desiredCoverCount} (Total: {unitCount}) | ValidSplines: {validSplineCount} | BoxHits: {hitCount} | Rej(nav:{rejectedNav}, xz:{rejectedXZ}, space:{rejectedSpacing})");

        // Fill remaining defenders strictly inside Interior rooms
        int reservesNeeded = unitCount - outPoses.Count;
        if (reservesNeeded > 0)
        {
            Vector3 toBreach = breachOrigin - transform.position;
            toBreach.y = 0f;
            Quaternion faceBreach = toBreach.sqrMagnitude > 0.1f
                ? Quaternion.LookRotation(toBreach.normalized)
                : transform.rotation;

            for (int i = 0; i < reservesNeeded; i++)
            {
                Vector3 bestPos = transform.position;
                bool foundValid = false;

                for (int attempt = 0; attempt < 20; attempt++)
                {
                    Vector3 randOffset = new Vector3(
                        Random.Range(-worldSize.x * 0.45f, worldSize.x * 0.45f),
                        0f,
                        Random.Range(-worldSize.z * 0.45f, worldSize.z * 0.45f)
                    );
                    Vector3 candidate = transform.position + transform.rotation * randOffset;

                    if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, reserveSampleRadius, areaMask))
                    {
                        bestPos = hit.position;
                        foundValid = true;
                        if (!IsTooCloseToExisting(hit.position, usedPositions, minUnitSpacing))
                            break;
                    }
                }

                if (!foundValid && NavMesh.SamplePosition(transform.position, out NavMeshHit centerHit, Mathf.Max(worldSize.x, worldSize.z) * 0.5f, areaMask))
                {
                    bestPos = centerHit.position;
                }

                usedPositions.Add(bestPos);
                outPoses.Add(new SpawnPose
                {
                    position = bestPos,
                    rotation = faceBreach,
                    startedInCover = false,
                    isLowCover = false
                });
            }
        }
    }

    private Vector3 ResolveSpacedNavMeshPosition(Vector3 preferredWorldPos, List<Vector3> usedPositions, int areaMask)
    {
        if (NavMesh.SamplePosition(preferredWorldPos, out NavMeshHit initialHit, navMeshSampleRadius, areaMask)
            && !IsTooCloseToExisting(initialHit.position, usedPositions, minUnitSpacing))
        {
            return initialHit.position;
        }

        for (int attempt = 0; attempt < 8; attempt++)
        {
            float angle = (attempt / 8f) * Mathf.PI * 2f;
            float radius = minUnitSpacing * (1f + (attempt / 4) * 0.6f);
            Vector3 offset = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

            if (NavMesh.SamplePosition(preferredWorldPos + offset, out NavMeshHit hit, navMeshSampleRadius, areaMask)
                && !IsTooCloseToExisting(hit.position, usedPositions, minUnitSpacing * 0.85f))
            {
                return hit.position;
            }
        }

        return NavMesh.SamplePosition(transform.position, out NavMeshHit centerHit, navMeshSampleRadius * 2f, areaMask)
            ? centerHit.position
            : preferredWorldPos;
    }

    private static bool IsTooCloseToExisting(Vector3 pos, List<Vector3> used, float minDist)
    {
        float minSqr = minDist * minDist;
        for (int i = 0; i < used.Count; i++)
        {
            if ((pos - used[i]).sqrMagnitude < minSqr) return true;
        }
        return false;
    }

    private void OnDrawGizmos()
    {
        Matrix4x4 prevMatrix = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.color = gizmoColor;
        Gizmos.DrawCube(Vector3.zero, zoneSize);

        Color wire = gizmoColor;
        wire.a = 0.9f;
        Gizmos.color = wire;
        Gizmos.DrawWireCube(Vector3.zero, zoneSize);

        Gizmos.DrawRay(Vector3.zero, Vector3.forward * (zoneSize.z * 0.5f + 1.5f));
        Gizmos.matrix = prevMatrix;
    }
}