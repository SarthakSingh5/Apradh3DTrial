using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Apradh.Campaign
{
    /// <summary>
    /// Individual Total War-style Unit Card (represents 1 Gun Unit, 1 General, or 1 Recruit option).
    /// Supports WhatsApp-style Long-Press (0.35s) and Shift+Click multi-select.
    /// </summary>
    public class CampaignUnitCardUI : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private const float LongPressDuration = 0.35f;

        [Header("References")]
        [SerializeField] private Image cardBackgroundImage;
        [SerializeField] private Image cardAccentImage;
        [SerializeField] private TMP_Text shortTagText;
        [SerializeField] private TMP_Text unitNameText;
        [SerializeField] private TMP_Text moveBadgeText;
        [SerializeField] private TMP_Text footerText;
        [SerializeField] private Button cardButton;
        [SerializeField] private GameObject selectionBorderObject;

        private string _instanceId;
        private bool _supportsLongPress;
        private bool _isPointerDown;
        private float _pointerDownTime;
        private bool _longPressTriggered;

        private Action<string> _onTapCallback;
        private Action<string> _onLongPressCallback;

        private void Update()
        {
            if (!_supportsLongPress || !_isPointerDown || _longPressTriggered)
            {
                return;
            }

            if (Time.unscaledTime - _pointerDownTime >= LongPressDuration)
            {
                _longPressTriggered = true;
                _onLongPressCallback?.Invoke(_instanceId);
            }
        }

        public void SetupAsIndividualCard(
            CampaignRosterUnit unit,
            bool isSelected,
            Action<string> onTap,
            Action<string> onLongPress)
        {
            if (unit == null || !unit.IsValid)
            {
                return;
            }

            _instanceId = unit.instanceId;
            _supportsLongPress = onLongPress != null;
            _onTapCallback = onTap;
            _onLongPressCallback = onLongPress;

            if (cardAccentImage != null) cardAccentImage.color = unit.CardColor;
            if (shortTagText != null) shortTagText.text = unit.ShortTag;
            if (unitNameText != null) unitNameText.text = unit.DisplayName;

            if (moveBadgeText != null)
            {
                moveBadgeText.text = $"M{unit.remainingMovement:0}";
            }

            if (footerText != null)
            {
                footerText.text = unit.isGeneral ? $"+{unit.Power} PWR" : $"P{unit.Power}";
            }

            if (selectionBorderObject != null)
            {
                selectionBorderObject.SetActive(isSelected);
            }

            if (cardBackgroundImage != null)
            {
                if (isSelected)
                {
                    cardBackgroundImage.color = new Color(0.20f, 0.36f, 0.28f, 1f);
                }
                else if (unit.isGeneral)
                {
                    cardBackgroundImage.color = new Color(0.24f, 0.20f, 0.12f, 1f);
                }
                else
                {
                    cardBackgroundImage.color = new Color(0.16f, 0.19f, 0.24f, 1f);
                }
            }

            if (cardButton != null)
            {
                cardButton.onClick.RemoveAllListeners();
                cardButton.interactable = true;
            }
        }

        public void SetupAsRecruitCard(CampaignUnitTypeData unitType, bool canRecruit, UnityAction onClick)
        {
            if (unitType == null)
            {
                return;
            }

            _instanceId = string.Empty;
            _supportsLongPress = false;
            _onTapCallback = null;
            _onLongPressCallback = null;

            if (cardAccentImage != null) cardAccentImage.color = unitType.CardColor;
            if (shortTagText != null) shortTagText.text = string.IsNullOrEmpty(unitType.ShortTag) ? "UN" : unitType.ShortTag;
            if (unitNameText != null) unitNameText.text = unitType.UnitName;
            if (moveBadgeText != null) moveBadgeText.text = $"M{unitType.MovementPointsPerTurn:0}";
            if (footerText != null) footerText.text = $"Rs.{unitType.RecruitCost} | P{unitType.CombatPower}";
            if (selectionBorderObject != null) selectionBorderObject.SetActive(false);

            if (cardBackgroundImage != null)
            {
                cardBackgroundImage.color = new Color(0.16f, 0.19f, 0.24f, 1f);
            }

            if (cardButton != null)
            {
                cardButton.onClick.RemoveAllListeners();
                cardButton.interactable = canRecruit;
                if (onClick != null)
                {
                    cardButton.onClick.AddListener(onClick);
                }
            }
        }

        public void SetupAsHireGeneralCard(int hireCost, bool canHire, UnityAction onClick)
        {
            _instanceId = string.Empty;
            _supportsLongPress = false;
            _onTapCallback = null;
            _onLongPressCallback = null;

            if (cardAccentImage != null) cardAccentImage.color = new Color(0.88f, 0.66f, 0.16f, 1f);
            if (shortTagText != null) shortTagText.text = "GEN";
            if (unitNameText != null) unitNameText.text = "Hire General";
            if (moveBadgeText != null) moveBadgeText.text = "NEW";
            if (footerText != null) footerText.text = $"Rs.{hireCost}";
            if (selectionBorderObject != null) selectionBorderObject.SetActive(false);

            if (cardBackgroundImage != null)
            {
                cardBackgroundImage.color = new Color(0.22f, 0.19f, 0.12f, 1f);
            }

            if (cardButton != null)
            {
                cardButton.onClick.RemoveAllListeners();
                cardButton.interactable = canHire;
                if (onClick != null)
                {
                    cardButton.onClick.AddListener(onClick);
                }
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!_supportsLongPress || eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            _isPointerDown = true;
            _longPressTriggered = false;
            _pointerDownTime = Time.unscaledTime;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_supportsLongPress || !_isPointerDown)
            {
                return;
            }

            _isPointerDown = false;

            if (_longPressTriggered)
            {
                return;
            }

            bool shiftHeld = Keyboard.current != null &&
                (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);

            if (shiftHeld)
            {
                _onLongPressCallback?.Invoke(_instanceId);
                return;
            }

            _onTapCallback?.Invoke(_instanceId);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isPointerDown = false;
        }
    }
}
