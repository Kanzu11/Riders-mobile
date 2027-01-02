using RidersMobile.Player;
using UnityEngine;
using UnityEngine.UI;

namespace RidersMobile.UI
{
    /// <summary>
    /// Flagship 270° radial speedometer arc with live speed color gradient
    /// (Ice White -> Solar Amber -> Redline Crimson) and wrapped outer
    /// Adrenaline / Flow State 2X ring.
    /// </summary>
    public class SpeedometerArcHUD : MonoBehaviour
    {
        [SerializeField] private Rigidbody playerRb;
        [SerializeField] private GearSwitcher gearSwitcher;
        [SerializeField] private Image speedArcFill;
        [SerializeField] private Image adrenalineArcFill;
        [SerializeField] private Text speedValueText;
        [SerializeField] private Text vehicleBadgeText;
        [SerializeField] private Text flowBadgeText;

        [SerializeField] private float maxSpeedKmh = 115f;

        private static readonly Color IceWhite = new Color(0.92f, 0.96f, 1.00f, 1f);
        private static readonly Color SolarAmber = new Color(1.00f, 0.62f, 0.17f, 1f);
        private static readonly Color RedlineCrimson = new Color(1.00f, 0.18f, 0.22f, 1f);
        private static readonly Color CyanFlow = new Color(0.12f, 0.91f, 1.00f, 1f);
        private static readonly Color GoldOverdrive = new Color(1.00f, 0.82f, 0.18f, 1f);

        private float smoothedSpeedT;
        private float smoothedAdr;

        public void Configure(
            Rigidbody rb, GearSwitcher switcher,
            Image speedArc, Image adrArc,
            Text speedVal, Text vehBadge, Text flowBadge)
        {
            playerRb = rb;
            gearSwitcher = switcher;
            speedArcFill = speedArc;
            adrenalineArcFill = adrArc;
            speedValueText = speedVal;
            vehicleBadgeText = vehBadge;
            flowBadgeText = flowBadge;
        }

        private void Awake()
        {
            if (gearSwitcher == null) gearSwitcher = FindFirstObjectByType<GearSwitcher>();
            if (playerRb == null && gearSwitcher != null) playerRb = gearSwitcher.GetComponent<Rigidbody>();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float kmh = playerRb != null ? playerRb.linearVelocity.magnitude * 3.6f : 0f;
            float targetT = Mathf.Clamp01(kmh / Mathf.Max(maxSpeedKmh, 1f));
            smoothedSpeedT = Mathf.Lerp(smoothedSpeedT, targetT, Mathf.Clamp01(dt * 12f));

            if (speedArcFill != null)
            {
                speedArcFill.fillAmount = smoothedSpeedT * 0.75f;
                speedArcFill.color = smoothedSpeedT < 0.55f
                    ? Color.Lerp(IceWhite, SolarAmber, smoothedSpeedT / 0.55f)
                    : Color.Lerp(SolarAmber, RedlineCrimson, (smoothedSpeedT - 0.55f) / 0.45f);
            }

            if (speedValueText != null)
            {
                speedValueText.text = $"{Mathf.RoundToInt(kmh):000}";
            }

            if (vehicleBadgeText != null && gearSwitcher != null)
            {
                switch (gearSwitcher.CurrentGear)
                {
                    case GearType.DirtMoto: vehicleBadgeText.text = "MOTO 450"; break;
                    case GearType.TrailATV: vehicleBadgeText.text = "4X4 ATV"; break;
                    case GearType.Hoverboard: vehicleBadgeText.text = "HOVER"; break;
                    default: vehicleBadgeText.text = "DH BIKE"; break;
                }
            }

            NearMissFlowController flow = NearMissFlowController.Instance;
            float targetAdr = flow != null ? flow.Adrenaline01 : 0f;
            bool flowActive = flow != null && flow.IsFlowStateActive;
            smoothedAdr = Mathf.Lerp(smoothedAdr, targetAdr, Mathf.Clamp01(dt * 10f));

            if (adrenalineArcFill != null)
            {
                adrenalineArcFill.fillAmount = smoothedAdr * 0.75f;
                if (flowActive)
                {
                    float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 11f);
                    adrenalineArcFill.color = new Color(GoldOverdrive.r, GoldOverdrive.g, GoldOverdrive.b, pulse);
                }
                else
                {
                    adrenalineArcFill.color = CyanFlow;
                }
            }

            if (flowBadgeText != null)
            {
                flowBadgeText.gameObject.SetActive(flowActive);
                if (flowActive)
                {
                    float s = 1.0f + 0.08f * Mathf.Sin(Time.unscaledTime * 10f);
                    flowBadgeText.transform.localScale = Vector3.one * s;
                }
            }
        }
    }
}
