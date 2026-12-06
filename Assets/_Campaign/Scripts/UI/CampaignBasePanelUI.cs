using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Apradh.Campaign
{
    /// <summary>
    /// Two-tab Total War Base Panel:
    /// - Building Tab: base overview and construction slot placeholders.
    /// - Army Tab: 20-card individual tray (Guns + Generals) + 1-tap recruit cards.
    ///   Long-press cards here and tap anywhere on the map to split & march/merge them out.
    /// </summary>
    public class CampaignBasePanelUI : MonoBehaviour
    {
        public enum BaseTab
        {
            Building,
            Army
        }

        [Header("Core References")]
        [SerializeField] private CampaignBaseSelector baseSelector;
        [SerializeField] private CampaignBaseRecruitmentController recruitmentController;
        [SerializeField] private CampaignFactionRoster factionRoster;
        [SerializeField] private GameObject panelRoot;

        [Header("Header")]
        [SerializeField] private TMP_Text baseTitleText;
        [SerializeField] private TMP_Text factionOwnerText;
        [SerializeField] private Image factionBadgeImage;
        [SerializeField] private Button buildingTabButton;
        [SerializeField] private Image buildingTabImage;
        [SerializeField] private Button armyTabButton;
        [SerializeField] private Image armyTabImage;
        [SerializeField] private Button closeButton;

        [Header("Building Tab")]
        [SerializeField] private GameObject buildingTabRoot;
        [SerializeField] private TMP_Text buildingSummaryText;
        [SerializeField] private GameObject buildingSlotsRow;
        [SerializeField] private Button[] buildingSlotButtons;
        [SerializeField] private TMP_Text statusFeedbackText;

        [Header("Army Tab (20-Card Tray)")]
        [SerializeField] private GameObject armyTabRoot;
        [SerializeField] private TMP_Text armyHeaderText;
        [SerializeField] private Button clearSelectionButton;
        [SerializeField] private Transform rosterCardsContainer;
        [SerializeField] private TMP_Text emptyRosterText;
        [SerializeField] private GameObject recruitSectionRoot;
        [SerializeField] private Transform recruitCardsContainer;
        [SerializeField] private CampaignUnitCardUI rosterCardTemplate;
        [SerializeField] private CampaignUnitCardUI recruitCardTemplate;

        [Header("Tab Colors")]
        [SerializeField] private Color activeTabColor = new Color(0.24f, 0.45f, 0.64f, 1f);
        [SerializeField] private Color inactiveTabColor = new Color(0.17f, 0.19f, 0.24f, 1f);

        private readonly List<GameObject> _spawnedRosterCards = new List<GameObject>();
        private readonly List<GameObject> _spawnedRecruitCards = new List<GameObject>();
        private readonly List<string> _selectedIdsBuffer = new List<string>();
        private readonly CampaignUnitSelectionHelper _multiSelect = new CampaignUnitSelectionHelper();

        private CampaignBaseNode _currentBase;
        private BaseTab _activeTab = BaseTab.Building;

        public event Action OnCardSelectionChanged;

        public bool HasSelectedCards => _multiSelect.IsActive;

        public void CopySelectedCardIds(List<string> results)
        {
            _multiSelect.CopySelectedIds(results);
        }

        public float GetSelectedCardsMinMovement()
        {
            if (_currentBase == null || _currentBase.Garrison == null || !_multiSelect.IsActive)
            {
                return 0f;
            }

            _multiSelect.CopySelectedIds(_selectedIdsBuffer);
            return _currentBase.Garrison.GetMinRemainingMovementForSelection(_selectedIdsBuffer);
        }

        public void ClearCardSelection()
        {
            _multiSelect.Clear();
            RefreshPanel();
            OnCardSelectionChanged?.Invoke();
        }

        private void Awake()
        {
            if (baseSelector == null) baseSelector = FindFirstObjectByType<CampaignBaseSelector>();
            if (recruitmentController == null) recruitmentController = FindFirstObjectByType<CampaignBaseRecruitmentController>();
            if (factionRoster == null) factionRoster = FindFirstObjectByType<CampaignFactionRoster>();

            if (buildingTabButton != null) buildingTabButton.onClick.AddListener(() => SwitchTab(BaseTab.Building));
            if (armyTabButton != null) armyTabButton.onClick.AddListener(() => SwitchTab(BaseTab.Army));
            if (closeButton != null) closeButton.onClick.AddListener(HandleCloseClicked);
            if (clearSelectionButton != null) clearSelectionButton.onClick.AddListener(ClearCardSelection);

            if (buildingSlotButtons != null)
            {
                for (int i = 0; i < buildingSlotButtons.Length; i++)
                {
                    int index = i;
                    Button btn = buildingSlotButtons[i];
                    if (btn != null)
                    {
                        btn.onClick.AddListener(() => HandleBuildingSlotClicked(index, btn));
                    }
                }
            }

            if (rosterCardTemplate != null) rosterCardTemplate.gameObject.SetActive(false);
            if (recruitCardTemplate != null) recruitCardTemplate.gameObject.SetActive(false);
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private void OnEnable()
        {
            if (baseSelector != null)
            {
                baseSelector.OnBaseSelected += HandleBaseSelected;
                HandleBaseSelected(baseSelector.SelectedBase);
            }

            if (recruitmentController != null)
            {
                recruitmentController.OnRecruitmentChanged += RefreshPanel;
            }

            if (factionRoster != null)
            {
                factionRoster.OnRosterChanged += RefreshPanel;
            }
        }

        private void OnDisable()
        {
            if (baseSelector != null)
            {
                baseSelector.OnBaseSelected -= HandleBaseSelected;
            }

            if (recruitmentController != null)
            {
                recruitmentController.OnRecruitmentChanged -= RefreshPanel;
            }

            if (factionRoster != null)
            {
                factionRoster.OnRosterChanged -= RefreshPanel;
            }

            UnsubscribeCurrentBase();
        }

        private void OnDestroy()
        {
            if (closeButton != null) closeButton.onClick.RemoveListener(HandleCloseClicked);
            if (clearSelectionButton != null) clearSelectionButton.onClick.RemoveListener(ClearCardSelection);
        }

        public void SwitchTab(BaseTab tab)
        {
            _multiSelect.Clear();
            _activeTab = tab;
            ApplyTabVisibility();
            RefreshPanel();
            OnCardSelectionChanged?.Invoke();
        }

        private void HandleBaseSelected(CampaignBaseNode selectedBase)
        {
            UnsubscribeCurrentBase();
            _multiSelect.Clear();
            _currentBase = selectedBase;

            if (_currentBase == null)
            {
                if (panelRoot != null) panelRoot.SetActive(false);
                OnCardSelectionChanged?.Invoke();
                return;
            }

            _currentBase.OnOwnerChanged += HandleCurrentBaseOwnerChanged;
            _currentBase.OnGarrisonChanged += RefreshPanel;

            if (panelRoot != null) panelRoot.SetActive(true);
            ApplyTabVisibility();
            RefreshPanel();
            OnCardSelectionChanged?.Invoke();
        }

        private void HandleCurrentBaseOwnerChanged(CampaignFactionData _)
        {
            _multiSelect.Clear();
            RefreshPanel();
            OnCardSelectionChanged?.Invoke();
        }

        private void RefreshPanel()
        {
            if (_currentBase == null)
            {
                return;
            }

            RefreshHeader();

            if (_activeTab == BaseTab.Building)
            {
                RefreshBuildingTab();
            }
            else
            {
                RefreshArmyTab();
            }
        }

        private void RefreshHeader()
        {
            if (baseTitleText != null) baseTitleText.text = _currentBase.BaseName;

            CampaignFactionData owner = _currentBase.OwnerFaction;
            if (factionOwnerText != null)
            {
                string ownerLabel = owner != null ? $"Owner: {owner.FactionName}" : "Owner: Unclaimed";
                if (_currentBase.StateZone != null)
                {
                    ownerLabel = $"{ownerLabel}  |  {_currentBase.StateZone.StateName} ({_currentBase.StateZone.Country})";
                }
                factionOwnerText.text = ownerLabel;
            }

            if (factionBadgeImage != null)
            {
                factionBadgeImage.color = owner != null ? owner.FactionColor : new Color(0.55f, 0.55f, 0.58f, 1f);
            }
        }

        private void ApplyTabVisibility()
        {
            bool isBuilding = _activeTab == BaseTab.Building;
            if (buildingTabRoot != null) buildingTabRoot.SetActive(isBuilding);
            if (armyTabRoot != null) armyTabRoot.SetActive(!isBuilding);
            if (buildingTabImage != null) buildingTabImage.color = isBuilding ? activeTabColor : inactiveTabColor;
            if (armyTabImage != null) armyTabImage.color = !isBuilding ? activeTabColor : inactiveTabColor;
        }

        private void RefreshBuildingTab()
        {
            CampaignUnitRoster garrison = _currentBase.Garrison;
            bool isOwned = _currentBase.IsPlayerOwned;

            if (buildingSummaryText != null)
            {
                buildingSummaryText.text = isOwned
                    ? $"Base Garrison: {garrison.TotalUnitCount}/{garrison.MaxTotalUnits} Cards (Power {garrison.TotalCombatPower})  |  Construction Slots:"
                    : $"Rival / Independent Turf — Garrison: {garrison.TotalUnitCount}/{garrison.MaxTotalUnits} Cards (Power {garrison.TotalCombatPower})";
            }

            if (buildingSlotsRow != null) buildingSlotsRow.SetActive(isOwned);

            if (statusFeedbackText != null)
            {
                statusFeedbackText.text = isOwned
                    ? "Select a building slot (placeholder) or switch to Army tab to recruit & march units."
                    : "Switch to the Army tab to inspect defending unit cards.";
            }
        }

        private void RefreshArmyTab()
        {
            CampaignUnitRoster garrison = _currentBase.Garrison;
            bool isOwned = _currentBase.IsPlayerOwned;
            _multiSelect.CopySelectedIds(_selectedIdsBuffer);
            int previousCount = _selectedIdsBuffer.Count;
            _multiSelect.PruneMissing(garrison);
            _multiSelect.CopySelectedIds(_selectedIdsBuffer);
            if (_selectedIdsBuffer.Count != previousCount)
            {
                OnCardSelectionChanged?.Invoke();
            }

            if (armyHeaderText != null)
            {
                if (isOwned && _multiSelect.IsActive)
                {
                    armyHeaderText.text = $"{_multiSelect.Count} Card(s) Selected — Tap map to march out, or tap a friendly Base/Squad to merge";
                }
                else
                {
                    string hint = isOwned ? "  (Long-press cards to march them out)" : "";
                    armyHeaderText.text =
                        $"Base Army: {garrison.TotalUnitCount}/{garrison.MaxTotalUnits}  |  Power {garrison.TotalCombatPower}{hint}";
                }
            }

            if (clearSelectionButton != null)
            {
                clearSelectionButton.gameObject.SetActive(isOwned && _multiSelect.IsActive);
            }

            RebuildRosterCards(garrison, isOwned);

            if (recruitSectionRoot != null)
            {
                recruitSectionRoot.SetActive(isOwned);
            }

            if (isOwned)
            {
                RebuildRecruitCards();
            }
            else
            {
                ClearCardList(_spawnedRecruitCards);
            }
        }

        private void RebuildRosterCards(CampaignUnitRoster garrison, bool allowMultiSelect)
        {
            ClearCardList(_spawnedRosterCards);

            if (rosterCardTemplate == null || rosterCardsContainer == null || garrison == null)
            {
                return;
            }

            IReadOnlyList<CampaignRosterUnit> units = garrison.Units;
            int shownCount = 0;

            for (int i = 0; i < units.Count; i++)
            {
                CampaignRosterUnit unit = units[i];
                if (unit == null || !unit.IsValid) continue;

                CampaignUnitCardUI card = Instantiate(rosterCardTemplate, rosterCardsContainer);
                card.gameObject.SetActive(true);
                _spawnedRosterCards.Add(card.gameObject);
                shownCount++;

                if (allowMultiSelect)
                {
                    card.SetupAsIndividualCard(
                        unit,
                        _multiSelect.IsSelected(unit.instanceId),
                        onTap: HandleRosterCardTapped,
                        onLongPress: HandleRosterCardLongPressed);
                }
                else
                {
                    card.SetupAsIndividualCard(unit, false, null, null);
                }
            }

            if (emptyRosterText != null)
            {
                emptyRosterText.gameObject.SetActive(shownCount == 0);
            }
        }

        private void RebuildRecruitCards()
        {
            ClearCardList(_spawnedRecruitCards);

            if (recruitCardTemplate == null || recruitCardsContainer == null || recruitmentController == null)
            {
                return;
            }

            IReadOnlyList<CampaignUnitTypeData> types = _currentBase.RecruitableUnitTypes;
            for (int i = 0; i < types.Count; i++)
            {
                CampaignUnitTypeData unitType = types[i];
                if (unitType == null) continue;

                bool canRecruit = recruitmentController.CanRecruitIntoGarrison(_currentBase, unitType);
                CampaignUnitTypeData capturedType = unitType;
                CampaignUnitCardUI card = Instantiate(recruitCardTemplate, recruitCardsContainer);
                card.gameObject.SetActive(true);
                card.SetupAsRecruitCard(unitType, canRecruit, () => recruitmentController.RecruitIntoGarrison(_currentBase, capturedType));
                _spawnedRecruitCards.Add(card.gameObject);
            }

            if (factionRoster != null)
            {
                bool canHireGen = factionRoster.CanHireNormalGeneralAtBase(_currentBase);
                CampaignUnitCardUI genCard = Instantiate(recruitCardTemplate, recruitCardsContainer);
                genCard.gameObject.SetActive(true);
                genCard.SetupAsHireGeneralCard(
                    factionRoster.HireNormalGeneralCost,
                    canHireGen,
                    () => recruitmentController.HireNormalGeneralIntoBase(_currentBase));
                _spawnedRecruitCards.Add(genCard.gameObject);
            }
        }

        private void HandleRosterCardLongPressed(string instanceId)
        {
            if (_multiSelect.IsSelected(instanceId))
            {
                _multiSelect.Toggle(instanceId);
            }
            else
            {
                _multiSelect.BeginOrSelect(instanceId);
            }

            RefreshArmyTab();
            OnCardSelectionChanged?.Invoke();
        }

        private void HandleRosterCardTapped(string instanceId)
        {
            if (_multiSelect.IsActive)
            {
                _multiSelect.Toggle(instanceId);
                RefreshArmyTab();
                OnCardSelectionChanged?.Invoke();
            }
        }

        private void HandleBuildingSlotClicked(int index, Button button)
        {
            TMP_Text label = button.GetComponentInChildren<TMP_Text>();
            string slotName = label != null ? label.text : $"Building Slot {index + 1}";

            if (statusFeedbackText != null)
            {
                statusFeedbackText.text = $"[{_currentBase.BaseName}] '{slotName}' — Construction mechanics coming soon.";
            }
        }

        private void HandleCloseClicked()
        {
            if (baseSelector != null)
            {
                baseSelector.ClearSelection();
            }
            else if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private static void ClearCardList(List<GameObject> spawned)
        {
            for (int i = 0; i < spawned.Count; i++)
            {
                if (spawned[i] != null)
                {
                    Destroy(spawned[i]);
                }
            }
            spawned.Clear();
        }

        private void UnsubscribeCurrentBase()
        {
            if (_currentBase != null)
            {
                _currentBase.OnOwnerChanged -= HandleCurrentBaseOwnerChanged;
                _currentBase.OnGarrisonChanged -= RefreshPanel;
                _currentBase = null;
            }
        }
    }
}
