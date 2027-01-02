using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;

namespace RidersMobile.UI
{
    public class MobileInputManager : MonoBehaviour
    {
        public static MobileInputManager Instance { get; private set; }

        [Header("On-Screen Mobile Controls")]
        [SerializeField] private VirtualJoystick moveJoystick;
        [SerializeField] private MobileActionButton jumpTrickButton;
        [SerializeField] private MobileActionButton boostButton;
        [SerializeField] private MobileActionButton brakeButton;
        [SerializeField] private MobileActionButton gearSwitchButton;
        [SerializeField] private MobileActionButton resetButton;

        [Header("Input Buffering")]
        [SerializeField] private float defaultJumpBufferWindow = 0.15f;

        public Vector2 MoveInput { get; private set; }
        public bool JumpHeld { get; private set; }
        public bool JumpPressedThisFrame { get; private set; }
        public bool JumpReleasedThisFrame { get; private set; }
        public bool BoostHeld { get; private set; }
        public bool BrakeHeld { get; private set; }
        public bool SwitchPressedThisFrame { get; private set; }
        public bool ResetPressedThisFrame { get; private set; }

        public event Action OnGearSwitchRequested;
        public event Action OnResetRequested;

        private float lastJumpPressedTime = -999f;
        private bool eventsSubscribed;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            if (!EnhancedTouchSupport.enabled)
            {
                EnhancedTouchSupport.Enable();
            }
        }

        private void OnEnable()
        {
            SubscribeButtonEvents();
        }

        private void OnDisable()
        {
            UnsubscribeButtonEvents();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void Configure(
            VirtualJoystick joystick,
            MobileActionButton jumpBtn,
            MobileActionButton boostBtn,
            MobileActionButton switchBtn,
            MobileActionButton resetBtn,
            MobileActionButton brakeBtn = null)
        {
            UnsubscribeButtonEvents();
            moveJoystick = joystick;
            jumpTrickButton = jumpBtn;
            boostButton = boostBtn;
            brakeButton = brakeBtn;
            gearSwitchButton = switchBtn;
            resetButton = resetBtn;
            SubscribeButtonEvents();
        }

        private void SubscribeButtonEvents()
        {
            if (eventsSubscribed)
            {
                return;
            }

            if (gearSwitchButton != null)
            {
                gearSwitchButton.OnPressed += HandleGearSwitchButtonPressed;
            }

            if (resetButton != null)
            {
                resetButton.OnPressed += HandleResetButtonPressed;
            }

            eventsSubscribed = true;
        }

        private void UnsubscribeButtonEvents()
        {
            if (!eventsSubscribed)
            {
                return;
            }

            if (gearSwitchButton != null)
            {
                gearSwitchButton.OnPressed -= HandleGearSwitchButtonPressed;
            }

            if (resetButton != null)
            {
                resetButton.OnPressed -= HandleResetButtonPressed;
            }

            eventsSubscribed = false;
        }

        private void HandleGearSwitchButtonPressed()
        {
            // When VehicleRadialWheelUI is active in the scene, it binds directly to Btn_SwitchGear
            // for both Tap-to-Open and Hold-Flick-Release; do not fire a second toggle on the same frame!
            if (VehicleRadialWheelUI.Instance != null) return;
            OnGearSwitchRequested?.Invoke();
        }

        private void HandleResetButtonPressed()
        {
            OnResetRequested?.Invoke();
        }

        private void Update()
        {
            Vector2 uiStick = moveJoystick != null ? moveJoystick.Value : Vector2.zero;
            Vector2 kbMove = Vector2.zero;

            bool kbJumpHeld = false;
            bool kbJumpDown = false;
            bool kbJumpUp = false;
            bool kbBoostHeld = false;
            bool kbSwitchDown = false;
            bool kbResetDown = false;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) kbMove.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) kbMove.x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) kbMove.y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) kbMove.y += 1f;

                kbJumpHeld = kb.spaceKey.isPressed;
                kbJumpDown = kb.spaceKey.wasPressedThisFrame;
                kbJumpUp = kb.spaceKey.wasReleasedThisFrame;
                kbBoostHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed || kb.eKey.isPressed;
                kbSwitchDown = kb.tabKey.wasPressedThisFrame;
                kbResetDown = kb.rKey.wasPressedThisFrame;
            }

            MoveInput = Vector2.ClampMagnitude(uiStick + kbMove, 1f);

            bool uiJumpHeld = jumpTrickButton != null && jumpTrickButton.IsHeld;
            bool uiJumpDown = jumpTrickButton != null && jumpTrickButton.IsPressedThisFrame;
            bool uiJumpUp = jumpTrickButton != null && jumpTrickButton.IsReleasedThisFrame;

            JumpHeld = uiJumpHeld || kbJumpHeld;
            JumpPressedThisFrame = uiJumpDown || kbJumpDown;
            JumpReleasedThisFrame = uiJumpUp || kbJumpUp;

            if (JumpPressedThisFrame)
            {
                lastJumpPressedTime = Time.unscaledTime;
            }

            bool uiBoostHeld = boostButton != null && boostButton.IsHeld;
            BoostHeld = uiBoostHeld || kbBoostHeld;

            bool uiBrakeHeld = brakeButton != null && brakeButton.IsHeld;
            BrakeHeld = uiBrakeHeld || (kb != null && (kb.sKey.isPressed || kb.downArrowKey.isPressed));

            bool uiSwitchDown = gearSwitchButton != null && gearSwitchButton.IsPressedThisFrame;
            SwitchPressedThisFrame = uiSwitchDown || kbSwitchDown;
            if (kbSwitchDown)
            {
                OnGearSwitchRequested?.Invoke();
            }

            bool uiResetDown = resetButton != null && resetButton.IsPressedThisFrame;
            ResetPressedThisFrame = uiResetDown || kbResetDown;
            if (kbResetDown)
            {
                OnResetRequested?.Invoke();
            }
        }

        public bool ConsumeJumpBuffer(float bufferWindow = -1f)
        {
            float window = bufferWindow > 0f ? bufferWindow : defaultJumpBufferWindow;
            if (Time.unscaledTime - lastJumpPressedTime <= window)
            {
                lastJumpPressedTime = -999f;
                return true;
            }

            return false;
        }
    }
}
