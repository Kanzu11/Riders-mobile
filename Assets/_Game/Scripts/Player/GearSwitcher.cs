using System;
using System.Collections;
using RidersMobile.UI;
using RidersMobile.Vehicles;
using UnityEngine;

namespace RidersMobile.Player
{
    public enum GearType
    {
        MountainBike = 0,
        Hoverboard = 1,
        DirtMoto = 2,
        TrailATV = 3
    }

    [RequireComponent(typeof(Rigidbody))]
    public class GearSwitcher : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private Rigidbody rb;
        [SerializeField] private BikeController bikeController;
        [SerializeField] private HoverboardController hoverboardController;
        [SerializeField] private MotoController motoController;
        [SerializeField] private AtvController atvController;
        [SerializeField] private GameObject bikeVisual;
        [SerializeField] private GameObject hoverboardVisual;
        [SerializeField] private GameObject motoVisual;
        [SerializeField] private GameObject atvVisual;
        [SerializeField] private ActionCamera actionCamera;

        [Header("Gear Switch Juice")]
        [SerializeField] private GearType startingGear = GearType.DirtMoto;
        [SerializeField] private float slowMoTimeScale = 0.28f;
        [SerializeField] private float slowMoHoldRealtime = 0.16f;
        [SerializeField] private float slowMoRecoverRealtime = 0.16f;
        [SerializeField] private float switchFovPunch = 14f;
        [SerializeField] private float switchFovDuration = 0.35f;
        [SerializeField] private float switchCooldownRealtime = 0.12f;

        public GearType CurrentGear { get; private set; }
        public bool IsRadialWheelSlowMoActive { get; private set; }

        public ArcadeVehicleBase ActiveVehicle
        {
            get
            {
                switch (CurrentGear)
                {
                    case GearType.Hoverboard: return hoverboardController;
                    case GearType.DirtMoto: return motoController != null ? (ArcadeVehicleBase)motoController : bikeController;
                    case GearType.TrailATV: return atvController != null ? (ArcadeVehicleBase)atvController : bikeController;
                    default: return bikeController;
                }
            }
        }

        public GameObject ActiveVisualRoot
        {
            get
            {
                switch (CurrentGear)
                {
                    case GearType.Hoverboard: return hoverboardVisual;
                    case GearType.DirtMoto: return motoVisual != null ? motoVisual : bikeVisual;
                    case GearType.TrailATV: return atvVisual != null ? atvVisual : bikeVisual;
                    default: return bikeVisual;
                }
            }
        }

        public event Action<GearType> OnGearSwitched;

        private float baseFixedDeltaTime = 0.02f;
        private float lastSwitchRealtime = -999f;
        private Coroutine slowMoRoutine;
        private bool inputSubscribed;

        // Backward-compatible overload for PrototypeSceneBuilder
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

        public void ConfigureAllVehicles(
            Rigidbody targetRb,
            BikeController bike,
            HoverboardController hoverboard,
            MotoController moto,
            AtvController atv,
            GameObject bikeModel,
            GameObject hoverboardModel,
            GameObject motoModel,
            GameObject atvModel,
            ActionCamera cam)
        {
            rb = targetRb;
            bikeController = bike;
            hoverboardController = hoverboard;
            motoController = moto;
            atvController = atv;
            bikeVisual = bikeModel;
            hoverboardVisual = hoverboardModel;
            motoVisual = motoModel;
            atvVisual = atvModel;
            actionCamera = cam;
        }

        private void Awake()
        {
            if (rb == null) rb = GetComponent<Rigidbody>();
            if (bikeController == null) bikeController = GetComponent<BikeController>();
            if (hoverboardController == null) hoverboardController = GetComponent<HoverboardController>();
            if (motoController == null) motoController = GetComponent<MotoController>();
            if (atvController == null) atvController = GetComponent<AtvController>();
            if (motoVisual == null) motoVisual = transform.Find("MotoVisual")?.gameObject;
            if (atvVisual == null) atvVisual = transform.Find("AtvVisual")?.gameObject;
            if (actionCamera == null) actionCamera = FindFirstObjectByType<ActionCamera>();

            baseFixedDeltaTime = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;
            ApplyGearState(startingGear, preserveVelocity: false);
        }

        private void OnEnable() => TrySubscribeInput();
        private void Start() => TrySubscribeInput();

        private void Update()
        {
            if (!inputSubscribed) TrySubscribeInput();
        }

        private void OnDisable()
        {
            UnsubscribeInput();
            IsRadialWheelSlowMoActive = false;
            RestoreNormalTimeScale();
        }

