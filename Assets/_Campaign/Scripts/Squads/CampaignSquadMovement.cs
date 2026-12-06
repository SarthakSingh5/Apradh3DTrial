using System;
using System.Collections.Generic;
using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Handles Total War-style open movement across the flat campaign map,
    /// steering around base footprints and drawing the active movement path.
    /// </summary>
    public class CampaignSquadMovement : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CampaignGangSquad squad;
        [SerializeField] private Transform visualPivot;
        [SerializeField] private LineRenderer pathLineRenderer;
        [SerializeField] private CampaignMapBounds mapBounds;

        [Header("Movement Settings")]
        [SerializeField] private float moveSpeed = 12f;
        [SerializeField] private float turnSpeed = 540f;
        [SerializeField] private float baseClearancePadding = 0.6f;
        [SerializeField] private float pathLineHeight = 0.06f;
        [SerializeField] private float pathLineWidth = 0.24f;
        [SerializeField] private Color pathLineColor = new Color(1f, 0.85f, 0.25f, 0.95f);

        private readonly List<Vector3> _waypoints = new List<Vector3>();
        private CampaignBaseNode[] _cachedBases;

        public bool IsMoving => _waypoints.Count > 0;

        public event Action OnMoveStarted;
        public event Action OnArrivedAtDestination;
        public event Action OnMovementCancelled;

        private void Awake()
        {
            if (squad == null)
            {
                squad = GetComponent<CampaignGangSquad>();
            }

            if (mapBounds == null)
            {
                mapBounds = FindFirstObjectByType<CampaignMapBounds>();
            }

            RefreshBaseCache();

            if (pathLineRenderer != null)
            {
                pathLineRenderer.enabled = false;
            }
        }

        private void Update()
        {
            if (_waypoints.Count == 0)
            {
                if (pathLineRenderer != null && pathLineRenderer.enabled)
                {
                    pathLineRenderer.enabled = false;
                }
                return;
            }

            float budget = squad != null ? squad.RemainingMovementRange : float.MaxValue;
            if (budget <= 0.001f)
            {
                _waypoints.Clear();
                if (pathLineRenderer != null)
                {
                    pathLineRenderer.enabled = false;
                }
                OnArrivedAtDestination?.Invoke();
                return;
            }

            float stepDistance = Mathf.Min(moveSpeed * Time.deltaTime, budget);
            Vector3 currentPos = squad != null ? squad.GroundPosition : new Vector3(transform.position.x, 0f, transform.position.z);

            while (stepDistance > 0.0001f && _waypoints.Count > 0)
            {
                Vector3 target = _waypoints[0];
                Vector3 toTarget = target - currentPos;
                toTarget.y = 0f;
                float distToWaypoint = toTarget.magnitude;

                if (distToWaypoint <= stepDistance)
                {
                    currentPos = target;
                    stepDistance -= distToWaypoint;
                    squad?.ConsumeMovement(distToWaypoint);
                    RotateVisualTowards(toTarget);
                    _waypoints.RemoveAt(0);
                }
                else
                {
                    Vector3 dir = toTarget / distToWaypoint;
                    currentPos += dir * stepDistance;
                    squad?.ConsumeMovement(stepDistance);
                    RotateVisualTowards(dir);
                    stepDistance = 0f;
                }
            }

            transform.position = new Vector3(currentPos.x, 0f, currentPos.z);
            UpdatePathLineVisual();

            if (_waypoints.Count == 0)
            {
                OnArrivedAtDestination?.Invoke();
            }
        }

        /// <summary>
        /// Computes an obstacle-avoiding path within remaining movement range and starts marching.
        /// </summary>
        public void MoveTo(Vector3 rawDestination)
        {
            if (squad == null || squad.RemainingMovementRange <= 0.05f)
            {
                return;
            }

            if (_cachedBases == null || _cachedBases.Length == 0)
            {
                RefreshBaseCache();
            }

            Vector3 start = squad.GroundPosition;
            Vector3 dest = SanitizePoint(new Vector3(rawDestination.x, 0f, rawDestination.z));

            if (Vector3.Distance(start, dest) < 0.1f)
            {
                return;
            }

            List<Vector3> path = BuildDetourPath(start, dest);
            TrimPathToRange(start, path, squad.RemainingMovementRange);
            if (path.Count > 0)
            {
                path[path.Count - 1] = SanitizePoint(path[path.Count - 1]);
            }

            _waypoints.Clear();
            _waypoints.AddRange(path);
            UpdatePathLineVisual();
            OnMoveStarted?.Invoke();
        }

        public Vector3 GetBaseApproachPoint(CampaignBaseNode targetBase)
        {
            if (targetBase == null)
            {
                return squad != null ? squad.GroundPosition : transform.position;
            }

            Vector3 rawPoint = ComputeApproachPoint(targetBase.GroundPosition, GetBaseApproachRadius(targetBase));
            return mapBounds != null ? mapBounds.ClampPosition(rawPoint) : rawPoint;
        }

        public bool IsWithinAttackRange(CampaignBaseNode targetBase, float tolerance = 1.25f)
        {
            if (targetBase == null)
            {
                return false;
            }

            Vector3 squadPos = squad != null ? squad.GroundPosition : new Vector3(transform.position.x, 0f, transform.position.z);
            float dist = Vector3.Distance(squadPos, targetBase.GroundPosition);
            return dist <= GetBaseApproachRadius(targetBase) + tolerance;
        }

        private float GetBaseApproachRadius(CampaignBaseNode targetBase)
        {
            Vector2 footprint = targetBase.FootprintSize;
            float radiusOffset = (squad != null ? squad.SquadRadius : 1.4f) + baseClearancePadding;
            return (Mathf.Max(footprint.x, footprint.y) * 0.5f) + radiusOffset + 0.15f;
        }

        public Vector3 GetSquadApproachPoint(CampaignGangSquad targetSquad)
        {
            if (targetSquad == null)
            {
                return squad != null ? squad.GroundPosition : transform.position;
            }

            return SanitizePoint(ComputeApproachPoint(targetSquad.GroundPosition, GetSquadApproachRadius(targetSquad)));
        }

        public bool IsWithinClashRange(CampaignGangSquad targetSquad, float tolerance = 1.25f)
        {
            if (targetSquad == null)
            {
                return false;
            }

            Vector3 squadPos = squad != null ? squad.GroundPosition : new Vector3(transform.position.x, 0f, transform.position.z);
            float dist = Vector3.Distance(squadPos, targetSquad.GroundPosition);
            return dist <= GetSquadApproachRadius(targetSquad) + tolerance;
        }

        private float GetSquadApproachRadius(CampaignGangSquad targetSquad)
        {
            float selfRadius = squad != null ? squad.SquadRadius : 1.4f;
            return selfRadius + targetSquad.SquadRadius + 0.6f;
        }

        private Vector3 ComputeApproachPoint(Vector3 targetPos, float approachRadius)
        {
            Vector3 squadPos = squad != null ? squad.GroundPosition : new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 dirToSquad = squadPos - targetPos;
            dirToSquad.y = 0f;

            if (dirToSquad.sqrMagnitude < 0.001f)
            {
                dirToSquad = Vector3.back;
            }
            else
            {
                dirToSquad.Normalize();
            }

            return targetPos + (dirToSquad * approachRadius);
        }

        public void StopMovement()
        {
            _waypoints.Clear();
            if (pathLineRenderer != null)
            {
                pathLineRenderer.enabled = false;
            }

            OnMovementCancelled?.Invoke();
        }

        public void RefreshBaseCache()
        {
            _cachedBases = FindObjectsByType<CampaignBaseNode>(FindObjectsSortMode.None);
        }

        private Vector3 SanitizePoint(Vector3 point)
        {
            point.y = 0f;
            if (mapBounds != null)
            {
                point = mapBounds.ClampPosition(point);
            }

            if (_cachedBases == null)
            {
                return point;
            }

            float radiusOffset = (squad != null ? squad.SquadRadius : 1.4f) + baseClearancePadding;

            for (int i = 0; i < _cachedBases.Length; i++)
            {
                CampaignBaseNode baseNode = _cachedBases[i];
                if (baseNode == null) continue;

                Vector3 center = baseNode.GroundPosition;
                Vector2 footprint = baseNode.FootprintSize;
                float blockerRadius = (Mathf.Max(footprint.x, footprint.y) * 0.5f) + radiusOffset;

                Vector3 offset = point - center;
                offset.y = 0f;
                float dist = offset.magnitude;

                if (dist < blockerRadius)
                {
                    Vector3 pushDir = dist > 0.001f ? offset / dist : (point - squad.GroundPosition).normalized;
                    if (pushDir.sqrMagnitude < 0.001f) pushDir = Vector3.forward;
                    point = center + (pushDir * (blockerRadius + 0.1f));
                }
            }

            if (mapBounds != null)
            {
                point = mapBounds.ClampPosition(point);
            }

            return point;
        }

        private List<Vector3> BuildDetourPath(Vector3 start, Vector3 end)
        {
            List<Vector3> points = new List<Vector3> { start, end };
            if (_cachedBases == null)
            {
                points.RemoveAt(0);
                return points;
            }

            float radiusOffset = (squad != null ? squad.SquadRadius : 1.4f) + baseClearancePadding;
            const int maxPasses = 4;
            const int maxPoints = 16;

            for (int pass = 0; pass < maxPasses && points.Count < maxPoints; pass++)
            {
                bool inserted = false;

                for (int i = 0; i < points.Count - 1; i++)
                {
                    Vector3 a = points[i];
                    Vector3 b = points[i + 1];

                    if (TryFindBlockingBase(a, b, radiusOffset, out Vector3 detourPoint))
                    {
                        points.Insert(i + 1, detourPoint);
                        inserted = true;
                        break;
                    }
                }

                if (!inserted)
                {
                    break;
                }
            }

            points.RemoveAt(0); // Remove start point so list contains only target waypoints
            return points;
        }

        private bool TryFindBlockingBase(Vector3 a, Vector3 b, float radiusOffset, out Vector3 detourPoint)
        {
            detourPoint = Vector3.zero;
            Vector3 ab = b - a;
            ab.y = 0f;
            float abSqr = ab.sqrMagnitude;
            if (abSqr < 0.01f)
            {
                return false;
            }

            for (int i = 0; i < _cachedBases.Length; i++)
            {
                CampaignBaseNode baseNode = _cachedBases[i];
                if (baseNode == null) continue;

                Vector3 center = baseNode.GroundPosition;
                Vector2 footprint = baseNode.FootprintSize;
                float blockerRadius = (Mathf.Max(footprint.x, footprint.y) * 0.5f) + radiusOffset;

                float t = Mathf.Clamp01(Vector3.Dot(center - a, ab) / abSqr);
                Vector3 closest = a + (ab * t);
                Vector3 fromCenter = closest - center;
                fromCenter.y = 0f;

                if (fromCenter.magnitude < blockerRadius - 0.05f)
                {
                    Vector3 dir = fromCenter.sqrMagnitude > 0.001f
                        ? fromCenter.normalized
                        : Vector3.Cross(Vector3.up, ab).normalized;

                    detourPoint = SanitizePoint(center + (dir * (blockerRadius + 0.25f)));
                    return true;
                }
            }

            return false;
        }

        private static void TrimPathToRange(Vector3 start, List<Vector3> waypoints, float maxDistance)
        {
            float accumulated = 0f;
            Vector3 prev = start;

            for (int i = 0; i < waypoints.Count; i++)
            {
                Vector3 next = waypoints[i];
                float segLen = Vector3.Distance(prev, next);

                if (accumulated + segLen >= maxDistance)
                {
                    float remaining = Mathf.Max(0f, maxDistance - accumulated);
                    Vector3 dir = segLen > 0.0001f ? (next - prev) / segLen : Vector3.zero;
                    waypoints[i] = prev + (dir * remaining);

                    int removeStart = i + 1;
                    if (removeStart < waypoints.Count)
                    {
                        waypoints.RemoveRange(removeStart, waypoints.Count - removeStart);
                    }
                    return;
                }

                accumulated += segLen;
                prev = next;
            }
        }

        private void RotateVisualTowards(Vector3 direction)
        {
            if (visualPivot == null || direction.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Quaternion targetRot = Quaternion.LookRotation(direction.normalized, Vector3.up);
            visualPivot.rotation = Quaternion.RotateTowards(visualPivot.rotation, targetRot, turnSpeed * Time.deltaTime);
        }

        private void UpdatePathLineVisual()
        {
            if (pathLineRenderer == null)
            {
                return;
            }

            if (_waypoints.Count == 0)
            {
                pathLineRenderer.enabled = false;
                return;
            }

            pathLineRenderer.enabled = true;
            pathLineRenderer.useWorldSpace = true;
            pathLineRenderer.loop = false;
            pathLineRenderer.startWidth = pathLineWidth;
            pathLineRenderer.endWidth = pathLineWidth;
            pathLineRenderer.startColor = pathLineColor;
            pathLineRenderer.endColor = pathLineColor;

            int count = _waypoints.Count + 1;
            if (pathLineRenderer.positionCount != count)
            {
                pathLineRenderer.positionCount = count;
            }

            Vector3 current = squad != null ? squad.GroundPosition : transform.position;
            pathLineRenderer.SetPosition(0, new Vector3(current.x, pathLineHeight, current.z));

            for (int i = 0; i < _waypoints.Count; i++)
            {
                Vector3 wp = _waypoints[i];
                pathLineRenderer.SetPosition(i + 1, new Vector3(wp.x, pathLineHeight, wp.z));
            }
        }

        private void OnValidate()
        {
            moveSpeed = Mathf.Max(0.5f, moveSpeed);
            turnSpeed = Mathf.Max(60f, turnSpeed);
            baseClearancePadding = Mathf.Max(0f, baseClearancePadding);
            pathLineWidth = Mathf.Max(0.05f, pathLineWidth);
        }
    }
}

