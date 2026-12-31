using UnityEngine;
using UnityEngine.EventSystems;

namespace RidersMobile.UI
{
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private RectTransform backgroundRect;
        [SerializeField] private RectTransform handleRect;
        [SerializeField] private float handleRange = 85f;
        [SerializeField] private float deadZone = 0.08f;

        public Vector2 Value { get; private set; }

        private int activePointerId = int.MinValue;
        private Canvas parentCanvas;
        private Camera uiCamera;

        private void Awake()
        {
            if (backgroundRect == null)
            {
                backgroundRect = GetComponent<RectTransform>();
            }

            parentCanvas = GetComponentInParent<Canvas>();
            if (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                uiCamera = parentCanvas.worldCamera;
            }
        }

        private void OnDisable()
        {
            ResetJoystick();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                ResetJoystick();
            }
        }

        public void Configure(RectTransform background, RectTransform handle, float range = 85f, float dead = 0.08f)
        {
            backgroundRect = background;
            handleRect = handle;
            handleRange = range;
            deadZone = dead;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId != int.MinValue && activePointerId != eventData.pointerId)
            {
                return;
            }

            activePointerId = eventData.pointerId;
            UpdateJoystick(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId)
            {
                return;
            }

            UpdateJoystick(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId)
            {
                return;
            }

            ResetJoystick();
        }

        private void UpdateJoystick(PointerEventData eventData)
        {
            if (backgroundRect == null)
            {
                return;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    backgroundRect,
                    eventData.position,
                    uiCamera,
                    out Vector2 localPoint))
            {
                return;
            }

            Vector2 normalized = localPoint / Mathf.Max(handleRange, 1f);
            float magnitude = normalized.magnitude;

            if (magnitude > 1f)
            {
                normalized /= magnitude;
                magnitude = 1f;
            }

            if (magnitude < deadZone)
            {
                Value = Vector2.zero;
            }
            else
            {
                float remapped = (magnitude - deadZone) / Mathf.Max(1f - deadZone, 0.001f);
                Value = normalized.normalized * Mathf.Clamp01(remapped);
            }

            if (handleRect != null)
            {
                handleRect.anchoredPosition = normalized * handleRange;
            }
        }

        public void ResetJoystick()
        {
            activePointerId = int.MinValue;
            Value = Vector2.zero;
            if (handleRect != null)
            {
                handleRect.anchoredPosition = Vector2.zero;
            }
        }
    }
}
