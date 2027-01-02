using RidersMobile.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RidersMobile.UI
{
    /// <summary>
    /// Slow-motion circular vehicle wheel triggered by tapping or holding the
    /// round CHANGE button (or pressing Tab / Q). Freezes action down to 0.10x
    /// slow-mo so you can switch smoothly between:
    ///   Top:    ENDURO MOTO     (GearType.DirtMoto)
    ///   Right:  4x4 QUAD ATV    (GearType.TrailATV)
    ///   Bottom: PRO HOVERBOARD  (GearType.Hoverboard)
    ///   Left:   CARBON DH BIKE  (GearType.MountainBike)
    /// Supports both Hold-Drag-Release flick selection AND Tap-to-Open clicks.
    /// </summary>
    public class VehicleRadialWheelUI : MonoBehaviour
    {
        public static VehicleRadialWheelUI Instance { get; private set; }

        [Header("Core References")]
        [SerializeField] private GearSwitcher gearSwitcher;
        [SerializeField] private GameObject wheelRoot;
        [SerializeField] private CanvasGroup wheelGroup;
        [SerializeField] private RectTransform centerDialRect;
        [SerializeField] private Text activePreviewLabel;
        [SerializeField] private MobileActionButton triggerButton;

        [Header("4 Radial Vehicle Nodes (Top=Moto, Right=ATV, Bottom=Hover, Left=Bike)")]
        [SerializeField] private Button motoButton;
        [SerializeField] private Button atvButton;
        [SerializeField] private Button hoverButton;
        [SerializeField] private Button bikeButton;
        [SerializeField] private Button closeCenterButton;
        [SerializeField] private Image motoHighlight;
        [SerializeField] private Image atvHighlight;
        [SerializeField] private Image hoverHighlight;
        [SerializeField] private Image bikeHighlight;

        [Header("Slow-Mo Tuning")]
        [SerializeField] private float wheelSlowMoScale = 0.10f;
        [SerializeField] private float dragThresholdPx = 32f;
        [SerializeField] private float idleAutoCloseSec = 5.0f;

        public bool IsOpen { get; private set; }

        private GearType hoveredGear = GearType.DirtMoto;
        private float openedRealtime;
        private float lastInteractRealtime;
        private float lastToggleRealtime = -999f;
        private Vector2 pressStartPos;
        private bool triggerHeld;
        private bool triggerBound;

        private static readonly Color MotoCol = new Color(1.00f, 0.28f, 0.20f, 0.96f);
        private static readonly Color AtvCol = new Color(1.00f, 0.68f, 0.14f, 0.96f);
        private static readonly Color HoverCol = new Color(0.12f, 0.88f, 1.00f, 0.96f);
        private static readonly Color BikeCol = new Color(0.68f, 0.34f, 1.00f, 0.96f);
        private static readonly Color DimCol = new Color(0.08f, 0.12f, 0.20f, 0.84f);

        public void Configure(
            GearSwitcher switcher,
            GameObject root,
            CanvasGroup group,
            RectTransform dial,
            Text previewLbl,
            MobileActionButton trigBtn,
            Button motoBtn, Image motoBg,
            Button atvBtn, Image atvBg,
            Button hoverBtn, Image hoverBg,
            Button bikeBtn, Image bikeBg,
            Button centerCloseBtn)
        {
            gearSwitcher = switcher;
            wheelRoot = root;
            wheelGroup = group;
            centerDialRect = dial;
            activePreviewLabel = previewLbl;
            triggerButton = trigBtn;
            motoButton = motoBtn; motoHighlight = motoBg;
            atvButton = atvBtn; atvHighlight = atvBg;
            hoverButton = hoverBtn; hoverHighlight = hoverBg;
            bikeButton = bikeBtn; bikeHighlight = bikeBg;
            closeCenterButton = centerCloseBtn;
            BindAllButtons();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            if (gearSwitcher == null) gearSwitcher = FindFirstObjectByType<GearSwitcher>();
            BindAllButtons();
            if (wheelRoot != null) wheelRoot.SetActive(false);
        }

        private void OnDisable()
        {
            if (IsOpen) CloseWheel(applySelected: false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (IsOpen && gearSwitcher != null) gearSwitcher.EndRadialSlowMo(false);
        }

        private void BindAllButtons()
        {
            if (motoButton != null) { motoButton.onClick.RemoveAllListeners(); motoButton.onClick.AddListener(() => SelectAndClose(GearType.DirtMoto)); }
            if (atvButton != null) { atvButton.onClick.RemoveAllListeners(); atvButton.onClick.AddListener(() => SelectAndClose(GearType.TrailATV)); }
            if (hoverButton != null) { hoverButton.onClick.RemoveAllListeners(); hoverButton.onClick.AddListener(() => SelectAndClose(GearType.Hoverboard)); }
            if (bikeButton != null) { bikeButton.onClick.RemoveAllListeners(); bikeButton.onClick.AddListener(() => SelectAndClose(GearType.MountainBike)); }
            if (closeCenterButton != null) { closeCenterButton.onClick.RemoveAllListeners(); closeCenterButton.onClick.AddListener(() => CloseWheel(applySelected: false)); }

            if (triggerButton != null && !triggerBound)
            {
                triggerButton.OnPressed += HandleTriggerPressed;
                triggerButton.OnReleased += HandleTriggerReleased;
                triggerBound = true;
            }
        }

        private void HandleTriggerPressed()
        {
            triggerHeld = true;
            Pointer p = Pointer.current;
            pressStartPos = p != null ? p.position.ReadValue() : new Vector2(Screen.width * 0.85f, Screen.height * 0.25f);
            if (!IsOpen)
            {
                OpenWheel();
            }
            else if (Time.unscaledTime - openedRealtime > 0.18f)
            {
                GearType next = (GearType)(((int)hoveredGear + 1) % 4);
                SelectAndClose(next);
            }
        }

        private void HandleTriggerReleased()
        {
            triggerHeld = false;
            if (!IsOpen) return;

            Pointer p = Pointer.current;
            Vector2 releasePos = p != null ? p.position.ReadValue() : pressStartPos;
            Vector2 dragDelta = releasePos - pressStartPos;
            float heldDuration = Time.unscaledTime - openedRealtime;

            // Hold-Drag-Release flick selection!
            if (dragDelta.magnitude >= dragThresholdPx && heldDuration >= 0.10f)
            {
                hoveredGear = ResolveGearFromDirection(dragDelta);
                SelectAndClose(hoveredGear);
            }
        }

        public void ToggleFromShortcut()
        {
            if (Time.unscaledTime - lastToggleRealtime < 0.12f) return;
            lastToggleRealtime = Time.unscaledTime;
            if (IsOpen) CloseWheel(applySelected: false);
            else OpenWheel();
        }

        public void OpenWheel()
        {
            if (gearSwitcher == null) gearSwitcher = FindFirstObjectByType<GearSwitcher>();
            IsOpen = true;
            openedRealtime = Time.unscaledTime;
            lastInteractRealtime = openedRealtime;
            lastToggleRealtime = openedRealtime;
            hoveredGear = gearSwitcher != null ? gearSwitcher.CurrentGear : GearType.DirtMoto;

            if (wheelRoot != null) wheelRoot.SetActive(true);
            if (centerDialRect != null) centerDialRect.localScale = Vector3.one * 0.72f;
            if (wheelGroup != null) wheelGroup.alpha = 0f;

            if (gearSwitcher != null) gearSwitcher.BeginRadialSlowMo(wheelSlowMoScale);
            RefreshHighlights();
        }

        public void SelectAndClose(GearType targetGear)
        {
            hoveredGear = targetGear;
            IsOpen = false;
            if (wheelRoot != null) wheelRoot.SetActive(false);

            if (gearSwitcher != null)
            {
                gearSwitcher.SwitchToGear(targetGear, triggerJuice: true);
            }
        }

        public void CloseWheel(bool applySelected)
        {
            if (!IsOpen) return;
            if (applySelected)
            {
                SelectAndClose(hoveredGear);
                return;
            }

            IsOpen = false;
            if (wheelRoot != null) wheelRoot.SetActive(false);
            if (gearSwitcher != null) gearSwitcher.EndRadialSlowMo(triggerSwitchPunch: false);
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.qKey.wasPressedThisFrame) ToggleFromShortcut();
                if (IsOpen)
                {
                    if (kb.digit1Key.wasPressedThisFrame) SelectAndClose(GearType.DirtMoto);
                    else if (kb.digit2Key.wasPressedThisFrame) SelectAndClose(GearType.TrailATV);
                    else if (kb.digit3Key.wasPressedThisFrame) SelectAndClose(GearType.Hoverboard);
                    else if (kb.digit4Key.wasPressedThisFrame) SelectAndClose(GearType.MountainBike);
                    else if (kb.escapeKey.wasPressedThisFrame) CloseWheel(applySelected: false);
                }
            }

            if (!IsOpen) return;

            // Smooth pop-in animation in unscaled time (stays snappy at 0.10x slow-mo!)
            float dt = Time.unscaledDeltaTime;
            if (centerDialRect != null) centerDialRect.localScale = Vector3.Lerp(centerDialRect.localScale, Vector3.one, Mathf.Clamp01(dt * 18f));
            if (wheelGroup != null) wheelGroup.alpha = Mathf.Lerp(wheelGroup.alpha, 1f, Mathf.Clamp01(dt * 16f));

            // Live drag highlight preview while thumb is held down
            if (triggerHeld && Pointer.current != null)
            {
                Vector2 delta = Pointer.current.position.ReadValue() - pressStartPos;
                if (delta.magnitude >= dragThresholdPx)
                {
                    hoveredGear = ResolveGearFromDirection(delta);
                    lastInteractRealtime = Time.unscaledTime;
                    RefreshHighlights();
                }
            }

            if (!triggerHeld && Time.unscaledTime - lastInteractRealtime >= idleAutoCloseSec)
            {
                CloseWheel(applySelected: false);
            }
        }

        private static GearType ResolveGearFromDirection(Vector2 delta)
        {
            if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
                return delta.x >= 0f ? GearType.TrailATV : GearType.MountainBike;
            return delta.y >= 0f ? GearType.DirtMoto : GearType.Hoverboard;
        }

        private void RefreshHighlights()
        {
            SetNode(motoHighlight, motoButton, hoveredGear == GearType.DirtMoto, MotoCol);
            SetNode(atvHighlight, atvButton, hoveredGear == GearType.TrailATV, AtvCol);
            SetNode(hoverHighlight, hoverButton, hoveredGear == GearType.Hoverboard, HoverCol);
            SetNode(bikeHighlight, bikeButton, hoveredGear == GearType.MountainBike, BikeCol);

            if (activePreviewLabel != null)
            {
                activePreviewLabel.text = GameSessionConfig.GetGearDisplayName(hoveredGear);
            }
        }

        private static void SetNode(Image img, Button btn, bool selected, Color activeCol)
        {
            if (img != null) img.color = selected ? activeCol : DimCol;
            if (btn != null) btn.transform.localScale = Vector3.one * (selected ? 1.15f : 0.96f);
        }
    }
}
