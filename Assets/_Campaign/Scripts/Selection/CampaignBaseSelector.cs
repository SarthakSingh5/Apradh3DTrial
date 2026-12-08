using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Apradh.Campaign
{
    /// <summary>
    /// Routes single-tap/click selection for bases and squads, normal squad movement,
    /// and Long-Press selected-card split + march/merge commands directly from map clicks.
    /// </summary>
    public class CampaignBaseSelector : MonoBehaviour
    {
        private static readonly Plane GroundPlane = new Plane(Vector3.up, Vector3.zero);

        [Header("References")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Transform selectionIndicator;
        [SerializeField] private CampaignBaseRaidController raidController;
        [SerializeField] private CampaignBaseRecruitmentController recruitmentController;
        [SerializeField] private CampaignTurnManager turnManager;
        [SerializeField] private CampaignBasePanelUI basePanelUI;
        [SerializeField] private CampaignSquadPanelUI squadPanelUI;

        [Header("Selection Settings")]
        [SerializeField] private LayerMask selectionLayerMask = ~0;
        [SerializeField] private float tapThresholdPixels = 8f;
        [SerializeField] private float maxRayDistance = 500f;

        [Header("Indicator Framing")]
        [SerializeField] private float indicatorPadding = 1.4f;
        [SerializeField] private float indicatorHeightOffset = 0.04f;
        [SerializeField] private float indicatorThickness = 0.06f;

        private readonly List<string> _selectedIdsBuffer = new List<string>();
        private LineRenderer _basePreviewRangeRing;
        private bool _isTrackingPress;
        private bool _pressStartedOverUI;
        private Vector2 _pressScreenPos;

        public CampaignBaseNode SelectedBase { get; private set; }
        public CampaignGangSquad SelectedSquad { get; private set; }

        public event Action<CampaignBaseNode> OnBaseSelected;
        public event Action<CampaignGangSquad> OnSquadSelected;

        private void Awake()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (raidController == null) raidController = FindFirstObjectByType<CampaignBaseRaidController>();
            if (recruitmentController == null) recruitmentController = FindFirstObjectByType<CampaignBaseRecruitmentController>();
            if (turnManager == null) turnManager = FindFirstObjectByType<CampaignTurnManager>();
            if (basePanelUI == null) basePanelUI = FindFirstObjectByType<CampaignBasePanelUI>();
            if (squadPanelUI == null) squadPanelUI = FindFirstObjectByType<CampaignSquadPanelUI>();

            UpdateSelectionIndicator(null);
            RefreshBasePreviewRangeRing();
        }

        private void OnEnable()
        {
            if (basePanelUI == null)
            {
                basePanelUI = FindFirstObjectByType<CampaignBasePanelUI>();
            }

            if (basePanelUI != null)
            {
                basePanelUI.OnCardSelectionChanged += HandleBaseCardSelectionChanged;
            }

            RefreshBasePreviewRangeRing();
        }

        private void OnDisable()
        {
            if (basePanelUI != null)
            {
                basePanelUI.OnCardSelectionChanged -= HandleBaseCardSelectionChanged;
            }

            if (_basePreviewRangeRing != null)
            {
                _basePreviewRangeRing.enabled = false;
            }
        }

        private void OnDestroy()
        {
            if (_basePreviewRangeRing != null)
            {
                Destroy(_basePreviewRangeRing.gameObject);
                _basePreviewRangeRing = null;
            }
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || targetCamera == null)
            {
                return;
            }

            if ((turnManager != null && turnManager.IsProcessingTurn) ||
                (raidController != null && raidController.IsRaidPromptOpen))
            {
                _isTrackingPress = false;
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
            RefreshBasePreviewRangeRing();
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

            CampaignDiplomacyPanelUI diplomacyUI = FindFirstObjectByType<CampaignDiplomacyPanelUI>();
            if (diplomacyUI != null && diplomacyUI.IsOpen)
            {
                return;
            }

            Vector2 screenPos = mouse.position.ReadValue();
            if (TryExecuteSelectedCardsSplitOrder(screenPos))
            {
                return;
            }

            if (SelectedSquad == null || !SelectedSquad.CanPlayerControl)
            {
                return;
            }

            Ray ray = targetCamera.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, selectionLayerMask, QueryTriggerInteraction.Ignore))
            {
                CampaignGangSquad hitSquad = hit.collider.GetComponentInParent<CampaignGangSquad>();
                if (hitSquad != null)
                {
                    if (hitSquad.CanPlayerControl && raidController != null && raidController.RequestMergeIntoSquad(SelectedSquad, hitSquad))
                    {
                        return;
                    }

                    if (TryRequestSquadClash(SelectedSquad, hitSquad))
                    {
                        return;
                    }
                }

                CampaignBaseNode hitBase = hit.collider.GetComponentInParent<CampaignBaseNode>();
                if (hitBase != null)
                {
                    if (hitBase.IsPlayerOwned && raidController != null && raidController.RequestMergeIntoBase(SelectedSquad, hitBase))
                    {
                        return;
                    }

                    if (TryRequestBaseRaid(SelectedSquad, hitBase))
                    {
                        return;
                    }
                }
            }

            if (TryGetGroundPoint(screenPos, out Vector3 groundPoint))
            {
                TryCommandSquadMove(SelectedSquad, groundPoint);
            }
        }

        private void HandleTap(Vector2 screenPosition)
        {
            // If Diplomacy Mode is active, clicking ANY territory on the map selects the controlling clan.
            CampaignDiplomacyPanelUI diplomacyUI = FindFirstObjectByType<CampaignDiplomacyPanelUI>();
            if (diplomacyUI != null && diplomacyUI.IsOpen)
            {
                if (TryGetGroundPoint(screenPosition, out Vector3 groundClick))
                {
                    CampaignDiplomacyMapOverlay overlay = CampaignDiplomacyMapOverlay.EnsureInstance();
                    if (overlay != null && overlay.TryGetFactionAtWorldPoint(groundClick, out CampaignFactionData territoryOwner))
                    {
                        diplomacyUI.SelectFaction(territoryOwner);
                        return;
                    }
                }

                Ray dipRay = targetCamera.ScreenPointToRay(screenPosition);
                if (Physics.Raycast(dipRay, out RaycastHit dipHit, Mathf.Max(maxRayDistance, 2500f), selectionLayerMask, QueryTriggerInteraction.Ignore))
                {
                    CampaignBaseNode clickedBase = dipHit.collider.GetComponentInParent<CampaignBaseNode>();
                    if (clickedBase != null && clickedBase.OwnerFaction != null)
                    {
                        diplomacyUI.SelectFaction(clickedBase.OwnerFaction);
                    }
                }
                return;
            }

            // Priority 1: If player long-press selected unit cards in BasePanel or SquadPanel,
            // tapping anywhere on the map splits and marches/merges ONLY those selected cards.
            if (TryExecuteSelectedCardsSplitOrder(screenPosition))
            {
                return;
            }

            // Priority 2: Standard object raycast (Squads and Bases)
            Ray ray = targetCamera.ScreenPointToRay(screenPosition);
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, selectionLayerMask, QueryTriggerInteraction.Ignore))
            {
                CampaignGangSquad hitSquad = hit.collider.GetComponentInParent<CampaignGangSquad>();
                if (hitSquad != null)
                {
                    if (hitSquad == SelectedSquad)
                    {
                        SelectSquad(null);
                    }
                    else if (SelectedSquad != null && SelectedSquad.CanPlayerControl)
                    {
                        if (hitSquad.CanPlayerControl && raidController != null && raidController.RequestMergeIntoSquad(SelectedSquad, hitSquad))
                        {
                            return;
                        }

                        if (TryRequestSquadClash(SelectedSquad, hitSquad))
                        {
                            return;
                        }

                        SelectSquad(hitSquad);
                    }
                    else
                    {
                        SelectSquad(hitSquad);
                    }
                    return;
                }

                CampaignBaseNode hitBase = hit.collider.GetComponentInParent<CampaignBaseNode>();
                if (hitBase != null)
                {
                    if (SelectedSquad != null && SelectedSquad.CanPlayerControl)
                    {
                        if (hitBase.IsPlayerOwned && raidController != null && raidController.RequestMergeIntoBase(SelectedSquad, hitBase))
                        {
                            return;
                        }

                        if (TryRequestBaseRaid(SelectedSquad, hitBase))
                        {
                            return;
                        }
                    }

                    SelectBase(hitBase);
                    return;
                }
            }

            // Priority 3: Whole SelectedSquad ground march
            if (SelectedSquad != null &&
                SelectedSquad.CanPlayerControl &&
                TryGetGroundPoint(screenPosition, out Vector3 groundPoint) &&
                TryCommandSquadMove(SelectedSquad, groundPoint))
            {
                return;
            }

            ClearAllSelections();
        }

        private bool TryExecuteSelectedCardsSplitOrder(Vector2 screenPosition)
        {
            if (recruitmentController == null)
            {
                return false;
            }

            bool fromBase = SelectedBase != null && SelectedBase.IsPlayerOwned && basePanelUI != null && basePanelUI.HasSelectedCards;
            bool fromSquad = SelectedSquad != null && SelectedSquad.CanPlayerControl && squadPanelUI != null && squadPanelUI.HasSelectedCards;

            if (!fromBase && !fromSquad)
            {
                return false;
            }

            Ray ray = targetCamera.ScreenPointToRay(screenPosition);
            CampaignGangSquad hitSquad = null;
            CampaignBaseNode hitBase = null;

            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, selectionLayerMask, QueryTriggerInteraction.Ignore))
            {
                hitSquad = hit.collider.GetComponentInParent<CampaignGangSquad>();
                hitBase = hit.collider.GetComponentInParent<CampaignBaseNode>();
            }

            // Tapping the same base you're currently inspecting shouldn't split onto itself
            if (fromBase && hitBase == SelectedBase)
            {
                return false;
            }

            Vector3 groundPoint = Vector3.zero;
            bool hasGroundPoint = TryGetGroundPoint(screenPosition, out groundPoint);
            if (hitSquad == null && hitBase == null && !hasGroundPoint)
            {
                return false;
            }

            _selectedIdsBuffer.Clear();
            CampaignGangSquad movingSquad = null;

            if (fromBase)
            {
                basePanelUI.CopySelectedCardIds(_selectedIdsBuffer);
                if (!recruitmentController.SplitCardsFromBase(SelectedBase, _selectedIdsBuffer, out movingSquad) || movingSquad == null)
                {
                    return true;
                }
                basePanelUI.ClearCardSelection();
            }
            else
            {
                squadPanelUI.CopySelectedCardIds(_selectedIdsBuffer);
                if (!recruitmentController.SplitCardsFromSquad(SelectedSquad, _selectedIdsBuffer, out movingSquad) || movingSquad == null)
                {
                    return true;
                }
                squadPanelUI.ClearCardSelection();
            }

            SelectSquad(movingSquad);

            if (hitSquad != null)
            {
                if (hitSquad.CanPlayerControl && raidController != null)
                {
                    raidController.RequestMergeIntoSquad(movingSquad, hitSquad);
                }
                else
                {
                    TryRequestSquadClash(movingSquad, hitSquad);
                }
                return true;
            }

            if (hitBase != null)
            {
                if (hitBase.IsPlayerOwned && raidController != null)
                {
                    raidController.RequestMergeIntoBase(movingSquad, hitBase);
                }
                else
                {
                    TryRequestBaseRaid(movingSquad, hitBase);
                }
                return true;
            }

            TryCommandSquadMove(movingSquad, groundPoint);
            return true;
        }

        private bool TryRequestSquadClash(CampaignGangSquad attacker, CampaignGangSquad targetSquad)
        {
            if (attacker == null || !attacker.CanPlayerControl || raidController == null)
            {
                return false;
            }

            if (targetSquad == attacker || targetSquad.OwnerFaction == attacker.OwnerFaction)
            {
                return false;
            }

            return raidController.CanInitiateOrMarchToSquadClash(attacker, targetSquad) &&
                   raidController.RequestSquadClash(attacker, targetSquad);
        }

        private bool TryRequestBaseRaid(CampaignGangSquad attacker, CampaignBaseNode targetBase)
        {
            if (attacker == null || !attacker.CanPlayerControl || raidController == null)
            {
                return false;
            }

            if (targetBase.OwnerFaction == attacker.OwnerFaction)
            {
                return false;
            }

            return raidController.CanInitiateOrMarchToRaid(attacker, targetBase) &&
                   raidController.RequestBaseRaid(attacker, targetBase);
        }

        private static bool TryCommandSquadMove(CampaignGangSquad squad, Vector3 groundPoint)
        {
            if (squad == null || squad.RemainingMovementRange <= 0.05f)
            {
                return false;
            }

            CampaignSquadMovement movement = squad.GetComponent<CampaignSquadMovement>();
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
            float maxDist = Mathf.Max(maxRayDistance, 2500f);
            if (GroundPlane.Raycast(ray, out float enter) && enter > 0f && enter < maxDist)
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

        private void HandleBaseCardSelectionChanged()
        {
            RefreshBasePreviewRangeRing();
        }

        private void RefreshBasePreviewRangeRing()
        {
            bool shouldShow = SelectedBase != null &&
                              SelectedBase.IsPlayerOwned &&
                              basePanelUI != null &&
                              basePanelUI.HasSelectedCards;

            if (!shouldShow)
            {
                if (_basePreviewRangeRing != null)
                {
                    _basePreviewRangeRing.enabled = false;
                }
                return;
            }

            CampaignMapBounds bounds = FindFirstObjectByType<CampaignMapBounds>();
            float moveMult = bounds != null ? bounds.MovementRangeMultiplier : 1f;
            float minMove = basePanelUI.GetSelectedCardsMinMovement() * moveMult;
            if (minMove <= 0.25f)
            {
                if (_basePreviewRangeRing != null)
                {
                    _basePreviewRangeRing.enabled = false;
                }
                return;
            }

            EnsureBasePreviewRangeRing();

            Vector2 footprint = SelectedBase.FootprintSize;
            float spawnOffset = (Mathf.Max(footprint.x, footprint.y) * 0.5f) + 2.4f;
            Vector3 center = SelectedBase.GroundPosition;
            _basePreviewRangeRing.transform.position = new Vector3(center.x, 0.03f, center.z);
            _basePreviewRangeRing.enabled = true;
            CampaignSquadVisual.DrawCircle(
                _basePreviewRangeRing,
                spawnOffset + minMove,
                0.22f,
                new Color(0.22f, 0.92f, 0.65f, 0.8f),
                56);
        }

        private void EnsureBasePreviewRangeRing()
        {
            if (_basePreviewRangeRing != null)
            {
                return;
            }

            GameObject ringGo = new GameObject("BasePreviewRangeRing");
            ringGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            LineRenderer lr = ringGo.AddComponent<LineRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            if (shader != null)
            {
                lr.sharedMaterial = new Material(shader);
            }

            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            _basePreviewRangeRing = lr;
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
