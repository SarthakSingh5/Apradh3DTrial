using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Apradh.Campaign
{
    /// <summary>
    /// Displays a non-blocking, importance-sorted summary of diplomatic events
    /// (Wars at top -> Broken Treaties -> Alliances -> Pacts -> Peace) at the start
    /// of each new turn, plus a HUD Log button to reopen it anytime.
    /// </summary>
    public class CampaignTurnSummaryUI : MonoBehaviour
    {
        private static readonly Color PanelBgColor = new Color(0.10f, 0.11f, 0.14f, 0.96f);
        private static readonly Color SubBoxBgColor = new Color(0.07f, 0.08f, 0.11f, 0.92f);
        private static readonly Color GoldAccentColor = new Color(0.95f, 0.80f, 0.32f, 1f);

        [SerializeField] private CampaignTurnManager turnManager;
        [SerializeField] private CampaignDiplomacyManager diplomacyManager;
        [SerializeField] private Button logToggleButton;
        [SerializeField] private TMP_Text logToggleLabel;
        [SerializeField] private GameObject summaryCardRoot;
        [SerializeField] private TMP_Text headerTitleText;
        [SerializeField] private Transform eventsListContent;
        [SerializeField] private Button closeButton;

        private readonly List<CampaignDiplomacyEventEntry> _eventsBuffer = new List<CampaignDiplomacyEventEntry>();
        private int _lastDisplayedTurn = 1;

        public static CampaignTurnSummaryUI EnsureAttached(
            Transform canvasTransform,
            CampaignTurnManager turnMgr,
            CampaignDiplomacyManager dipMgr)
        {
            if (canvasTransform == null)
            {
                return null;
            }

            CampaignTurnSummaryUI ui = canvasTransform.GetComponent<CampaignTurnSummaryUI>();
            if (ui == null)
            {
                ui = canvasTransform.gameObject.AddComponent<CampaignTurnSummaryUI>();
            }

            ui.turnManager = turnMgr != null ? turnMgr : FindFirstObjectByType<CampaignTurnManager>();
            ui.diplomacyManager = dipMgr != null ? dipMgr : CampaignDiplomacyManager.EnsureInstance();

            if (ui.logToggleButton == null)
            {
                ui.BuildHUDLogButton(canvasTransform);
            }

            if (ui.summaryCardRoot == null)
            {
                ui.BuildSummaryCard(canvasTransform);
            }

            ui.BindListeners();
            ui.SubscribeEvents();
            ui.Hide();
            ui.RefreshLogBadge(1);
            return ui;
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void SubscribeEvents()
        {
            if (turnManager == null) turnManager = FindFirstObjectByType<CampaignTurnManager>();
            if (diplomacyManager == null) diplomacyManager = CampaignDiplomacyManager.EnsureInstance();

            if (turnManager != null)
            {
                turnManager.OnTurnStarted -= HandleTurnStarted;
                turnManager.OnTurnStarted += HandleTurnStarted;
                turnManager.OnAITurnStarted -= HandleAITurnStarted;
                turnManager.OnAITurnStarted += HandleAITurnStarted;
            }
        }

        private void UnsubscribeEvents()
        {
            if (turnManager != null)
            {
                turnManager.OnTurnStarted -= HandleTurnStarted;
                turnManager.OnAITurnStarted -= HandleAITurnStarted;
            }
        }

        private void BindListeners()
        {
            if (logToggleButton != null)
            {
                logToggleButton.onClick.RemoveListener(Toggle);
                logToggleButton.onClick.AddListener(Toggle);
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(Hide);
                closeButton.onClick.AddListener(Hide);
            }
        }

        private void HandleAITurnStarted()
        {
            Hide();
            if (logToggleButton != null) logToggleButton.interactable = false;
        }

        private void HandleTurnStarted(int newTurn)
        {
            if (logToggleButton != null) logToggleButton.interactable = true;
            int completedTurn = Mathf.Max(1, newTurn - 1);
            _lastDisplayedTurn = completedTurn;

            if (diplomacyManager == null) return;

            diplomacyManager.GetEventsForTurn(completedTurn, _eventsBuffer);
            RefreshLogBadge(completedTurn);

            if (newTurn >= 2 && _eventsBuffer.Count > 0)
            {
                ShowForTurn(completedTurn);
            }
            else
            {
                Hide();
            }
        }

        public void Toggle()
        {
            if (summaryCardRoot != null && summaryCardRoot.activeSelf)
            {
                Hide();
                return;
            }

            int currentTurn = turnManager != null ? turnManager.CurrentTurn : 1;
            int targetTurn = _lastDisplayedTurn;
            if (diplomacyManager != null)
            {
                diplomacyManager.GetEventsForTurn(currentTurn, _eventsBuffer);
                if (_eventsBuffer.Count > 0)
                {
                    targetTurn = currentTurn;
                }
            }

            ShowForTurn(targetTurn);
        }

        public void ShowForTurn(int turn)
        {
            if (summaryCardRoot == null || diplomacyManager == null) return;

            diplomacyManager.GetEventsForTurn(turn, _eventsBuffer);
            if (headerTitleText != null)
            {
                headerTitleText.text = $"TURN {turn}  -  DIPLOMATIC SUMMARY";
            }

            RebuildEventRows();
            summaryCardRoot.transform.SetAsLastSibling();
            summaryCardRoot.SetActive(true);
        }

        public void Hide()
        {
            if (summaryCardRoot != null)
            {
                summaryCardRoot.SetActive(false);
            }
        }

        private void RefreshLogBadge(int turn)
        {
            if (logToggleLabel == null) return;
            int count = _eventsBuffer.Count;
            logToggleLabel.text = count > 0 ? $"Log ({count})" : "Log";
        }

        private void RebuildEventRows()
        {
            if (eventsListContent == null) return;

            for (int i = eventsListContent.childCount - 1; i >= 0; i--)
            {
                Destroy(eventsListContent.GetChild(i).gameObject);
            }

            if (_eventsBuffer.Count == 0)
            {
                TMP_Text empty = CreateText("Empty", eventsListContent, "No diplomatic changes recorded.", 13f, FontStyles.Italic, new Color(0.70f, 0.75f, 0.82f, 1f), TextAlignmentOptions.Center);
                LayoutElement le = empty.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 36f;
                return;
            }

            for (int i = 0; i < _eventsBuffer.Count; i++)
            {
                CampaignDiplomacyEventEntry entry = _eventsBuffer[i];
                GameObject rowGo = CreateUIObject("EventRow", eventsListContent);
                rowGo.AddComponent<Image>().color = new Color(0.14f, 0.16f, 0.20f, 0.94f);
                LayoutElement le = rowGo.AddComponent<LayoutElement>();
                le.preferredHeight = 32f;
                le.minHeight = 32f;

                GameObject tagGo = CreateUIObject("Tag", rowGo.transform);
                tagGo.AddComponent<Image>().color = new Color(entry.AccentColor.r * 0.55f, entry.AccentColor.g * 0.55f, entry.AccentColor.b * 0.55f, 1f);
                RectTransform tRt = tagGo.GetComponent<RectTransform>();
                tRt.anchorMin = new Vector2(0f, 0.5f);
                tRt.anchorMax = new Vector2(0f, 0.5f);
                tRt.pivot = new Vector2(0f, 0.5f);
                tRt.anchoredPosition = new Vector2(6f, 0f);
                tRt.sizeDelta = new Vector2(72f, 22f);

                TMP_Text tagTxt = CreateText("TagText", tagGo.transform, entry.CategoryLabel, 10.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                StretchToParent(tagTxt.rectTransform);

                TMP_Text msgTxt = CreateText("MsgText", rowGo.transform, entry.Summary, 12.5f, entry.Priority == CampaignDiplomacyEventPriority.War ? FontStyles.Bold : FontStyles.Normal, entry.Priority == CampaignDiplomacyEventPriority.War ? new Color(0.98f, 0.42f, 0.38f, 1f) : new Color(0.92f, 0.94f, 0.96f, 1f), TextAlignmentOptions.MidlineLeft);
                msgTxt.enableAutoSizing = true;
                msgTxt.fontSizeMin = 9.5f;
                msgTxt.fontSizeMax = 12.5f;
                RectTransform mRt = msgTxt.rectTransform;
                StretchToParent(mRt);
                mRt.offsetMin = new Vector2(86f, 2f);
                mRt.offsetMax = new Vector2(-8f, -2f);
            }

            if (eventsListContent is RectTransform rt)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }
        }

        private void BuildHUDLogButton(Transform canvasTransform)
        {
            logToggleButton = CreateButton("DiplomacyLogButton", canvasTransform, "Log", new Color(0.16f, 0.20f, 0.28f, 0.96f), 17f, GoldAccentColor);
            logToggleLabel = logToggleButton.GetComponentInChildren<TMP_Text>(true);
            RectTransform rt = logToggleButton.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(812f, -24f);
            rt.sizeDelta = new Vector2(98f, 58f);
        }

        private void BuildSummaryCard(Transform canvasTransform)
        {
            summaryCardRoot = CreateUIObject("TurnSummaryCard", canvasTransform);
            summaryCardRoot.AddComponent<Image>().color = PanelBgColor;
            RectTransform rt = summaryCardRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(28f, -94f);
            rt.sizeDelta = new Vector2(470f, 260f);

            GameObject trim = CreateUIObject("GoldTrim", summaryCardRoot.transform);
            trim.AddComponent<Image>().color = GoldAccentColor;
            RectTransform trRt = trim.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0f, 1f);
            trRt.anchorMax = new Vector2(1f, 1f);
            trRt.offsetMin = new Vector2(0f, -3f);
            trRt.offsetMax = Vector2.zero;

            headerTitleText = CreateText("Header", summaryCardRoot.transform, "TURN 1 - DIPLOMATIC SUMMARY", 14.5f, FontStyles.Bold, GoldAccentColor, TextAlignmentOptions.MidlineLeft);
            RectTransform hRt = headerTitleText.rectTransform;
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.offsetMin = new Vector2(14f, -36f);
            hRt.offsetMax = new Vector2(-46f, -6f);

            closeButton = CreateButton("CloseSummaryBtn", summaryCardRoot.transform, "X", new Color(0.72f, 0.24f, 0.24f, 1f), 14f, Color.white);
            RectTransform cRt = closeButton.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-8f, -8f);
            cRt.sizeDelta = new Vector2(28f, 26f);

            GameObject listBg = CreateUIObject("ScrollArea", summaryCardRoot.transform);
            listBg.AddComponent<Image>().color = SubBoxBgColor;
            RectTransform lbRt = listBg.GetComponent<RectTransform>();
            StretchToParent(lbRt);
            lbRt.offsetMin = new Vector2(10f, 10f);
            lbRt.offsetMax = new Vector2(-10f, -40f);

            GameObject viewport = CreateUIObject("Viewport", listBg.transform);
            viewport.AddComponent<RectMask2D>();
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            StretchToParent(vpRt);
            vpRt.offsetMin = new Vector2(4f, 4f);
            vpRt.offsetMax = new Vector2(-4f, -4f);

            GameObject content = CreateUIObject("Content", viewport.transform);
            RectTransform ctRt = content.GetComponent<RectTransform>();
            ctRt.anchorMin = new Vector2(0f, 1f);
            ctRt.anchorMax = new Vector2(1f, 1f);
            ctRt.pivot = new Vector2(0.5f, 1f);
            ctRt.anchoredPosition = Vector2.zero;
            ctRt.sizeDelta = Vector2.zero;
            ctRt.offsetMin = Vector2.zero;
            ctRt.offsetMax = Vector2.zero;

            VerticalLayoutGroup layout = content.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 4f;
            layout.padding = new RectOffset(2, 2, 2, 4);
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = listBg.AddComponent<ScrollRect>();
            scroll.viewport = vpRt;
            scroll.content = ctRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 24f;

            eventsListContent = content.transform;
            summaryCardRoot.SetActive(false);
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, float size, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = CreateUIObject(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateButton(string name, Transform parent, string label, Color bgCol, float size, Color txtCol)
        {
            GameObject go = CreateUIObject(name, parent);
            go.AddComponent<Image>().color = bgCol;
            Button btn = go.AddComponent<Button>();
            TMP_Text txt = CreateText("Label", go.transform, label, size, FontStyles.Bold, txtCol, TextAlignmentOptions.Center);
            StretchToParent(txt.rectTransform);
            return btn;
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

