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
        [SerializeField] private Button massRushButton;
        [SerializeField] private Image freeRoamHighlight;
        [SerializeField] private Image timeTrialHighlight;
        [SerializeField] private Image massRushHighlight;

        [Header("Career & Livery Showroom (v1.0.0)")]
        [SerializeField] private Text careerRankText;
        [SerializeField] private Image careerXpFill;
        [SerializeField] private Text contractsText;
        [SerializeField] private Text liveryNameText;
        [SerializeField] private Button[] liverySwatchButtons;
        [SerializeField] private Image[] liverySwatchRings;
        [SerializeField] private Button cycleRiderButton;
        [SerializeField] private Text cycleRiderLabel;

        [Header("Gear Showcase Selector (4 Vehicles)")]
        [SerializeField] private Button bikeGearButton;
        [SerializeField] private Button hoverboardGearButton;
        [SerializeField] private Button motoGearButton;
        [SerializeField] private Button atvGearButton;
        [SerializeField] private Image bikeGearHighlight;
        [SerializeField] private Image hoverboardGearHighlight;
        [SerializeField] private Image motoGearHighlight;
        [SerializeField] private Image atvGearHighlight;

        [Header("Vehicle Spec Bars (Right Showroom Card)")]
        [SerializeField] private Text specVehicleTitle;
        [SerializeField] private Image specSpeedFill;
        [SerializeField] private Image specGripFill;
        [SerializeField] private Image specAirFill;
        [SerializeField] private Image specSuspFill;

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

        private float targetSpd = 0.8f, targetGrip = 0.8f, targetAir = 0.7f, targetSusp = 0.85f;

        public void ConfigureExtras(
            Button motoBtn, Image motoBg,
            Button atvBtn, Image atvBg,
            Text specTitle, Image spdFill, Image gripFill, Image airFill, Image suspFill)
        {
            motoGearButton = motoBtn; motoGearHighlight = motoBg;
            atvGearButton = atvBtn; atvGearHighlight = atvBg;
            specVehicleTitle = specTitle;
            specSpeedFill = spdFill;
            specGripFill = gripFill;
            specAirFill = airFill;
            specSuspFill = suspFill;
            if (motoGearButton != null) motoGearButton.onClick.AddListener(() => SelectGear(GearType.DirtMoto));
            if (atvGearButton != null) atvGearButton.onClick.AddListener(() => SelectGear(GearType.TrailATV));
        }

        public void ConfigureShowroomV100(
            Button massBtn, Image massBg,
            Text rankLbl, Image xpFill, Text contractsLbl,
            Text liveryLbl, Button[] swatchBtns, Image[] swatchRings)
        {
            massRushButton = massBtn;
            massRushHighlight = massBg;
            careerRankText = rankLbl;
            careerXpFill = xpFill;
            contractsText = contractsLbl;
            liveryNameText = liveryLbl;
            liverySwatchButtons = swatchBtns;
            liverySwatchRings = swatchRings;
        }

        public void ConfigureRiderSelector(Button riderBtn, Text riderLbl)
        {
            cycleRiderButton = riderBtn;
            cycleRiderLabel = riderLbl;
            if (cycleRiderButton != null)
            {
                cycleRiderButton.onClick.RemoveAllListeners();
                cycleRiderButton.onClick.AddListener(CycleRiderCharacter);
            }
            RefreshRiderLabel();
        }

        private void CycleRiderCharacter()
        {
            int next = (GameSessionConfig.SelectedRiderIndex + 1) % 4;
            GameSessionConfig.SelectedRiderIndex = next;
            showcaseCamera?.ApplyRiderIndexToShowroom(next);
            showcaseCamera?.NotifyShowroomPunch();
            RefreshRiderLabel();
        }

        private void RefreshRiderLabel()
        {
            if (cycleRiderLabel != null)
            {
                cycleRiderLabel.text = $"RIDER: {GameSessionConfig.GetRiderDisplayName(GameSessionConfig.SelectedRiderIndex)}  ⟳";
            }
        }

        private void BindButtons()
        {
            if (alpinePeaksButton != null) alpinePeaksButton.onClick.AddListener(() => SelectMap(MapId.AlpinePeaks));
            if (redCanyonButton != null) redCanyonButton.onClick.AddListener(() => SelectMap(MapId.RedCanyon));
            if (pineValleyButton != null) pineValleyButton.onClick.AddListener(() => SelectMap(MapId.PineValley));

            if (freeRoamButton != null) freeRoamButton.onClick.AddListener(() => SelectMode(GameMode.FreeRoam));
            if (timeTrialButton != null) timeTrialButton.onClick.AddListener(() => SelectMode(GameMode.TimeTrial));
            if (massRushButton != null) massRushButton.onClick.AddListener(() => SelectMode(GameMode.MassRush));

            if (bikeGearButton != null) bikeGearButton.onClick.AddListener(() => SelectGear(GearType.MountainBike));
            if (hoverboardGearButton != null) hoverboardGearButton.onClick.AddListener(() => SelectGear(GearType.Hoverboard));
            if (motoGearButton != null) motoGearButton.onClick.AddListener(() => SelectGear(GearType.DirtMoto));
            if (atvGearButton != null) atvGearButton.onClick.AddListener(() => SelectGear(GearType.TrailATV));

            if (liverySwatchButtons != null)
            {
                for (int i = 0; i < liverySwatchButtons.Length; i++)
                {
                    int idx = i;
                    if (liverySwatchButtons[i] != null)
                    {
                        liverySwatchButtons[i].onClick.AddListener(() => SelectLivery(idx));
                    }
                }
            }

            if (playButton != null) playButton.onClick.AddListener(LaunchGame);
        }

        private void SelectLivery(int index)
        {
            CareerProgressionManager career = CareerProgressionManager.Instance;
            if (career == null) return;
            if (!career.IsLiveryUnlocked(index))
            {
                if (liveryNameText != null)
                {
                    liveryNameText.text = $"LOCKED — REACH LVL {career.GetLiveryUnlockLevel(index)}";
                    liveryNameText.color = new Color(1f, 0.56f, 0.24f, 1f);
                }
                return;
            }
            career.SelectedLiveryIndex = index;
            showcaseCamera?.ApplyLiveryToShowroom(index);
            showcaseCamera?.NotifyShowroomPunch();
            RefreshCareerAndLiveryUI();
        }

        private void RefreshCareerAndLiveryUI()
        {
            CareerProgressionManager career = CareerProgressionManager.Instance;
            if (career == null) return;

            int lvl = career.CurrentLevel;
            if (careerRankText != null)
            {
                careerRankText.text = $"LVL {lvl}  —  {CareerProgressionManager.GetRankTitle(lvl)}  ({career.TotalXP:N0} XP)";
            }
            if (careerXpFill != null)
            {
                careerXpFill.fillAmount = career.LevelProgress01;
            }
            if (contractsText != null)
            {
                contractsText.text = career.GetContractSummaryText();
            }

            int sel = career.SelectedLiveryIndex;
            if (liveryNameText != null)
            {
                liveryNameText.text = $"LIVERY: {career.GetLiveryName(sel)}";
                liveryNameText.color = Color.white;
            }

            if (liverySwatchRings != null)
            {
                for (int i = 0; i < liverySwatchRings.Length; i++)
                {
                    if (liverySwatchRings[i] == null) continue;
                    bool unlocked = career.IsLiveryUnlocked(i);
                    bool selected = (i == sel);
                    liverySwatchRings[i].color = selected
                        ? new Color(1f, 0.88f, 0.22f, 1f)
                        : (unlocked ? new Color(1f, 1f, 1f, 0.35f) : new Color(0.25f, 0.25f, 0.30f, 0.45f));
                }
            }
            showcaseCamera?.ApplyLiveryToShowroom(sel);
        }

        private void Update()
        {
            float t = Mathf.Clamp01(Time.unscaledDeltaTime * 8f);
            if (specSpeedFill != null) specSpeedFill.fillAmount = Mathf.Lerp(specSpeedFill.fillAmount, targetSpd, t);
            if (specGripFill != null) specGripFill.fillAmount = Mathf.Lerp(specGripFill.fillAmount, targetGrip, t);
            if (specAirFill != null) specAirFill.fillAmount = Mathf.Lerp(specAirFill.fillAmount, targetAir, t);
            if (specSuspFill != null) specSuspFill.fillAmount = Mathf.Lerp(specSuspFill.fillAmount, targetSusp, t);
            if (playButton != null && !isLoading)
            {
                float pulse = 1.0f + Mathf.Sin(Time.unscaledTime * 3.0f) * 0.022f;
                playButton.transform.localScale = Vector3.one * pulse;
            }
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
            SetHighlight(massRushHighlight, selectedMode == GameMode.MassRush, new Color(1.00f, 0.34f, 0.16f, 0.96f));

            SetHighlight(bikeGearHighlight, selectedGear == GearType.MountainBike, activeGearColor);
            SetHighlight(hoverboardGearHighlight, selectedGear == GearType.Hoverboard, new Color(0.10f, 0.88f, 1.00f, 0.96f));
            SetHighlight(motoGearHighlight, selectedGear == GearType.DirtMoto, new Color(1.00f, 0.28f, 0.18f, 0.96f));
            SetHighlight(atvGearHighlight, selectedGear == GearType.TrailATV, new Color(1.00f, 0.68f, 0.14f, 0.96f));

            if (specVehicleTitle != null) specVehicleTitle.text = GameSessionConfig.GetGearDisplayName(selectedGear);
            switch (selectedGear)
            {
                case GearType.DirtMoto:
                    targetSpd = 0.94f; targetGrip = 0.86f; targetAir = 0.72f; targetSusp = 0.92f;
                    break;
                case GearType.TrailATV:
                    targetSpd = 0.84f; targetGrip = 0.98f; targetAir = 0.56f; targetSusp = 0.96f;
                    break;
                case GearType.Hoverboard:
                    targetSpd = 0.96f; targetGrip = 0.45f; targetAir = 1.00f; targetSusp = 0.82f;
                    break;
                default:
                    targetSpd = 0.74f; targetGrip = 0.80f; targetAir = 0.88f; targetSusp = 0.80f;
                    break;
            }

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
                if (selectedMode == GameMode.MassRush)
                    modeDescText.text = "Side-by-side summit race vs 6 pro AI riders down all 8 gates for Gold podium XP!";
                else if (selectedMode == GameMode.TimeTrial)
                    modeDescText.text = "Race 8 sequential checkpoints from summit to valley for the fastest time.";
                else
                    modeDescText.text = "Explore freely across all chunks, skim trees for Flow 2X, and teleport anytime.";
            }

            RefreshCareerAndLiveryUI();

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
                showcaseCamera.NotifyShowroomPunch();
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
