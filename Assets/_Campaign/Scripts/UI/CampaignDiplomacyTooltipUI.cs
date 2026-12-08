using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Apradh.Campaign
{
    /// <summary>
    /// Lightweight Hybrid Hover (PC) + Tap (Mobile) Tooltip for Diplomacy icons,
    /// Balance of Power bars, and personality traits.
    /// </summary>
    public class CampaignDiplomacyTooltipUI : MonoBehaviour
    {
        private static readonly Color BgColor = new Color(0.08f, 0.09f, 0.12f, 0.97f);
        private static readonly Color GoldColor = new Color(0.95f, 0.80f, 0.32f, 1f);
        private static readonly Color BodyColor = new Color(0.88f, 0.90f, 0.94f, 1f);

        private GameObject _cardGo;
        private RectTransform _cardRt;
        private TMP_Text _titleText;
        private TMP_Text _bodyText;

        private RectTransform _activeTarget;
        private bool _pinnedByTap;
        private int _pinnedFrame = -1;

        public bool IsShowing => _cardGo != null && _cardGo.activeSelf;

        public static CampaignDiplomacyTooltipUI CreateInto(Transform parent)
        {
            GameObject go = new GameObject("DiplomacyTooltip", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            CampaignDiplomacyTooltipUI ui = go.AddComponent<CampaignDiplomacyTooltipUI>();
            ui.BuildCard(go);
            ui.Hide();
            return ui;
        }

        private void BuildCard(GameObject root)
        {
            _cardGo = root;
            _cardRt = root.GetComponent<RectTransform>();
            _cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            _cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            _cardRt.pivot = new Vector2(0.5f, 0f);
            _cardRt.sizeDelta = new Vector2(280f, 90f);

            Image bg = root.AddComponent<Image>();
            bg.color = BgColor;
            bg.raycastTarget = false;

            VerticalLayoutGroup layout = root.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 10, 10);
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = root.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject trimGo = new GameObject("TopGoldTrim", typeof(RectTransform));
            trimGo.transform.SetParent(root.transform, false);
            Image trimImg = trimGo.AddComponent<Image>();
            trimImg.color = GoldColor;
            trimImg.raycastTarget = false;
            LayoutElement trimLe = trimGo.AddComponent<LayoutElement>();
            trimLe.preferredHeight = 2f;
            trimLe.minHeight = 2f;

            _titleText = CreateText("Title", root.transform, "Tooltip", 13.5f, FontStyles.Bold, GoldColor);
            _bodyText = CreateText("Body", root.transform, "Details", 12f, FontStyles.Normal, BodyColor);
        }

        public void Show(RectTransform target, string title, string body, bool pinnedByTap)
        {
            if (_cardGo == null || target == null || string.IsNullOrEmpty(title))
            {
                return;
            }

            if (_pinnedByTap && !pinnedByTap)
            {
                // Keep a mobile-tapped tooltip open until tapped elsewhere or closed
                return;
            }

            _activeTarget = target;
            _pinnedByTap = pinnedByTap;
            if (pinnedByTap)
            {
                _pinnedFrame = Time.frameCount;
            }

            _titleText.text = title;
            _bodyText.text = body ?? string.Empty;
            _bodyText.gameObject.SetActive(!string.IsNullOrEmpty(body));

            _cardGo.transform.SetAsLastSibling();
            _cardGo.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_cardRt);
            PositionAboveTarget(target);
        }

        public void HideFromHover(RectTransform target)
        {
            if (_pinnedByTap || _activeTarget != target)
            {
                return;
            }

            Hide();
        }

        public void TogglePin(RectTransform target, string title, string body)
        {
            if (IsShowing && _pinnedByTap && _activeTarget == target)
            {
                Hide();
                return;
            }

            _pinnedByTap = false;
            Show(target, title, body, true);
        }

        public void Hide()
        {
            _pinnedByTap = false;
            _activeTarget = null;
            if (_cardGo != null)
            {
                _cardGo.SetActive(false);
            }
        }

        private void Update()
        {
            if (!IsShowing || !_pinnedByTap)
            {
                return;
            }

            if (Time.frameCount == _pinnedFrame)
            {
                return;
            }

            bool tapped = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
                          (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);
            if (tapped)
            {
                Hide();
            }
        }

        private void PositionAboveTarget(RectTransform target)
        {
            Vector3[] corners = new Vector3[4];
            target.GetWorldCorners(corners);
            // corners[1] = top-left, corners[2] = top-right in ScreenSpaceOverlay
            Vector3 topCenter = (corners[1] + corners[2]) * 0.5f;

            float scale = transform.lossyScale.x > 0.01f ? transform.lossyScale.x : 1f;
            float halfW = (_cardRt.rect.width * 0.5f) * scale;
            float cardH = _cardRt.rect.height * scale;

            float x = Mathf.Clamp(topCenter.x, halfW + 12f, Screen.width - halfW - 12f);
            float y = topCenter.y + 10f;
            if (y + cardH > Screen.height - 12f)
            {
                // Flip below target if near top of screen
                Vector3 bottomCenter = (corners[0] + corners[3]) * 0.5f;
                y = Mathf.Max(12f, bottomCenter.y - cardH - 10f);
            }

            _cardRt.position = new Vector3(x, y, 0f);
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, float size, FontStyles style, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }
    }

    /// <summary>
    /// Pointer trigger for Hybrid Hover (PC) + Tap (Mobile) Diplomacy tooltips.
    /// </summary>
    public class CampaignDiplomacyTooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private CampaignDiplomacyTooltipUI _tooltip;
        private Func<string> _titleProvider;
        private Func<string> _bodyProvider;
        private RectTransform _rect;

        public void Bind(CampaignDiplomacyTooltipUI tooltip, Func<string> titleProvider, Func<string> bodyProvider)
        {
            _tooltip = tooltip;
            _titleProvider = titleProvider;
            _bodyProvider = bodyProvider;
            _rect = transform as RectTransform;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_tooltip == null || _titleProvider == null) return;
            _tooltip.Show(_rect, _titleProvider(), _bodyProvider != null ? _bodyProvider() : string.Empty, false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_tooltip == null) return;
            _tooltip.HideFromHover(_rect);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_tooltip == null || _titleProvider == null) return;
            _tooltip.TogglePin(_rect, _titleProvider(), _bodyProvider != null ? _bodyProvider() : string.Empty);
        }
    }
}

