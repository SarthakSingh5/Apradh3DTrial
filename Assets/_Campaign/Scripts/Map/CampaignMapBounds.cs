using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Defines the playable rectangular bounds of the flat campaign map plane on the XZ plane.
    /// Used by camera and future map systems as a single source of truth.
    /// </summary>
    public class CampaignMapBounds : MonoBehaviour
    {
        [Header("Map Dimensions (World Units)")]
        [SerializeField] private Vector2 mapSize = new Vector2(100f, 100f);
        [SerializeField] private float edgePadding = 6f;
        [SerializeField] private float movementRangeMultiplier = 1f;

        public Vector2 MapSize => mapSize;
        public float EdgePadding => edgePadding;
        public float MovementRangeMultiplier => Mathf.Max(0.1f, movementRangeMultiplier);

        /// <summary>
        /// Clamps a world-space target position within the padded XZ bounds of the map plane.
        /// Preserves the input Y coordinate.
        /// </summary>
        public Vector3 ClampPosition(Vector3 worldPosition)
        {
            Vector3 center = transform.position;
            float halfWidth = Mathf.Max(0f, (mapSize.x * 0.5f) - edgePadding);
            float halfLength = Mathf.Max(0f, (mapSize.y * 0.5f) - edgePadding);

            float clampedX = Mathf.Clamp(worldPosition.x, center.x - halfWidth, center.x + halfWidth);
            float clampedZ = Mathf.Clamp(worldPosition.z, center.z - halfLength, center.z + halfLength);

            return new Vector3(clampedX, worldPosition.y, clampedZ);
        }

        /// <summary>
        /// Updates mapSize from a Unity Plane (10x10 units at scale 1) attached to this Transform.
        /// </summary>
        public void SyncFromUnityPlaneTransform()
        {
            Vector3 scale = transform.lossyScale;
            mapSize = new Vector2(Mathf.Abs(scale.x) * 10f, Mathf.Abs(scale.z) * 10f);
        }

        private void OnValidate()
        {
            mapSize.x = Mathf.Max(10f, mapSize.x);
            mapSize.y = Mathf.Max(10f, mapSize.y);
            float maxPadding = Mathf.Min(mapSize.x, mapSize.y) * 0.45f;
            edgePadding = Mathf.Clamp(edgePadding, 0f, maxPadding);
            movementRangeMultiplier = Mathf.Max(0.1f, movementRangeMultiplier);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 center = transform.position;

            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
            Gizmos.DrawWireCube(center, new Vector3(mapSize.x, 0.1f, mapSize.y));

            float clampedW = Mathf.Max(0f, mapSize.x - (edgePadding * 2f));
            float clampedL = Mathf.Max(0f, mapSize.y - (edgePadding * 2f));
            Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.9f);
            Gizmos.DrawWireCube(center, new Vector3(clampedW, 0.1f, clampedL));
        }
    }
}

