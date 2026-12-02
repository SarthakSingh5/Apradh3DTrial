using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Displays a base's faction ownership via a colored flag banner and ground border ring
    /// without tinting the 3D base building model itself.
    /// </summary>
    [ExecuteAlways]
    public class CampaignBaseOwnershipVisual : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly Color UnclaimedColor = new Color(0.55f, 0.55f, 0.58f, 1f);

        [Header("References")]
        [SerializeField] private CampaignBaseNode baseNode;
        [SerializeField] private Renderer flagRenderer;
        [SerializeField] private LineRenderer groundRingRenderer;

        [Header("Ground Ring Settings")]
        [SerializeField] private float ringPadding = 1.6f;
        [SerializeField] private float ringWidth = 0.28f;
        [SerializeField] private int ringSegments = 40;

        private MaterialPropertyBlock _propertyBlock;

        private void Awake()
        {
            if (baseNode == null)
            {
                baseNode = GetComponent<CampaignBaseNode>();
            }

            RefreshVisual();
        }

        private void OnEnable()
        {
            if (baseNode == null)
            {
                baseNode = GetComponent<CampaignBaseNode>();
            }

            if (baseNode != null)
            {
                baseNode.OnOwnerChanged += HandleOwnerChanged;
            }

            RefreshVisual();
        }

        private void OnDisable()
        {
            if (baseNode != null)
            {
                baseNode.OnOwnerChanged -= HandleOwnerChanged;
            }
        }

        private void OnValidate()
        {
            ringPadding = Mathf.Max(0.1f, ringPadding);
            ringWidth = Mathf.Max(0.05f, ringWidth);
            ringSegments = Mathf.Clamp(ringSegments, 12, 96);
            RefreshVisual();
        }

        public void RefreshVisual()
        {
            if (baseNode == null)
            {
                baseNode = GetComponent<CampaignBaseNode>();
            }

            Color factionColor = (baseNode != null && baseNode.OwnerFaction != null)
                ? baseNode.OwnerFaction.FactionColor
                : UnclaimedColor;

            UpdateFlagColor(factionColor);
            UpdateGroundRing(factionColor);
        }

        private void HandleOwnerChanged(CampaignFactionData _)
        {
            RefreshVisual();
        }

        private void UpdateFlagColor(Color color)
        {
            if (flagRenderer == null)
            {
                return;
            }

            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            flagRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, color);
            _propertyBlock.SetColor(ColorId, color);
            flagRenderer.SetPropertyBlock(_propertyBlock);
        }

        private void UpdateGroundRing(Color color)
        {
            if (groundRingRenderer == null)
            {
                return;
            }

            Vector2 footprint = baseNode != null ? baseNode.FootprintSize : new Vector2(4f, 4f);
            float radius = (Mathf.Max(footprint.x, footprint.y) * 0.5f) + ringPadding;

            groundRingRenderer.useWorldSpace = false;
            groundRingRenderer.loop = true;
            groundRingRenderer.alignment = LineAlignment.TransformZ;
            groundRingRenderer.startWidth = ringWidth;
            groundRingRenderer.endWidth = ringWidth;

            Color ringColor = new Color(color.r, color.g, color.b, 0.9f);
            groundRingRenderer.startColor = ringColor;
            groundRingRenderer.endColor = ringColor;

            if (groundRingRenderer.positionCount != ringSegments)
            {
                groundRingRenderer.positionCount = ringSegments;
            }

            float angleStep = (Mathf.PI * 2f) / ringSegments;
            for (int i = 0; i < ringSegments; i++)
            {
                float angle = i * angleStep;
                groundRingRenderer.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
            }
        }
    }
}

