using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Apradh.Campaign
{
    /// <summary>
    /// Total War: Rome II inspired flat open-map Diplomacy UI:
    /// - Left Box: Player Clan emblem, name, Reliability, and 4 diplomatic tie rows.
    /// - Right Box: Selected Clan emblem, name, Aggressiveness / Reliability, face sprite, 4 diplomatic tie rows, and speech bubble.
    /// - Bottom-Center Box: Swaps cleanly between "KNOWN CLANS" and the 3-column "DIPLOMACY" Negotiation Desk
    ///   (Your Offers | Your Demands | Treaties) with context-sensitive "Add Offer / Demand" menu & Payments stepper.
    /// </summary>
    public class CampaignDiplomacyPanelUI : MonoBehaviour
    {
        private const int PaymentStep = 200;

        private static readonly Color WarNameColor = new Color(0.96f, 0.28f, 0.24f, 1f);
        private static readonly Color NormalNameColor = new Color(0.93f, 0.94f, 0.96f, 1f);
        private static readonly Color EliminatedNameColor = new Color(0.55f, 0.57f, 0.62f, 1f);
        private static readonly Color SelectedRowBgColor = new Color(0.22f, 0.30f, 0.42f, 0.96f);
        private static readonly Color NormalRowBgColor = new Color(0.14f, 0.16f, 0.20f, 0.92f);
        private static readonly Color PanelBgColor = new Color(0.10f, 0.11f, 0.14f, 0.96f);
        private static readonly Color SubBoxBgColor = new Color(0.07f, 0.08f, 0.11f, 0.92f);
        private static readonly Color GoldAccentColor = new Color(0.95f, 0.80f, 0.32f, 1f);

        private class ClanRowView
        {
            public CampaignFactionData Faction;
            public GameObject Root;
            public Image Background;
            public Button Button;
            public Image EmblemBg;
            public TMP_Text EmblemLetters;
            public TMP_Text NameText;
            public Image StandingBg;
            public TMP_Text StandingText;
            public Image RelationBg;
            public Image RelationFace;
        }

        private class ClanMapBadgeView
        {
            public CampaignFactionData Faction;
            public GameObject Root;
            public RectTransform Rect;
            public Image Background;
            public Image EmblemBg;
            public TMP_Text NameText;
            public Button Button;
        }

        [Serializable]
        private class SideTiesRows
        {
            public TMP_Text PactsText;
            public TMP_Text DefensiveAlliesText;
            public TMP_Text MilitaryAlliesText;
            public TMP_Text WarRivalsText;
        }

        [Header("Scene References")]
        [SerializeField] private CampaignTurnManager turnManager;
        [SerializeField] private CampaignFactionRoster factionRoster;
        [SerializeField] private CampaignDiplomacyManager diplomacyManager;
        [SerializeField] private CampaignDiplomacyMapOverlay mapOverlay;
        [SerializeField] private CampaignCameraController cameraController;
        [SerializeField] private CampaignTurnHUD turnHUD;
        [SerializeField] private CampaignBaseSelector baseSelector;

        [Header("HUD & Root")]
        [SerializeField] private Button openDiplomacyButton;
        [SerializeField] private TMP_Text openButtonLabel;
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Transform mapBadgesContainer;
        [SerializeField] private CampaignDiplomacyTooltipUI tooltipUI;

        [Header("Top-Right Map Overlay Legend")]
        [SerializeField] private Button perspectiveToggleButton;
        [SerializeField] private TMP_Text perspectiveToggleLabel;
        [SerializeField] private Button overlayToggleButton;
        [SerializeField] private TMP_Text overlayToggleLabel;

        [Header("Left Card - Player Clan")]
        [SerializeField] private Image playerEmblemBg;
        [SerializeField] private TMP_Text playerEmblemLetters;
        [SerializeField] private TMP_Text playerNameText;
        [SerializeField] private TMP_Text playerSubtitleText;
        [SerializeField] private SideTiesRows playerTiesRows;

        [Header("Right Card - Selected Clan")]
        [SerializeField] private Image detailEmblemBg;
        [SerializeField] private TMP_Text detailEmblemLetters;
        [SerializeField] private TMP_Text detailClanNameText;
        [SerializeField] private TMP_Text detailSubtitleText;
        [SerializeField] private Image detailRelationPillBg;
        [SerializeField] private Image detailRelationFace;
        [SerializeField] private SideTiesRows selectedTiesRows;
        [SerializeField] private GameObject speechBubbleRoot;
        [SerializeField] private TMP_Text speechBubbleText;

        [Header("Bottom-Center - Known Clans Mode")]
        [SerializeField] private GameObject knownClansViewRoot;
        [SerializeField] private Transform clanListContent;
        [SerializeField] private RectTransform knownBalanceFill;
        [SerializeField] private Button openNegotiateButton;
        [SerializeField] private TMP_Text openNegotiateLabel;
        [SerializeField] private Button closeFromListButton;

        [Header("Bottom-Center - Negotiate Desk Mode")]
        [SerializeField] private GameObject negotiateViewRoot;
        [SerializeField] private TMP_Text negotiateHeaderTitleText;
        [SerializeField] private TMP_Text negotiateTreasuryText;
        [SerializeField] private RectTransform negotiateBalanceFill;
        [SerializeField] private Button addOfferDemandButton;
        [SerializeField] private Transform offersColumnContent;
        [SerializeField] private Transform demandsColumnContent;
        [SerializeField] private Transform treatiesColumnContent;
        [SerializeField] private TMP_Text likelihoodStatusText;
        [SerializeField] private Button sendProposalButton;
        [SerializeField] private TMP_Text sendProposalLabel;
        [SerializeField] private Button backToListButton;
        [SerializeField] private Button closeFromNegotiateButton;

        [Header("Add Offer/Demand Popup & Payments Sub-Panel")]
        [SerializeField] private GameObject actionsMenuRoot;
        [SerializeField] private Transform actionsMenuContent;
        [SerializeField] private GameObject paymentsSubPanelRoot;
        [SerializeField] private Button payOfferModeButton;
        [SerializeField] private Button payDemandModeButton;
        [SerializeField] private Button payDecreaseButton;
        [SerializeField] private Button payIncreaseButton;
        [SerializeField] private TMP_Text payAmountText;
        [SerializeField] private Button payConfirmButton;
        [SerializeField] private Button payCancelButton;

        private readonly List<ClanRowView> _rowPool = new List<ClanRowView>();
        private readonly List<ClanMapBadgeView> _mapBadgePool = new List<ClanMapBadgeView>();
        private readonly List<CampaignFactionData> _sortedTargets = new List<CampaignFactionData>();
        private readonly List<CampaignRelationFactor> _factorsBuffer = new List<CampaignRelationFactor>();
        private readonly List<CampaignFactionData> _tempAlliesBuffer = new List<CampaignFactionData>();
        private readonly CampaignDiplomacyOffer _stagedOffer = new CampaignDiplomacyOffer();

        private CampaignIncomingOffer _activeIncomingEnvoy;
        private Action<bool> _envoyCallback;
        private bool _isIncomingEnvoyMode;
        private bool _isCounterOfferMode;
        private TMP_Text _backToListLabel;
        private TMP_Text _closeFromNegotiateLabel;

        private GameObject _warNoticeRoot;
        private Image _warNoticeEmblemBg;
        private TMP_Text _warNoticeEmblemMono;
        private TMP_Text _warNoticeTitleText;
        private TMP_Text _warNoticeSubtitleText;
        private TMP_Text _warNoticeQuoteText;
        private Action<bool> _warNoticeCallback;

        private Camera _cachedMainCamera;
        private CampaignFactionData _selectedTarget;
        private bool _isNegotiateMode;
        private bool _mapOverlayEnabled = true;
        private bool _viewFromSelectedClan = true;

        private bool _paymentIsOffer = true;
        private int _paymentDraftAmount = 400;
        private string _lastOutcomeMessage;
        private bool _lastOutcomePositive;

        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        public static CampaignDiplomacyPanelUI EnsureAttached(
            Transform canvasTransform,
            CampaignTurnManager turnMgr,
            CampaignFactionRoster roster,
            CampaignDiplomacyManager diplomacyMgr)
        {
            if (canvasTransform == null)
            {
                return null;
            }

            CampaignDiplomacyPanelUI panelUI = canvasTransform.GetComponent<CampaignDiplomacyPanelUI>();
            if (panelUI == null)
            {
                panelUI = canvasTransform.gameObject.AddComponent<CampaignDiplomacyPanelUI>();
            }

            panelUI.turnManager = turnMgr != null ? turnMgr : FindFirstObjectByType<CampaignTurnManager>();
            panelUI.factionRoster = roster != null ? roster : FindFirstObjectByType<CampaignFactionRoster>();
            panelUI.diplomacyManager = diplomacyMgr != null ? diplomacyMgr : CampaignDiplomacyManager.EnsureInstance();
            panelUI.mapOverlay = CampaignDiplomacyMapOverlay.EnsureInstance();
            panelUI.cameraController = FindFirstObjectByType<CampaignCameraController>();
            panelUI.turnHUD = canvasTransform.GetComponent<CampaignTurnHUD>();
            panelUI.baseSelector = FindFirstObjectByType<CampaignBaseSelector>();

            if (panelUI.openDiplomacyButton == null)
            {
                Transform existingBtn = canvasTransform.Find("DiplomacyButton");
                if (existingBtn != null)
                {
                    panelUI.openDiplomacyButton = existingBtn.GetComponent<Button>();
                    panelUI.openButtonLabel = existingBtn.GetComponentInChildren<TMP_Text>(true);
                }
                else
                {
                    CreateHUDButton(canvasTransform, out Button btn, out TMP_Text lbl);
                    panelUI.openDiplomacyButton = btn;
                    panelUI.openButtonLabel = lbl;
                }
            }

            Transform existingPanel = canvasTransform.Find("DiplomacyPanel");
            if (existingPanel != null && NeedsPanelRebuild(existingPanel))
            {
                existingPanel.gameObject.name = "DiplomacyPanel_Obsolete";
                if (Application.isPlaying) Destroy(existingPanel.gameObject);
                else DestroyImmediate(existingPanel.gameObject);
                panelUI.panelRoot = null;
            }

            if (panelUI.panelRoot == null)
            {
                existingPanel = canvasTransform.Find("DiplomacyPanel");
                if (existingPanel != null && !NeedsPanelRebuild(existingPanel) && panelUI.clanListContent != null && panelUI.offersColumnContent != null)
                {
                    panelUI.panelRoot = existingPanel.gameObject;
                }
                else
                {
                    if (existingPanel != null)
                    {
                        existingPanel.gameObject.name = "DiplomacyPanel_Obsolete";
                        if (Application.isPlaying) Destroy(existingPanel.gameObject);
                        else DestroyImmediate(existingPanel.gameObject);
                    }
                    panelUI.BuildPanelHierarchy(canvasTransform);
                }
            }

            panelUI.BindListeners();
            if (panelUI.panelRoot != null)
            {
                panelUI.panelRoot.SetActive(false);
            }

            panelUI.RefreshOpenButtonBadge();
            return panelUI;
        }

        private static bool NeedsPanelRebuild(Transform existingPanel)
        {
            return existingPanel.Find("KnownClansDock") == null ||
                   existingPanel.Find("MapOverlayLegend") == null ||
                   existingPanel.Find("MapClanBadges") == null ||
                   existingPanel.Find("DiplomacyTooltip") == null ||
                   existingPanel.Find("KnownClansDock/NegotiateView/ThreeColumns") == null ||
                   existingPanel.Find("KnownClansDock/AddOfferActionsMenu") == null;
        }

        public static void CreateHUDButton(Transform canvasTransform, out Button button, out TMP_Text label)
        {
            button = CreateButton(
                "DiplomacyButton",
                canvasTransform,
                "Diplomacy",
                new Color(0.17f, 0.25f, 0.35f, 0.96f),
                20f,
                GoldAccentColor);

            RectTransform rt = button.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(604f, -24f);
            rt.sizeDelta = new Vector2(195f, 58f);

            label = button.GetComponentInChildren<TMP_Text>(true);
        }

        public void BuildPanelHierarchy(Transform canvasTransform)
        {
            panelRoot = CreateUIObject("DiplomacyPanel", canvasTransform);
            StretchToParent(panelRoot.GetComponent<RectTransform>());

            GameObject badgesRoot = CreateUIObject("MapClanBadges", panelRoot.transform);
            StretchToParent(badgesRoot.GetComponent<RectTransform>());
            mapBadgesContainer = badgesRoot.transform;

            BuildMapOverlayLegend(panelRoot.transform);
            BuildPlayerSideCard(panelRoot.transform);
            BuildCenterDock(panelRoot.transform);
            BuildSelectedSideCard(panelRoot.transform);
            BuildSpeechBubble(panelRoot.transform);
            tooltipUI = CampaignDiplomacyTooltipUI.CreateInto(panelRoot.transform);
            AttachStaticTooltips();
        }

        private void BuildMapOverlayLegend(Transform parent)
        {
            GameObject bar = CreateUIObject("MapOverlayLegend", parent);
            bar.AddComponent<Image>().color = PanelBgColor;
            RectTransform rt = bar.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-20f, -24f);
            rt.sizeDelta = new Vector2(860f, 58f);

            perspectiveToggleButton = CreateButton(
                "PerspectiveToggleButton",
                bar.transform,
                "View: Selected Clan",
                new Color(0.18f, 0.25f, 0.35f, 1f),
                14f,
                GoldAccentColor);
            perspectiveToggleLabel = perspectiveToggleButton.GetComponentInChildren<TMP_Text>(true);
            RectTransform pRt = perspectiveToggleButton.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0f, 0.5f);
            pRt.anchorMax = new Vector2(0f, 0.5f);
            pRt.pivot = new Vector2(0f, 0.5f);
            pRt.anchoredPosition = new Vector2(10f, 0f);
            pRt.sizeDelta = new Vector2(275f, 40f);

            CreateLegendChip(bar.transform, "ChipSelf", new Color(0.98f, 0.98f, 0.96f, 1f), "Selected", 298f);
            CreateLegendChip(bar.transform, "ChipFriend", new Color(0.24f, 0.68f, 0.34f, 1f), "Friendly", 398f);
            CreateLegendChip(bar.transform, "ChipNeutral", new Color(0.88f, 0.78f, 0.36f, 1f), "Neutral", 502f);
            CreateLegendChip(bar.transform, "ChipHostile", new Color(0.84f, 0.20f, 0.16f, 1f), "Hostile", 602f);

            TMP_Text warNote = CreateText("WarNote", bar.transform, "Red Label = War", 12.5f, FontStyles.Bold, WarNameColor, TextAlignmentOptions.MidlineLeft);
            RectTransform wRt = warNote.rectTransform;
            wRt.anchorMin = new Vector2(0f, 0.5f);
            wRt.anchorMax = new Vector2(0f, 0.5f);
            wRt.pivot = new Vector2(0f, 0.5f);
            wRt.anchoredPosition = new Vector2(692f, 0f);
            wRt.sizeDelta = new Vector2(96f, 36f);

            overlayToggleButton = CreateButton(
                "OverlayToggleButton",
                bar.transform,
                "Map: ON",
                new Color(0.18f, 0.44f, 0.32f, 1f),
                13.5f,
                Color.white);
            overlayToggleLabel = overlayToggleButton.GetComponentInChildren<TMP_Text>(true);
            RectTransform oRt = overlayToggleButton.GetComponent<RectTransform>();
            oRt.anchorMin = new Vector2(1f, 0.5f);
            oRt.anchorMax = new Vector2(1f, 0.5f);
            oRt.pivot = new Vector2(1f, 0.5f);
            oRt.anchoredPosition = new Vector2(-10f, 0f);
            oRt.sizeDelta = new Vector2(72f, 38f);
        }

        private void BuildPlayerSideCard(Transform parent)
        {
            GameObject card = CreateUIObject("PlayerClanCard", parent);
            card.AddComponent<Image>().color = PanelBgColor;
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(20f, 18f);
            rt.sizeDelta = new Vector2(280f, 350f);

            AddTopGoldBorder(card.transform);

            GameObject embGo = CreateUIObject("PlayerEmblem", card.transform);
            playerEmblemBg = embGo.AddComponent<Image>();
            RectTransform embRt = embGo.GetComponent<RectTransform>();
            embRt.anchorMin = new Vector2(0.5f, 1f);
            embRt.anchorMax = new Vector2(0.5f, 1f);
            embRt.pivot = new Vector2(0.5f, 1f);
            embRt.anchoredPosition = new Vector2(0f, -14f);
            embRt.sizeDelta = new Vector2(62f, 62f);

            playerEmblemLetters = CreateText("Letters", embGo.transform, "RO", 22f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchToParent(playerEmblemLetters.rectTransform);

            playerNameText = CreateText("PlayerName", card.transform, "Your Clan", 20f, FontStyles.Bold, GoldAccentColor, TextAlignmentOptions.Center);
            RectTransform nRt = playerNameText.rectTransform;
            nRt.anchorMin = new Vector2(0f, 1f);
            nRt.anchorMax = new Vector2(1f, 1f);
            nRt.offsetMin = new Vector2(12f, -106f);
            nRt.offsetMax = new Vector2(-12f, -80f);

            playerSubtitleText = CreateText("PlayerSubtitle", card.transform, "Steadfast", 12.5f, FontStyles.Normal, NormalNameColor, TextAlignmentOptions.Center);
            playerSubtitleText.raycastTarget = true;
            RectTransform sRt = playerSubtitleText.rectTransform;
            sRt.anchorMin = new Vector2(0f, 1f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.offsetMin = new Vector2(12f, -128f);
            sRt.offsetMax = new Vector2(-12f, -106f);

            playerTiesRows = BuildFourTiesStack(card.transform, -134f);
        }

        private void BuildSelectedSideCard(Transform parent)
        {
            GameObject card = CreateUIObject("SelectedClanCard", parent);
            card.AddComponent<Image>().color = PanelBgColor;
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-20f, 18f);
            rt.sizeDelta = new Vector2(280f, 350f);

            AddTopGoldBorder(card.transform);

            GameObject embGo = CreateUIObject("DetailEmblem", card.transform);
            detailEmblemBg = embGo.AddComponent<Image>();
            RectTransform embRt = embGo.GetComponent<RectTransform>();
            embRt.anchorMin = new Vector2(0.5f, 1f);
            embRt.anchorMax = new Vector2(0.5f, 1f);
            embRt.pivot = new Vector2(0.5f, 1f);
            embRt.anchoredPosition = new Vector2(0f, -14f);
            embRt.sizeDelta = new Vector2(62f, 62f);

            detailEmblemLetters = CreateText("Letters", embGo.transform, "CL", 22f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchToParent(detailEmblemLetters.rectTransform);

            detailClanNameText = CreateText("DetailClanName", card.transform, "Select a Clan", 20f, FontStyles.Bold, NormalNameColor, TextAlignmentOptions.Center);
            RectTransform nRt = detailClanNameText.rectTransform;
            nRt.anchorMin = new Vector2(0f, 1f);
            nRt.anchorMax = new Vector2(1f, 1f);
            nRt.offsetMin = new Vector2(12f, -104f);
            nRt.offsetMax = new Vector2(-12f, -78f);

            detailSubtitleText = CreateText("DetailSubtitle", card.transform, "Cautious / Loyal", 12f, FontStyles.Normal, NormalNameColor, TextAlignmentOptions.Center);
            detailSubtitleText.raycastTarget = true;
            RectTransform sRt = detailSubtitleText.rectTransform;
            sRt.anchorMin = new Vector2(0f, 1f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.offsetMin = new Vector2(12f, -124f);
            sRt.offsetMax = new Vector2(-12f, -104f);

            GameObject relPill = CreateUIObject("RelationPill", card.transform);
            detailRelationPillBg = relPill.AddComponent<Image>();
            detailRelationPillBg.color = Color.clear;
            detailRelationPillBg.raycastTarget = true;
            RectTransform rpRt = relPill.GetComponent<RectTransform>();
            rpRt.anchorMin = new Vector2(0.5f, 1f);
            rpRt.anchorMax = new Vector2(0.5f, 1f);
            rpRt.pivot = new Vector2(0.5f, 1f);
            rpRt.anchoredPosition = new Vector2(0f, -124f);
            rpRt.sizeDelta = new Vector2(28f, 28f);

            GameObject faceGo = CreateUIObject("FaceIcon", relPill.transform);
            detailRelationFace = faceGo.AddComponent<Image>();
            detailRelationFace.preserveAspect = true;
            detailRelationFace.raycastTarget = false;
            StretchToParent(faceGo.GetComponent<RectTransform>());

            selectedTiesRows = BuildFourTiesStack(card.transform, -154f);
        }

        private void BuildSpeechBubble(Transform parent)
        {
            speechBubbleRoot = CreateUIObject("SpeechBubble", parent);
            Image bg = speechBubbleRoot.AddComponent<Image>();
            bg.color = new Color(0.86f, 0.80f, 0.66f, 0.96f);
            bg.raycastTarget = false;

            RectTransform rt = speechBubbleRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-20f, 376f);
            rt.sizeDelta = new Vector2(280f, 54f);

            speechBubbleText = CreateText("Greeting", speechBubbleRoot.transform, "Speak quickly.", 12f, FontStyles.Italic, new Color(0.12f, 0.10f, 0.08f, 1f), TextAlignmentOptions.Center);
            RectTransform tRt = speechBubbleText.rectTransform;
            StretchToParent(tRt);
            tRt.offsetMin = new Vector2(10f, 4f);
            tRt.offsetMax = new Vector2(-10f, -4f);

            speechBubbleRoot.SetActive(false);
        }

        private SideTiesRows BuildFourTiesStack(Transform cardParent, float topOffset)
        {
            GameObject box = CreateUIObject("TiesRowsBox", cardParent);
            box.AddComponent<Image>().color = SubBoxBgColor;
            RectTransform rt = box.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(12f, 12f);
            rt.offsetMax = new Vector2(-12f, topOffset);

            VerticalLayoutGroup layout = box.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 6, 6);
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            return new SideTiesRows
            {
                PactsText = CreateTieStrip(box.transform, "PactsRow", new Color(0.36f, 0.68f, 0.94f, 1f), "PACTS:"),
                DefensiveAlliesText = CreateTieStrip(box.transform, "DefAlliesRow", new Color(0.28f, 0.80f, 0.72f, 1f), "DEF. ALLIES:"),
                MilitaryAlliesText = CreateTieStrip(box.transform, "MilAlliesRow", new Color(0.36f, 0.86f, 0.48f, 1f), "MIL. ALLIES:"),
                WarRivalsText = CreateTieStrip(box.transform, "WarRivalsRow", WarNameColor, "AT WAR:")
            };
        }

        private static TMP_Text CreateTieStrip(Transform parent, string name, Color accentColor, string title)
        {
            GameObject strip = CreateUIObject(name, parent);
            strip.AddComponent<Image>().color = new Color(0.11f, 0.12f, 0.16f, 0.90f);

            GameObject bar = CreateUIObject("Accent", strip.transform);
            bar.AddComponent<Image>().color = accentColor;
            RectTransform bRt = bar.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 0f);
            bRt.anchorMax = new Vector2(0f, 1f);
            bRt.pivot = new Vector2(0f, 0.5f);
            bRt.sizeDelta = new Vector2(4f, 0f);

            TMP_Text txt = CreateText("Text", strip.transform, $"{title} None", 11.5f, FontStyles.Normal, NormalNameColor, TextAlignmentOptions.MidlineLeft);
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 9.5f;
            txt.fontSizeMax = 12f;
            RectTransform tRt = txt.rectTransform;
            StretchToParent(tRt);
            tRt.offsetMin = new Vector2(9f, 2f);
            tRt.offsetMax = new Vector2(-6f, -2f);
            return txt;
        }

        private void BuildCenterDock(Transform parent)
        {
            GameObject dock = CreateUIObject("KnownClansDock", parent);
            dock.AddComponent<Image>().color = PanelBgColor;
            RectTransform rt = dock.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 18f);
            rt.sizeDelta = new Vector2(700f, 305f);

            AddTopGoldBorder(dock.transform);

            BuildKnownClansSubView(dock.transform);
            BuildNegotiateSubView(dock.transform);
            BuildAddOfferActionsMenu(dock.transform);
            BuildPaymentsSubPanel(dock.transform);
        }

        private void BuildKnownClansSubView(Transform dock)
        {
            knownClansViewRoot = CreateUIObject("KnownClansView", dock);
            StretchToParent(knownClansViewRoot.GetComponent<RectTransform>());

            knownBalanceFill = CreateBalanceOfPowerBar(knownClansViewRoot.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -15f), new Vector2(126f, 12f));

            TMP_Text title = CreateText("DockTitle", knownClansViewRoot.transform, "KNOWN CLANS", 18f, FontStyles.Bold, GoldAccentColor, TextAlignmentOptions.Center);
            RectTransform tRt = title.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.offsetMin = new Vector2(148f, -34f);
            tRt.offsetMax = new Vector2(-148f, -6f);

            GameObject listBg = CreateUIObject("ScrollArea", knownClansViewRoot.transform);
            listBg.AddComponent<Image>().color = SubBoxBgColor;
            RectTransform lbRt = listBg.GetComponent<RectTransform>();
            lbRt.anchorMin = Vector2.zero;
            lbRt.anchorMax = Vector2.one;
            lbRt.offsetMin = new Vector2(12f, 52f);
            lbRt.offsetMax = new Vector2(-12f, -38f);

            GameObject viewportGo = CreateUIObject("Viewport", listBg.transform);
            viewportGo.AddComponent<RectMask2D>();
            RectTransform vpRt = viewportGo.GetComponent<RectTransform>();
            StretchToParent(vpRt);
            vpRt.offsetMin = new Vector2(4f, 4f);
            vpRt.offsetMax = new Vector2(-4f, -4f);

            GameObject contentGo = CreateUIObject("Content", viewportGo.transform);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = Vector2.zero;
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;

            VerticalLayoutGroup layout = contentGo.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 4f;
            layout.padding = new RectOffset(2, 2, 2, 4);
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            contentGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = listBg.AddComponent<ScrollRect>();
            scroll.viewport = vpRt;
            scroll.content = contentRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 26f;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            clanListContent = contentGo.transform;

            openNegotiateButton = CreateButton("OpenNegotiateButton", knownClansViewRoot.transform, "Negotiate", new Color(0.20f, 0.44f, 0.62f, 1f), 15f, Color.white);
            openNegotiateLabel = openNegotiateButton.GetComponentInChildren<TMP_Text>(true);
            RectTransform negRt = openNegotiateButton.GetComponent<RectTransform>();
            negRt.anchorMin = new Vector2(0.5f, 0f);
            negRt.anchorMax = new Vector2(0.5f, 0f);
            negRt.pivot = new Vector2(0.5f, 0f);
            negRt.anchoredPosition = new Vector2(-28f, 10f);
            negRt.sizeDelta = new Vector2(260f, 34f);

            closeFromListButton = CreateButton("CloseListButton", knownClansViewRoot.transform, "X", new Color(0.72f, 0.24f, 0.24f, 1f), 16f, Color.white);
            RectTransform clRt = closeFromListButton.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(0.5f, 0f);
            clRt.anchorMax = new Vector2(0.5f, 0f);
            clRt.pivot = new Vector2(0.5f, 0f);
            clRt.anchoredPosition = new Vector2(130f, 10f);
            clRt.sizeDelta = new Vector2(40f, 34f);
        }

        private void BuildNegotiateSubView(Transform dock)
        {
            negotiateViewRoot = CreateUIObject("NegotiateView", dock);
            StretchToParent(negotiateViewRoot.GetComponent<RectTransform>());

            // Top Bar: [Rs. Cash]  [DIPLOMACY]  [Balance Bar]
            negotiateTreasuryText = CreateText("NegCash", negotiateViewRoot.transform, "Rs. 1,000", 14f, FontStyles.Bold, new Color(0.45f, 0.94f, 0.62f, 1f), TextAlignmentOptions.MidlineLeft);
            RectTransform cRt = negotiateTreasuryText.rectTransform;
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(0.32f, 1f);
            cRt.offsetMin = new Vector2(16f, -34f);
            cRt.offsetMax = new Vector2(0f, -6f);

            negotiateHeaderTitleText = CreateText("NegHeader", negotiateViewRoot.transform, "DIPLOMACY", 17f, FontStyles.Bold, GoldAccentColor, TextAlignmentOptions.Center);
            RectTransform hRt = negotiateHeaderTitleText.rectTransform;
            hRt.anchorMin = new Vector2(0.28f, 1f);
            hRt.anchorMax = new Vector2(0.72f, 1f);
            hRt.offsetMin = new Vector2(0f, -34f);
            hRt.offsetMax = new Vector2(0f, -6f);

            negotiateBalanceFill = CreateBalanceOfPowerBar(negotiateViewRoot.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -15f), new Vector2(126f, 12f));

            // Add Offer / Demand Bar
            addOfferDemandButton = CreateButton("AddOfferDemandBtn", negotiateViewRoot.transform, "Add Offer / Demand", new Color(0.22f, 0.25f, 0.30f, 1f), 14f, GoldAccentColor);
            RectTransform addRt = addOfferDemandButton.GetComponent<RectTransform>();
            addRt.anchorMin = new Vector2(0f, 1f);
            addRt.anchorMax = new Vector2(1f, 1f);
            addRt.offsetMin = new Vector2(14f, -68f);
            addRt.offsetMax = new Vector2(-14f, -38f);

            // 3 Columns: YOUR OFFERS | YOUR DEMANDS | TREATIES
            GameObject colsContainer = CreateUIObject("ThreeColumns", negotiateViewRoot.transform);
            RectTransform ccRt = colsContainer.GetComponent<RectTransform>();
            ccRt.anchorMin = Vector2.zero;
            ccRt.anchorMax = Vector2.one;
            ccRt.offsetMin = new Vector2(14f, 66f);
            ccRt.offsetMax = new Vector2(-14f, -74f);

            offersColumnContent = CreateDealColumn(colsContainer.transform, "OffersCol", "YOUR OFFERS", 0f, 0.355f, new Vector2(0f, 0f), new Vector2(-4f, 0f));
            demandsColumnContent = CreateDealColumn(colsContainer.transform, "DemandsCol", "YOUR DEMANDS", 0.355f, 0.71f, new Vector2(4f, 0f), new Vector2(-4f, 0f));
            treatiesColumnContent = CreateDealColumn(colsContainer.transform, "TreatiesCol", "TREATIES", 0.71f, 1f, new Vector2(4f, 0f), new Vector2(0f, 0f));

            // Footer: Likelihood / Result + [Known Clans] [Send Proposal] [Close X]
            likelihoodStatusText = CreateText("LikelihoodStatus", negotiateViewRoot.transform, "Add an offer or demand.", 13f, FontStyles.Bold, NormalNameColor, TextAlignmentOptions.Center);
            RectTransform lsRt = likelihoodStatusText.rectTransform;
            lsRt.anchorMin = new Vector2(0f, 0f);
            lsRt.anchorMax = new Vector2(1f, 0f);
            lsRt.offsetMin = new Vector2(14f, 42f);
            lsRt.offsetMax = new Vector2(-14f, 64f);

            backToListButton = CreateButton("BackToListButton", negotiateViewRoot.transform, "Known Clans", new Color(0.22f, 0.27f, 0.34f, 1f), 13.5f, Color.white);
            _backToListLabel = backToListButton.GetComponentInChildren<TMP_Text>(true);
            RectTransform bkRt = backToListButton.GetComponent<RectTransform>();
            bkRt.anchorMin = new Vector2(0.5f, 0f);
            bkRt.anchorMax = new Vector2(0.5f, 0f);
            bkRt.pivot = new Vector2(0.5f, 0f);
            bkRt.anchoredPosition = new Vector2(-142f, 8f);
            bkRt.sizeDelta = new Vector2(130f, 32f);

            sendProposalButton = CreateButton("SendProposalButton", negotiateViewRoot.transform, "Send Proposal", new Color(0.20f, 0.54f, 0.34f, 1f), 14f, Color.white);
            sendProposalLabel = sendProposalButton.GetComponentInChildren<TMP_Text>(true);
            RectTransform spRt = sendProposalButton.GetComponent<RectTransform>();
            spRt.anchorMin = new Vector2(0.5f, 0f);
            spRt.anchorMax = new Vector2(0.5f, 0f);
            spRt.pivot = new Vector2(0.5f, 0f);
            spRt.anchoredPosition = new Vector2(0f, 8f);
            spRt.sizeDelta = new Vector2(138f, 32f);

            closeFromNegotiateButton = CreateButton("CloseNegotiateButton", negotiateViewRoot.transform, "X", new Color(0.72f, 0.24f, 0.24f, 1f), 14f, Color.white);
            _closeFromNegotiateLabel = closeFromNegotiateButton.GetComponentInChildren<TMP_Text>(true);
            RectTransform cnRt = closeFromNegotiateButton.GetComponent<RectTransform>();
            cnRt.anchorMin = new Vector2(0.5f, 0f);
            cnRt.anchorMax = new Vector2(0.5f, 0f);
            cnRt.pivot = new Vector2(0.5f, 0f);
            cnRt.anchoredPosition = new Vector2(142f, 8f);
            cnRt.sizeDelta = new Vector2(130f, 32f);

            negotiateViewRoot.SetActive(false);
        }

        private Transform CreateDealColumn(
            Transform parent,
            string name,
            string headerTitle,
            float anchorMinX,
            float anchorMaxX,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            GameObject col = CreateUIObject(name, parent);
            col.AddComponent<Image>().color = SubBoxBgColor;
            RectTransform rt = col.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(anchorMinX, 0f);
            rt.anchorMax = new Vector2(anchorMaxX, 1f);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            TMP_Text hdr = CreateText("ColHeader", col.transform, headerTitle, 11.5f, FontStyles.Bold, new Color(0.78f, 0.80f, 0.86f, 1f), TextAlignmentOptions.Center);
            RectTransform hRt = hdr.rectTransform;
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.offsetMin = new Vector2(4f, -24f);
            hRt.offsetMax = new Vector2(-4f, -2f);

            GameObject divider = CreateUIObject("Divider", col.transform);
            divider.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.12f);
            RectTransform dRt = divider.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0f, 1f);
            dRt.anchorMax = new Vector2(1f, 1f);
            dRt.offsetMin = new Vector2(6f, -25f);
            dRt.offsetMax = new Vector2(-6f, -24f);

            GameObject content = CreateUIObject("ItemsContent", col.transform);
            RectTransform cRt = content.GetComponent<RectTransform>();
            cRt.anchorMin = Vector2.zero;
            cRt.anchorMax = Vector2.one;
            cRt.offsetMin = new Vector2(6f, 6f);
            cRt.offsetMax = new Vector2(-6f, -28f);

            VerticalLayoutGroup layout = content.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            return content.transform;
        }

        private void BuildAddOfferActionsMenu(Transform dock)
        {
            actionsMenuRoot = CreateUIObject("AddOfferActionsMenu", dock);
            actionsMenuRoot.AddComponent<Image>().color = new Color(0.09f, 0.10f, 0.13f, 0.98f);
            RectTransform rt = actionsMenuRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 8f);
            rt.sizeDelta = new Vector2(290f, 200f);

            AddTopGoldBorder(actionsMenuRoot.transform);

            VerticalLayoutGroup layout = actionsMenuRoot.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 10, 8);
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = actionsMenuRoot.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            actionsMenuContent = actionsMenuRoot.transform;
            actionsMenuRoot.SetActive(false);
        }

        private void BuildPaymentsSubPanel(Transform dock)
        {
            paymentsSubPanelRoot = CreateUIObject("PaymentsSubPanel", dock);
            paymentsSubPanelRoot.AddComponent<Image>().color = new Color(0.09f, 0.10f, 0.13f, 0.99f);
            StretchToParent(paymentsSubPanelRoot.GetComponent<RectTransform>());
            AddTopGoldBorder(paymentsSubPanelRoot.transform);

            TMP_Text title = CreateText("PayTitle", paymentsSubPanelRoot.transform, "PAYMENTS", 18f, FontStyles.Bold, GoldAccentColor, TextAlignmentOptions.Center);
            RectTransform tRt = title.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.offsetMin = new Vector2(16f, -40f);
            tRt.offsetMax = new Vector2(-16f, -10f);

            payOfferModeButton = CreateButton("OfferPayMode", paymentsSubPanelRoot.transform, "Offer Payment", new Color(0.22f, 0.45f, 0.64f, 1f), 14f, Color.white);
            RectTransform omRt = payOfferModeButton.GetComponent<RectTransform>();
            omRt.anchorMin = new Vector2(0.5f, 1f);
            omRt.anchorMax = new Vector2(0.5f, 1f);
            omRt.pivot = new Vector2(0.5f, 1f);
            omRt.anchoredPosition = new Vector2(-95f, -58f);
            omRt.sizeDelta = new Vector2(175f, 34f);

            payDemandModeButton = CreateButton("DemandPayMode", paymentsSubPanelRoot.transform, "Demand Payment", new Color(0.24f, 0.26f, 0.30f, 1f), 14f, Color.white);
            RectTransform dmRt = payDemandModeButton.GetComponent<RectTransform>();
            dmRt.anchorMin = new Vector2(0.5f, 1f);
            dmRt.anchorMax = new Vector2(0.5f, 1f);
            dmRt.pivot = new Vector2(0.5f, 1f);
            dmRt.anchoredPosition = new Vector2(95f, -58f);
            dmRt.sizeDelta = new Vector2(175f, 34f);

            payDecreaseButton = CreateButton("PayDec", paymentsSubPanelRoot.transform, "<", new Color(0.24f, 0.26f, 0.32f, 1f), 18f, GoldAccentColor);
            RectTransform decRt = payDecreaseButton.GetComponent<RectTransform>();
            decRt.anchorMin = new Vector2(0.5f, 0.5f);
            decRt.anchorMax = new Vector2(0.5f, 0.5f);
            decRt.anchoredPosition = new Vector2(-105f, -8f);
            decRt.sizeDelta = new Vector2(44f, 38f);

            payAmountText = CreateText("PayAmt", paymentsSubPanelRoot.transform, "Rs. 400", 20f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            RectTransform amtRt = payAmountText.rectTransform;
            amtRt.anchorMin = new Vector2(0.5f, 0.5f);
            amtRt.anchorMax = new Vector2(0.5f, 0.5f);
            amtRt.anchoredPosition = new Vector2(0f, -8f);
            amtRt.sizeDelta = new Vector2(140f, 38f);

            payIncreaseButton = CreateButton("PayInc", paymentsSubPanelRoot.transform, ">", new Color(0.24f, 0.26f, 0.32f, 1f), 18f, GoldAccentColor);
            RectTransform incRt = payIncreaseButton.GetComponent<RectTransform>();
            incRt.anchorMin = new Vector2(0.5f, 0.5f);
            incRt.anchorMax = new Vector2(0.5f, 0.5f);
            incRt.anchoredPosition = new Vector2(105f, -8f);
            incRt.sizeDelta = new Vector2(44f, 38f);

            payConfirmButton = CreateButton("PayConfirm", paymentsSubPanelRoot.transform, "Add to Deal", new Color(0.20f, 0.54f, 0.34f, 1f), 14.5f, Color.white);
            RectTransform pcRt = payConfirmButton.GetComponent<RectTransform>();
            pcRt.anchorMin = new Vector2(0.5f, 0f);
            pcRt.anchorMax = new Vector2(0.5f, 0f);
            pcRt.pivot = new Vector2(0.5f, 0f);
            pcRt.anchoredPosition = new Vector2(-80f, 16f);
            pcRt.sizeDelta = new Vector2(145f, 34f);

            payCancelButton = CreateButton("PayCancel", paymentsSubPanelRoot.transform, "Cancel", new Color(0.62f, 0.22f, 0.22f, 1f), 14.5f, Color.white);
            RectTransform pxRt = payCancelButton.GetComponent<RectTransform>();
            pxRt.anchorMin = new Vector2(0.5f, 0f);
            pxRt.anchorMax = new Vector2(0.5f, 0f);
            pxRt.pivot = new Vector2(0.5f, 0f);
            pxRt.anchoredPosition = new Vector2(80f, 16f);
            pxRt.sizeDelta = new Vector2(145f, 34f);

            paymentsSubPanelRoot.SetActive(false);
        }

        private void Awake()
        {
            ResolveManagers();
            BindListeners();

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            ResolveManagers();
            SubscribeEvents();
            RefreshOpenButtonBadge();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void Update()
        {
            if (_warNoticeRoot != null && _warNoticeRoot.activeSelf && Keyboard.current != null &&
                (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame))
            {
                DismissWarNotice();
                return;
            }

            if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (paymentsSubPanelRoot != null && paymentsSubPanelRoot.activeSelf)
                {
                    paymentsSubPanelRoot.SetActive(false);
                }
                else if (actionsMenuRoot != null && actionsMenuRoot.activeSelf)
                {
                    actionsMenuRoot.SetActive(false);
                }
                else if (_isIncomingEnvoyMode)
                {
                    FinishIncomingEnvoy(false);
                }
                else if (_isNegotiateMode)
                {
                    SetNegotiateMode(false);
                }
                else
                {
                    Close();
                }
            }
        }

        private void LateUpdate()
        {
            if (IsOpen)
            {
                UpdateMapClanBadgePositions();
            }
        }

        public void Open()
        {
            ResolveManagers();
            if (turnManager != null && turnManager.IsProcessingTurn && !_isIncomingEnvoyMode)
            {
                return;
            }

            if (panelRoot == null || NeedsPanelRebuild(panelRoot.transform) || clanListContent == null || offersColumnContent == null)
            {
                if (panelRoot != null)
                {
                    panelRoot.name = "DiplomacyPanel_Obsolete";
                    Destroy(panelRoot);
                    panelRoot = null;
                }
                BuildPanelHierarchy(transform);
                BindListeners();
            }

            if (baseSelector != null) baseSelector.ClearAllSelections();
            if (turnHUD != null) turnHUD.SetEndTurnVisible(false);
            if (cameraController != null) cameraController.SetStrategicOverviewMode(true);

            if (!_isIncomingEnvoyMode)
            {
                _stagedOffer.Clear();
                _lastOutcomeMessage = null;
                _isNegotiateMode = false;
            }
            CloseMenus();
            panelRoot.SetActive(true);
            RefreshOpenButtonBadge();
            RefreshAll();
        }

        public void Close()
        {
            if (_isIncomingEnvoyMode)
            {
                FinishIncomingEnvoy(false);
                return;
            }

            _stagedOffer.Clear();
            _lastOutcomeMessage = null;
            _isNegotiateMode = false;
            CloseMenus();

            if (panelRoot != null) panelRoot.SetActive(false);
            if (speechBubbleRoot != null) speechBubbleRoot.SetActive(false);
            if (mapOverlay != null) mapOverlay.Hide();
            if (tooltipUI != null) tooltipUI.Hide();
            if (cameraController != null) cameraController.SetStrategicOverviewMode(false);
            if (turnHUD != null) turnHUD.SetEndTurnVisible(true);

            RefreshOpenButtonBadge();
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void ShowIncomingEnvoyModal(CampaignIncomingOffer offer, Action<bool> onResolved)
        {
            if (offer == null || offer.Sender == null)
            {
                onResolved?.Invoke(false);
                return;
            }

            ResolveManagers();

            if (offer.IsWarDeclarationNotice)
            {
                ShowWarDeclarationNotice(offer, onResolved);
                return;
            }

            _activeIncomingEnvoy = offer;
            _envoyCallback = onResolved;
            _isIncomingEnvoyMode = true;
            _isCounterOfferMode = false;
            _lastOutcomeMessage = null;

            LoadOfferFromIncomingEnvoy(offer);

            _viewFromSelectedClan = true;
            _selectedTarget = offer.Sender;
            _isNegotiateMode = true;

            Open();
        }

        private void ShowWarDeclarationNotice(CampaignIncomingOffer offer, Action<bool> onResolved)
        {
            EnsureWarNoticeBuilt();
            _warNoticeCallback = onResolved;

            CampaignFactionData sender = offer.Sender;
            if (_warNoticeEmblemBg != null) _warNoticeEmblemBg.color = sender.FactionColor;
            if (_warNoticeEmblemMono != null) _warNoticeEmblemMono.text = GetMonogram(sender.FactionName);
            if (_warNoticeTitleText != null) _warNoticeTitleText.text = $"WAR DECLARED: {sender.FactionName.ToUpperInvariant()}";

            if (_warNoticeSubtitleText != null && diplomacyManager != null)
            {
                string aggro = CampaignDiplomacyManager.GetAggressivenessLabel(diplomacyManager.GetAggressiveness(sender));
                string rel = CampaignDiplomacyManager.GetReliabilityLabel(diplomacyManager.GetReliability(sender), false);
                _warNoticeSubtitleText.text = $"{aggro}  /  {rel}";
            }

            if (_warNoticeQuoteText != null)
            {
                _warNoticeQuoteText.text = !string.IsNullOrEmpty(offer.SpeechLine)
                    ? offer.SpeechLine
                    : $"\"{sender.FactionName} has declared war on your clan!\"";
            }

            _warNoticeRoot.SetActive(true);
            _warNoticeRoot.transform.SetAsLastSibling();
        }

        private void DismissWarNotice()
        {
            if (_warNoticeRoot != null)
            {
                _warNoticeRoot.SetActive(false);
            }

            Action<bool> cb = _warNoticeCallback;
            _warNoticeCallback = null;
            cb?.Invoke(true);
        }

        private void EnsureWarNoticeBuilt()
        {
            if (_warNoticeRoot != null) return;

            Transform parent = transform;
            _warNoticeRoot = CreateUIObject("WarDeclarationNotice", parent);
            _warNoticeRoot.AddComponent<Image>().color = new Color(0.08f, 0.09f, 0.11f, 0.97f);
            Outline noticeOutline = _warNoticeRoot.AddComponent<Outline>();
            noticeOutline.effectColor = new Color(0.76f, 0.22f, 0.20f, 1f);
            noticeOutline.effectDistance = new Vector2(2f, -2f);
            RectTransform rt = _warNoticeRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(440f, 224f);

            GameObject topBar = CreateUIObject("TopStripe", _warNoticeRoot.transform);
            topBar.AddComponent<Image>().color = new Color(0.78f, 0.20f, 0.18f, 1f);
            RectTransform tbRt = topBar.GetComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0f, 1f);
            tbRt.anchorMax = new Vector2(1f, 1f);
            tbRt.pivot = new Vector2(0.5f, 1f);
            tbRt.anchoredPosition = Vector2.zero;
            tbRt.sizeDelta = new Vector2(0f, 5f);

            GameObject emb = CreateUIObject("Emblem", _warNoticeRoot.transform);
            _warNoticeEmblemBg = emb.AddComponent<Image>();
            _warNoticeEmblemBg.color = new Color(0.5f, 0.2f, 0.2f, 1f);
            RectTransform eRt = emb.GetComponent<RectTransform>();
            eRt.anchorMin = new Vector2(0f, 1f);
            eRt.anchorMax = new Vector2(0f, 1f);
            eRt.pivot = new Vector2(0f, 1f);
            eRt.anchoredPosition = new Vector2(18f, -20f);
            eRt.sizeDelta = new Vector2(48f, 48f);

            _warNoticeEmblemMono = CreateText("Mono", emb.transform, "?", 18f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchToParent(_warNoticeEmblemMono.rectTransform);

            _warNoticeTitleText = CreateText("Title", _warNoticeRoot.transform, "WAR DECLARED", 17f, FontStyles.Bold, WarNameColor, TextAlignmentOptions.MidlineLeft);
            RectTransform tRt = _warNoticeTitleText.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0f, 1f);
            tRt.offsetMin = new Vector2(78f, -44f);
            tRt.offsetMax = new Vector2(-18f, -18f);

            _warNoticeSubtitleText = CreateText("Subtitle", _warNoticeRoot.transform, string.Empty, 12f, FontStyles.Normal, new Color(0.74f, 0.78f, 0.84f, 1f), TextAlignmentOptions.MidlineLeft);
            RectTransform sRt = _warNoticeSubtitleText.rectTransform;
            sRt.anchorMin = new Vector2(0f, 1f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.pivot = new Vector2(0f, 1f);
            sRt.offsetMin = new Vector2(78f, -66f);
            sRt.offsetMax = new Vector2(-18f, -44f);

            GameObject quoteBox = CreateUIObject("QuoteBox", _warNoticeRoot.transform);
            quoteBox.AddComponent<Image>().color = new Color(0.84f, 0.78f, 0.64f, 1f);
            Outline quoteOutline = quoteBox.AddComponent<Outline>();
            quoteOutline.effectColor = new Color(0.45f, 0.36f, 0.24f, 1f);
            quoteOutline.effectDistance = new Vector2(1f, -1f);
            RectTransform qRt = quoteBox.GetComponent<RectTransform>();
            qRt.anchorMin = new Vector2(0f, 1f);
            qRt.anchorMax = new Vector2(1f, 1f);
            qRt.pivot = new Vector2(0.5f, 1f);
            qRt.offsetMin = new Vector2(18f, -150f);
            qRt.offsetMax = new Vector2(-18f, -82f);

            _warNoticeQuoteText = CreateText("QuoteText", quoteBox.transform, string.Empty, 13f, FontStyles.Italic, new Color(0.14f, 0.11f, 0.08f, 1f), TextAlignmentOptions.Center);
            _warNoticeQuoteText.textWrappingMode = TextWrappingModes.Normal;
            RectTransform qtRt = _warNoticeQuoteText.rectTransform;
            StretchToParent(qtRt);
            qtRt.offsetMin = new Vector2(12f, 6f);
            qtRt.offsetMax = new Vector2(-12f, -6f);

            Button okBtn = CreateButton("UnderstoodBtn", _warNoticeRoot.transform, "Understood", new Color(0.68f, 0.20f, 0.18f, 1f), 14f, Color.white);
            RectTransform bRt = okBtn.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.5f, 0f);
            bRt.anchorMax = new Vector2(0.5f, 0f);
            bRt.pivot = new Vector2(0.5f, 0f);
            bRt.anchoredPosition = new Vector2(0f, 16f);
            bRt.sizeDelta = new Vector2(160f, 36f);
            okBtn.onClick.AddListener(DismissWarNotice);

            _warNoticeRoot.SetActive(false);
        }

        private void LoadOfferFromIncomingEnvoy(CampaignIncomingOffer offer)
        {
            _stagedOffer.Clear();
            if (offer != null && !offer.IsWarDeclarationNotice && !offer.IsCallToArms)
            {
                _stagedOffer.HasTreatyProposal = true;
                _stagedOffer.RequestedStanding = offer.ProposedStanding;
                _stagedOffer.DemandCash = offer.OfferCash;
            }
        }

        private void FinishIncomingEnvoy(bool accepted)
        {
            _isIncomingEnvoyMode = false;
            _isCounterOfferMode = false;
            _activeIncomingEnvoy = null;
            _stagedOffer.Clear();

            Action<bool> cb = _envoyCallback;
            _envoyCallback = null;

            if (diplomacyManager == null || !diplomacyManager.HasPendingEnvoys)
            {
                Close();
            }

            cb?.Invoke(accepted);
        }

        public void SelectFaction(CampaignFactionData faction)
        {
            if (faction == null || _isIncomingEnvoyMode) return;

            if (!IsOpen) Open();

            CampaignFactionData player = factionRoster != null ? factionRoster.GetPlayerFaction() : null;
            _stagedOffer.Clear();
            _lastOutcomeMessage = null;
            CloseMenus();

            if (faction == player)
            {
                _viewFromSelectedClan = false;
                _isNegotiateMode = false;
                RefreshAll();
                return;
            }

            _viewFromSelectedClan = true;
            _selectedTarget = faction;
            RefreshAll();
        }

        private void SetNegotiateMode(bool negotiate)
        {
            if (_isIncomingEnvoyMode && !negotiate)
            {
                return;
            }
            if (negotiate && (_selectedTarget == null || diplomacyManager.IsFactionEliminated(_selectedTarget)))
            {
                return;
            }

            _stagedOffer.Clear();
            _lastOutcomeMessage = null;
            CloseMenus();
            _isNegotiateMode = negotiate;
            RefreshAll();
        }

        private void CloseMenus()
        {
            if (actionsMenuRoot != null) actionsMenuRoot.SetActive(false);
            if (paymentsSubPanelRoot != null) paymentsSubPanelRoot.SetActive(false);
        }

        private void ResolveManagers()
        {
            if (turnManager == null) turnManager = FindFirstObjectByType<CampaignTurnManager>();
            if (factionRoster == null) factionRoster = FindFirstObjectByType<CampaignFactionRoster>();
            if (diplomacyManager == null) diplomacyManager = CampaignDiplomacyManager.EnsureInstance();
            if (mapOverlay == null) mapOverlay = CampaignDiplomacyMapOverlay.EnsureInstance();
            if (cameraController == null) cameraController = FindFirstObjectByType<CampaignCameraController>();
            if (turnHUD == null) turnHUD = GetComponent<CampaignTurnHUD>();
            if (baseSelector == null) baseSelector = FindFirstObjectByType<CampaignBaseSelector>();
            if (_cachedMainCamera == null) _cachedMainCamera = Camera.main;
        }

        private void SubscribeEvents()
        {
            if (diplomacyManager != null) diplomacyManager.OnDiplomacyChanged += HandleStateChanged;
            if (factionRoster != null) factionRoster.OnRosterChanged += HandleStateChanged;
            if (turnManager != null)
            {
                turnManager.OnTurnStarted += HandleTurnStarted;
                turnManager.OnAITurnStarted += HandleAITurnStarted;
            }
        }

        private void UnsubscribeEvents()
        {
            if (diplomacyManager != null) diplomacyManager.OnDiplomacyChanged -= HandleStateChanged;
            if (factionRoster != null) factionRoster.OnRosterChanged -= HandleStateChanged;
            if (turnManager != null)
            {
                turnManager.OnTurnStarted -= HandleTurnStarted;
                turnManager.OnAITurnStarted -= HandleAITurnStarted;
            }
        }

        private void BindListeners()
        {
            RebindButton(openDiplomacyButton, Toggle);
            RebindButton(closeFromListButton, Close);
            RebindButton(closeFromNegotiateButton, HandleCloseFromNegotiateClicked);
            RebindButton(openNegotiateButton, HandleOpenNegotiateClicked);
            RebindButton(backToListButton, HandleBackToListClicked);
            RebindButton(perspectiveToggleButton, HandlePerspectiveToggleClicked);
            RebindButton(overlayToggleButton, HandleOverlayToggleClicked);

            RebindButton(addOfferDemandButton, HandleToggleActionsMenuClicked);
            RebindButton(sendProposalButton, HandleSendProposalClicked);

            RebindButton(payOfferModeButton, HandleSelectOfferPaymentMode);
            RebindButton(payDemandModeButton, HandleSelectDemandPaymentMode);
            RebindButton(payDecreaseButton, HandleDecreasePayment);
            RebindButton(payIncreaseButton, HandleIncreasePayment);
            RebindButton(payConfirmButton, HandleConfirmPayment);
            RebindButton(payCancelButton, HandleCancelPayment);

            AttachStaticTooltips();
        }

        private static void RebindButton(Button button, UnityEngine.Events.UnityAction handler)
        {
            if (button == null || handler == null) return;
            button.onClick.RemoveListener(handler);
            button.onClick.AddListener(handler);
        }

        private void HandleOpenNegotiateClicked() => SetNegotiateMode(true);
        private void HandleBackToListClicked()
        {
            if (_isIncomingEnvoyMode)
            {
                if (!_isCounterOfferMode)
                {
                    _isCounterOfferMode = true;
                    _lastOutcomeMessage = null;
                }
                else
                {
                    _isCounterOfferMode = false;
                    _lastOutcomeMessage = null;
                    LoadOfferFromIncomingEnvoy(_activeIncomingEnvoy);
                    CloseMenus();
                }
                RefreshBottomCenterDock(factionRoster != null ? factionRoster.GetPlayerFaction() : null);
                return;
            }
            SetNegotiateMode(false);
        }

        private void HandleCloseFromNegotiateClicked()
        {
            if (_isIncomingEnvoyMode)
            {
                FinishIncomingEnvoy(false);
                return;
            }
            Close();
        }

        private void HandleTurnStarted(int _)
        {
            if (openDiplomacyButton != null) openDiplomacyButton.interactable = true;
            RefreshOpenButtonBadge();
            if (IsOpen) RefreshAll();
        }

        private void HandleAITurnStarted()
        {
            Close();
            if (openDiplomacyButton != null) openDiplomacyButton.interactable = false;
        }

        private void HandleStateChanged()
        {
            RefreshOpenButtonBadge();
            if (IsOpen) RefreshAll();
        }

        private void RefreshOpenButtonBadge()
        {
            if (openButtonLabel == null) return;

            if (IsOpen)
            {
                openButtonLabel.text = "Exit Diplomacy";
                return;
            }

            CampaignFactionData player = factionRoster != null ? factionRoster.GetPlayerFaction() : null;
            if (player == null || diplomacyManager == null)
            {
                openButtonLabel.text = "Diplomacy";
                return;
            }

            int warCount = diplomacyManager.CountActiveWars(player);
            openButtonLabel.text = warCount > 0 ? $"Diplomacy ({warCount} War)" : "Diplomacy";
        }

        private void RefreshAll()
        {
            if (diplomacyManager == null || factionRoster == null) return;

            diplomacyManager.RefreshKnownFactions();
            CampaignFactionData player = factionRoster.GetPlayerFaction();

            if (knownClansViewRoot != null) knownClansViewRoot.SetActive(!_isNegotiateMode);
            if (negotiateViewRoot != null) negotiateViewRoot.SetActive(_isNegotiateMode);

            RebuildKnownClanRows(player);
            RefreshSideCardForFaction(
                player,
                null,
                playerEmblemBg,
                playerEmblemLetters,
                playerNameText,
                playerSubtitleText,
                null,
                null,
                playerTiesRows,
                true);

            RefreshSideCardForFaction(
                _selectedTarget,
                player,
                detailEmblemBg,
                detailEmblemLetters,
                detailClanNameText,
                detailSubtitleText,
                detailRelationPillBg,
                detailRelationFace,
                selectedTiesRows,
                false);

            RefreshSpeechBubble(player, _selectedTarget);
            RefreshBottomCenterDock(player);
            UpdateBalanceOfPowerBars(player, _selectedTarget);
            RefreshMapOverlay(player);
        }

        private void RefreshSpeechBubble(CampaignFactionData player, CampaignFactionData target)
        {
            if (speechBubbleRoot == null || speechBubbleText == null) return;

            bool show = IsOpen && _isNegotiateMode && player != null && target != null && !diplomacyManager.IsFactionEliminated(target);
            speechBubbleRoot.SetActive(show);
            if (!show) return;

            if (_isIncomingEnvoyMode && _activeIncomingEnvoy != null)
            {
                if (_isCounterOfferMode && !string.IsNullOrEmpty(_lastOutcomeMessage))
                {
                    speechBubbleText.text = "\"Those terms are unacceptable. Adjust your counter-offer or accept our original proposal.\"";
                    return;
                }
                if (!string.IsNullOrEmpty(_activeIncomingEnvoy.SpeechLine))
                {
                    speechBubbleText.text = _activeIncomingEnvoy.SpeechLine;
                    return;
                }
            }

            if (diplomacyManager.AreAtWar(player, target))
            {
                speechBubbleText.text = "\"Our blades are drawn. Do you come seeking peace?\"";
                return;
            }

            int rel = diplomacyManager.GetRelationScore(player, target);
            if (rel >= 20)
            {
                speechBubbleText.text = "\"Welcome, friend! What terms do we share today?\"";
            }
            else if (rel <= -20)
            {
                speechBubbleText.text = "\"Speak quickly—my patience is thin.\"";
            }
            else
            {
                speechBubbleText.text = "\"We are listening. State your offer or demand.\"";
            }
        }

        private void UpdateBalanceOfPowerBars(CampaignFactionData player, CampaignFactionData target)
        {
            if (diplomacyManager == null) return;

            float ratio = 0.5f;
            if (player != null && target != null)
            {
                int pPower = diplomacyManager.GetStrategicPower(player, factionRoster);
                int tPower = diplomacyManager.GetStrategicPower(target, factionRoster);
                int total = pPower + tPower;
                ratio = total > 0 ? Mathf.Clamp((float)pPower / total, 0.06f, 0.94f) : 0.5f;
            }

            if (knownBalanceFill != null) knownBalanceFill.anchorMax = new Vector2(ratio, 1f);
            if (negotiateBalanceFill != null) negotiateBalanceFill.anchorMax = new Vector2(ratio, 1f);
        }

        private static RectTransform CreateBalanceOfPowerBar(
            Transform parent,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size)
        {
            GameObject rim = CreateUIObject("BalanceBar", parent);
            rim.AddComponent<Image>().color = new Color(0.08f, 0.07f, 0.06f, 1f);
            RectTransform rRt = rim.GetComponent<RectTransform>();
            rRt.anchorMin = anchor;
            rRt.anchorMax = anchor;
            rRt.pivot = pivot;
            rRt.anchoredPosition = anchoredPos;
            rRt.sizeDelta = size;

            GameObject redBg = CreateUIObject("EnemyPowerRed", rim.transform);
            redBg.AddComponent<Image>().color = new Color(0.76f, 0.18f, 0.16f, 1f);
            RectTransform rbRt = redBg.GetComponent<RectTransform>();
            StretchToParent(rbRt);
            rbRt.offsetMin = new Vector2(1f, 1f);
            rbRt.offsetMax = new Vector2(-1f, -1f);

            GameObject yellowFill = CreateUIObject("PlayerPowerYellow", redBg.transform);
            yellowFill.AddComponent<Image>().color = new Color(0.94f, 0.78f, 0.22f, 1f);
            RectTransform yfRt = yellowFill.GetComponent<RectTransform>();
            yfRt.anchorMin = Vector2.zero;
            yfRt.anchorMax = new Vector2(0.5f, 1f);
            yfRt.offsetMin = Vector2.zero;
            yfRt.offsetMax = Vector2.zero;

            return yfRt;
        }

        private void AttachStaticTooltips()
        {
            if (tooltipUI == null) return;

            if (detailRelationPillBg != null)
            {
                AttachTooltip(detailRelationPillBg.gameObject, () => BuildRelationTooltipTitle(_selectedTarget), () => BuildRelationTooltipBody(_selectedTarget));
            }
            if (playerSubtitleText != null)
            {
                AttachTooltip(playerSubtitleText.gameObject, () => BuildTraitsTooltipTitle(factionRoster != null ? factionRoster.GetPlayerFaction() : null, true), () => BuildTraitsTooltipBody(factionRoster != null ? factionRoster.GetPlayerFaction() : null, true));
            }
            if (detailSubtitleText != null)
            {
                AttachTooltip(detailSubtitleText.gameObject, () => BuildTraitsTooltipTitle(_selectedTarget, false), () => BuildTraitsTooltipBody(_selectedTarget, false));
            }
            if (knownBalanceFill != null && knownBalanceFill.parent != null && knownBalanceFill.parent.parent != null)
            {
                AttachTooltip(knownBalanceFill.parent.parent.gameObject, () => "Balance of Power", BuildBalanceTooltipBody);
            }
            if (negotiateBalanceFill != null && negotiateBalanceFill.parent != null && negotiateBalanceFill.parent.parent != null)
            {
                AttachTooltip(negotiateBalanceFill.parent.parent.gameObject, () => "Balance of Power", BuildBalanceTooltipBody);
            }
        }

        private void AttachTooltip(GameObject targetGo, Func<string> titleProvider, Func<string> bodyProvider)
        {
            if (targetGo == null || tooltipUI == null) return;
            CampaignDiplomacyTooltipTrigger trigger = targetGo.GetComponent<CampaignDiplomacyTooltipTrigger>();
            if (trigger == null) trigger = targetGo.AddComponent<CampaignDiplomacyTooltipTrigger>();
            trigger.Bind(tooltipUI, titleProvider, bodyProvider);
        }

        private string BuildRelationTooltipTitle(CampaignFactionData target)
        {
            CampaignFactionData player = factionRoster != null ? factionRoster.GetPlayerFaction() : null;
            if (player == null || target == null || diplomacyManager == null) return string.Empty;

            int rel = diplomacyManager.GetRelationScore(player, target);
            string tier = CampaignDiplomacyManager.GetRelationTierLabel(rel);
            string sign = rel > 0 ? "+" : "";
            return $"{tier} ({sign}{rel})";
        }

        private string BuildRelationTooltipBody(CampaignFactionData target)
        {
            CampaignFactionData player = factionRoster != null ? factionRoster.GetPlayerFaction() : null;
            if (player == null || target == null || diplomacyManager == null) return string.Empty;

            diplomacyManager.GetRelationScore(player, target, _factorsBuffer);
            if (_factorsBuffer.Count == 0) return "No active diplomatic modifiers.";

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < _factorsBuffer.Count; i++)
            {
                CampaignRelationFactor f = _factorsBuffer[i];
                string sign = f.Delta > 0 ? "+" : "";
                sb.Append(sign).Append(f.Delta).Append("  ").Append(f.Reason);
                if (i + 1 < _factorsBuffer.Count) sb.AppendLine();
            }
            return sb.ToString();
        }

        private string BuildBalanceTooltipBody()
        {
            CampaignFactionData player = factionRoster != null ? factionRoster.GetPlayerFaction() : null;
            if (player == null || _selectedTarget == null || diplomacyManager == null) return "Select a clan to compare strength.";

            int pPower = diplomacyManager.GetStrategicPower(player, factionRoster);
            int tPower = diplomacyManager.GetStrategicPower(_selectedTarget, factionRoster);
            string summary = pPower > tPower * 1.25f ? "You are stronger." : (tPower > pPower * 1.25f ? $"{_selectedTarget.FactionName} is stronger." : "Evenly matched.");
            return $"You (Yellow): {pPower}  vs  {_selectedTarget.FactionName} (Red): {tPower}\n{summary}";
        }

        private string BuildTraitsTooltipTitle(CampaignFactionData subject, bool isPlayer)
        {
            if (subject == null || diplomacyManager == null) return string.Empty;
            int rel = diplomacyManager.GetReliability(subject);
            string relWord = CampaignDiplomacyManager.GetReliabilityLabel(rel, isPlayer);
            if (isPlayer) return $"Reliability: {relWord} ({rel})";

            int aggro = diplomacyManager.GetAggressiveness(subject);
            return $"{CampaignDiplomacyManager.GetAggressivenessLabel(aggro)} / {relWord}";
        }

        private string BuildTraitsTooltipBody(CampaignFactionData subject, bool isPlayer)
        {
            if (subject == null || diplomacyManager == null) return string.Empty;
            int rel = diplomacyManager.GetReliability(subject);
            string relHint = rel >= 20 ? "Honors treaties; trusted in alliances." : "Broken treaties lower trust with all clans.";
            if (isPlayer) return relHint;

            int aggro = diplomacyManager.GetAggressiveness(subject);
            string aggroHint = aggro >= 20 ? "Eager for war & expansion; dislikes pacts." : (aggro <= -20 ? "Prefers defense, peace & pacts." : "Balanced expansion & caution.");
            return $"{aggroHint}\n{relHint}";
        }

        private void RefreshSideCardForFaction(
            CampaignFactionData subject,
            CampaignFactionData relativeToPlayer,
            Image emblemBg,
            TMP_Text emblemLetters,
            TMP_Text nameText,
            TMP_Text subtitleText,
            Image relationPillBg,
            Image relationFace,
            SideTiesRows rows,
            bool isPlayerCard)
        {
            if (subject == null || rows == null)
            {
                if (nameText != null) nameText.text = "Select a Clan";
                return;
            }

            bool eliminated = diplomacyManager.IsFactionEliminated(subject);
            bool atWarWithPlayer = !isPlayerCard && relativeToPlayer != null && diplomacyManager.AreAtWar(relativeToPlayer, subject);

            emblemBg.color = eliminated ? new Color(0.28f, 0.28f, 0.30f, 1f) : subject.FactionColor;
            emblemLetters.text = GetMonogram(subject.FactionName);

            if (eliminated)
            {
                nameText.color = EliminatedNameColor;
                nameText.text = $"{subject.FactionName} (Eliminated)";
            }
            else if (atWarWithPlayer)
            {
                nameText.color = WarNameColor;
                nameText.text = subject.FactionName;
            }
            else
            {
                nameText.color = isPlayerCard ? GoldAccentColor : NormalNameColor;
                nameText.text = subject.FactionName;
            }

            int reliability = diplomacyManager.GetReliability(subject);
            string relWord = CampaignDiplomacyManager.GetReliabilityLabel(reliability, isPlayerCard);
            string relHex = ColorUtility.ToHtmlStringRGB(CampaignDiplomacyManager.GetReliabilityColor(reliability));
            if (isPlayerCard)
            {
                subtitleText.text = $"<color=#{relHex}>{relWord}</color>";
            }
            else
            {
                string aggroWord = CampaignDiplomacyManager.GetAggressivenessLabel(diplomacyManager.GetAggressiveness(subject));
                subtitleText.text = $"{aggroWord} / <color=#{relHex}>{relWord}</color>";
            }

            if (relationPillBg != null && relativeToPlayer != null)
            {
                int rel = diplomacyManager.GetRelationScore(relativeToPlayer, subject);
                relationPillBg.color = Color.clear;
                if (relationFace != null) relationFace.sprite = CampaignDiplomacyFaceIcons.GetFaceSprite(rel);
            }

            PopulateFourTiesRows(subject, rows);
        }

        private void PopulateFourTiesRows(CampaignFactionData subject, SideTiesRows rows)
        {
            List<string> pacts = new List<string>();
            List<string> defAllies = new List<string>();
            List<string> milAllies = new List<string>();
            List<string> wars = new List<string>();

            IReadOnlyList<CampaignFactionData> known = diplomacyManager.KnownFactions;
            for (int i = 0; i < known.Count; i++)
            {
                CampaignFactionData other = known[i];
                if (other == null || other == subject || diplomacyManager.IsFactionEliminated(other)) continue;

                switch (diplomacyManager.GetStanding(subject, other))
                {
                    case CampaignDiplomacyStanding.NonAggression: pacts.Add(other.FactionName); break;
                    case CampaignDiplomacyStanding.DefensiveAlliance: defAllies.Add(other.FactionName); break;
                    case CampaignDiplomacyStanding.MilitaryAlliance: milAllies.Add(other.FactionName); break;
                    case CampaignDiplomacyStanding.War: wars.Add(other.FactionName); break;
                }
            }

            rows.PactsText.text = FormatTieLine("PACTS:", pacts, "#70BAFF");
            rows.DefensiveAlliesText.text = FormatTieLine("DEF. ALLIES:", defAllies, "#4ED8C4");
            rows.MilitaryAlliesText.text = FormatTieLine("MIL. ALLIES:", milAllies, "#66E088");
            rows.WarRivalsText.text = FormatTieLine("AT WAR:", wars, "#F5473D");
        }

        private static string FormatTieLine(string prefix, List<string> names, string hexColor)
        {
            if (names.Count == 0) return $"<color=#96A0AF>{prefix}</color> <color=#78808E>None</color>";
            return $"<color=#D6DCE6>{prefix}</color> <color={hexColor}>{string.Join(", ", names)}</color>";
        }

        private void RefreshBottomCenterDock(CampaignFactionData player)
        {
            if (!_isNegotiateMode)
            {
                bool canNegotiate = _selectedTarget != null && !diplomacyManager.IsFactionEliminated(_selectedTarget);
                if (openNegotiateButton != null) openNegotiateButton.interactable = canNegotiate;
                if (openNegotiateLabel != null)
                {
                    openNegotiateLabel.text = _selectedTarget != null ? $"Negotiate: {_selectedTarget.FactionName}" : "Select a Clan";
                }
                return;
            }

            if (_selectedTarget == null || player == null || diplomacyManager.IsFactionEliminated(_selectedTarget))
            {
                SetNegotiateMode(false);
                return;
            }

            CampaignFactionData target = _selectedTarget;
            CampaignDiplomacyStanding standing = diplomacyManager.GetStanding(player, target);
            int currentTurn = turnManager != null ? turnManager.CurrentTurn : 1;

            if (negotiateHeaderTitleText != null)
            {
                negotiateHeaderTitleText.color = standing == CampaignDiplomacyStanding.War ? WarNameColor : GoldAccentColor;
                negotiateHeaderTitleText.text = $"DIPLOMACY  -  {target.FactionName.ToUpperInvariant()}";
            }

            if (negotiateTreasuryText != null)
            {
                negotiateTreasuryText.text = $"Rs. {factionRoster.GetCash(player):N0}";
            }

            RebuildDealColumns(player, target, standing);

            if (_isIncomingEnvoyMode && _activeIncomingEnvoy != null)
            {
                bool allowEdit = _isCounterOfferMode;
                if (addOfferDemandButton != null) addOfferDemandButton.gameObject.SetActive(allowEdit);

                if (_activeIncomingEnvoy.IsWarDeclarationNotice)
                {
                    if (likelihoodStatusText != null)
                    {
                        likelihoodStatusText.text = _activeIncomingEnvoy.Headline;
                        likelihoodStatusText.color = WarNameColor;
                    }
                    backToListButton.gameObject.SetActive(false);
                    closeFromNegotiateButton.gameObject.SetActive(false);
                    sendProposalButton.gameObject.SetActive(true);
                    sendProposalButton.interactable = true;
                    if (sendProposalLabel != null) sendProposalLabel.text = "Understood";
                }
                else if (_activeIncomingEnvoy.IsCallToArms)
                {
                    if (likelihoodStatusText != null)
                    {
                        likelihoodStatusText.text = $"Join War vs {_activeIncomingEnvoy.WarEnemy.FactionName}? (Declining breaks Alliance)";
                        likelihoodStatusText.color = WarNameColor;
                    }
                    backToListButton.gameObject.SetActive(false);
                    sendProposalButton.gameObject.SetActive(true);
                    sendProposalButton.interactable = true;
                    if (sendProposalLabel != null) sendProposalLabel.text = "Join War";
                    closeFromNegotiateButton.gameObject.SetActive(true);
                    if (_closeFromNegotiateLabel != null) _closeFromNegotiateLabel.text = "Decline";
                }
                else if (!_isCounterOfferMode)
                {
                    if (likelihoodStatusText != null)
                    {
                        likelihoodStatusText.text = $"{_activeIncomingEnvoy.Headline} - Accept, Counter-Offer, or Decline.";
                        likelihoodStatusText.color = GoldAccentColor;
                    }
                    backToListButton.gameObject.SetActive(true);
                    if (_backToListLabel != null) _backToListLabel.text = "Counter-Offer";
                    sendProposalButton.gameObject.SetActive(true);
                    sendProposalButton.interactable = true;
                    if (sendProposalLabel != null) sendProposalLabel.text = "Accept";
                    closeFromNegotiateButton.gameObject.SetActive(true);
                    if (_closeFromNegotiateLabel != null) _closeFromNegotiateLabel.text = "Decline";
                }
                else
                {
                    CampaignTreatyProposalResult eval = diplomacyManager.EvaluateDeal(player, target, _stagedOffer, factionRoster, currentTurn);
                    if (likelihoodStatusText != null)
                    {
                        likelihoodStatusText.text = !string.IsNullOrEmpty(_lastOutcomeMessage)
                            ? _lastOutcomeMessage
                            : $"Counter-Offer Likelihood: {eval.LikelihoodLabel}";
                        likelihoodStatusText.color = !string.IsNullOrEmpty(_lastOutcomeMessage)
                            ? new Color(0.96f, 0.62f, 0.34f, 1f)
                            : GetLikelihoodColor(eval.LikelihoodLabel);
                    }
                    backToListButton.gameObject.SetActive(true);
                    if (_backToListLabel != null) _backToListLabel.text = "Back to Offer";
                    sendProposalButton.gameObject.SetActive(true);
                    sendProposalButton.interactable = _stagedOffer.HasAnyTerm && eval.LikelihoodLabel != "Impossible";
                    if (sendProposalLabel != null) sendProposalLabel.text = "Send Counter";
                    closeFromNegotiateButton.gameObject.SetActive(true);
                    if (_closeFromNegotiateLabel != null) _closeFromNegotiateLabel.text = "Decline";
                }
                return;
            }

            if (addOfferDemandButton != null) addOfferDemandButton.gameObject.SetActive(true);
            backToListButton.gameObject.SetActive(true);
            if (_backToListLabel != null) _backToListLabel.text = "Known Clans";
            closeFromNegotiateButton.gameObject.SetActive(true);
            if (_closeFromNegotiateLabel != null) _closeFromNegotiateLabel.text = "X";

            if (_stagedOffer.HasAnyTerm)
            {
                CampaignTreatyProposalResult eval = diplomacyManager.EvaluateDeal(player, target, _stagedOffer, factionRoster, currentTurn);
                if (likelihoodStatusText != null)
                {
                    likelihoodStatusText.text = _stagedOffer.DeclareWar || _stagedOffer.BreakActiveTreaty
                        ? eval.Message
                        : $"Likelihood of success: {eval.LikelihoodLabel}";
                    likelihoodStatusText.color = GetLikelihoodColor(eval.LikelihoodLabel);
                }
                if (sendProposalButton != null) sendProposalButton.interactable = eval.LikelihoodLabel != "Impossible";
                if (sendProposalLabel != null)
                {
                    if (_stagedOffer.DeclareWar) sendProposalLabel.text = "Declare War";
                    else if (_stagedOffer.BreakActiveTreaty) sendProposalLabel.text = "Break Treaty";
                    else sendProposalLabel.text = "Send Proposal";
                }
            }
            else
            {
                if (likelihoodStatusText != null)
                {
                    likelihoodStatusText.text = !string.IsNullOrEmpty(_lastOutcomeMessage)
                        ? _lastOutcomeMessage
                        : "Click 'Add Offer / Demand' to build a proposal.";
                    likelihoodStatusText.color = !string.IsNullOrEmpty(_lastOutcomeMessage)
                        ? (_lastOutcomePositive ? new Color(0.45f, 0.94f, 0.60f, 1f) : new Color(0.96f, 0.62f, 0.34f, 1f))
                        : new Color(0.76f, 0.80f, 0.86f, 1f);
                }
                if (sendProposalButton != null) sendProposalButton.interactable = false;
                if (sendProposalLabel != null) sendProposalLabel.text = "Send Proposal";
            }
        }

        private void RebuildDealColumns(CampaignFactionData player, CampaignFactionData target, CampaignDiplomacyStanding standing)
        {
            ClearTransformChildren(offersColumnContent);
            ClearTransformChildren(demandsColumnContent);
            ClearTransformChildren(treatiesColumnContent);

            // 1. YOUR OFFERS (and bilateral treaty)
            if (_stagedOffer.DeclareWar)
            {
                CreateStagedTermChip(offersColumnContent, $"Declare War on {target.FactionName}", new Color(0.66f, 0.18f, 0.18f, 1f), () => { _stagedOffer.DeclareWar = false; _stagedOffer.SelectedAlliesToCall.Clear(); _stagedOffer.CallMilitaryAllies = false; RefreshBottomCenterDock(player); });

                diplomacyManager.GetAlliesForWarCall(player, target, false, _tempAlliesBuffer);
                for (int i = 0; i < _tempAlliesBuffer.Count; i++)
                {
                    CampaignFactionData ally = _tempAlliesBuffer[i];
                    bool selected = _stagedOffer.IsAllySelected(ally);
                    bool likely = diplomacyManager.WillAllyLikelyJoinCall(ally, player, false);
                    string hint = likely ? "Likely" : "May Refuse";
                    string callLbl = $"Call {ally.FactionName} ({hint}): {(selected ? "YES" : "NO")}";
                    Color callBg = selected ? new Color(0.22f, 0.48f, 0.34f, 1f) : new Color(0.28f, 0.30f, 0.34f, 1f);
                    CampaignFactionData capturedAlly = ally;
                    CreateStagedTermChip(offersColumnContent, callLbl, callBg, () =>
                    {
                        _stagedOffer.ToggleAlly(capturedAlly);
                        _stagedOffer.CallMilitaryAllies = _stagedOffer.SelectedAlliesToCall.Count > 0;
                        RefreshBottomCenterDock(player);
                    });
                }
            }
            if (_stagedOffer.BreakActiveTreaty)
            {
                CreateStagedTermChip(offersColumnContent, $"Break {CampaignDiplomacyManager.GetStandingLabel(standing)}", new Color(0.52f, 0.30f, 0.18f, 1f), () => { _stagedOffer.BreakActiveTreaty = false; RefreshBottomCenterDock(player); });
            }
            if (_stagedOffer.HasTreatyProposal)
            {
                string lbl = _stagedOffer.RequestedStanding == CampaignDiplomacyStanding.Neutral
                    ? "Make Peace"
                    : CampaignDiplomacyManager.GetStandingLabel(_stagedOffer.RequestedStanding);
                CreateStagedTermChip(offersColumnContent, lbl, new Color(0.18f, 0.44f, 0.56f, 1f), () => { _stagedOffer.HasTreatyProposal = false; RefreshBottomCenterDock(player); });
            }
            if (_stagedOffer.OfferCash > 0)
            {
                CreateStagedTermChip(offersColumnContent, $"Offer Payment: Rs. {_stagedOffer.OfferCash:N0}", new Color(0.55f, 0.42f, 0.16f, 1f), () => { _stagedOffer.OfferCash = 0; RefreshBottomCenterDock(player); });
            }

            // 2. YOUR DEMANDS
            if (_stagedOffer.HasTreatyProposal)
            {
                string lbl = _stagedOffer.RequestedStanding == CampaignDiplomacyStanding.Neutral
                    ? "Make Peace"
                    : CampaignDiplomacyManager.GetStandingLabel(_stagedOffer.RequestedStanding);
                CreateStagedTermChip(demandsColumnContent, lbl, new Color(0.18f, 0.44f, 0.56f, 1f), () => { _stagedOffer.HasTreatyProposal = false; RefreshBottomCenterDock(player); });
            }
            if (_stagedOffer.DemandCash > 0)
            {
                CreateStagedTermChip(demandsColumnContent, $"Demand Payment: Rs. {_stagedOffer.DemandCash:N0}", new Color(0.55f, 0.42f, 0.16f, 1f), () => { _stagedOffer.DemandCash = 0; RefreshBottomCenterDock(player); });
            }
            if (_stagedOffer.JoinWarTarget != null)
            {
                CreateStagedTermChip(demandsColumnContent, $"Join War vs {_stagedOffer.JoinWarTarget.FactionName}", new Color(0.62f, 0.24f, 0.22f, 1f), () => { _stagedOffer.JoinWarTarget = null; RefreshBottomCenterDock(player); });
            }

            // 3. ACTIVE TREATIES
            if (standing == CampaignDiplomacyStanding.War)
            {
                CreateStaticInfoLabel(treatiesColumnContent, "At War", WarNameColor);
            }
            else if (standing == CampaignDiplomacyStanding.Neutral)
            {
                CreateStaticInfoLabel(treatiesColumnContent, "None", new Color(0.58f, 0.62f, 0.68f, 1f));
            }
            else
            {
                CreateStagedTermChip(treatiesColumnContent, CampaignDiplomacyManager.GetStandingLabel(standing), GetStandingBadgeColor(standing), () =>
                {
                    _stagedOffer.Clear();
                    _stagedOffer.BreakActiveTreaty = true;
                    CloseMenus();
                    RefreshBottomCenterDock(player);
                });
            }
        }

        private void HandleToggleActionsMenuClicked()
        {
            if (actionsMenuRoot == null || _selectedTarget == null) return;
            if (paymentsSubPanelRoot != null) paymentsSubPanelRoot.SetActive(false);

            bool show = !actionsMenuRoot.activeSelf;
            actionsMenuRoot.SetActive(show);
            if (show)
            {
                PopulateContextActionsMenu();
            }
        }

        private void PopulateContextActionsMenu()
        {
            ClearTransformChildren(actionsMenuContent);
            CampaignFactionData player = factionRoster != null ? factionRoster.GetPlayerFaction() : null;
            if (player == null || _selectedTarget == null || diplomacyManager == null) return;

            CampaignDiplomacyStanding standing = diplomacyManager.GetStanding(player, _selectedTarget);
            bool atWar = standing == CampaignDiplomacyStanding.War;

            AddMenuOptionButton("Payments (Offer / Demand Rs.)", new Color(0.48f, 0.38f, 0.16f, 1f), OpenPaymentsSubPanel);

            if (atWar)
            {
                AddMenuOptionButton("Make Peace", new Color(0.20f, 0.52f, 0.36f, 1f), () => StageTreaty(CampaignDiplomacyStanding.Neutral));
                return;
            }

            if (standing == CampaignDiplomacyStanding.Neutral)
            {
                AddMenuOptionButton("Non-Aggression Pact", new Color(0.20f, 0.44f, 0.64f, 1f), () => StageTreaty(CampaignDiplomacyStanding.NonAggression));
            }
            else if (standing == CampaignDiplomacyStanding.NonAggression && !_isIncomingEnvoyMode)
            {
                AddMenuOptionButton("Break Non-Aggression Pact", new Color(0.52f, 0.30f, 0.18f, 1f), StageBreakTreaty);
            }

            if (standing < CampaignDiplomacyStanding.DefensiveAlliance)
            {
                AddMenuOptionButton("Defensive Alliance", new Color(0.16f, 0.50f, 0.48f, 1f), () => StageTreaty(CampaignDiplomacyStanding.DefensiveAlliance));
            }
            else if (standing == CampaignDiplomacyStanding.DefensiveAlliance && !_isIncomingEnvoyMode)
            {
                AddMenuOptionButton("Break Defensive Alliance", new Color(0.52f, 0.30f, 0.18f, 1f), StageBreakTreaty);
            }

            if (standing < CampaignDiplomacyStanding.MilitaryAlliance)
            {
                AddMenuOptionButton("Military Alliance", new Color(0.18f, 0.56f, 0.34f, 1f), () => StageTreaty(CampaignDiplomacyStanding.MilitaryAlliance));
            }
            else if (standing == CampaignDiplomacyStanding.MilitaryAlliance && !_isIncomingEnvoyMode)
            {
                AddMenuOptionButton("Break Military Alliance", new Color(0.52f, 0.30f, 0.18f, 1f), StageBreakTreaty);
            }

            // Join War against player's current enemies (max 2 shown cleanly)
            IReadOnlyList<CampaignFactionData> known = diplomacyManager.KnownFactions;
            int enemyOptions = 0;
            for (int i = 0; i < known.Count && enemyOptions < 2; i++)
            {
                CampaignFactionData enemy = known[i];
                if (enemy == null || enemy == player || enemy == _selectedTarget || diplomacyManager.IsFactionEliminated(enemy)) continue;
                if (diplomacyManager.AreAtWar(player, enemy) && !diplomacyManager.AreAtWar(_selectedTarget, enemy))
                {
                    CampaignFactionData capturedEnemy = enemy;
                    AddMenuOptionButton($"Join War vs {capturedEnemy.FactionName}", new Color(0.52f, 0.24f, 0.20f, 1f), () => StageJoinWar(capturedEnemy));
                    enemyOptions++;
                }
            }

            if (!_isIncomingEnvoyMode)
            {
                AddMenuOptionButton("Declare War", new Color(0.68f, 0.18f, 0.18f, 1f), StageDeclareWar);
            }
        }

        private void AddMenuOptionButton(string label, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            Button btn = CreateButton("MenuOption", actionsMenuContent, label, bgColor, 13f, Color.white);
            LayoutElement le = btn.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 28f;
            le.minHeight = 28f;
            btn.onClick.AddListener(onClick);
        }

        private void StageTreaty(CampaignDiplomacyStanding standing)
        {
            _stagedOffer.DeclareWar = false;
            _stagedOffer.BreakActiveTreaty = false;
            _stagedOffer.HasTreatyProposal = true;
            _stagedOffer.RequestedStanding = standing;
            CloseMenus();
            RefreshBottomCenterDock(factionRoster.GetPlayerFaction());
        }

        private void StageBreakTreaty()
        {
            _stagedOffer.Clear();
            _stagedOffer.BreakActiveTreaty = true;
            CloseMenus();
            RefreshBottomCenterDock(factionRoster.GetPlayerFaction());
        }

        private void StageJoinWar(CampaignFactionData enemy)
        {
            _stagedOffer.DeclareWar = false;
            _stagedOffer.BreakActiveTreaty = false;
            _stagedOffer.JoinWarTarget = enemy;
            CloseMenus();
            RefreshBottomCenterDock(factionRoster.GetPlayerFaction());
        }

        private void StageDeclareWar()
        {
            _stagedOffer.Clear();
            _stagedOffer.DeclareWar = true;

            CampaignFactionData player = factionRoster != null ? factionRoster.GetPlayerFaction() : null;
            if (player != null && _selectedTarget != null && diplomacyManager != null)
            {
                diplomacyManager.GetAlliesForWarCall(player, _selectedTarget, false, _tempAlliesBuffer);
                for (int i = 0; i < _tempAlliesBuffer.Count; i++)
                {
                    CampaignFactionData ally = _tempAlliesBuffer[i];
                    if (diplomacyManager.WillAllyLikelyJoinCall(ally, player, false))
                    {
                        _stagedOffer.SelectedAlliesToCall.Add(ally);
                    }
                }
            }
            _stagedOffer.CallMilitaryAllies = _stagedOffer.SelectedAlliesToCall.Count > 0;

            CloseMenus();
            RefreshBottomCenterDock(player);
        }

        private void OpenPaymentsSubPanel()
        {
            if (actionsMenuRoot != null) actionsMenuRoot.SetActive(false);
            if (paymentsSubPanelRoot == null) return;

            if (_stagedOffer.OfferCash > 0)
            {
                _paymentIsOffer = true;
                _paymentDraftAmount = _stagedOffer.OfferCash;
            }
            else if (_stagedOffer.DemandCash > 0)
            {
                _paymentIsOffer = false;
                _paymentDraftAmount = _stagedOffer.DemandCash;
            }
            else
            {
                _paymentIsOffer = true;
                _paymentDraftAmount = 400;
            }

            paymentsSubPanelRoot.SetActive(true);
            RefreshPaymentsSubPanel();
        }

        private void HandleSelectOfferPaymentMode()
        {
            _paymentIsOffer = true;
            RefreshPaymentsSubPanel();
        }

        private void HandleSelectDemandPaymentMode()
        {
            _paymentIsOffer = false;
            RefreshPaymentsSubPanel();
        }

        private void HandleDecreasePayment()
        {
            _paymentDraftAmount = Mathf.Max(PaymentStep, _paymentDraftAmount - PaymentStep);
            RefreshPaymentsSubPanel();
        }

        private void HandleIncreasePayment()
        {
            CampaignFactionData payer = _paymentIsOffer ? factionRoster.GetPlayerFaction() : _selectedTarget;
            int maxCash = payer != null ? Mathf.Max(PaymentStep, (factionRoster.GetCash(payer) / PaymentStep) * PaymentStep) : 2000;
            _paymentDraftAmount = Mathf.Min(maxCash, _paymentDraftAmount + PaymentStep);
            RefreshPaymentsSubPanel();
        }

        private void HandleConfirmPayment()
        {
            _stagedOffer.DeclareWar = false;
            _stagedOffer.BreakActiveTreaty = false;
            if (_paymentIsOffer)
            {
                _stagedOffer.DemandCash = 0;
                _stagedOffer.OfferCash = _paymentDraftAmount;
            }
            else
            {
                _stagedOffer.OfferCash = 0;
                _stagedOffer.DemandCash = _paymentDraftAmount;
            }

            if (paymentsSubPanelRoot != null) paymentsSubPanelRoot.SetActive(false);
            RefreshBottomCenterDock(factionRoster.GetPlayerFaction());
        }

        private void HandleCancelPayment()
        {
            if (paymentsSubPanelRoot != null) paymentsSubPanelRoot.SetActive(false);
        }

        private void RefreshPaymentsSubPanel()
        {
            if (payOfferModeButton != null)
            {
                payOfferModeButton.GetComponent<Image>().color = _paymentIsOffer ? new Color(0.22f, 0.48f, 0.68f, 1f) : new Color(0.22f, 0.24f, 0.28f, 1f);
            }
            if (payDemandModeButton != null)
            {
                payDemandModeButton.GetComponent<Image>().color = !_paymentIsOffer ? new Color(0.60f, 0.44f, 0.18f, 1f) : new Color(0.22f, 0.24f, 0.28f, 1f);
            }
            if (payAmountText != null)
            {
                payAmountText.text = $"Rs. {_paymentDraftAmount:N0}";
            }
        }

        private void HandleSendProposalClicked()
        {
            CampaignFactionData player = factionRoster != null ? factionRoster.GetPlayerFaction() : null;
            if (player == null || _selectedTarget == null || diplomacyManager == null)
            {
                return;
            }

            if (_isIncomingEnvoyMode && _activeIncomingEnvoy != null)
            {
                if (_activeIncomingEnvoy.IsWarDeclarationNotice || _activeIncomingEnvoy.IsCallToArms || !_isCounterOfferMode)
                {
                    FinishIncomingEnvoy(true);
                    return;
                }

                // Sending Counter-Offer
                if (!_stagedOffer.HasAnyTerm) return;
                int turn = turnManager != null ? turnManager.CurrentTurn : 1;
                CampaignTreatyProposalResult counterRes = diplomacyManager.ExecuteDeal(player, _selectedTarget, _stagedOffer, factionRoster, turn);
                if (counterRes.Accepted)
                {
                    FinishIncomingEnvoy(false);
                }
                else
                {
                    _lastOutcomeMessage = counterRes.Message;
                    RefreshSpeechBubble(player, _selectedTarget);
                    RefreshBottomCenterDock(player);
                }
                return;
            }

            if (!_stagedOffer.HasAnyTerm) return;

            int currentTurn = turnManager != null ? turnManager.CurrentTurn : 1;
            CampaignTreatyProposalResult result = diplomacyManager.ExecuteDeal(player, _selectedTarget, _stagedOffer, factionRoster, currentTurn);
            _lastOutcomeMessage = result.Message;
            _lastOutcomePositive = result.Accepted && !_stagedOffer.DeclareWar && !_stagedOffer.BreakActiveTreaty;
            if (result.Accepted)
            {
                _stagedOffer.Clear();
            }
            RefreshAll();
        }

        private void RebuildKnownClanRows(CampaignFactionData player)
        {
            if (clanListContent == null || player == null) return;

            _sortedTargets.Clear();
            IReadOnlyList<CampaignFactionData> known = diplomacyManager.KnownFactions;
            for (int i = 0; i < known.Count; i++)
            {
                CampaignFactionData f = known[i];
                if (f != null && f != player) _sortedTargets.Add(f);
            }

            _sortedTargets.Sort((a, b) => CompareTargets(player, a, b));

            if (_selectedTarget == null || _selectedTarget == player || !_sortedTargets.Contains(_selectedTarget))
            {
                _selectedTarget = _sortedTargets.Count > 0 ? _sortedTargets[0] : null;
            }

            while (_rowPool.Count < _sortedTargets.Count)
            {
                _rowPool.Add(CreateClanRowView(clanListContent));
            }

            for (int i = 0; i < _rowPool.Count; i++)
            {
                ClanRowView row = _rowPool[i];
                if (i >= _sortedTargets.Count)
                {
                    row.Root.SetActive(false);
                    continue;
                }

                row.Root.SetActive(true);
                BindClanRow(row, player, _sortedTargets[i]);
            }

            if (clanListContent is RectTransform contentRect)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
            }
        }

        private int CompareTargets(CampaignFactionData player, CampaignFactionData a, CampaignFactionData b)
        {
            bool elimA = diplomacyManager.IsFactionEliminated(a);
            bool elimB = diplomacyManager.IsFactionEliminated(b);
            if (elimA != elimB) return elimA ? 1 : -1;

            int rankA = GetStandingSortRank(diplomacyManager.GetStanding(player, a));
            int rankB = GetStandingSortRank(diplomacyManager.GetStanding(player, b));
            if (rankA != rankB) return rankA.CompareTo(rankB);

            bool borderA = diplomacyManager.DoFactionsShareBorder(player, a);
            bool borderB = diplomacyManager.DoFactionsShareBorder(player, b);
            if (borderA != borderB) return borderA ? -1 : 1;

            return string.CompareOrdinal(a.FactionName, b.FactionName);
        }

        private static int GetStandingSortRank(CampaignDiplomacyStanding standing)
        {
            switch (standing)
            {
                case CampaignDiplomacyStanding.War: return 0;
                case CampaignDiplomacyStanding.MilitaryAlliance: return 1;
                case CampaignDiplomacyStanding.DefensiveAlliance: return 2;
                case CampaignDiplomacyStanding.NonAggression: return 3;
                default: return 4;
            }
        }

        private void BindClanRow(ClanRowView row, CampaignFactionData player, CampaignFactionData target)
        {
            row.Faction = target;
            bool selected = target == _selectedTarget;
            bool eliminated = diplomacyManager.IsFactionEliminated(target);
            CampaignDiplomacyStanding standing = diplomacyManager.GetStanding(player, target);
            int relation = diplomacyManager.GetRelationScore(player, target);

            row.Background.color = selected ? SelectedRowBgColor : NormalRowBgColor;
            row.EmblemBg.color = eliminated ? new Color(0.28f, 0.28f, 0.30f, 1f) : target.FactionColor;
            row.EmblemLetters.text = GetMonogram(target.FactionName);

            if (eliminated)
            {
                row.NameText.color = EliminatedNameColor;
                row.NameText.text = $"{target.FactionName} (Eliminated)";
            }
            else
            {
                row.NameText.color = standing == CampaignDiplomacyStanding.War ? WarNameColor : NormalNameColor;
                row.NameText.text = target.FactionName;
            }

            bool showTreatyBadge = standing >= CampaignDiplomacyStanding.NonAggression;
            if (row.StandingBg != null)
            {
                row.StandingBg.gameObject.SetActive(showTreatyBadge);
                if (showTreatyBadge)
                {
                    row.StandingBg.color = GetStandingBadgeColor(standing);
                    row.StandingText.text = GetShortStandingLabel(standing);
                }
            }

            row.RelationBg.color = Color.clear;
            if (row.RelationFace != null) row.RelationFace.sprite = CampaignDiplomacyFaceIcons.GetFaceSprite(relation);
        }

        private void RefreshMapOverlay(CampaignFactionData player)
        {
            CampaignFactionData perspective = (_viewFromSelectedClan && _selectedTarget != null) ? _selectedTarget : player;

            if (perspectiveToggleLabel != null)
            {
                string who = perspective != null ? perspective.FactionName : "None";
                string mode = _viewFromSelectedClan && _selectedTarget != null ? "Selected" : "Your Clan";
                perspectiveToggleLabel.text = $"View ({mode}): {who}";
            }

            if (overlayToggleLabel != null) overlayToggleLabel.text = _mapOverlayEnabled ? "Map: ON" : "Map: OFF";
            if (mapOverlay == null) mapOverlay = CampaignDiplomacyMapOverlay.EnsureInstance();
            if (mapOverlay == null) return;

            if (IsOpen && _mapOverlayEnabled && perspective != null) mapOverlay.Show(perspective, true);
            else mapOverlay.Hide();

            RefreshMapClanBadges(perspective);
        }

        private void RefreshMapClanBadges(CampaignFactionData perspective)
        {
            if (mapBadgesContainer == null || diplomacyManager == null) return;

            bool showBadges = IsOpen && _mapOverlayEnabled;
            mapBadgesContainer.gameObject.SetActive(showBadges);
            if (!showBadges) return;

            IReadOnlyList<CampaignFactionData> known = diplomacyManager.KnownFactions;
            while (_mapBadgePool.Count < known.Count) _mapBadgePool.Add(CreateClanMapBadgeView(mapBadgesContainer));

            for (int i = 0; i < _mapBadgePool.Count; i++)
            {
                ClanMapBadgeView view = _mapBadgePool[i];
                if (i >= known.Count || known[i] == null || diplomacyManager.IsFactionEliminated(known[i]))
                {
                    view.Faction = null;
                    view.Root.SetActive(false);
                    continue;
                }

                CampaignFactionData clan = known[i];
                view.Faction = clan;
                view.Root.SetActive(true);
                view.EmblemBg.color = clan.FactionColor;

                bool isPerspective = clan == perspective;
                bool isAtWar = !isPerspective && perspective != null && diplomacyManager.AreAtWar(perspective, clan);

                if (isPerspective)
                {
                    view.Background.color = new Color(0.95f, 0.87f, 0.34f, 0.96f);
                    view.NameText.color = new Color(0.08f, 0.08f, 0.08f, 1f);
                }
                else if (isAtWar)
                {
                    view.Background.color = new Color(0.11f, 0.08f, 0.08f, 0.92f);
                    view.NameText.color = WarNameColor;
                }
                else
                {
                    view.Background.color = new Color(0.10f, 0.11f, 0.13f, 0.90f);
                    view.NameText.color = NormalNameColor;
                }

                view.NameText.text = clan.FactionName;
            }

            UpdateMapClanBadgePositions();
        }

        private void UpdateMapClanBadgePositions()
        {
            if (mapOverlay == null || mapBadgesContainer == null || !mapBadgesContainer.gameObject.activeSelf) return;
            if (_cachedMainCamera == null) _cachedMainCamera = Camera.main;
            if (_cachedMainCamera == null) return;

            for (int i = 0; i < _mapBadgePool.Count; i++)
            {
                ClanMapBadgeView view = _mapBadgePool[i];
                if (view.Faction == null) continue;

                if (!mapOverlay.TryGetFactionCentroid(view.Faction, out Vector3 centroid))
                {
                    view.Root.SetActive(false);
                    continue;
                }

                Vector3 screenPos = _cachedMainCamera.WorldToScreenPoint(centroid);
                if (screenPos.z <= 0f)
                {
                    view.Root.SetActive(false);
                    continue;
                }

                if (!view.Root.activeSelf) view.Root.SetActive(true);
                view.Rect.position = new Vector3(screenPos.x, screenPos.y, 0f);
            }
        }

        private void HandlePerspectiveToggleClicked()
        {
            _viewFromSelectedClan = !_viewFromSelectedClan;
            RefreshMapOverlay(factionRoster != null ? factionRoster.GetPlayerFaction() : null);
        }

        private void HandleOverlayToggleClicked()
        {
            _mapOverlayEnabled = !_mapOverlayEnabled;
            RefreshMapOverlay(factionRoster != null ? factionRoster.GetPlayerFaction() : null);
        }

        private void HandleRowClicked(CampaignFactionData target)
        {
            _viewFromSelectedClan = true;
            _selectedTarget = target;
            _stagedOffer.Clear();
            _lastOutcomeMessage = null;
            RefreshAll();
        }

        private void CreateStagedTermChip(Transform parent, string label, Color bgColor, UnityEngine.Events.UnityAction onRemove)
        {
            GameObject chip = CreateUIObject("TermChip", parent);
            chip.AddComponent<Image>().color = bgColor;
            LayoutElement le = chip.AddComponent<LayoutElement>();
            le.preferredHeight = 28f;
            le.minHeight = 28f;

            TMP_Text txt = CreateText("Label", chip.transform, label, 11.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft);
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 9f;
            txt.fontSizeMax = 12f;
            RectTransform tRt = txt.rectTransform;
            StretchToParent(tRt);
            tRt.offsetMin = new Vector2(8f, 2f);
            tRt.offsetMax = new Vector2(-26f, -2f);

            Button removeBtn = CreateButton("RemoveBtn", chip.transform, "X", new Color(0.16f, 0.12f, 0.12f, 0.85f), 11f, Color.white);
            RectTransform rRt = removeBtn.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(1f, 0.5f);
            rRt.anchorMax = new Vector2(1f, 0.5f);
            rRt.pivot = new Vector2(1f, 0.5f);
            rRt.anchoredPosition = new Vector2(-3f, 0f);
            rRt.sizeDelta = new Vector2(20f, 20f);
            removeBtn.onClick.AddListener(onRemove);
        }

        private static void CreateStaticInfoLabel(Transform parent, string text, Color color)
        {
            TMP_Text lbl = CreateText("InfoLabel", parent, text, 12f, FontStyles.Italic, color, TextAlignmentOptions.Center);
            LayoutElement le = lbl.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 28f;
        }

        private static void ClearTransformChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Destroy(parent.GetChild(i).gameObject);
            }
        }

        private ClanRowView CreateClanRowView(Transform parent)
        {
            GameObject rowGo = CreateUIObject("ClanRow", parent);
            Image bg = rowGo.AddComponent<Image>();
            bg.color = NormalRowBgColor;

            RectTransform rt = rowGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, 40f);

            LayoutElement le = rowGo.AddComponent<LayoutElement>();
            le.preferredHeight = 40f;
            le.minHeight = 40f;

            Button btn = rowGo.AddComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.15f, 1f);
            colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            btn.colors = colors;

            GameObject embGo = CreateUIObject("Emblem", rowGo.transform);
            Image embBg = embGo.AddComponent<Image>();
            RectTransform embRt = embGo.GetComponent<RectTransform>();
            embRt.anchorMin = new Vector2(0f, 0.5f);
            embRt.anchorMax = new Vector2(0f, 0.5f);
            embRt.pivot = new Vector2(0f, 0.5f);
            embRt.anchoredPosition = new Vector2(8f, 0f);
            embRt.sizeDelta = new Vector2(28f, 28f);
            TMP_Text embText = CreateText("Letters", embGo.transform, "CL", 11.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchToParent(embText.rectTransform);

            TMP_Text nameText = CreateText("ClanName", rowGo.transform, "Clan", 14.5f, FontStyles.Bold, NormalNameColor, TextAlignmentOptions.MidlineLeft);
            RectTransform nRt = nameText.rectTransform;
            nRt.anchorMin = new Vector2(0f, 0f);
            nRt.anchorMax = new Vector2(0.70f, 1f);
            nRt.offsetMin = new Vector2(44f, 0f);
            nRt.offsetMax = new Vector2(-4f, 0f);

            GameObject standGo = CreateUIObject("StandingBadge", rowGo.transform);
            Image standBg = standGo.AddComponent<Image>();
            RectTransform sbRt = standGo.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(0.71f, 0.5f);
            sbRt.anchorMax = new Vector2(0.875f, 0.5f);
            sbRt.pivot = new Vector2(0.5f, 0.5f);
            sbRt.sizeDelta = new Vector2(0f, 22f);
            TMP_Text standText = CreateText("StandingText", standGo.transform, "PACT", 10.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchToParent(standText.rectTransform);

            GameObject relGo = CreateUIObject("RelationBadge", rowGo.transform);
            Image relBg = relGo.AddComponent<Image>();
            relBg.color = Color.clear;
            relBg.raycastTarget = true;
            RectTransform rbRt = relGo.GetComponent<RectTransform>();
            rbRt.anchorMin = new Vector2(0.94f, 0.5f);
            rbRt.anchorMax = new Vector2(0.94f, 0.5f);
            rbRt.pivot = new Vector2(0.5f, 0.5f);
            rbRt.sizeDelta = new Vector2(26f, 26f);

            GameObject rowFaceGo = CreateUIObject("FaceIcon", relGo.transform);
            Image rowFace = rowFaceGo.AddComponent<Image>();
            rowFace.preserveAspect = true;
            rowFace.raycastTarget = false;
            StretchToParent(rowFaceGo.GetComponent<RectTransform>());

            ClanRowView view = new ClanRowView
            {
                Root = rowGo,
                Background = bg,
                Button = btn,
                EmblemBg = embBg,
                EmblemLetters = embText,
                NameText = nameText,
                StandingBg = standBg,
                StandingText = standText,
                RelationBg = relBg,
                RelationFace = rowFace
            };

            btn.onClick.AddListener(() =>
            {
                if (view.Faction != null) HandleRowClicked(view.Faction);
            });

            AttachTooltip(relGo, () => BuildRelationTooltipTitle(view.Faction), () => BuildRelationTooltipBody(view.Faction));
            return view;
        }

        private ClanMapBadgeView CreateClanMapBadgeView(Transform parent)
        {
            GameObject go = CreateUIObject("ClanMapBadge", parent);
            Image bg = go.AddComponent<Image>();
            bg.color = new Color(0.10f, 0.11f, 0.13f, 0.90f);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(148f, 24f);

            Button btn = go.AddComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            btn.colors = colors;

            GameObject embGo = CreateUIObject("Emblem", go.transform);
            Image embBg = embGo.AddComponent<Image>();
            RectTransform embRt = embGo.GetComponent<RectTransform>();
            embRt.anchorMin = new Vector2(0f, 0.5f);
            embRt.anchorMax = new Vector2(0f, 0.5f);
            embRt.pivot = new Vector2(0f, 0.5f);
            embRt.anchoredPosition = new Vector2(4f, 0f);
            embRt.sizeDelta = new Vector2(16f, 16f);

            TMP_Text nameText = CreateText("Name", go.transform, "Clan", 12f, FontStyles.Bold, NormalNameColor, TextAlignmentOptions.Center);
            nameText.enableAutoSizing = true;
            nameText.fontSizeMin = 9f;
            nameText.fontSizeMax = 12f;
            RectTransform nRt = nameText.rectTransform;
            nRt.anchorMin = Vector2.zero;
            nRt.anchorMax = Vector2.one;
            nRt.offsetMin = new Vector2(22f, 0f);
            nRt.offsetMax = new Vector2(-4f, 0f);

            ClanMapBadgeView view = new ClanMapBadgeView
            {
                Root = go,
                Rect = rt,
                Background = bg,
                EmblemBg = embBg,
                NameText = nameText,
                Button = btn
            };

            btn.onClick.AddListener(() =>
            {
                if (view.Faction != null) SelectFaction(view.Faction);
            });

            return view;
        }

        private static void CreateLegendChip(Transform parent, string name, Color swatchColor, string text, float xPos)
        {
            GameObject chip = CreateUIObject(name, parent);
            RectTransform cRt = chip.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 0.5f);
            cRt.anchorMax = new Vector2(0f, 0.5f);
            cRt.pivot = new Vector2(0f, 0.5f);
            cRt.anchoredPosition = new Vector2(xPos, 0f);
            cRt.sizeDelta = new Vector2(96f, 28f);

            GameObject sw = CreateUIObject("Swatch", chip.transform);
            sw.AddComponent<Image>().color = swatchColor;
            RectTransform swRt = sw.GetComponent<RectTransform>();
            swRt.anchorMin = new Vector2(0f, 0.5f);
            swRt.anchorMax = new Vector2(0f, 0.5f);
            swRt.pivot = new Vector2(0f, 0.5f);
            swRt.anchoredPosition = Vector2.zero;
            swRt.sizeDelta = new Vector2(18f, 18f);

            TMP_Text lbl = CreateText("Label", chip.transform, text, 13f, FontStyles.Bold, NormalNameColor, TextAlignmentOptions.MidlineLeft);
            RectTransform lRt = lbl.rectTransform;
            lRt.anchorMin = Vector2.zero;
            lRt.anchorMax = Vector2.one;
            lRt.offsetMin = new Vector2(24f, 0f);
            lRt.offsetMax = Vector2.zero;
        }

        private static Color GetLikelihoodColor(string label)
        {
            switch (label)
            {
                case "High": return new Color(0.40f, 0.90f, 0.52f, 1f);
                case "Moderate": return new Color(0.92f, 0.82f, 0.34f, 1f);
                case "Low": return new Color(0.94f, 0.56f, 0.24f, 1f);
                case "Unilateral": return new Color(0.96f, 0.65f, 0.34f, 1f);
                default: return new Color(0.94f, 0.30f, 0.26f, 1f);
            }
        }

        private static string GetMonogram(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            string trimmed = name.Trim();
            int spaceIdx = trimmed.IndexOf(' ');
            if (spaceIdx > 0 && spaceIdx + 1 < trimmed.Length)
            {
                return $"{char.ToUpperInvariant(trimmed[0])}{char.ToUpperInvariant(trimmed[spaceIdx + 1])}";
            }
            return trimmed.Length >= 2
                ? $"{char.ToUpperInvariant(trimmed[0])}{char.ToUpperInvariant(trimmed[1])}"
                : char.ToUpperInvariant(trimmed[0]).ToString();
        }

        private static string GetShortStandingLabel(CampaignDiplomacyStanding standing)
        {
            switch (standing)
            {
                case CampaignDiplomacyStanding.War: return "AT WAR";
                case CampaignDiplomacyStanding.NonAggression: return "PACT";
                case CampaignDiplomacyStanding.DefensiveAlliance: return "DEF ALLY";
                case CampaignDiplomacyStanding.MilitaryAlliance: return "MIL ALLY";
                default: return "NEUTRAL";
            }
        }

        private static Color GetStandingBadgeColor(CampaignDiplomacyStanding standing)
        {
            switch (standing)
            {
                case CampaignDiplomacyStanding.War: return new Color(0.68f, 0.17f, 0.17f, 1f);
                case CampaignDiplomacyStanding.NonAggression: return new Color(0.20f, 0.44f, 0.64f, 1f);
                case CampaignDiplomacyStanding.DefensiveAlliance: return new Color(0.16f, 0.50f, 0.48f, 1f);
                case CampaignDiplomacyStanding.MilitaryAlliance: return new Color(0.18f, 0.56f, 0.34f, 1f);
                default: return new Color(0.26f, 0.29f, 0.34f, 1f);
            }
        }

        private static void AddTopGoldBorder(Transform cardTransform)
        {
            GameObject trim = CreateUIObject("GoldTrim", cardTransform);
            trim.AddComponent<Image>().color = GoldAccentColor;
            RectTransform rt = trim.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(0f, -3f);
            rt.offsetMax = Vector2.zero;
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static TMP_Text CreateText(
            string name,
            Transform parent,
            string text,
            float fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions alignment)
        {
            GameObject go = CreateUIObject(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateButton(
            string name,
            Transform parent,
            string label,
            Color backgroundColor,
            float fontSize,
            Color textColor)
        {
            GameObject btnGo = CreateUIObject(name, parent);
            Image image = btnGo.AddComponent<Image>();
            image.color = backgroundColor;

            Button button = btnGo.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.80f, 0.80f, 0.80f, 1f);
            colors.disabledColor = new Color(0.50f, 0.50f, 0.50f, 0.55f);
            button.colors = colors;

            TMP_Text labelText = CreateText("Label", btnGo.transform, label, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center);
            StretchToParent(labelText.rectTransform);
            return button;
        }

        private static void StretchToParent(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
