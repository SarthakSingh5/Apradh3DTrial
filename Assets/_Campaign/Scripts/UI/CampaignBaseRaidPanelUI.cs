using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Apradh.Campaign
{
    /// <summary>
    /// Modal pre-battle confirmation UI shown when a player squad reaches a non-friendly base or rival squad.
    /// </summary>
    public class CampaignBaseRaidPanelUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CampaignBaseRaidController raidController;
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text detailsText;
        [SerializeField] private Button captureButton;
        [SerializeField] private TMP_Text captureButtonText;
        [SerializeField] private Button cancelButton;
        [SerializeField] private TMP_Text cancelButtonText;

        private GameObject _balanceBarRoot;
        private Button _fightBattleButton;
        private TMP_Text _fightBattleButtonText;
        private TMP_Text _leftPowerText;
        private TMP_Text _centerOddsText;
        private TMP_Text _rightPowerText;
        private Image _leftFillImage;
        private Image _rightFillImage;
        private RectTransform _leftFillRect;
        private RectTransform _rightFillRect;
        private RectTransform _sliderPipRect;

        private void Awake()
        {
            if (raidController == null)
            {
                raidController = FindFirstObjectByType<CampaignBaseRaidController>();
            }

            if (captureButton != null)
            {
                captureButton.onClick.AddListener(HandleCaptureClicked);
                if (captureButtonText == null)
                {
                    captureButtonText = captureButton.GetComponentInChildren<TMP_Text>();
                }
            }

            if (cancelButton != null)
            {
                cancelButton.onClick.AddListener(HandleCancelClicked);
                if (cancelButtonText == null)
                {
                    cancelButtonText = cancelButton.GetComponentInChildren<TMP_Text>();
                }
            }

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (raidController != null)
            {
                raidController.OnRaidPromptOpened += HandleRaidPromptOpened;
                raidController.OnSquadClashPromptOpened += HandleSquadClashPromptOpened;
                raidController.OnAIDefensePromptOpened += HandleAIDefensePromptOpened;
                raidController.OnBattleResolved += HandleBattleResolved;
                raidController.OnRaidPromptClosed += HandleRaidPromptClosed;

                if (!raidController.IsShowingResult)
                {
                    if (raidController.IsAIDefenseMode)
                    {
                        HandleAIDefensePromptOpened(
                            raidController.ActiveAttacker,
                            raidController.ActiveTargetBase,
                            raidController.ActiveTargetSquad);
                    }
                    else if (raidController.ActiveTargetBase != null)
                    {
                        HandleRaidPromptOpened(raidController.ActiveAttacker, raidController.ActiveTargetBase);
                    }
                    else if (raidController.ActiveTargetSquad != null)
                    {
                        HandleSquadClashPromptOpened(raidController.ActiveAttacker, raidController.ActiveTargetSquad);
                    }
                }
            }
        }

        private void OnDisable()
        {
            if (raidController != null)
            {
                raidController.OnRaidPromptOpened -= HandleRaidPromptOpened;
                raidController.OnSquadClashPromptOpened -= HandleSquadClashPromptOpened;
                raidController.OnAIDefensePromptOpened -= HandleAIDefensePromptOpened;
                raidController.OnBattleResolved -= HandleBattleResolved;
                raidController.OnRaidPromptClosed -= HandleRaidPromptClosed;
            }
        }

        private void OnDestroy()
        {
            if (captureButton != null)
            {
                captureButton.onClick.RemoveListener(HandleCaptureClicked);
            }

            if (cancelButton != null)
            {
                cancelButton.onClick.RemoveListener(HandleCancelClicked);
            }
        }

        private void HandleRaidPromptOpened(CampaignGangSquad attacker, CampaignBaseNode targetBase)
        {
            if (attacker == null || targetBase == null)
            {
                return;
            }

            string attackerFaction = attacker.OwnerFaction != null ? attacker.OwnerFaction.FactionName : "Your Gang";
            string defenderFaction = targetBase.OwnerFaction != null ? targetBase.OwnerFaction.FactionName : "Unclaimed";

            CampaignCombatOdds odds = CampaignCombatResolver.CalculateOdds(attacker.UnitRoster, targetBase.Garrison);
            string title = $"Raid {targetBase.BaseName}?";
            string confirmLabel = odds.IsWalkIn ? "Capture Empty Base" : "Auto-Resolve";
            string warNotice = BuildWarNotice(attacker.OwnerFaction, targetBase.OwnerFaction, ref title, ref confirmLabel, odds.IsWalkIn);

            ShowPreBattleModal(
                title,
                $"{attacker.SquadName} ({attackerFaction}) - {attacker.UnitRoster.TotalUnitCount} Units (Power {attacker.TotalCombatPower})",
                $"{defenderFaction} Garrison - {targetBase.Garrison.TotalUnitCount} Units (Power {targetBase.Garrison.TotalCombatPower})",
                odds,
                true,
                GetFactionColor(attacker.OwnerFaction, new Color(0.22f, 0.72f, 0.42f, 1f)),
                GetFactionColor(targetBase.OwnerFaction, new Color(0.68f, 0.44f, 0.24f, 1f)),
                confirmLabel,
                "Retreat",
                warNotice);
        }

        private void HandleSquadClashPromptOpened(CampaignGangSquad attacker, CampaignGangSquad targetSquad)
        {
            if (attacker == null || targetSquad == null)
            {
                return;
            }

            string attackerFaction = attacker.OwnerFaction != null ? attacker.OwnerFaction.FactionName : "Your Gang";
            string defenderFaction = targetSquad.OwnerFaction != null ? targetSquad.OwnerFaction.FactionName : "Rival";
            CampaignCombatOdds odds = CampaignCombatResolver.CalculateOdds(attacker.UnitRoster, targetSquad.UnitRoster);

            string title = $"Clash with {targetSquad.SquadName}?";
            string confirmLabel = "Auto-Resolve";
            string warNotice = BuildWarNotice(attacker.OwnerFaction, targetSquad.OwnerFaction, ref title, ref confirmLabel, false);

            ShowPreBattleModal(
                title,
                $"{attacker.SquadName} ({attackerFaction}) - {attacker.UnitRoster.TotalUnitCount} Units (Power {attacker.TotalCombatPower})",
                $"{targetSquad.SquadName} ({defenderFaction}) - {targetSquad.UnitRoster.TotalUnitCount} Units (Power {targetSquad.TotalCombatPower})",
                odds,
                true,
                GetFactionColor(attacker.OwnerFaction, new Color(0.22f, 0.72f, 0.42f, 1f)),
                GetFactionColor(targetSquad.OwnerFaction, new Color(0.80f, 0.26f, 0.26f, 1f)),
                confirmLabel,
                "Retreat",
                warNotice);
        }

        private void HandleAIDefensePromptOpened(CampaignGangSquad aiAttacker, CampaignBaseNode playerBase, CampaignGangSquad playerSquad)
        {
            if (aiAttacker == null)
            {
                return;
            }

            string attackerFaction = aiAttacker.OwnerFaction != null ? aiAttacker.OwnerFaction.FactionName : "Rival";
            string attackerLabel = $"{aiAttacker.SquadName} ({attackerFaction}) - {aiAttacker.UnitRoster.TotalUnitCount} Units (Power {aiAttacker.TotalCombatPower})";
            Color enemyColor = GetFactionColor(aiAttacker.OwnerFaction, new Color(0.80f, 0.26f, 0.26f, 1f));

            if (playerBase != null)
            {
                CampaignCombatOdds odds = CampaignCombatResolver.CalculateOdds(aiAttacker.UnitRoster, playerBase.Garrison);
                ShowPreBattleModal(
                    $"Defend {playerBase.BaseName}!",
                    attackerLabel,
                    $"{playerBase.BaseName} Garrison - {playerBase.Garrison.TotalUnitCount} Units (Power {playerBase.Garrison.TotalCombatPower})",
                    odds,
                    false,
                    GetFactionColor(playerBase.OwnerFaction, new Color(0.22f, 0.72f, 0.42f, 1f)),
                    enemyColor,
                    "Auto-Resolve",
                    "Surrender Base");
                return;
            }

            if (playerSquad != null)
            {
                string defenderFaction = playerSquad.OwnerFaction != null ? playerSquad.OwnerFaction.FactionName : "Your Gang";
                CampaignCombatOdds odds = CampaignCombatResolver.CalculateOdds(aiAttacker.UnitRoster, playerSquad.UnitRoster);
                ShowPreBattleModal(
                    "Squad Under Attack!",
                    attackerLabel,
                    $"{playerSquad.SquadName} ({defenderFaction}) - {playerSquad.UnitRoster.TotalUnitCount} Units (Power {playerSquad.TotalCombatPower})",
                    odds,
                    false,
                    GetFactionColor(playerSquad.OwnerFaction, new Color(0.22f, 0.72f, 0.42f, 1f)),
                    enemyColor,
                    "Auto-Resolve",
                    "Yield Squad");
            }
        }

        private void ShowPreBattleModal(
            string title,
            string attackerInfo,
            string defenderInfo,
            CampaignCombatOdds odds,
            bool isPlayerAttacker,
            Color playerColor,
            Color enemyColor,
            string confirmLabel,
            string cancelLabel,
            string extraWarning = null)
        {
            string expectedLosses = odds.GetEstimatedCasualtiesLabel(isPlayerAttacker);

            if (titleText != null)
            {
                titleText.text = title;
            }

            UpdateBalanceBar(odds, isPlayerAttacker, playerColor, enemyColor);

            if (detailsText != null)
            {
                string warningSuffix = string.IsNullOrEmpty(extraWarning) ? string.Empty : $"\n{extraWarning}";
                detailsText.text =
                    $"Attacker: {attackerInfo}\n" +
                    $"Defender: {defenderInfo}\n\n" +
                    $"Expected Losses: {expectedLosses}{warningSuffix}";
            }

            if (captureButton != null)
            {
                captureButton.gameObject.SetActive(true);
            }

            if (captureButtonText != null)
            {
                captureButtonText.text = confirmLabel;
            }

            if (cancelButton != null)
            {
                cancelButton.gameObject.SetActive(true);
            }

            if (cancelButtonText != null)
            {
                cancelButtonText.text = cancelLabel;
            }

            EnsureFightBattleButton();
            if (_fightBattleButton != null)
            {
                bool needsWar = raidController != null && raidController.NeedsWarDeclaration;
                bool showFight = !needsWar && raidController != null && raidController.CanFightInBattleScene;
                _fightBattleButton.gameObject.SetActive(showFight);
                if (_fightBattleButtonText != null)
                {
                    _fightBattleButtonText.text = "Fight Battle";
                }
            }

            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }
        }

        private void HandleBattleResolved(CampaignBattleResult result, bool playerWon, string attackerLabel, string defenderLabel)
        {
            if (_balanceBarRoot != null)
            {
                _balanceBarRoot.SetActive(false);
            }
            if (titleText != null)
            {
                if (result.IsWalkInCapture)
                {
                    titleText.text = $"{defenderLabel} Captured!";
                }
                else
                {
                    titleText.text = playerWon ? "Victory!" : "Defeat!";
                }
            }

            if (detailsText != null)
            {
                if (result.IsWalkInCapture)
                {
                    detailsText.text =
                        $"{attackerLabel} walked into undefended {defenderLabel}.\n" +
                        "No casualties suffered.";
                }
                else
                {
                    detailsText.text =
                        $"{attackerLabel}: -{result.AttackerLosses} units ({result.AttackerSurvivors}/{result.AttackerInitialUnits} left)\n" +
                        $"{defenderLabel}: -{result.DefenderLosses} units ({result.DefenderSurvivors}/{result.DefenderInitialUnits} left)";
                }
            }

            if (captureButton != null)
            {
                captureButton.gameObject.SetActive(true);
            }

            if (captureButtonText != null)
            {
                captureButtonText.text = "Continue";
            }

            if (cancelButton != null)
            {
                cancelButton.gameObject.SetActive(false);
            }

            if (_fightBattleButton != null)
            {
                _fightBattleButton.gameObject.SetActive(false);
            }

            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }
        }

        private void HandleRaidPromptClosed()
        {
            if (cancelButton != null)
            {
                cancelButton.gameObject.SetActive(true);
            }

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void HandleCaptureClicked()
        {
            if (raidController != null)
            {
                raidController.ConfirmCapture();
            }
        }

        private void HandleCancelClicked()
        {
            if (raidController != null)
            {
                raidController.CancelRaid();
            }
        }

        private void UpdateBalanceBar(CampaignCombatOdds odds, bool isPlayerAttacker, Color playerColor, Color enemyColor)
        {
            EnsureBalanceBar();
            if (_balanceBarRoot == null)
            {
                return;
            }

            _balanceBarRoot.SetActive(true);

            float playerSplit = Mathf.Clamp01(odds.GetPerspectiveWinChance(isPlayerAttacker));
            int playerPower = isPlayerAttacker ? odds.AttackerPower : odds.DefenderPower;
            int enemyPower = isPlayerAttacker ? odds.DefenderPower : odds.AttackerPower;
            float winPct = Mathf.Round(playerSplit * 100f);
            string verdict = odds.GetVerdictLabel(isPlayerAttacker);

            if (_leftPowerText != null)
            {
                _leftPowerText.text = $"YOU: PWR {playerPower}";
            }

            if (_centerOddsText != null)
            {
                _centerOddsText.text = $"{winPct:0}% - {verdict}";
            }

            if (_rightPowerText != null)
            {
                _rightPowerText.text = $"ENEMY: PWR {enemyPower}";
            }

            if (_leftFillImage != null)
            {
                _leftFillImage.color = Color.Lerp(playerColor, Color.white, 0.12f);
            }

            if (_rightFillImage != null)
            {
                _rightFillImage.color = Color.Lerp(enemyColor, Color.white, 0.08f);
            }

            if (_leftFillRect != null)
            {
                _leftFillRect.anchorMin = Vector2.zero;
                _leftFillRect.anchorMax = new Vector2(playerSplit, 1f);
                _leftFillRect.offsetMin = Vector2.zero;
                _leftFillRect.offsetMax = Vector2.zero;
            }

            if (_rightFillRect != null)
            {
                _rightFillRect.anchorMin = new Vector2(playerSplit, 0f);
                _rightFillRect.anchorMax = Vector2.one;
                _rightFillRect.offsetMin = Vector2.zero;
                _rightFillRect.offsetMax = Vector2.zero;
            }

            if (_sliderPipRect != null)
            {
                _sliderPipRect.anchorMin = new Vector2(playerSplit, 0.5f);
                _sliderPipRect.anchorMax = new Vector2(playerSplit, 0.5f);
                _sliderPipRect.anchoredPosition = Vector2.zero;
            }
        }

        private void EnsureBalanceBar()
        {
            if (_balanceBarRoot != null || detailsText == null || detailsText.transform.parent == null)
            {
                return;
            }

            Transform cardTransform = detailsText.transform.parent;
            RectTransform cardRect = cardTransform as RectTransform;
            if (cardRect != null && cardRect.sizeDelta.y < 410f)
            {
                cardRect.sizeDelta = new Vector2(cardRect.sizeDelta.x, 410f);
            }

            RectTransform detailsRect = detailsText.rectTransform;
            detailsRect.offsetMax = new Vector2(detailsRect.offsetMax.x, -156f);

            TMP_FontAsset sharedFont = titleText != null ? titleText.font : detailsText.font;

            _balanceBarRoot = new GameObject("BalanceOfPowerBar", typeof(RectTransform));
            _balanceBarRoot.transform.SetParent(cardTransform, false);
            RectTransform groupRect = _balanceBarRoot.GetComponent<RectTransform>();
            groupRect.anchorMin = new Vector2(0f, 1f);
            groupRect.anchorMax = new Vector2(1f, 1f);
            groupRect.pivot = new Vector2(0.5f, 1f);
            groupRect.offsetMin = new Vector2(36f, -144f);
            groupRect.offsetMax = new Vector2(-36f, -84f);

            // Header row: Left power | Center odds % | Right power
            GameObject headerGo = new GameObject("HeaderRow", typeof(RectTransform));
            headerGo.transform.SetParent(_balanceBarRoot.transform, false);
            RectTransform headerRect = headerGo.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.offsetMin = new Vector2(0f, -24f);
            headerRect.offsetMax = Vector2.zero;

            _leftPowerText = CreateBarLabel("LeftPowerText", headerGo.transform, sharedFont, 15f, FontStyles.Bold, new Color(0.58f, 0.94f, 0.72f, 1f), TextAlignmentOptions.Left);
            _centerOddsText = CreateBarLabel("CenterOddsText", headerGo.transform, sharedFont, 16f, FontStyles.Bold, new Color(1f, 0.90f, 0.45f, 1f), TextAlignmentOptions.Center);
            _rightPowerText = CreateBarLabel("RightPowerText", headerGo.transform, sharedFont, 15f, FontStyles.Bold, new Color(0.96f, 0.56f, 0.56f, 1f), TextAlignmentOptions.Right);

            // Outer frame
            GameObject frameGo = new GameObject("BarFrame", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(_balanceBarRoot.transform, false);
            Image frameImg = frameGo.GetComponent<Image>();
            frameImg.color = new Color(0.05f, 0.06f, 0.08f, 1f);
            frameImg.raycastTarget = false;
            RectTransform frameRect = frameGo.GetComponent<RectTransform>();
            frameRect.anchorMin = new Vector2(0f, 0f);
            frameRect.anchorMax = new Vector2(1f, 0f);
            frameRect.pivot = new Vector2(0.5f, 0f);
            frameRect.offsetMin = new Vector2(0f, 2f);
            frameRect.offsetMax = new Vector2(0f, 28f);

            // Inner track
            GameObject trackGo = new GameObject("Track", typeof(RectTransform));
            trackGo.transform.SetParent(frameGo.transform, false);
            RectTransform trackRect = trackGo.GetComponent<RectTransform>();
            trackRect.anchorMin = Vector2.zero;
            trackRect.anchorMax = Vector2.one;
            trackRect.offsetMin = new Vector2(2f, 2f);
            trackRect.offsetMax = new Vector2(-2f, -2f);

            GameObject leftGo = new GameObject("PlayerFill", typeof(RectTransform), typeof(Image));
            leftGo.transform.SetParent(trackGo.transform, false);
            _leftFillImage = leftGo.GetComponent<Image>();
            _leftFillImage.raycastTarget = false;
            _leftFillRect = leftGo.GetComponent<RectTransform>();

            GameObject rightGo = new GameObject("EnemyFill", typeof(RectTransform), typeof(Image));
            rightGo.transform.SetParent(trackGo.transform, false);
            _rightFillImage = rightGo.GetComponent<Image>();
            _rightFillImage.raycastTarget = false;
            _rightFillRect = rightGo.GetComponent<RectTransform>();

            // Subtle 50% midpoint marker
            GameObject midGo = new GameObject("CenterTick", typeof(RectTransform), typeof(Image));
            midGo.transform.SetParent(trackGo.transform, false);
            Image midImg = midGo.GetComponent<Image>();
            midImg.color = new Color(1f, 1f, 1f, 0.4f);
            midImg.raycastTarget = false;
            RectTransform midRect = midGo.GetComponent<RectTransform>();
            midRect.anchorMin = new Vector2(0.5f, 0.5f);
            midRect.anchorMax = new Vector2(0.5f, 0.5f);
            midRect.sizeDelta = new Vector2(2f, 26f);

            // Sliding Total War-style divider needle
            GameObject pipGo = new GameObject("BalanceSliderPip", typeof(RectTransform), typeof(Image));
            pipGo.transform.SetParent(trackGo.transform, false);
            Image pipImg = pipGo.GetComponent<Image>();
            pipImg.color = new Color(1f, 0.94f, 0.65f, 1f);
            pipImg.raycastTarget = false;
            _sliderPipRect = pipGo.GetComponent<RectTransform>();
            _sliderPipRect.sizeDelta = new Vector2(6f, 32f);
        }

        private static TMP_Text CreateBarLabel(
            string objectName,
            Transform parent,
            TMP_FontAsset font,
            float fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI label = go.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                label.font = font;
            }
            label.fontSize = fontSize;
            label.fontStyle = style;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;

            RectTransform rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return label;
        }

        private static string BuildWarNotice(
            CampaignFactionData attackerFaction,
            CampaignFactionData defenderFaction,
            ref string title,
            ref string confirmLabel,
            bool isWalkIn)
        {
            if (attackerFaction == null || defenderFaction == null || attackerFaction == defenderFaction)
            {
                return null;
            }

            CampaignDiplomacyManager diplomacy = CampaignDiplomacyManager.EnsureInstance();
            if (diplomacy == null || diplomacy.AreAtWar(attackerFaction, defenderFaction))
            {
                return null;
            }

            CampaignDiplomacyStanding standing = diplomacy.GetStanding(attackerFaction, defenderFaction);
            title = $"Declare War on {defenderFaction.FactionName}?";
            confirmLabel = "Declare War";

            if (standing >= CampaignDiplomacyStanding.NonAggression)
            {
                return $"WARNING: Breaks active {CampaignDiplomacyManager.GetStandingLabel(standing)} (Reputation penalty)!";
            }

            return "Standing: Neutral - Attacking will Declare War!";
        }

        private static Color GetFactionColor(CampaignFactionData faction, Color fallback)
        {
            return faction != null ? faction.FactionColor : fallback;
        }

        private void EnsureFightBattleButton()
        {
            if (_fightBattleButton != null || captureButton == null)
            {
                return;
            }

            GameObject clone = Instantiate(captureButton.gameObject, captureButton.transform.parent);
            clone.name = "FightBattleButton";
            _fightBattleButton = clone.GetComponent<Button>();
            _fightBattleButtonText = clone.GetComponentInChildren<TMP_Text>(true);

            Image bg = clone.GetComponent<Image>();
            if (bg != null)
            {
                bg.color = new Color(0.18f, 0.56f, 0.30f, 1f);
            }

            if (_fightBattleButton != null)
            {
                _fightBattleButton.onClick.RemoveAllListeners();
                _fightBattleButton.onClick.AddListener(() =>
                {
                    if (raidController != null)
                    {
                        raidController.FightBattle();
                    }
                });
            }

            clone.transform.SetSiblingIndex(captureButton.transform.GetSiblingIndex());
        }
    }
}

