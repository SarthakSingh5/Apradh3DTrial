using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Apradh.Campaign
{
    /// <summary>
    /// Compact mobile-style bottom panel shown when a gang squad is selected.
    /// Displays faction ownership, remaining movement range, and a Reset Move button for testing.
    /// </summary>
    public class CampaignSquadPanelUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CampaignBaseSelector selector;
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private TMP_Text squadTitleText;
        [SerializeField] private TMP_Text factionOwnerText;
        [SerializeField] private Image factionBadgeImage;
        [SerializeField] private TMP_Text movementRangeText;
        [SerializeField] private Button resetMoveButton;
        [SerializeField] private Button closeButton;

        private CampaignGangSquad _currentSquad;

        private void Awake()
        {
            if (selector == null)
            {
                selector = FindFirstObjectByType<CampaignBaseSelector>();
            }

            if (resetMoveButton != null)
            {
                resetMoveButton.onClick.AddListener(HandleResetMoveClicked);
            }

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(HandleCloseClicked);
            }

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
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
            if (resetMoveButton != null)
            {
                resetMoveButton.onClick.RemoveListener(HandleResetMoveClicked);
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(HandleCloseClicked);
            }
        }

        private void HandleSquadSelected(CampaignGangSquad selectedSquad)
        {
            UnsubscribeCurrentSquad();
            _currentSquad = selectedSquad;

            if (_currentSquad == null)
            {
                if (panelRoot != null)
                {
                    panelRoot.SetActive(false);
                }
                return;
            }

            _currentSquad.OnSquadChanged += RefreshSquadDisplay;
            RefreshSquadDisplay();

            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }
        }

        private void RefreshSquadDisplay()
        {
            if (_currentSquad == null)
            {
                return;
            }

            if (squadTitleText != null)
            {
                squadTitleText.text = _currentSquad.SquadName;
            }

            CampaignFactionData owner = _currentSquad.OwnerFaction;
            if (factionOwnerText != null)
            {
                factionOwnerText.text = owner != null
                    ? $"Faction: {owner.FactionName}"
                    : "Faction: Unassigned";
            }

            if (factionBadgeImage != null)
            {
                factionBadgeImage.color = owner != null
                    ? owner.FactionColor
                    : new Color(0.55f, 0.55f, 0.58f, 1f);
            }

            if (movementRangeText != null)
            {
                movementRangeText.text = $"Movement: {_currentSquad.RemainingMovementRange:0.0} / {_currentSquad.MaxMovementRange:0.0}  (Tap inside green circle to march)";
            }
        }

        private void HandleResetMoveClicked()
        {
            if (_currentSquad != null)
            {
                _currentSquad.ResetMovement();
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

        private void UnsubscribeCurrentSquad()
        {
            if (_currentSquad != null)
            {
                _currentSquad.OnSquadChanged -= RefreshSquadDisplay;
                _currentSquad = null;
            }
        }
    }
}

