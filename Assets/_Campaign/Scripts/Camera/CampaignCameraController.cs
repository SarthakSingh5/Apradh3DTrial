using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Apradh.Campaign
{
    /// <summary>
    /// Mobile-inspired, Clash of Clans / Total War style campaign camera controller (Pan + Zoom, North-up locked).
    /// Currently driven by PC mouse & keyboard via Unity Input System for easy testing before mobile touch mapping.
    /// </summary>
    public class CampaignCameraController : MonoBehaviour
    {
        private static readonly Plane GroundPlane = new Plane(Vector3.up, Vector3.zero);

        [Header("References")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private CampaignMapBounds mapBounds;

        [Header("Camera Framing")]
        [SerializeField, Range(25f, 85f)] private float pitchAngle = 55f;
        [SerializeField] private float defaultZoomDistance = 32f;
        [SerializeField] private float minZoomDistance = 12f;
        [SerializeField] private float maxZoomDistance = 65f;

        [Header("Panning")]
        [SerializeField] private bool allowLeftMouseDrag = true;
        [SerializeField] private bool allowMiddleMouseDrag = true;
        [SerializeField] private float dragThresholdPixels = 8f;
        [SerializeField] private float dragSensitivity = 1f;
        [SerializeField] private float keyboardPanSpeed = 28f;
        [SerializeField] private float panSmoothTime = 0.08f;

        [Header("Zooming")]
        [SerializeField] private float zoomStep = 5f;
        [SerializeField] private float zoomSmoothTime = 0.1f;

        private Vector3 _targetPivotPosition;
        private Vector3 _panVelocity;
        private float _targetZoomDistance;
        private float _currentZoomDistance;
        private float _zoomVelocity;
        private float _currentPitchAngle;
        private float _targetPitchAngle;
        private float _pitchVelocity;
        private float _effectiveMaxZoom;

        private bool _strategicMode;
        private float _savedPitchAngle;
        private float _savedZoomDistance;
        private Vector3 _savedPivotPosition;

        private bool _isPointerTracking;
        private bool _isDragging;
        private bool _trackingMiddleButton;
        private Vector2 _pointerDownScreenPos;
        private Vector2 _prevPointerScreenPos;

        /// <summary>
        /// True while the player is actively drag-panning the camera (useful for ignoring click-release selection later).
        /// </summary>
        public bool IsDragging => _isDragging;

        private void Awake()
        {
            if (targetCamera == null)
            {
                targetCamera = GetComponentInChildren<Camera>();
                if (targetCamera == null)
                {
                    targetCamera = Camera.main;
                }
            }

            if (mapBounds == null)
            {
                mapBounds = FindFirstObjectByType<CampaignMapBounds>();
            }

            _targetZoomDistance = Mathf.Clamp(defaultZoomDistance, minZoomDistance, maxZoomDistance);
            _currentZoomDistance = _targetZoomDistance;
            _effectiveMaxZoom = maxZoomDistance;
            _currentPitchAngle = pitchAngle;
            _targetPitchAngle = pitchAngle;

            Vector3 startPos = new Vector3(transform.position.x, 0f, transform.position.z);
            _targetPivotPosition = ClampToBounds(startPos);
            transform.position = _targetPivotPosition;

            ApplyCameraLocalTransform();
        }

        private void Update()
        {
            HandleMouseDragInput();
            HandleKeyboardPanInput();
            HandleZoomInput();
        }

        private void LateUpdate()
        {
            _targetPivotPosition = ClampToBounds(_targetPivotPosition);
            _targetPivotPosition.y = 0f;

            Vector3 smoothedPos = Vector3.SmoothDamp(
                transform.position,
                _targetPivotPosition,
                ref _panVelocity,
                panSmoothTime);

            smoothedPos = ClampToBounds(smoothedPos);
            smoothedPos.y = 0f;
            transform.position = smoothedPos;

            _currentZoomDistance = Mathf.SmoothDamp(
                _currentZoomDistance,
                _targetZoomDistance,
                ref _zoomVelocity,
                zoomSmoothTime);

            _currentPitchAngle = Mathf.SmoothDamp(
                _currentPitchAngle,
                _targetPitchAngle,
                ref _pitchVelocity,
                0.14f);

            ApplyCameraLocalTransform();
        }

        public void SetStrategicOverviewMode(bool enabled)
        {
            if (enabled == _strategicMode)
            {
                return;
            }

            if (enabled)
            {
                _savedPitchAngle = _targetPitchAngle;
                _savedZoomDistance = _targetZoomDistance;
                _savedPivotPosition = _targetPivotPosition;
                _strategicMode = true;

                float mapH = mapBounds != null ? mapBounds.MapSize.y : 200f;
                float fovRad = (targetCamera != null ? targetCamera.fieldOfView : 60f) * Mathf.Deg2Rad;
                float fitZoom = (mapH * 0.48f) / Mathf.Max(0.15f, Mathf.Tan(fovRad * 0.5f));
                _effectiveMaxZoom = Mathf.Max(maxZoomDistance, fitZoom * 1.25f);
                _targetPitchAngle = 89.5f;
                _targetZoomDistance = Mathf.Clamp(fitZoom, minZoomDistance, _effectiveMaxZoom);

                if (mapBounds != null)
                {
                    Vector3 c = mapBounds.transform.position;
                    _targetPivotPosition = ClampToBounds(new Vector3(c.x, 0f, c.z - (mapH * 0.05f)));
                }
            }
            else
            {
                _strategicMode = false;
                _effectiveMaxZoom = maxZoomDistance;
                _targetPitchAngle = _savedPitchAngle > 1f ? _savedPitchAngle : pitchAngle;
                _targetZoomDistance = Mathf.Clamp(_savedZoomDistance, minZoomDistance, maxZoomDistance);
                _targetPivotPosition = ClampToBounds(_savedPivotPosition);
            }
        }

        /// <summary>
        /// Smoothly or instantaneously moves the camera focus to a world-space point on the map.
        /// </summary>
        public void FocusOn(Vector3 worldPosition, bool instant = false)
        {
            Vector3 clamped = ClampToBounds(new Vector3(worldPosition.x, 0f, worldPosition.z));
            _targetPivotPosition = clamped;

            if (instant)
            {
                _panVelocity = Vector3.zero;
                transform.position = clamped;
            }
        }

        private void HandleMouseDragInput()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || targetCamera == null)
            {
                return;
            }

            bool leftPressedThisFrame = allowLeftMouseDrag && mouse.leftButton.wasPressedThisFrame;
            bool middlePressedThisFrame = allowMiddleMouseDrag && mouse.middleButton.wasPressedThisFrame;

            if (!_isPointerTracking && (leftPressedThisFrame || middlePressedThisFrame))
            {
                if (IsPointerOverUI())
                {
                    return;
                }

                _isPointerTracking = true;
                _isDragging = false;
                _trackingMiddleButton = middlePressedThisFrame;
                _pointerDownScreenPos = mouse.position.ReadValue();
                _prevPointerScreenPos = _pointerDownScreenPos;
                return;
            }

            if (!_isPointerTracking)
            {
                return;
            }

            bool isStillHeld = _trackingMiddleButton
                ? (allowMiddleMouseDrag && mouse.middleButton.isPressed)
                : (allowLeftMouseDrag && mouse.leftButton.isPressed);

            if (!isStillHeld)
            {
                _isPointerTracking = false;
                _isDragging = false;
                return;
            }

            Vector2 currentScreenPos = mouse.position.ReadValue();

            if (!_isDragging)
            {
                if (Vector2.Distance(_pointerDownScreenPos, currentScreenPos) >= dragThresholdPixels)
                {
                    _isDragging = true;
                    _prevPointerScreenPos = currentScreenPos;
                }
                return;
            }

            if (TryGetGroundPoint(_prevPointerScreenPos, out Vector3 prevGround) &&
                TryGetGroundPoint(currentScreenPos, out Vector3 currentGround))
            {
                Vector3 delta = prevGround - currentGround;
                delta.y = 0f;
                _targetPivotPosition += delta * dragSensitivity;
            }

            _prevPointerScreenPos = currentScreenPos;
        }

        private void HandleKeyboardPanInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            float horizontal = 0f;
            float vertical = 0f;

            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) horizontal -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) horizontal += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) vertical -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) vertical += 1f;

            if (Mathf.Approximately(horizontal, 0f) && Mathf.Approximately(vertical, 0f))
            {
                return;
            }

            Vector3 moveDir = new Vector3(horizontal, 0f, vertical).normalized;
            float zoomT = Mathf.InverseLerp(minZoomDistance, maxZoomDistance, _currentZoomDistance);
            float zoomSpeedScale = Mathf.Lerp(0.65f, 1.75f, zoomT);

            _targetPivotPosition += moveDir * (keyboardPanSpeed * zoomSpeedScale * Time.unscaledDeltaTime);
        }

        private void HandleZoomInput()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || IsPointerOverUI())
            {
                return;
            }

            float rawScroll = mouse.scroll.ReadValue().y;
            if (Mathf.Approximately(rawScroll, 0f))
            {
                return;
            }

            // Input System returns ±120 per wheel notch on Windows, or ±1 on some platforms.
            float normalizedScroll = Mathf.Abs(rawScroll) >= 20f ? rawScroll / 120f : rawScroll;
            float zoomCap = Mathf.Max(maxZoomDistance, _effectiveMaxZoom);
            _targetZoomDistance = Mathf.Clamp(
                _targetZoomDistance - (normalizedScroll * zoomStep),
                minZoomDistance,
                zoomCap);
        }

        private void ApplyCameraLocalTransform()
        {
            if (targetCamera == null)
            {
                return;
            }

            Quaternion pitchRot = Quaternion.Euler(_currentPitchAngle, 0f, 0f);
            targetCamera.transform.localRotation = pitchRot;
            targetCamera.transform.localPosition = pitchRot * new Vector3(0f, 0f, -_currentZoomDistance);
        }

        private bool TryGetGroundPoint(Vector2 screenPos, out Vector3 worldPoint)
        {
            Ray ray = targetCamera.ScreenPointToRay(screenPos);
            float maxEnter = Mathf.Max(2500f, _currentZoomDistance * 4f);
            if (GroundPlane.Raycast(ray, out float enter) && enter > 0f && enter < maxEnter)
            {
                worldPoint = ray.GetPoint(enter);
                return true;
            }

            worldPoint = Vector3.zero;
            return false;
        }

        private Vector3 ClampToBounds(Vector3 position)
        {
            return mapBounds != null ? mapBounds.ClampPosition(position) : position;
        }

        private static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private void OnValidate()
        {
            minZoomDistance = Mathf.Max(2f, minZoomDistance);
            maxZoomDistance = Mathf.Max(minZoomDistance + 1f, maxZoomDistance);
            defaultZoomDistance = Mathf.Clamp(defaultZoomDistance, minZoomDistance, maxZoomDistance);
            dragThresholdPixels = Mathf.Max(0f, dragThresholdPixels);
            panSmoothTime = Mathf.Max(0.01f, panSmoothTime);
            zoomSmoothTime = Mathf.Max(0.01f, zoomSmoothTime);
        }
    }
}

