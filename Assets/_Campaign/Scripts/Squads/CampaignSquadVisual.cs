using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Renders a gang squad's faction banner color, selection ring, and Total War-style movement range circle.
    /// </summary>
    [ExecuteAlways]
    public class CampaignSquadVisual : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly Color DefaultFactionColor = new Color(0.6f, 0.62f, 0.66f, 1f);

        [Header("References")]
        [SerializeField] private CampaignGangSquad squad;
        [SerializeField] private Renderer flagRenderer;
        [SerializeField] private LineRenderer selectionRingRenderer;
        [SerializeField] private LineRenderer rangeRingRenderer;

        [Header("Visual Settings")]
        [SerializeField] private Color selectionRingColor = new Color(1f, 0.82f, 0.2f, 0.95f);
        [SerializeField] private Color rangeRingColor = new Color(0.22f, 0.92f, 0.65f, 0.8f);
        [SerializeField] private float selectionRingPadding = 0.5f;
        [SerializeField] private int circleSegments = 56;

        private MaterialPropertyBlock _propertyBlock;
        private bool _isSelected;
        private float? _previewRangeOverride;

        private void Awake()
        {
            if (squad == null)
            {
                squad = GetComponent<CampaignGangSquad>();
            }

            RefreshVisual();
        }

        private void OnEnable()
        {
            if (squad == null)
            {
                squad = GetComponent<CampaignGangSquad>();
            }

            if (squad != null)
            {
                squad.OnSquadChanged += RefreshVisual;
            }

            RefreshVisual();
        }

        private void OnDisable()
        {
            if (squad != null)
            {
                squad.OnSquadChanged -= RefreshVisual;
            }
        }

        private void OnValidate()
        {
            circleSegments = Mathf.Clamp(circleSegments, 16, 128);
            RefreshVisual();
        }

        public void SetSelected(bool selected)
        {
            _isSelected = selected;
            if (!selected)
            {
                _previewRangeOverride = null;
            }
            RefreshVisual();
        }

        public void SetPreviewRangeOverride(float? previewRange)
        {
            _previewRangeOverride = previewRange;
            UpdateRangeRing();
        }

        public void RefreshVisual()
        {
            if (squad == null)
            {
                squad = GetComponent<CampaignGangSquad>();
            }

            Color factionColor = (squad != null && squad.OwnerFaction != null)
                ? squad.OwnerFaction.FactionColor
                : DefaultFactionColor;

            UpdateFlagColor(factionColor);
            UpdateSelectionRing();
            UpdateRangeRing();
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

        private void UpdateSelectionRing()
        {
            if (selectionRingRenderer == null)
            {
                return;
            }

            bool show = Application.isPlaying && _isSelected;
            selectionRingRenderer.enabled = show;
            if (!show)
            {
                return;
            }

            float radius = (squad != null ? squad.SquadRadius : 1.4f) + selectionRingPadding;
            DrawCircle(selectionRingRenderer, radius, 0.16f, selectionRingColor, 28);
        }

        private void UpdateRangeRing()
        {
            if (rangeRingRenderer == null)
            {
                return;
            }

            float range = _previewRangeOverride.HasValue
                ? _previewRangeOverride.Value
                : (squad != null ? squad.RemainingMovementRange : 0f);
            bool canShowRange = Application.isPlaying && _isSelected && squad != null && squad.CanPlayerControl && range > 0.25f;
            rangeRingRenderer.enabled = canShowRange;
            if (!canShowRange)
            {
                return;
            }

            DrawCircle(rangeRingRenderer, range, 0.22f, rangeRingColor, circleSegments);
        }

        public static void DrawCircle(LineRenderer lr, float radius, float width, Color color, int segments)
        {
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.alignment = LineAlignment.TransformZ;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.startColor = color;
            lr.endColor = color;

            if (lr.positionCount != segments)
            {
                lr.positionCount = segments;
            }

            float step = (Mathf.PI * 2f) / segments;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * step;
                lr.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
            }
        }
    }
}

