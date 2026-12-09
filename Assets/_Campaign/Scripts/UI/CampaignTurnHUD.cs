using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Apradh.Campaign
{
    /// <summary>
    /// Displays the current campaign turn and hooks up the End Turn HUD button.
    /// </summary>
    public class CampaignTurnHUD : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CampaignTurnManager turnManager;
        [SerializeField] private CampaignFactionRoster factionRoster;
        [SerializeField] private CampaignBaseRaidController raidController;
        [SerializeField] private TMP_Text turnText;
        [SerializeField] private TMP_Text cashText;
        [SerializeField] private Button endTurnButton;

        private void Awake()
        {
            if (turnManager == null)
            {
                turnManager = FindFirstObjectByType<CampaignTurnManager>();
            }

            if (factionRoster == null)
            {
                factionRoster = FindFirstObjectByType<CampaignFactionRoster>();
            }

            if (raidController == null)
            {
                raidController = FindFirstObjectByType<CampaignBaseRaidController>();
            }

            if (endTurnButton != null)
            {
                endTurnButton.onClick.AddListener(HandleEndTurnClicked);
            }
        }

        private void Start()
        {
            CampaignDiplomacyManager diplomacyMgr = CampaignDiplomacyManager.EnsureInstance();
            CampaignDiplomacyPanelUI.EnsureAttached(
                transform,
                turnManager,
                factionRoster,
                diplomacyMgr);
            CampaignTurnSummaryUI.EnsureAttached(
                transform,
                turnManager,
                diplomacyMgr);
        }

        private void OnEnable()
        {
            if (turnManager != null)
            {
                turnManager.OnTurnStarted += HandleTurnStarted;
                turnManager.OnAITurnStarted += HandleAITurnStarted;

                if (turnManager.IsProcessingTurn)
                {
                    HandleAITurnStarted();
                }
                else
                {
                    RefreshDisplay(turnManager.CurrentTurn);
                }
            }

            if (factionRoster != null)
            {
                factionRoster.OnRosterChanged += RefreshCashDisplay;
            }

            if (raidController != null)
            {
                raidController.OnRaidPromptClosed += RefreshCashDisplay;
            }

            RefreshCashDisplay();
        }

        private void OnDisable()
        {
            if (turnManager != null)
            {
                turnManager.OnTurnStarted -= HandleTurnStarted;
                turnManager.OnAITurnStarted -= HandleAITurnStarted;
            }

            if (factionRoster != null)
            {
                factionRoster.OnRosterChanged -= RefreshCashDisplay;
            }

            if (raidController != null)
            {
                raidController.OnRaidPromptClosed -= RefreshCashDisplay;
            }
        }

        private void OnDestroy()
        {
            if (endTurnButton != null)
            {
                endTurnButton.onClick.RemoveListener(HandleEndTurnClicked);
            }
        }

        private void HandleTurnStarted(int turnNumber)
        {
            RefreshDisplay(turnNumber);
            RefreshCashDisplay();
        }

        private void HandleAITurnStarted()
        {
            if (turnText != null)
            {
                turnText.text = "Rival Turn...";
            }

            if (endTurnButton != null)
            {
                endTurnButton.interactable = false;
            }
        }

        public void SetActiveAITurnFaction(string factionName)
        {
            if (turnText != null)
            {
                turnText.text = string.IsNullOrEmpty(factionName) ? "Rival Turn..." : $"{factionName} Turn...";
            }
        }

        private void RefreshDisplay(int turnNumber)
        {
            if (turnText != null)
            {
                turnText.text = $"Turn {Mathf.Max(1, turnNumber)}";
            }

            if (endTurnButton != null && turnManager != null)
            {
                endTurnButton.interactable = !turnManager.IsProcessingTurn;
            }
        }

        private void RefreshCashDisplay()
        {
            if (cashText == null || factionRoster == null)
            {
                return;
            }

            CampaignFactionData playerFaction = factionRoster.GetPlayerFaction();
            if (playerFaction == null)
            {
                cashText.text = "Cash: Rs. 0";
                return;
            }

            int cash = factionRoster.GetCash(playerFaction);
            int income = factionRoster.GetIncomePerTurn(playerFaction);
            cashText.text = $"Cash: Rs. {cash:N0}  (+Rs. {income:N0}/turn)";
        }

        public void SetEndTurnVisible(bool visible)
        {
            if (endTurnButton != null)
            {
                endTurnButton.gameObject.SetActive(visible);
            }
        }

        private void HandleEndTurnClicked()
        {
            if (turnManager != null)
            {
                turnManager.EndTurn();
            }
        }
    }
}