        private void OnDestroy()
        {
            UnsubscribeInput();
            IsRadialWheelSlowMoActive = false;
            RestoreNormalTimeScale();
        }

        private void TrySubscribeInput()
        {
            if (inputSubscribed || MobileInputManager.Instance == null) return;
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

        public void BeginRadialSlowMo(float targetScale = 0.10f)
        {
            if (slowMoRoutine != null)
            {
                StopCoroutine(slowMoRoutine);
                slowMoRoutine = null;
            }
            IsRadialWheelSlowMoActive = true;
            Time.timeScale = Mathf.Clamp(targetScale, 0.05f, 0.45f);
            Time.fixedDeltaTime = baseFixedDeltaTime * Time.timeScale;
        }

        public void EndRadialSlowMo(bool triggerSwitchPunch = false)
        {
            IsRadialWheelSlowMoActive = false;
            if (triggerSwitchPunch)
            {
                if (slowMoRoutine != null) StopCoroutine(slowMoRoutine);
                slowMoRoutine = StartCoroutine(SlowMotionRoutine());
            }
            else
            {
                if (slowMoRoutine != null)
                {
                    StopCoroutine(slowMoRoutine);
                    slowMoRoutine = null;
                }
                RestoreNormalTimeScale();
            }
        }

        public void SetGearImmediate(GearType targetGear)
        {
            if (slowMoRoutine != null)
            {
                StopCoroutine(slowMoRoutine);
                slowMoRoutine = null;
            }
            IsRadialWheelSlowMoActive = false;
            RestoreNormalTimeScale();
            ApplyGearState(targetGear, preserveVelocity: false);
            OnGearSwitched?.Invoke(CurrentGear);
        }

        public void SwitchGear()
        {
            // When the Circular Radial Vehicle Wheel is present, it intercepts the button/Tab to enter slow-mo!
            if (VehicleRadialWheelUI.Instance != null)
            {
                VehicleRadialWheelUI.Instance.ToggleFromShortcut();
                return;
            }

            GearType nextGear = (GearType)(((int)CurrentGear + 1) % 4);
            SwitchToGear(nextGear, triggerJuice: true);
        }

        public void SwitchToGear(GearType targetGear, bool triggerJuice = true)
        {
            if (Time.unscaledTime - lastSwitchRealtime < switchCooldownRealtime && !IsRadialWheelSlowMoActive)
            {
                return;
            }

            lastSwitchRealtime = Time.unscaledTime;
            bool changed = targetGear != CurrentGear;
            ApplyGearState(targetGear, preserveVelocity: true);

            if (triggerJuice)
            {
                IsRadialWheelSlowMoActive = false;
                if (slowMoRoutine != null) StopCoroutine(slowMoRoutine);
                slowMoRoutine = StartCoroutine(SlowMotionRoutine());

                if (actionCamera != null && changed)
                {
                    actionCamera.TriggerFovPunch(switchFovPunch, switchFovDuration);
                }
            }

            OnGearSwitched?.Invoke(CurrentGear);
        }

        private void ApplyGearState(GearType targetGear, bool preserveVelocity)
        {
            Vector3 linearVel = rb != null ? rb.linearVelocity : Vector3.zero;
            Vector3 angularVel = rb != null ? rb.angularVelocity : Vector3.zero;

            CurrentGear = targetGear;
            bool isBike = CurrentGear == GearType.MountainBike;
            bool isHover = CurrentGear == GearType.Hoverboard;
            bool isMoto = CurrentGear == GearType.DirtMoto && motoController != null;
            bool isAtv = CurrentGear == GearType.TrailATV && atvController != null;
            if (CurrentGear == GearType.DirtMoto && motoController == null) isBike = true;
            if (CurrentGear == GearType.TrailATV && atvController == null) isBike = true;

            if (bikeController != null) bikeController.enabled = isBike;
            if (hoverboardController != null) hoverboardController.enabled = isHover;
            if (motoController != null) motoController.enabled = isMoto;
            if (atvController != null) atvController.enabled = isAtv;

            if (bikeVisual != null) bikeVisual.SetActive(isBike);
            if (hoverboardVisual != null) hoverboardVisual.SetActive(isHover);
            if (motoVisual != null) motoVisual.SetActive(isMoto);
            if (atvVisual != null) atvVisual.SetActive(isAtv);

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
                if (IsRadialWheelSlowMoActive) yield break;
                holdElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            float recoverElapsed = 0f;
            while (recoverElapsed < slowMoRecoverRealtime)
            {
                if (IsRadialWheelSlowMoActive) yield break;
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
