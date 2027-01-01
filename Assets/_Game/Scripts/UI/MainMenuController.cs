using RidersMobile.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RidersMobile.UI
{
    public class MainMenuController : MonoBehaviour
    {
        [Header("Map Selector")]
        [SerializeField] private Button alpinePeaksButton;
        [SerializeField] private Button redCanyonButton;
        [SerializeField] private Button pineValleyButton;
        [SerializeField] private Image alpinePeaksHighlight;
        [SerializeField] private Image redCanyonHighlight;
        [SerializeField] private Image pineValleyHighlight;

        [Header("Mode Selector")]
        [SerializeField] private Button freeRoamButton;
        [SerializeField] private Button timeTrialButton;
        [SerializeField] private Image freeRoamHighlight;
        [SerializeField] private Image timeTrialHighlight;

        [Header("Gear Showcase Selector")]
        [SerializeField] private Button bikeGearButton;
        [SerializeField] private Button hoverboardGearButton;
        [SerializeField] private Image bikeGearHighlight;
        [SerializeField] private Image hoverboardGearHighlight;

        [Header("Launch Button")]
        [SerializeField] private Button playButton;
        [SerializeField] private Text playButtonLabel;

        [Header("Info Readouts")]
        [SerializeField] private Text selectedMapTitleText;
        [SerializeField] private Text selectedMapDescText;
        [SerializeField] private Text modeDescText;
        [SerializeField] private Text bestStatsText;

        [Header("3D Showcase Camera")]
        [SerializeField] private GearShowcaseCamera showcaseCamera;

        [Header("Theme Colors")]
        [SerializeField] private Color activeMapColor = new Color(1.00f, 0.48f, 0.12f, 0.96f);
        [SerializeField] private Color activeModeColor = new Color(0.14f, 0.80f, 1.00f, 0.96f);
        [SerializeField] private Color activeGearColor = new Color(0.62f, 0.30f, 0.98f, 0.96f);
        [SerializeField] private Color inactiveColor = new Color(0.10f, 0.14f, 0.22f, 0.82f);

        private MapId selectedMap;
        private GameMode selectedMode;
        private GearType selectedGear;
        private bool isLoading;

        public void Configure(
            Button alpineBtn, Image alpineBg,
            Button canyonBtn, Image canyonBg,
            Button pineBtn, Image pineBg,
            Button freeBtn, Image freeBg,
            Button trialBtn, Image trialBg,
            Button bikeBtn, Image bikeBg,
            Button hoverBtn, Image hoverBg,
            Button launchBtn, Text launchText,
            Text mapTitle, Text mapDesc, Text modeDesc, Text bestStats,
            GearShowcaseCamera cam)
        {
            alpinePeaksButton = alpineBtn; alpinePeaksHighlight = alpineBg;
            redCanyonButton = canyonBtn; redCanyonHighlight = canyonBg;
            pineValleyButton = pineBtn; pineValleyHighlight = pineBg;
            freeRoamButton = freeBtn; freeRoamHighlight = freeBg;
            timeTrialButton = trialBtn; timeTrialHighlight = trialBg;
            bikeGearButton = bikeBtn; bikeGearHighlight = bikeBg;
            hoverboardGearButton = hoverBtn; hoverboardGearHighlight = hoverBg;
            playButton = launchBtn; playButtonLabel = launchText;
            selectedMapTitleText = mapTitle;
            selectedMapDescText = mapDesc;
            modeDescText = modeDesc;
            bestStatsText = bestStats;
            showcaseCamera = cam;
        }

        private void Awake()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;

            selectedMap = GameSessionConfig.SelectedMap;
            selectedMode = GameSessionConfig.SelectedMode;
            selectedGear = GameSessionConfig.SelectedStartingGear;

            if (showcaseCamera == null)
            {
                showcaseCamera = FindFirstObjectByType<GearShowcaseCamera>();
            }

            BindButtons();
        }

        private void Start()
        {
            RefreshUI();
        }

        private void BindButtons()
        {
            if (alpinePeaksButton != null) alpinePeaksButton.onClick.AddListener(() => SelectMap(MapId.AlpinePeaks));
            if (redCanyonButton != null) redCanyonButton.onClick.AddListener(() => SelectMap(MapId.RedCanyon));
            if (pineValleyButton != null) pineValleyButton.onClick.AddListener(() => SelectMap(MapId.PineValley));

            if (freeRoamButton != null) freeRoamButton.onClick.AddListener(() => SelectMode(GameMode.FreeRoam));
            if (timeTrialButton != null) timeTrialButton.onClick.AddListener(() => SelectMode(GameMode.TimeTrial));

            if (bikeGearButton != null) bikeGearButton.onClick.AddListener(() => SelectGear(GearType.MountainBike));
            if (hoverboardGearButton != null) hoverboardGearButton.onClick.AddListener(() => SelectGear(GearType.Hoverboard));

            if (playButton != null) playButton.onClick.AddListener(LaunchGame);
        }

        private void SelectMap(MapId map)
        {
            selectedMap = map;
            GameSessionConfig.SelectedMap = map;
            RefreshUI();
        }

        private void SelectMode(GameMode mode)
        {
            selectedMode = mode;
            GameSessionConfig.SelectedMode = mode;
            RefreshUI();
        }

        private void SelectGear(GearType gear)
        {
            selectedGear = gear;
            GameSessionConfig.SelectedStartingGear = gear;
            RefreshUI();
        }

        private void RefreshUI()
        {
            SetHighlight(alpinePeaksHighlight, selectedMap == MapId.AlpinePeaks, activeMapColor);
            SetHighlight(redCanyonHighlight, selectedMap == MapId.RedCanyon, activeMapColor);
            SetHighlight(pineValleyHighlight, selectedMap == MapId.PineValley, activeMapColor);

            SetHighlight(freeRoamHighlight, selectedMode == GameMode.FreeRoam, activeModeColor);
            SetHighlight(timeTrialHighlight, selectedMode == GameMode.TimeTrial, activeModeColor);

            SetHighlight(bikeGearHighlight, selectedGear == GearType.MountainBike, activeGearColor);
            SetHighlight(hoverboardGearHighlight, selectedGear == GearType.Hoverboard, activeGearColor);

            if (selectedMapTitleText != null)
            {
                selectedMapTitleText.text = GameSessionConfig.GetMapDisplayName(selectedMap);
            }

            if (selectedMapDescText != null)
            {
                switch (selectedMap)
                {
                    case MapId.RedCanyon:
                        selectedMapDescText.text = "Steep sandstone mesas, sun-baked arches & massive canyon gap jumps. (4 streamed chunks)";
                        break;
                    case MapId.PineValley:
                        selectedMapDescText.text = "Fast evergreen forest trails, timber kickers & sweeping valley runouts. (4 streamed chunks)";
                        break;
                    default:
                        selectedMapDescText.text = "Glacial steep chutes, sheer cliff kickers & high-altitude ice spires. (4 streamed chunks)";
                        break;
                }
            }

            if (modeDescText != null)
            {
                modeDescText.text = selectedMode == GameMode.TimeTrial
                    ? "Race 8 sequential checkpoints from summit to valley for the fastest time."
                    : "Explore freely across all chunks, chain tricks, and teleport to peak anytime.";
            }

            if (bestStatsText != null)
            {
                MapModeBestRecord rec = RunRecordManager.GetRecord(selectedMap, selectedMode);
                bestStatsText.text =
                    $"BEST SCORE: {rec.bestScore:N0}   |   MAX COMBO: {Mathf.Max(1, rec.bestCombo)}x\n" +
                    $"BEST TIME: {RunRecordManager.FormatTime(rec.bestTimeSeconds)}   |   CLEARED RUNS: {rec.runsCompleted}";
            }

            if (showcaseCamera != null)
            {
                showcaseCamera.SetFocusedGear(selectedGear);
                showcaseCamera.ApplyMapThemePreview(selectedMap);
            }
        }

        private void SetHighlight(Image img, bool active, Color activeCol)
        {
            if (img != null)
            {
                img.color = active ? activeCol : inactiveColor;
            }
        }

        private void LaunchGame()
        {
            if (isLoading)
            {
                return;
            }

            isLoading = true;
            GameSessionConfig.SelectedMap = selectedMap;
            GameSessionConfig.SelectedMode = selectedMode;
            GameSessionConfig.SelectedStartingGear = selectedGear;

            if (playButton != null) playButton.interactable = false;
            if (LoadingScreenOverlay.Instance != null)
            {
                LoadingScreenOverlay.Instance.BeginSceneTransition("OpenWorldCore", selectedMap);
            }
            else
            {
                if (playButtonLabel != null) playButtonLabel.text = "STREAMING WORLD...";
                SceneManager.LoadSceneAsync("OpenWorldCore", LoadSceneMode.Single);
            }
        }
    }
}
