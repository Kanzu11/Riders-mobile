using RidersMobile.Player;
using RidersMobile.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RidersMobile.UI
{
    public class TrickScoreHUD : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private TrickSystem trickSystem;
        [SerializeField] private GearSwitcher gearSwitcher;
        [SerializeField] private CheckpointSystem checkpointSystem;
        [SerializeField] private WorldStreamer worldStreamer;

        [Header("Scoring UI Elements")]
        [SerializeField] private Text scoreText;
        [SerializeField] private Text comboText;
        [SerializeField] private Text bestRunText;
        [SerializeField] private Text modeTimerText;
        [SerializeField] private Text mapChunkText;
        [SerializeField] private Text statusBannerText;
        [SerializeField] private Image comboTimerFillBar;

        [Header("Buttons (Bound at Runtime)")]
        [SerializeField] private Button teleportPeakButton;
        [SerializeField] private Button mainMenuButton;

        [Header("Combo Tuning")]
        [SerializeField] private float comboWindowDuration = 5.5f;
        [SerializeField] private int maxComboMultiplier = 25;
        [SerializeField] private int flipPointsValue = 500;
        [SerializeField] private int spinPointsValue = 350;
        [SerializeField] private int airPointsPerSecond = 150;
        [SerializeField] private int midAirSwitchBonus = 300;
        [SerializeField] private int checkpointBonus = 250;

        public int TotalRunScore { get; private set; }
        public int MaxComboThisRun { get; private set; } = 1;

        private int pendingComboBasePoints;
        private int currentComboMultiplier = 1;
        private float comboTimer;
        private float statusBannerTimer;
        private float comboPopScale = 1f;
        private float bannerPopScale = 1f;
        private bool eventsSubscribed;
        private bool careerSubscribed;

        public void Configure(
            TrickSystem tricks,
            GearSwitcher switcher,
            CheckpointSystem checkpoints,
            WorldStreamer streamer,
            Text scoreLabel,
            Text comboLabel,
            Text bestLabel,
            Text modeTimerLabel,
            Text mapChunkLabel,
            Text statusLabel,
            Image comboFill,
            Button teleportBtn,
            Button menuBtn)
        {
            UnsubscribeEvents();

            trickSystem = tricks;
            gearSwitcher = switcher;
            checkpointSystem = checkpoints;
            worldStreamer = streamer;

            scoreText = scoreLabel;
            comboText = comboLabel;
            bestRunText = bestLabel;
            modeTimerText = modeTimerLabel;
            mapChunkText = mapChunkLabel;
            statusBannerText = statusLabel;
            comboTimerFillBar = comboFill;

            teleportPeakButton = teleportBtn;
            mainMenuButton = menuBtn;

            SubscribeEvents();
            BindButtons();
            RefreshBestRunLabel();
            RefreshMapChunkLabel();
        }

        private void Awake()
        {
            if (trickSystem == null) trickSystem = FindFirstObjectByType<TrickSystem>();
            if (gearSwitcher == null) gearSwitcher = FindFirstObjectByType<GearSwitcher>();
            if (checkpointSystem == null) checkpointSystem = FindFirstObjectByType<CheckpointSystem>();
            if (worldStreamer == null) worldStreamer = FindFirstObjectByType<WorldStreamer>();

            BindButtons();
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void Start()
        {
            SubscribeEvents();
            RefreshBestRunLabel();
            RefreshMapChunkLabel();
            RefreshScoreLabels();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void BindButtons()
        {
            if (teleportPeakButton != null)
            {
                teleportPeakButton.onClick.RemoveListener(OnTeleportPeakClicked);
                teleportPeakButton.onClick.AddListener(OnTeleportPeakClicked);
            }

            if (mainMenuButton != null)
            {
                mainMenuButton.onClick.RemoveListener(OnMainMenuClicked);
                mainMenuButton.onClick.AddListener(OnMainMenuClicked);
            }
        }

        private void SubscribeEvents()
        {
            if (eventsSubscribed)
            {
                return;
            }

            if (trickSystem != null)
            {
                trickSystem.OnTrickLanded += HandleTrickLanded;
                trickSystem.OnStyleBonus += HandleStyleBonus;
                trickSystem.OnWipeout += HandleWipeout;
            }

            if (gearSwitcher != null)
            {
                gearSwitcher.OnGearSwitched += HandleGearSwitched;
            }

            if (checkpointSystem != null)
            {
                checkpointSystem.OnCheckpointCleared += HandleCheckpointCleared;
                checkpointSystem.OnRunCompleted += HandleRunCompleted;
                checkpointSystem.OnRunResetToPeak += HandleRunResetToPeak;
            }

            if (worldStreamer != null)
            {
                worldStreamer.OnChunkCountChanged += HandleChunkCountChanged;
                worldStreamer.OnMapInitialized += HandleMapInitialized;
            }

            if (!careerSubscribed && CareerProgressionManager.Instance != null)
            {
                CareerProgressionManager.Instance.OnContractCompleted += HandleContractCompleted;
                CareerProgressionManager.Instance.OnLevelUp += HandleLevelUp;
                careerSubscribed = true;
            }

            eventsSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (careerSubscribed && CareerProgressionManager.Instance != null)
            {
                CareerProgressionManager.Instance.OnContractCompleted -= HandleContractCompleted;
                CareerProgressionManager.Instance.OnLevelUp -= HandleLevelUp;
            }
            careerSubscribed = false;

            if (!eventsSubscribed)
            {
                return;
            }

            if (trickSystem != null)
            {
                trickSystem.OnTrickLanded -= HandleTrickLanded;
                trickSystem.OnStyleBonus -= HandleStyleBonus;
                trickSystem.OnWipeout -= HandleWipeout;
            }

            if (gearSwitcher != null)
            {
                gearSwitcher.OnGearSwitched -= HandleGearSwitched;
            }

            if (checkpointSystem != null)
            {
                checkpointSystem.OnCheckpointCleared -= HandleCheckpointCleared;
                checkpointSystem.OnRunCompleted -= HandleRunCompleted;
                checkpointSystem.OnRunResetToPeak -= HandleRunResetToPeak;
            }

            if (worldStreamer != null)
            {
                worldStreamer.OnChunkCountChanged -= HandleChunkCountChanged;
                worldStreamer.OnMapInitialized -= HandleMapInitialized;
            }

            eventsSubscribed = false;
        }

        private void Update()
        {
            bool airborne = trickSystem != null && trickSystem.IsAirborne;

            // Award continuous style combo points + career contract progress while holding a balanced Wheelie!
            var activeVeh = gearSwitcher != null ? gearSwitcher.ActiveVehicle : null;
            if (!airborne && activeVeh != null && activeVeh.IsWheelieActive)
            {
                CareerProgressionManager.Instance?.ReportWheelieTime(Time.deltaTime);
                wheelieAccum += 140f * Time.deltaTime;
                if (wheelieAccum >= 10f)
                {
                    int pts = Mathf.FloorToInt(wheelieAccum);
                    wheelieAccum -= pts;
                    pendingComboBasePoints += pts;
                    comboTimer = comboWindowDuration;
                }
            }

            // Damped elastic spring-pop feedback on combo & status callouts
            float ud = Time.unscaledDeltaTime;
            comboPopScale = Mathf.Lerp(comboPopScale, 1f, Mathf.Clamp01(ud * 12f));
            bannerPopScale = Mathf.Lerp(bannerPopScale, 1f, Mathf.Clamp01(ud * 11f));
            if (comboText != null) comboText.transform.localScale = Vector3.one * comboPopScale;
            if (statusBannerText != null) statusBannerText.transform.localScale = Vector3.one * bannerPopScale;

            if (pendingComboBasePoints > 0 && !airborne)
            {
                comboTimer -= Time.deltaTime;
                if (comboTimer <= 0f)
                {
                    BankPendingCombo(showBanner: true);
                }
            }

            if (comboTimerFillBar != null)
            {
                bool showFill = pendingComboBasePoints > 0;
                comboTimerFillBar.fillAmount = showFill
                    ? Mathf.Clamp01(comboTimer / Mathf.Max(comboWindowDuration, 0.1f))
                    : 0f;
            }

            if (statusBannerText != null && statusBannerTimer > 0f)
            {
                statusBannerTimer -= Time.unscaledDeltaTime;
                if (statusBannerTimer <= 0f)
                {
                    statusBannerText.text = string.Empty;
                }
                else if (statusBannerTimer < 0.45f)
                {
                    Color c = statusBannerText.color;
                    c.a = Mathf.Clamp01(statusBannerTimer / 0.45f);
                    statusBannerText.color = c;
                }
            }

            RefreshScoreLabels();
            RefreshModeTimerLabel();
        }

        private void RefreshScoreLabels()
        {
            if (scoreText != null)
            {
                scoreText.text = $"SCORE  {TotalRunScore:N0}";
            }

            if (comboText == null)
            {
                return;
            }

            if (trickSystem != null && trickSystem.IsAirborne)
            {
                int liveAirBase = CalculateTrickPoints(
                    trickSystem.CompletedFlips,
                    trickSystem.CompletedSpins,
                    trickSystem.AirTime);
                int previewBase = pendingComboBasePoints + liveAirBase;
                int previewMult = Mathf.Clamp(
                    currentComboMultiplier + (trickSystem.CompletedFlips + trickSystem.CompletedSpins > 0 ? 1 : 0),
                    1,
                    maxComboMultiplier);
                comboText.text = $"AIR COMBO  {previewBase:N0} × {previewMult}x";
                comboText.color = new Color(1.00f, 0.90f, 0.22f, 1f);
            }
            else if (pendingComboBasePoints > 0)
            {
                comboText.text = $"COMBO  {pendingComboBasePoints:N0} × {currentComboMultiplier}x";
                comboText.color = new Color(0.24f, 0.94f, 1.00f, 1f);
            }
            else
            {
                comboText.text = string.Empty;
            }
        }

        private void RefreshBestRunLabel()
        {
            if (bestRunText == null)
            {
                return;
            }

            MapId map = worldStreamer != null ? worldStreamer.ActiveMapId : GameSessionConfig.SelectedMap;
            GameMode mode = checkpointSystem != null ? checkpointSystem.ActiveMode : GameSessionConfig.SelectedMode;
            MapModeBestRecord rec = RunRecordManager.GetRecord(map, mode);

            if (mode == GameMode.TimeTrial)
            {
                bestRunText.text = $"BEST: {RunRecordManager.FormatTime(rec.bestTimeSeconds)}  |  HI: {rec.bestScore:N0}  |  MAX: {Mathf.Max(1, rec.bestCombo)}x";
            }
            else
            {
                bestRunText.text = $"BEST: {rec.bestScore:N0}  |  MAX COMBO: {Mathf.Max(1, rec.bestCombo)}x";
            }
        }

        private void RefreshModeTimerLabel()
        {
            if (modeTimerText == null || checkpointSystem == null)
            {
                return;
            }

            string modeName = GameSessionConfig.GetModeDisplayName(checkpointSystem.ActiveMode);
            string cp = $"CP {checkpointSystem.ClearedCount}/{checkpointSystem.TotalCheckpoints}";

            if (checkpointSystem.ActiveMode == GameMode.MassRush)
            {
                int rank = checkpointSystem.IsRunCompleted
                    ? checkpointSystem.LastMassRushRank
                    : (AIRivalRidersManager.Instance != null ? AIRivalRidersManager.Instance.GetPlayerRaceRank() : 1);
                if (checkpointSystem.IsRunCompleted)
                {
                    string medal = rank == 1 ? "GOLD PODIUM!" : (rank == 2 ? "SILVER!" : (rank == 3 ? "BRONZE!" : "FINISHED!"));
                    modeTimerText.text = $"FINISH!  POS {rank}/7  —  {medal}";
                }
                else
                {
                    modeTimerText.text = $"{modeName}  |  POS {rank}/7  |  {RunRecordManager.FormatTime(checkpointSystem.ElapsedTimeSeconds)}  |  {cp}";
                }
            }
            else if (checkpointSystem.ActiveMode == GameMode.TimeTrial)
            {
                modeTimerText.text = $"{modeName}  |  {RunRecordManager.FormatTime(checkpointSystem.ElapsedTimeSeconds)}  |  {cp}";
            }
            else
            {
                modeTimerText.text = $"{modeName}  |  {cp}";
            }
        }

        private void RefreshMapChunkLabel()
        {
            if (mapChunkText == null)
            {
                return;
            }

            if (worldStreamer != null)
            {
                int lvl = CareerProgressionManager.Instance != null ? CareerProgressionManager.Instance.CurrentLevel : 1;
                string rank = CareerProgressionManager.GetRankTitle(lvl);
                mapChunkText.text = $"{worldStreamer.ActiveMapDisplayName}  •  LVL {lvl} {rank}";
            }
            else
            {
                mapChunkText.text = "RIDERS MOBILE";
            }
        }

        private int CalculateTrickPoints(int flips, int spins, float airTime)
        {
            return Mathf.RoundToInt(airTime * airPointsPerSecond)
                   + flips * flipPointsValue
                   + spins * spinPointsValue;
        }

        private void HandleTrickLanded(int flips, int spins, float airTime, float boostBonus)
        {
            int gained = CalculateTrickPoints(flips, spins, airTime);
            pendingComboBasePoints += gained;

            int multIncrease = 1 + Mathf.Max(0, flips + spins - 1);
            currentComboMultiplier = Mathf.Clamp(currentComboMultiplier + multIncrease, 1, maxComboMultiplier);
            if (currentComboMultiplier > MaxComboThisRun)
            {
                MaxComboThisRun = currentComboMultiplier;
            }

            comboTimer = comboWindowDuration;
            comboPopScale = 1.32f;
        }

        private float wheelieAccum;

        private void HandleStyleBonus(string label, int points)
        {
            pendingComboBasePoints += points;
            currentComboMultiplier = Mathf.Clamp(currentComboMultiplier + 1, 1, maxComboMultiplier);
            if (currentComboMultiplier > MaxComboThisRun) MaxComboThisRun = currentComboMultiplier;
            comboTimer = comboWindowDuration;
            comboPopScale = 1.34f;
            ShowStatusBanner($"{label}! +{points}", new Color(1.00f, 0.72f, 0.16f, 1f), 1.65f);
        }

        private void HandleContractCompleted(string title, int xpReward)
        {
            RidersMobile.Audio.ProceduralAudioManager.Instance?.PlayContractCompletedSfx();
            ShowStatusBanner($"CONTRACT COMPLETE! {title}  +{xpReward} XP", new Color(1.00f, 0.86f, 0.18f, 1f), 2.8f);
            RefreshMapChunkLabel();
        }

        private void HandleLevelUp(int newLevel, string rankTitle)
        {
            ShowStatusBanner($"LEVEL UP! LVL {newLevel} — {rankTitle}", new Color(0.24f, 0.96f, 1.00f, 1f), 3.2f);
            RefreshMapChunkLabel();
        }

        private void HandleGearSwitched(GearType gear)
        {
            if (trickSystem != null && trickSystem.IsAirborne)
            {
                pendingComboBasePoints += midAirSwitchBonus;
                currentComboMultiplier = Mathf.Clamp(currentComboMultiplier + 1, 1, maxComboMultiplier);
                if (currentComboMultiplier > MaxComboThisRun)
                {
                    MaxComboThisRun = currentComboMultiplier;
                }
                comboTimer = comboWindowDuration;
                ShowStatusBanner($"MID-AIR SWITCH BONUS! +{midAirSwitchBonus}", new Color(0.75f, 0.42f, 1f, 1f), 1.3f);
            }
        }

        private void HandleCheckpointCleared(int index, int total, float splitTime)
        {
            if (pendingComboBasePoints > 0)
            {
                pendingComboBasePoints += checkpointBonus;
                comboTimer = comboWindowDuration;
            }
            else
            {
                TotalRunScore += checkpointBonus;
            }

            string msg = GameSessionConfig.SelectedMode == GameMode.TimeTrial
                ? $"CHECKPOINT {index + 1}/{total}  ({RunRecordManager.FormatTime(splitTime)})  +{checkpointBonus}"
                : $"CHECKPOINT {index + 1}/{total}  +{checkpointBonus}";
            ShowStatusBanner(msg, new Color(0.24f, 0.96f, 0.56f, 1f), 1.6f);
        }

        private void HandleWipeout(string reason)
        {
            if (pendingComboBasePoints > 0)
            {
                int lost = pendingComboBasePoints * currentComboMultiplier;
                pendingComboBasePoints = 0;
                currentComboMultiplier = 1;
                comboTimer = 0f;
                ShowStatusBanner($"COMBO LOST (-{lost:N0})", new Color(1f, 0.28f, 0.28f, 1f), 1.5f);
            }
        }

        private void HandleRunCompleted(float elapsedSeconds)
        {
            if (pendingComboBasePoints > 0)
            {
                BankPendingCombo(showBanner: false);
            }

            MapId map = worldStreamer != null ? worldStreamer.ActiveMapId : GameSessionConfig.SelectedMap;
            GameMode mode = checkpointSystem != null ? checkpointSystem.ActiveMode : GameSessionConfig.SelectedMode;

            RunRecordManager.SubmitCompletedRun(
                map,
                mode,
                TotalRunScore,
                MaxComboThisRun,
                elapsedSeconds,
                out bool newBestScore,
                out bool newBestTime);

            RefreshBestRunLabel();

            if (mode == GameMode.MassRush)
            {
                int r = checkpointSystem != null ? checkpointSystem.LastMassRushRank : 1;
                string medal = r == 1 ? "GOLD!" : (r == 2 ? "SILVER!" : (r == 3 ? "BRONZE!" : "DONE!"));
                ShowStatusBanner($"MASS RUSH POS {r}/7 — {medal}  {RunRecordManager.FormatTime(elapsedSeconds)}",
                    new Color(1f, 0.86f, 0.16f, 1f), 3.6f);
            }
            else if (mode == GameMode.TimeTrial)
            {
                string tag = newBestTime ? "NEW RECORD TIME!" : "RUN COMPLETE!";
                ShowStatusBanner($"{tag}  {RunRecordManager.FormatTime(elapsedSeconds)}  |  SCORE {TotalRunScore:N0}",
                    new Color(1f, 0.88f, 0.20f, 1f), 3.0f);
            }
            else
            {
                string tag = newBestScore ? "NEW BEST SCORE!" : "FINISH REACHED!";
                ShowStatusBanner($"{tag}  SCORE {TotalRunScore:N0}  |  KEEP ROAMING!",
                    new Color(0.28f, 1f, 0.55f, 1f), 3.0f);
            }
        }

        private void HandleRunResetToPeak()
        {
            if (GameSessionConfig.SelectedMode == GameMode.TimeTrial || GameSessionConfig.SelectedMode == GameMode.MassRush)
            {
                pendingComboBasePoints = 0;
                currentComboMultiplier = 1;
                comboTimer = 0f;
                TotalRunScore = 0;
                MaxComboThisRun = 1;
            }
            else if (pendingComboBasePoints > 0)
            {
                BankPendingCombo(showBanner: false);
            }

            RefreshBestRunLabel();
            RefreshScoreLabels();
            ShowStatusBanner("TELEPORTED TO PEAK!", new Color(0.24f, 0.88f, 1f, 1f), 1.4f);
        }

        private void HandleChunkCountChanged(int loaded, int total)
        {
            RefreshMapChunkLabel();
        }

        private void HandleMapInitialized(MapId mapId)
        {
            RefreshBestRunLabel();
            RefreshMapChunkLabel();
        }

        private void BankPendingCombo(bool showBanner)
        {
            int flowMult = (NearMissFlowController.Instance != null && NearMissFlowController.Instance.IsFlowStateActive) ? 2 : 1;
            int banked = pendingComboBasePoints * currentComboMultiplier * flowMult;
            TotalRunScore += banked;
            pendingComboBasePoints = 0;
            currentComboMultiplier = 1;
            comboTimer = 0f;

            CareerProgressionManager.Instance?.AddXP(Mathf.Clamp(banked / 18, 8, 450));

            MapId map = worldStreamer != null ? worldStreamer.ActiveMapId : GameSessionConfig.SelectedMap;
            GameMode mode = checkpointSystem != null ? checkpointSystem.ActiveMode : GameSessionConfig.SelectedMode;
            bool isNewBest = RunRecordManager.SubmitScoreAndCombo(map, mode, TotalRunScore, MaxComboThisRun);
            RefreshBestRunLabel();

            if (showBanner)
            {
                string flowTag = flowMult > 1 ? " (FLOW 2X)" : string.Empty;
                string msg = isNewBest
                    ? $"NEW BEST! +{banked:N0}{flowTag}"
                    : $"+{banked:N0} PTS BANKED{flowTag}";
                ShowStatusBanner(msg, isNewBest ? new Color(1f, 0.88f, 0.16f, 1f) : new Color(0.28f, 1f, 0.52f, 1f), 1.6f);
            }
        }

        private void OnTeleportPeakClicked()
        {
            if (checkpointSystem != null)
            {
                checkpointSystem.TeleportToPeak();
            }
            else if (worldStreamer != null)
            {
                worldStreamer.TeleportPlayerToPeak();
            }
            else if (trickSystem != null)
            {
                trickSystem.RespawnAtSummit();
            }
        }

        private void OnMainMenuClicked()
        {
            if (pendingComboBasePoints > 0)
            {
                BankPendingCombo(showBanner: false);
            }

            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            SceneManager.LoadScene("MainMenu", LoadSceneMode.Single);
        }

        private void ShowStatusBanner(string text, Color color, float duration)
        {
            if (statusBannerText == null)
            {
                return;
            }

            color.a = 1f;
            statusBannerText.text = text;
            statusBannerText.color = color;
            statusBannerTimer = duration;
            bannerPopScale = 1.24f;
        }
    }
}
