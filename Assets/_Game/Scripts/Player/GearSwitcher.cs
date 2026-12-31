using System;
using System.Collections;
using RidersMobile.UI;
using RidersMobile.Vehicles;
using UnityEngine;

namespace RidersMobile.Player
{
    public enum GearType
    {
        MountainBike,
        Hoverboard
    }

    [RequireComponent(typeof(Rigidbody))]
    public class GearSwitcher : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private Rigidbody rb;
        [SerializeField] private BikeController bikeController;
        [SerializeField] private HoverboardController hoverboardController;
        [SerializeField] private GameObject bikeVisual;
        [SerializeField] private GameObject hoverboardVisual;
        [SerializeField] private ActionCamera actionCamera;

        [Header("Gear Switch Juice")]
        [SerializeField] private GearType startingGear = GearType.MountainBike;
        [SerializeField] private float slowMoTimeScale = 0.32f;
        [SerializeField] private float slowMoHoldRealtime = 0.16f;
        [SerializeField] private float slowMoRecoverRealtime = 0.14f;
        [SerializeField] private float switchFovPunch = 14f;
        [SerializeField] private float switchFovDuration = 0.35f;
        [SerializeField] private float switchCooldownRealtime = 0.12f;

        public GearType CurrentGear { get; private set; }
        public ArcadeVehicleBase ActiveVehicle =>
            CurrentGear == GearType.MountainBike
                ? (ArcadeVehicleBase)bikeController
                : hoverboardController;

        public event Action<GearType> OnGearSwitched;

        private float baseFixedDeltaTime = 0.02f;
        private float lastSwitchRealtime = -999f;
        private Coroutine slowMoRoutine;
        private bool inputSubscribed;

        public void Configure(
            Rigidbody targetRb,
            BikeController bike,
            HoverboardController hoverboard,
            GameObject bikeModel,
            GameObject hoverboardModel,
            ActionCamera cam)
        {
            rb = targetRb;
            bikeController = bike;
            hoverboardController = hoverboard;
            bikeVisual = bikeModel;
            hoverboardVisual = hoverboardModel;
            actionCamera = cam;
        }

        private void Awake()
        {
            if (rb == null) rb = GetComponent<Rigidbody>();
            if (bikeController == null) bikeController = GetComponent<BikeController>();
            if (hoverboardController == null) hoverboardController = GetComponent<HoverboardController>();
            if (actionCamera == null) actionCamera = FindFirstObjectByType<ActionCamera>();

            baseFixedDeltaTime = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;
            ApplyGearState(startingGear, preserveVelocity: false);
        }

        private void OnEnable()
        {
            TrySubscribeInput();
        }

        private void Start()
        {
            TrySubscribeInput();
        }

        private void Update()
        {
            if (!inputSubscribed)
            {
                TrySubscribeInput();
            }
        }

        private void OnDisable()
        {
            UnsubscribeInput();
            RestoreNormalTimeScale();
        }

        private void OnDestroy()
        {
            UnsubscribeInput();
            RestoreNormalTimeScale();
        }

        private void TrySubscribeInput()
        {
            if (inputSubscribed || MobileInputManager.Instance == null)
            {
                return;
            }

            MobileInputManager.Instance.OnGearSwitchRequested += SwitchGear;
            inputSubscribed = true;
        }

        private void UnsubscribeInput()
        {
            if (!inputSubscribed || MobileInputManager.Instance == null)
            {
                inputSubscribed = false;
                return;
            }

            MobileInputManager.Instance.OnGearSwitchRequested -= SwitchGear;
            inputSubscribed = false;
        }

        public void SetGearImmediate(GearType targetGear)
        {
            if (slowMoRoutine != null)
            {
                StopCoroutine(slowMoRoutine);
                slowMoRoutine = null;
            }

            RestoreNormalTimeScale();
            ApplyGearState(targetGear, preserveVelocity: false);
            OnGearSwitched?.Invoke(CurrentGear);
        }

        public void SwitchGear()
        {
            if (Time.unscaledTime - lastSwitchRealtime < switchCooldownRealtime)
            {
                return;
            }

            lastSwitchRealtime = Time.unscaledTime;
            GearType nextGear = CurrentGear == GearType.MountainBike
                ? GearType.Hoverboard
                : GearType.MountainBike;

            ApplyGearState(nextGear, preserveVelocity: true);

            if (slowMoRoutine != null)
            {
                StopCoroutine(slowMoRoutine);
            }
            slowMoRoutine = StartCoroutine(SlowMotionRoutine());

            if (actionCamera != null)
            {
                actionCamera.TriggerFovPunch(switchFovPunch, switchFovDuration);
            }

            OnGearSwitched?.Invoke(CurrentGear);
        }

        private void ApplyGearState(GearType targetGear, bool preserveVelocity)
        {
            Vector3 linearVel = rb != null ? rb.linearVelocity : Vector3.zero;
            Vector3 angularVel = rb != null ? rb.angularVelocity : Vector3.zero;

            CurrentGear = targetGear;
            bool isBike = CurrentGear == GearType.MountainBike;

            if (bikeController != null) bikeController.enabled = isBike;
            if (hoverboardController != null) hoverboardController.enabled = !isBike;

            if (bikeVisual != null) bikeVisual.SetActive(isBike);
            if (hoverboardVisual != null) hoverboardVisual.SetActive(!isBike);

            if (preserveVelocity && rb != null)
            {
                rb.linearVelocity = linearVel;
                rb.angularVelocity = angularVel;
                ActiveVehicle?.OnGearActivated(linearVel, angularVel);
            }
        }

        private IEnumerator SlowMotionRoutine()
        {
            Time.timeScale = slowMoTimeScale;
            Time.fixedDeltaTime = baseFixedDeltaTime * Time.timeScale;

            float holdElapsed = 0f;
            while (holdElapsed < slowMoHoldRealtime)
            {
                holdElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            float recoverElapsed = 0f;
            while (recoverElapsed < slowMoRecoverRealtime)
            {
                recoverElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(recoverElapsed / Mathf.Max(slowMoRecoverRealtime, 0.001f));
                Time.timeScale = Mathf.Lerp(slowMoTimeScale, 1f, t);
                Time.fixedDeltaTime = baseFixedDeltaTime * Time.timeScale;
                yield return null;
            }

            RestoreNormalTimeScale();
            slowMoRoutine = null;
        }

        private void RestoreNormalTimeScale()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = baseFixedDeltaTime;
        }
    }
}
