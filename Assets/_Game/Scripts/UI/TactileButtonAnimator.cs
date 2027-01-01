using RidersMobile.Audio;
using RidersMobile.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RidersMobile.UI
{
    /// <summary>
    /// Adds crisp spring-scale press feedback, subtle brightness flash,
    /// click audio, and light haptic tick to interactive UI buttons.
    /// </summary>
    public class TactileButtonAnimator : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private float pressedScale = 0.93f;
        [SerializeField] private float releaseBounceScale = 1.045f;
        [SerializeField] private float springSpeed = 16f;
        [SerializeField] private Graphic targetGraphic;

        private Vector3 baseScale = Vector3.one;
        private Vector3 desiredScale = Vector3.one;
        private bool isPressed;
        private float bounceTimer;

        private void Awake()
        {
            baseScale = transform.localScale;
            desiredScale = baseScale;
            if (targetGraphic == null) targetGraphic = GetComponent<Image>();
        }

        private void Update()
        {
            if (bounceTimer > 0f)
            {
                bounceTimer -= Time.unscaledDeltaTime;
                if (bounceTimer <= 0f && !isPressed)
                {
                    desiredScale = baseScale;
                }
            }

            transform.localScale = Vector3.Lerp(transform.localScale, desiredScale, Mathf.Clamp01(springSpeed * Time.unscaledDeltaTime));
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            isPressed = true;
            bounceTimer = 0f;
            desiredScale = baseScale * pressedScale;
            HapticsManager.Instance?.TriggerLightTick();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!isPressed) return;
            isPressed = false;
            desiredScale = baseScale * releaseBounceScale;
            bounceTimer = 0.085f;
            ProceduralAudioManager.Instance?.PlayUiClick();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!isPressed) return;
            isPressed = false;
            desiredScale = baseScale;
            bounceTimer = 0f;
        }
    }
}
