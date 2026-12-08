using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Apradh.Campaign
{
    /// <summary>
    /// Bottom 20-card Total War tray shown when a squad is selected on the map.
    /// Long-press individual Gun or General cards, then tap anywhere on the map to split & march/merge
    /// ONLY those selected cards—leaving the rest behind.
    /// </summary>
    public class CampaignSquadPanelUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CampaignBaseSelector selector;
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private TMP_Text squadTitleText;
        [SerializeField] private TMP_Text factionOwnerText;
        [SerializeField] private Image factionBadgeImage;
        [SerializeField] private TMP_Text statsSummaryText;
        [SerializeField] private TMP_Text selectionHintText;
        [SerializeField] private Button clearSelectionButton;
        [SerializeField] private Button closeButton;

        [Header("20-Card Tray")]
        [SerializeField] private Transform rosterCardsContainer;
        [SerializeField] private CampaignUnitCardUI rosterCardTemplate;

        private readonly List<GameObject> _spawnedCards = new List<GameObject>();
        private readonly List<string> _selectedIdsBuffer = new List<string>();
        private readonly CampaignUnitSelectionHelper _multiSelect = new CampaignUnitSelectionHelper();

        private CampaignGangSquad _currentSquad;

        public bool HasSelectedCards => _multiSelect.IsActive;

        public void CopySelectedCardIds(List<string> results)
        {
            _multiSelect.CopySelectedIds(results);
        }

        public void ClearCardSelection()
        {
            _multiSelect.Clear();
            RefreshSquadDisplay();
        }

        private void Awake()
        {
            if (selector == null) selector = FindFirstObjectByType<CampaignBaseSelector>();

            if (clearSelectionButton != null) clearSelectionButton.onClick.AddListener(ClearCardSelection);
            if (closeButton != null) closeButton.onClick.AddListener(HandleCloseClicked);
            if (rosterCardTemplate != null) rosterCardTemplate.gameObject.SetActive(false);
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private void OnEnable()
        {
            if (selector != null)
            {
                selector.OnSquadSelected += HandleSquadSelected;
                HandleSquadSelected(selector.SelectedSquad);
            }
        }

        private void OnDisable()
        {
            if (selector != null)
            {
                selector.OnSquadSelected -= HandleSquadSelected;
            }

            UnsubscribeCurrentSquad();
        }

        private void OnDestroy()
        {
            if (clearSelectionButton != null) clearSelectionButton.onClick.RemoveListener(ClearCardSelection);
            if (closeButton != null) closeButton.onClick.RemoveListener(HandleCloseClicked);
        }

        private void HandleSquadSelected(CampaignGangSquad selectedSquad)
        {
            UnsubscribeCurrentSquad();
            _multiSelect.Clear();
            _currentSquad = selectedSquad;

            if (_currentSquad == null)
            {
                ClearSpawnedCards();
                if (panelRoot != null) panelRoot.SetActive(false);
                return;
            }

            _currentSquad.OnSquadChanged += RefreshSquadDisplay;
            RefreshSquadDisplay();

            if (panelRoot != null) panelRoot.SetActive(true);
        }

        private void RefreshSquadDisplay()
        {
            if (_currentSquad == null)
            {
                return;
            }

            CampaignUnitRoster roster = _currentSquad.UnitRoster;
            _multiSelect.PruneMissing(roster);

            if (squadTitleText != null)
            {
                squadTitleText.text = _currentSquad.SquadName;
            }

            CampaignFactionData owner = _currentSquad.OwnerFaction;
            if (factionOwnerText != null)
            {
                factionOwnerText.text = owner != null ? $"Faction: {owner.FactionName}" : "Faction: Unassigned";
            }

            if (factionBadgeImage != null)
            {
                factionBadgeImage.color = owner != null ? owner.FactionColor : new Color(0.55f, 0.55f, 0.58f, 1f);
            }

            bool isPlayer = _currentSquad.CanPlayerControl;
            float displayMove = _currentSquad.RemainingMovementRange;
            float displayMaxMove = _currentSquad.MaxMovementRange;

            if (isPlayer && _multiSelect.IsActive)
            {
                _multiSelect.CopySelectedIds(_selectedIdsBuffer);
                displayMove = roster.GetMinRemainingMovementForSelection(_selectedIdsBuffer) * _currentSquad.GetMovementMultiplier();
            }

            if (statsSummaryText != null)
            {
                string moveLabel = (isPlayer && _multiSelect.IsActive)
                    ? $"Selected Move: {displayMove:0.0}"
                    : $"Move: {displayMove:0.0}/{displayMaxMove:0.0}";
                statsSummaryText.text =
                    $"Power: {_currentSquad.TotalCombatPower}  |  Cards: {roster.TotalUnitCount}/{roster.MaxTotalUnits}  |  {moveLabel}";
            }

            SyncPreviewMovementCircle(isPlayer, displayMove);

            if (selectionHintText != null)
            {
                if (isPlayer && _multiSelect.IsActive)
                {
                    selectionHintText.text = $"{_multiSelect.Count} Card(s) Selected — Tap map to move only selected cards (tap friendly Base/Squad to merge)";
                }
                else
                {
                    selectionHintText.text = isPlayer
                        ? "Tap map to move whole army, or long-press cards to split & move only those cards."
                        : "Enemy Army (Inspect Only) — Select your army and tap here to clash.";
                }
            }

            if (clearSelectionButton != null)
            {
                clearSelectionButton.gameObject.SetActive(isPlayer && _multiSelect.IsActive);
            }

            RebuildUnitCards(isPlayer, roster);
        }

        private void RebuildUnitCards(bool allowMultiSelect, CampaignUnitRoster roster)
        {
            ClearSpawnedCards();
            if (rosterCardTemplate == null || rosterCardsContainer == null || roster == null)
            {
                return;
            }

            IReadOnlyList<CampaignRosterUnit> units = roster.Units;
            for (int i = 0; i < units.Count; i++)
            {
                CampaignRosterUnit unit = units[i];
                if (unit == null || !unit.IsValid) continue;

                CampaignUnitCardUI card = Instantiate(rosterCardTemplate, rosterCardsContainer);
                card.gameObject.SetActive(true);
                _spawnedCards.Add(card.gameObject);

                if (allowMultiSelect)
                {
                    card.SetupAsIndividualCard(
                        unit,
                        _multiSelect.IsSelected(unit.instanceId),
                        onTap: HandleCardTapped,
                        onLongPress: HandleCardLongPressed);
                }
                else
                {
                    card.SetupAsIndividualCard(unit, false, null, null);
                }
            }
        }

        private void HandleCardLongPressed(string instanceId)
        {
            if (_multiSelect.IsSelected(instanceId))
            {
                _multiSelect.Toggle(instanceId);
            }
            else
            {
                _multiSelect.BeginOrSelect(instanceId);
            }

            RefreshSquadDisplay();
        }

        private void HandleCardTapped(string instanceId)
        {
            if (_multiSelect.IsActive)
            {
                _multiSelect.Toggle(instanceId);
                RefreshSquadDisplay();
            }
        }

        private void HandleCloseClicked()
        {
            if (selector != null)
            {
                selector.SelectSquad(null);
            }
            else if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void ClearSpawnedCards()
        {
            for (int i = 0; i < _spawnedCards.Count; i++)
            {
                if (_spawnedCards[i] != null)
                {
                    Destroy(_spawnedCards[i]);
                }
            }
            _spawnedCards.Clear();
        }

        private void SyncPreviewMovementCircle(bool isPlayer, float selectedMinMove)
        {
            if (_currentSquad == null)
            {
                return;
            }

            CampaignSquadVisual visual = _currentSquad.GetComponent<CampaignSquadVisual>();
            if (visual == null)
            {
                return;
            }

            if (isPlayer && _multiSelect.IsActive)
            {
                visual.SetPreviewRangeOverride(selectedMinMove);
            }
            else
            {
                visual.SetPreviewRangeOverride(null);
            }
        }

        private void UnsubscribeCurrentSquad()
        {
            if (_currentSquad != null)
            {
                CampaignSquadVisual visual = _currentSquad.GetComponent<CampaignSquadVisual>();
                if (visual != null)
                {
                    visual.SetPreviewRangeOverride(null);
                }

                _currentSquad.OnSquadChanged -= RefreshSquadDisplay;
                _currentSquad = null;
            }
        }
    }
}
