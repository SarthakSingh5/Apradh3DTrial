using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Apradh.Campaign
{
    /// <summary>
    /// Routes single-tap/click selection for bases and gang squads, plus tap-to-move commands
    /// while ignoring camera drags and UI clicks.
    /// </summary>
    public class CampaignBaseSelector : MonoBehaviour
    {
        private static readonly Plane GroundPlane = new Plane(Vector3.up, Vector3.zero);

        [Header("References")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Transform selectionIndicator;

        [Header("Selection Settings")]
        [SerializeField] private LayerMask selectionLayerMask = ~0;
        [SerializeField] private float tapThresholdPixels = 8f;
        [SerializeField] private float maxRayDistance = 500f;
        [SerializeField] private float rangeEdgeTolerance = 0.5f;

        [Header("Indicator Framing")]
        [SerializeField] private float indicatorPadding = 1.4f;
        [SerializeField] private float indicatorHeightOffset = 0.04f;
        [SerializeField] private float indicatorThickness = 0.06f;

        private bool _isTrackingPress;
        private bool _pressStartedOverUI;
        private Vector2 _pressScreenPos;

        public CampaignBaseNode SelectedBase { get; private set; }
        public CampaignGangSquad SelectedSquad { get; private set; }

        public event Action<CampaignBaseNode> OnBaseSelected;
        public event Action<CampaignGangSquad> OnSquadSelected;

        private void Awake()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }

            UpdateSelectionIndicator(null);
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || targetCamera == null)
            {
                return;
            }

            HandleRightClickMove(mouse);

            if (mouse.leftButton.wasPressedThisFrame)
            {
                _isTrackingPress = true;
                _pressStartedOverUI = IsPointerOverUI();
                _pressScreenPos = mouse.position.ReadValue();
                return;
            }

            if (!_isTrackingPress || !mouse.leftButton.wasReleasedThisFrame)
            {
                return;
            }

            _isTrackingPress = false;

            if (_pressStartedOverUI || IsPointerOverUI())
            {
                return;
            }

            Vector2 releaseScreenPos = mouse.position.ReadValue();
            if (Vector2.Distance(_pressScreenPos, releaseScreenPos) > tapThresholdPixels)
            {
                return;
            }

            HandleTap(releaseScreenPos);
        }

        public void SelectBase(CampaignBaseNode baseNode)
        {
            if (baseNode != null && SelectedSquad != null)
            {
                SelectSquad(null);
            }

            if (SelectedBase == baseNode)
            {
                return;
            }

            SelectedBase = baseNode;
            UpdateSelectionIndicator(SelectedBase);
            OnBaseSelected?.Invoke(SelectedBase);
        }

        public void SelectSquad(CampaignGangSquad squad)
        {
            if (squad != null && SelectedBase != null)
            {
                SelectBase(null);
            }

            if (SelectedSquad == squad)
            {
                return;
            }

            SetSquadVisualSelected(SelectedSquad, false);
            SelectedSquad = squad;
            SetSquadVisualSelected(SelectedSquad, true);
            OnSquadSelected?.Invoke(SelectedSquad);
        }

        public void ClearSelection()
        {
            ClearAllSelections();
        }

        public void ClearAllSelections()
        {
            SelectBase(null);
            SelectSquad(null);
        }

        private void HandleRightClickMove(Mouse mouse)
        {
            if (!mouse.rightButton.wasPressedThisFrame || IsPointerOverUI())
            {
                return;
            }

            if (SelectedSquad == null || !SelectedSquad.CanPlayerControl)
            {
                return;
            }

            if (TryGetGroundPoint(mouse.position.ReadValue(), out Vector3 groundPoint))
            {
                TryCommandSelectedSquadMove(groundPoint);
            }
        }

        private void HandleTap(Vector2 screenPosition)
        {
            Ray ray = targetCamera.ScreenPointToRay(screenPosition);
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, selectionLayerMask, QueryTriggerInteraction.Ignore))
            {
                CampaignGangSquad hitSquad = hit.collider.GetComponentInParent<CampaignGangSquad>();
                if (hitSquad != null)
                {
                    SelectSquad(hitSquad);
                    return;
                }

                CampaignBaseNode hitBase = hit.collider.GetComponentInParent<CampaignBaseNode>();
                if (hitBase != null)
                {
                    SelectBase(hitBase);
                    return;
                }
            }

            if (SelectedSquad != null &&
                SelectedSquad.CanPlayerControl &&
                TryGetGroundPoint(screenPosition, out Vector3 groundPoint) &&
                TryCommandSelectedSquadMove(groundPoint))
            {
                return;
            }

            ClearAllSelections();
        }

        private bool TryCommandSelectedSquadMove(Vector3 groundPoint)
        {
            if (SelectedSquad == null || SelectedSquad.RemainingMovementRange <= 0.05f)
            {
                return false;
            }

            float distance = Vector3.Distance(SelectedSquad.GroundPosition, groundPoint);
            if (distance > SelectedSquad.RemainingMovementRange + rangeEdgeTolerance)
            {
                return false;
            }

            CampaignSquadMovement movement = SelectedSquad.GetComponent<CampaignSquadMovement>();
            if (movement == null)
            {
                return false;
            }

            movement.MoveTo(groundPoint);
            return true;
        }

        private bool TryGetGroundPoint(Vector2 screenPosition, out Vector3 worldPoint)
        {
            Ray ray = targetCamera.ScreenPointToRay(screenPosition);
            if (GroundPlane.Raycast(ray, out float enter) && enter > 0f && enter < maxRayDistance)
            {
                worldPoint = ray.GetPoint(enter);
                worldPoint.y = 0f;
                return true;
            }

            worldPoint = Vector3.zero;
            return false;
        }

        private static void SetSquadVisualSelected(CampaignGangSquad squad, bool selected)
        {
            if (squad == null)
            {
                return;
            }

            CampaignSquadVisual visual = squad.GetComponent<CampaignSquadVisual>();
            if (visual != null)
            {
                visual.SetSelected(selected);
            }
        }

        private void UpdateSelectionIndicator(CampaignBaseNode baseNode)
        {
            if (selectionIndicator == null)
            {
                return;
            }

            if (baseNode == null)
            {
                selectionIndicator.gameObject.SetActive(false);
                return;
            }

            Vector2 footprint = baseNode.FootprintSize;
            Vector3 groundPos = baseNode.GroundPosition;

            selectionIndicator.position = new Vector3(groundPos.x, indicatorHeightOffset, groundPos.z);
            selectionIndicator.localScale = new Vector3(
                footprint.x + indicatorPadding,
                indicatorThickness,
                footprint.y + indicatorPadding);
            selectionIndicator.gameObject.SetActive(true);
        }

        private static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private void OnValidate()
        {
            tapThresholdPixels = Mathf.Max(0f, tapThresholdPixels);
            indicatorPadding = Mathf.Max(0f, indicatorPadding);
            indicatorThickness = Mathf.Max(0.01f, indicatorThickness);
        }
    }
}

