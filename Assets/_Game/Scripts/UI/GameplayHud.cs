using RidersMobile.Player;
using UnityEngine;
using UnityEngine.UI;

namespace RidersMobile.UI
{
    public class GameplayHud : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private Rigidbody playerRb;
        [SerializeField] private GearSwitcher gearSwitcher;
        [SerializeField] private TrickSystem trickSystem;

        [Header("UI Text Elements")]
        [SerializeField] private Text speedText;
        [SerializeField] private Text gearText;
        [SerializeField] private Text trickText;
        [SerializeField] private Text bannerText;

        [Header("Gear Colors")]
        [SerializeField] private Color bikeColor = new Color(1f, 0.56f, 0.14f, 1f);
        [SerializeField] private Color hoverboardColor = new Color(0.16f, 0.92f, 1f, 1f);
        [SerializeField] private Color cleanLandingColor = new Color(0.28f, 1f, 0.45f, 1f);
        [SerializeField] private Color wipeoutColor = new Color(1f, 0.25f, 0.25f, 1f);

        private float bannerTimer;
        private bool eventsSubscribed;

        public void Configure(
            Rigidbody rb,
            GearSwitcher switcher,
            TrickSystem tricks,
            Text speedLabel,
            Text gearLabel,
            Text trickLabel,
            Text bannerLabel)
        {
            Unsubscribe();
            playerRb = rb;
            gearSwitcher = switcher;
            trickSystem = tricks;
            speedText = speedLabel;
            gearText = gearLabel;
            trickText = trickLabel;
            bannerText = bannerLabel;
            Subscribe();
            RefreshGearLabel(gearSwitcher != null ? gearSwitcher.CurrentGear : GearType.MountainBike);
        }

        private void Awake()
        {
            if (gearSwitcher == null)
            {
                gearSwitcher = FindFirstObjectByType<GearSwitcher>();
            }

            if (trickSystem == null)
            {
                trickSystem = FindFirstObjectByType<TrickSystem>();
            }

            if (playerRb == null && gearSwitcher != null)
            {
                playerRb = gearSwitcher.GetComponent<Rigidbody>();
            }
        }

        private void OnEnable()
        {
            Subscribe();
            if (gearSwitcher != null)
            {
                RefreshGearLabel(gearSwitcher.CurrentGear);
            }
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (eventsSubscribed)
            {
                return;
            }

            if (gearSwitcher != null)
            {
                gearSwitcher.OnGearSwitched += HandleGearSwitched;
            }

            if (trickSystem != null)
            {
                trickSystem.OnTrickLanded += HandleTrickLanded;
                trickSystem.OnWipeout += HandleWipeout;
            }

            eventsSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (!eventsSubscribed)
            {
                return;
            }

            if (gearSwitcher != null)
            {
                gearSwitcher.OnGearSwitched -= HandleGearSwitched;
            }

            if (trickSystem != null)
            {
                trickSystem.OnTrickLanded -= HandleTrickLanded;
                trickSystem.OnWipeout -= HandleWipeout;
            }

            eventsSubscribed = false;
        }

        private void Update()
        {
            if (speedText != null && playerRb != null)
            {
                int kmh = Mathf.RoundToInt(playerRb.linearVelocity.magnitude * 3.6f);
                speedText.text = $"{kmh:000} <size=26>KM/H</size>";
            }

            if (trickText != null && trickSystem != null)
            {
                if (trickSystem.IsAirborne)
                {
                    int flips = trickSystem.CompletedFlips;
                    int spins = trickSystem.CompletedSpins;
                    float jumpM = NearMissFlowController.Instance != null ? NearMissFlowController.Instance.CurrentAirJumpMeters : 0f;
                    string distTag = jumpM >= 5f ? $"  •  JUMP {jumpM:0.0}m" : string.Empty;
                    trickText.text = flips > 0 || spins > 0
                        ? $"AIR {trickSystem.AirTime:0.0}s{distTag}  |  FLIPS: {flips}  |  SPINS: {spins}"
                        : $"AIRTIME  {trickSystem.AirTime:0.0}s{distTag}";
                }
                else
                {
                    trickText.text = string.Empty;
                }
            }

            if (bannerText != null && bannerTimer > 0f)
            {
                bannerTimer -= Time.unscaledDeltaTime;
                if (bannerTimer <= 0f)
                {
                    bannerText.text = string.Empty;
                }
                else if (bannerTimer < 0.4f)
                {
                    Color c = bannerText.color;
                    c.a = Mathf.Clamp01(bannerTimer / 0.4f);
                    bannerText.color = c;
                }
            }
        }

        private void HandleGearSwitched(GearType gear)
        {
            RefreshGearLabel(gear);
            string label = $"VEHICLE: {GameSessionConfig.GetGearDisplayName(gear)}";
            Color color = GetGearColor(gear);
            ShowBanner(label, color, 1.0f);
        }

        private Color GetGearColor(GearType gear)
        {
            switch (gear)
            {
                case GearType.Hoverboard: return hoverboardColor;
                case GearType.DirtMoto: return new Color(1.00f, 0.28f, 0.22f, 1f);
                case GearType.TrailATV: return new Color(1.00f, 0.72f, 0.16f, 1f);
                default: return bikeColor;
            }
        }

        private void HandleTrickLanded(int flips, int spins, float airTime, float boostBonus)
        {
            string trickSummary = string.Empty;
            if (flips > 0) trickSummary += $"{flips}x FLIP  ";
            if (spins > 0) trickSummary += $"{spins}x SPIN  ";
            if (string.IsNullOrEmpty(trickSummary))
            {
                trickSummary = $"BIG AIR {airTime:0.0}s  ";
            }

            ShowBanner($"{trickSummary}CLEAN LANDING! +{Mathf.RoundToInt(boostBonus * 3.6f)} KM/H", cleanLandingColor, 1.8f);
        }

        private void HandleWipeout(string reason)
        {
            ShowBanner($"WIPEOUT! ({reason}) — RESPAWNED", wipeoutColor, 1.6f);
        }

        private void RefreshGearLabel(GearType gear)
        {
            if (gearText == null)
            {
                return;
            }

            gearText.text = $"VEHICLE: {GameSessionConfig.GetGearDisplayName(gear)}";
            gearText.color = GetGearColor(gear);
        }

        private void ShowBanner(string message, Color color, float duration)
        {
            if (bannerText == null)
            {
                return;
            }

            color.a = 1f;
            bannerText.text = message;
            bannerText.color = color;
            bannerTimer = duration;
        }
    }
}
