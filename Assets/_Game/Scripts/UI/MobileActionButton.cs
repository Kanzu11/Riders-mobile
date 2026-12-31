using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RidersMobile.UI
{
    public class MobileActionButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private RectTransform visualRect;
        [SerializeField] private Graphic targetGraphic;
        [SerializeField] private float pressedScale = 0.92f;
        [SerializeField] private float pressedAlphaMultiplier = 0.85f;

        public bool IsHeld { get; private set; }
        public int PressedFrame { get; private set; } = -1;
        public int ReleasedFrame { get; private set; } = -1;

        public bool IsPressedThisFrame => PressedFrame == Time.frameCount;
        public bool IsReleasedThisFrame => ReleasedFrame == Time.frameCount;

        public event Action OnPressed;
        public event Action OnReleased;

        private int activePointerId = int.MinValue;
        private Vector3 baseScale = Vector3.one;
        private Color baseColor = Color.white;
        private bool visualsCached;

        private void Awake()
        {
            CacheVisuals();
        }

        private void OnDisable()
        {
            ResetButtonState();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                ResetButtonState();
            }
        }

        private void ResetButtonState()
        {
            if (IsHeld)
            {
                IsHeld = false;
                activePointerId = int.MinValue;
                ApplyVisualState(false);
            }
        }

        public void Configure(RectTransform rect, Graphic graphic)
        {
            visualRect = rect;
            targetGraphic = graphic;
            visualsCached = false;
            CacheVisuals();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId != int.MinValue && activePointerId != eventData.pointerId)
            {
                return;
            }

            activePointerId = eventData.pointerId;
            IsHeld = true;
            PressedFrame = Time.frameCount;
            ApplyVisualState(true);
            OnPressed?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId)
            {
                return;
            }

            activePointerId = int.MinValue;
            IsHeld = false;
            ReleasedFrame = Time.frameCount;
            ApplyVisualState(false);
            OnReleased?.Invoke();
        }

        private void CacheVisuals()
        {
            if (visualsCached)
            {
                return;
            }

            if (visualRect == null)
            {
                visualRect = GetComponent<RectTransform>();
            }

            if (targetGraphic == null)
            {
                targetGraphic = GetComponent<Graphic>();
            }

            if (visualRect != null)
            {
                baseScale = visualRect.localScale;
            }

            if (targetGraphic != null)
            {
                baseColor = targetGraphic.color;
            }

            visualsCached = true;
        }

        private void ApplyVisualState(bool pressed)
        {
            CacheVisuals();

            if (visualRect != null)
            {
                visualRect.localScale = pressed ? baseScale * pressedScale : baseScale;
            }

            if (targetGraphic != null)
            {
                Color c = baseColor;
                if (pressed)
                {
                    c.a *= pressedAlphaMultiplier;
                }
                targetGraphic.color = c;
            }
        }
    }
}
