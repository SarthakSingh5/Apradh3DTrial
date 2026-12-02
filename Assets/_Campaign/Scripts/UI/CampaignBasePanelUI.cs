using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Apradh.Campaign
{
    /// <summary>
    /// Compact mobile-style bottom panel displayed when a campaign base is selected.
    /// Contains placeholder controls so future base features can be added incrementally.
    /// </summary>
    public class CampaignBasePanelUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CampaignBaseSelector baseSelector;
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private TMP_Text baseTitleText;
        [SerializeField] private TMP_Text baseSubtitleText;
        [SerializeField] private TMP_Text factionOwnerText;
        [SerializeField] private Image factionBadgeImage;
        [SerializeField] private TMP_Text statusFeedbackText;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button[] placeholderActionButtons;

        private CampaignBaseNode _currentBase;
        private string _currentBaseName = string.Empty;

        private void Awake()
        {
            if (baseSelector == null)
            {
                baseSelector = FindFirstObjectByType<CampaignBaseSelector>();
            }

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(HandleCloseClicked);
            }

            if (placeholderActionButtons != null)
            {
                for (int i = 0; i < placeholderActionButtons.Length; i++)
                {
                    int index = i;
                    Button btn = placeholderActionButtons[i];
                    if (btn != null)
                    {
                        btn.onClick.AddListener(() => HandlePlaceholderActionClicked(index, btn));
                    }
                }
            }

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (baseSelector != null)
            {
                baseSelector.OnBaseSelected += HandleBaseSelected;
                HandleBaseSelected(baseSelector.SelectedBase);
            }
        }

        private void OnDisable()
        {
            if (baseSelector != null)
            {
                baseSelector.OnBaseSelected -= HandleBaseSelected;
            }

            UnsubscribeCurrentBase();
        }

        private void OnDestroy()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(HandleCloseClicked);
            }
        }

        private void HandleBaseSelected(CampaignBaseNode selectedBase)
        {
            UnsubscribeCurrentBase();
            _currentBase = selectedBase;

            if (selectedBase == null)
            {
                _currentBaseName = string.Empty;
                if (panelRoot != null)
                {
                    panelRoot.SetActive(false);
                }
                return;
            }

            _currentBase.OnOwnerChanged += HandleCurrentBaseOwnerChanged;
            _currentBaseName = selectedBase.BaseName;

            if (baseTitleText != null)
            {
                baseTitleText.text = _currentBaseName;
            }

            UpdateFactionDisplay(selectedBase.OwnerFaction);

            if (baseSubtitleText != null)
            {
                baseSubtitleText.text = "Base Placeholder — Features will be added here step by step.";
            }

            if (statusFeedbackText != null)
            {
                statusFeedbackText.text = "Tap a placeholder action or click empty ground to close.";
            }

            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }
        }

        private void HandleCurrentBaseOwnerChanged(CampaignFactionData newOwner)
        {
            UpdateFactionDisplay(newOwner);
        }

        private void UpdateFactionDisplay(CampaignFactionData owner)
        {
            if (factionOwnerText != null)
            {
                factionOwnerText.text = owner != null
                    ? $"Owner: {owner.FactionName}"
                    : "Owner: Unclaimed";
            }

            if (factionBadgeImage != null)
            {
                factionBadgeImage.color = owner != null
                    ? owner.FactionColor
                    : new Color(0.55f, 0.55f, 0.58f, 1f);
            }
        }

        private void UnsubscribeCurrentBase()
        {
            if (_currentBase != null)
            {
                _currentBase.OnOwnerChanged -= HandleCurrentBaseOwnerChanged;
                _currentBase = null;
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

        private void HandlePlaceholderActionClicked(int index, Button button)
        {
            TMP_Text label = button.GetComponentInChildren<TMP_Text>();
            string actionLabel = label != null ? label.text : $"Action {index + 1}";

            if (statusFeedbackText != null)
            {
                statusFeedbackText.text = $"[{_currentBaseName}] '{actionLabel}' clicked (placeholder).";
            }
        }
    }
}

