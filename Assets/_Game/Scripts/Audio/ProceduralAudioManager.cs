using RidersMobile.Player;
using RidersMobile.UI;
using RidersMobile.Vehicles;
using RidersMobile.World;
using UnityEngine;

namespace RidersMobile.Audio
{
    public class ProceduralAudioManager : MonoBehaviour
    {
        public static ProceduralAudioManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (FindFirstObjectByType<ProceduralAudioManager>() == null)
            {
                GameObject go = new GameObject("ProceduralAudioManager_Auto");
                go.AddComponent<ProceduralAudioManager>();
            }
        }

        private const string PrefMasterVolume = "RidersMobile_MasterVolume";
        private const string PrefAudioMuted = "RidersMobile_AudioMuted";
        private const int SampleRate = 44100;

        [Header("Scene References (Auto-Resolved if Empty)")]
        [SerializeField] private Rigidbody playerRb;
        [SerializeField] private GearSwitcher gearSwitcher;
        [SerializeField] private TrickSystem trickSystem;
        [SerializeField] private CheckpointSystem checkpointSystem;

        [Header("Optional CC0 1.0 Audio Clip Overrides (Legacy)")]
        [SerializeField] private AudioClip overrideAlpineWindClip;
        [SerializeField] private AudioClip overrideForestAmbienceClip;
        [SerializeField] private AudioClip overrideBirdChirp1;
        [SerializeField] private AudioClip overrideBirdChirp2;
        [SerializeField] private AudioClip overrideEngineStartSfx;
        [SerializeField] private AudioClip overrideBoostSfx;
        [SerializeField] private AudioClip overrideTireScreechClip;
        [SerializeField] private AudioClip overrideCrashSfx;
        [SerializeField] private AudioClip overrideGearWhooshSfx;
        [SerializeField] private AudioClip overrideCheckpointSfx;
        [SerializeField] private AudioClip overrideUiClickSfx;

        [Header("Real Field-Recorded CC0 / PD Audio Bank (v1.0.0)")]
        [SerializeField] private AudioClip winterWindLoop;
        [SerializeField] private AudioClip roaringWindLoop;
        [SerializeField] private AudioClip canyonBreezeLoop;
        [SerializeField] private AudioClip forestBirdsChorus;
        [SerializeField] private AudioClip binauralBirdsLoop;
        [SerializeField] private AudioClip creekWaterLoop;
        [SerializeField] private AudioClip forestRainLoop;
        [SerializeField] private AudioClip birdChirp1;
        [SerializeField] private AudioClip birdChirp2;
        [SerializeField] private AudioClip mountainCrowCall;
        [SerializeField] private AudioClip canyonCrickets;
        [SerializeField] private AudioClip distantThunder;
        [SerializeField] private AudioClip flareCrackleLoop;
        [SerializeField] private AudioClip engineIdleLoop;
        [SerializeField] private AudioClip engineHighRpmLoop;
        [SerializeField] private AudioClip engineRevUp;
        [SerializeField] private AudioClip mtbFreehubLoop;
        [SerializeField] private AudioClip tireSnowGravelLoop;
        [SerializeField] private AudioClip chainClatterSfx;
        [SerializeField] private AudioClip nearMissWhooshSfx;
        [SerializeField] private AudioClip landingImpactSfx;
        [SerializeField] private AudioClip crashHeavySfx;
        [SerializeField] private AudioClip mechLatchSfx;
        [SerializeField] private AudioClip uiClickSfx;
        [SerializeField] private AudioClip waterSplashSfx;

        public AudioClip CreekWaterClip => creekWaterLoop != null ? creekWaterLoop : clipNatureForestCreek;
        public AudioClip FlareCrackleClip => flareCrackleLoop;
        public AudioClip EngineHighRpmClip => engineHighRpmLoop != null ? engineHighRpmLoop : clipMotoEngine;

        public void SetRealFieldAudioClips(
            AudioClip winterWind, AudioClip roaringWind, AudioClip canyonBreeze,
            AudioClip birdsChorus, AudioClip binauralBirds, AudioClip creekWater, AudioClip forestRain,
            AudioClip chirp1, AudioClip chirp2, AudioClip crowCall, AudioClip crickets,
            AudioClip thunder, AudioClip flareCrackle,
            AudioClip engineIdle, AudioClip engineHigh, AudioClip revUp,
            AudioClip freehubLoop, AudioClip tireLoop, AudioClip chainClatter,
            AudioClip nearMissWhoosh, AudioClip landingImpact, AudioClip crashHeavy,
            AudioClip mechLatch, AudioClip uiClick, AudioClip waterSplash)
        {
            winterWindLoop = winterWind;
            roaringWindLoop = roaringWind;
            canyonBreezeLoop = canyonBreeze;
            forestBirdsChorus = birdsChorus;
            binauralBirdsLoop = binauralBirds;
            creekWaterLoop = creekWater;
            forestRainLoop = forestRain;
            birdChirp1 = chirp1;
            birdChirp2 = chirp2;
            mountainCrowCall = crowCall;
            canyonCrickets = crickets;
            distantThunder = thunder;
            flareCrackleLoop = flareCrackle;
            engineIdleLoop = engineIdle;
            engineHighRpmLoop = engineHigh;
            engineRevUp = revUp;
            mtbFreehubLoop = freehubLoop;
            tireSnowGravelLoop = tireLoop;
            chainClatterSfx = chainClatter;
            nearMissWhooshSfx = nearMissWhoosh;
            landingImpactSfx = landingImpact;
            crashHeavySfx = crashHeavy;
            mechLatchSfx = mechLatch;
            uiClickSfx = uiClick;
            waterSplashSfx = waterSplash;
        }

        public void SetCC0AudioOverrides(
            AudioClip alpineWind, AudioClip forestAmbience, AudioClip bird1, AudioClip bird2,
            AudioClip engineStart, AudioClip boost, AudioClip tireScreech,
            AudioClip crash, AudioClip gearWhoosh, AudioClip checkpoint, AudioClip uiClick)
        {
            overrideAlpineWindClip = alpineWind;
            overrideForestAmbienceClip = forestAmbience;
            overrideBirdChirp1 = bird1;
            overrideBirdChirp2 = bird2;
            overrideEngineStartSfx = engineStart;
            overrideBoostSfx = boost;
            overrideTireScreechClip = tireScreech;
            overrideCrashSfx = crash;
            overrideGearWhooshSfx = gearWhoosh;
            overrideCheckpointSfx = checkpoint;
            overrideUiClickSfx = uiClick;
        }

        [Header("Mixing")]
        [SerializeField] private float maxSpeedForAudio = 26f;

        public float MasterVolume { get; private set; } = 0.85f;
        public bool IsMuted { get; private set; }

        private AudioSource windSource;
        private AudioSource highWindSource;
        private AudioSource bikeSource;
        private AudioSource motoSource;
        private AudioSource motoHighRpmSource;
        private AudioSource tireRollSource;
        private AudioSource hoverSource;
        private AudioSource carveSource;
        private AudioSource natureSource;
        private AudioSource natureDetailSource;
        private AudioSource sfxSource;

        private AudioLowPassFilter windLpf;
        private AudioLowPassFilter highWindLpf;
        private AudioLowPassFilter motoLpf;
        private AudioLowPassFilter motoHighLpf;
        private AudioLowPassFilter carveLpf;

        private AudioClip clipWind;
        private AudioClip clipHighWind;
        private AudioClip clipBike;
        private AudioClip clipMotoEngine;
        private AudioClip clipMotoHigh;
        private AudioClip clipTireRoll;
        private AudioClip clipHover;
        private AudioClip clipCarveSkid;
        private AudioClip clipNatureForestCreek;
        private AudioClip clipNatureAlpineGust;
        private AudioClip clipNatureCanyonWind;
        private AudioClip clipBirdChirp;
        private AudioClip clipHawkCall;
        private AudioClip clipGearSwitch;
        private AudioClip clipCleanLanding;
        private AudioClip clipCheckpointDing;
        private AudioClip clipWipeout;
        private AudioClip clipUiClick;
        private AudioClip clipJumpHop;
        private AudioClip clipBoostSurge;
        private AudioClip clipSuspensionThud;

        private WorldStreamer worldStreamer;
        private DynamicWeatherController weatherController;
        private MapId currentBiome = MapId.AlpinePeaks;
        private bool eventsSubscribed;
        private bool wasBoosting;
        private bool wasGrounded = true;
        private float prevThrottleLoad;
        private float lastDecelClatterTime = -99f;
        private float nextThunderTime = 24f;
        private float peakFallSpeed;
        private float nextNatureCallTime = 4.5f;
        private float startRealtime;

        public void Configure(
            Rigidbody rb,
            GearSwitcher switcher,
            TrickSystem tricks,
            CheckpointSystem checkpoints)
        {
            UnsubscribeEvents();
            playerRb = rb;
            gearSwitcher = switcher;
            trickSystem = tricks;
            checkpointSystem = checkpoints;
            SubscribeEvents();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            startRealtime = Time.unscaledTime;

            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMasterVolume, 0.85f));
            IsMuted = PlayerPrefs.GetInt(PrefAudioMuted, 0) == 1;
            ApplyListenerVolume();

            ResolveReferences();
            EnsureClipsReady();
            CreateAudioSources();
        }

        private void OnEnable() => SubscribeEvents();

        private void Start()
        {
            ResolveReferences();
            SubscribeEvents();
            if (windSource != null && !windSource.isPlaying) windSource.Play();
            if (highWindSource != null && !highWindSource.isPlaying) highWindSource.Play();
            if (bikeSource != null && !bikeSource.isPlaying) bikeSource.Play();
            if (motoSource != null && !motoSource.isPlaying) motoSource.Play();
            if (motoHighRpmSource != null && !motoHighRpmSource.isPlaying) motoHighRpmSource.Play();
            if (tireRollSource != null && !tireRollSource.isPlaying) tireRollSource.Play();
            if (hoverSource != null && !hoverSource.isPlaying) hoverSource.Play();
            if (carveSource != null && !carveSource.isPlaying) carveSource.Play();
            ApplyBiomeNatureLoop(worldStreamer != null ? worldStreamer.ActiveMapId : GameSessionConfig.SelectedMap);
            nextNatureCallTime = Time.unscaledTime + Random.Range(2.8f, 5.5f);
            nextThunderTime = Time.unscaledTime + Random.Range(18f, 34f);
        }

        private void OnDisable() => UnsubscribeEvents();

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void ResolveReferences()
        {
            if (gearSwitcher == null) gearSwitcher = FindFirstObjectByType<GearSwitcher>();
            if (trickSystem == null) trickSystem = FindFirstObjectByType<TrickSystem>();
            if (checkpointSystem == null) checkpointSystem = FindFirstObjectByType<CheckpointSystem>();
            if (worldStreamer == null) worldStreamer = FindFirstObjectByType<WorldStreamer>();
            if (weatherController == null) weatherController = FindFirstObjectByType<DynamicWeatherController>();
            if (playerRb == null && gearSwitcher != null) playerRb = gearSwitcher.GetComponent<Rigidbody>();
        }

        private void SubscribeEvents()
        {
            if (eventsSubscribed) return;
            if (gearSwitcher != null) gearSwitcher.OnGearSwitched += HandleGearSwitched;
            if (trickSystem != null)
            {
                trickSystem.OnTrickLanded += HandleTrickLanded;
                trickSystem.OnWipeout += HandleWipeout;
            }
            if (checkpointSystem != null)
            {
                checkpointSystem.OnCheckpointCleared += HandleCheckpointCleared;
                checkpointSystem.OnRunCompleted += HandleRunCompleted;
            }
            if (worldStreamer != null) worldStreamer.OnMapInitialized += ApplyBiomeNatureLoop;
            eventsSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!eventsSubscribed) return;
            if (gearSwitcher != null) gearSwitcher.OnGearSwitched -= HandleGearSwitched;
            if (trickSystem != null)
            {
                trickSystem.OnTrickLanded -= HandleTrickLanded;
                trickSystem.OnWipeout -= HandleWipeout;
            }
            if (checkpointSystem != null)
            {
                checkpointSystem.OnCheckpointCleared -= HandleCheckpointCleared;
                checkpointSystem.OnRunCompleted -= HandleRunCompleted;
            }
            if (worldStreamer != null) worldStreamer.OnMapInitialized -= ApplyBiomeNatureLoop;
            eventsSubscribed = false;
        }

        private void EnsureClipsReady()
        {
            clipWind = winterWindLoop != null ? winterWindLoop : GenerateWindLoop(3.0f);
            clipHighWind = roaringWindLoop != null ? roaringWindLoop : clipWind;
            clipBike = mtbFreehubLoop != null ? mtbFreehubLoop : GenerateBikeTireAndFreehubLoop(2.0f);
            clipMotoEngine = engineIdleLoop != null ? engineIdleLoop : GenerateMotoEngineLoop(2.0f);
            clipMotoHigh = engineHighRpmLoop != null ? engineHighRpmLoop : clipMotoEngine;
            clipTireRoll = tireSnowGravelLoop != null ? tireSnowGravelLoop : GenerateCarveSkidLoop(1.8f);
            clipHover = GenerateHoverThrusterLoop(2.0f);
            clipCarveSkid = tireSnowGravelLoop != null ? tireSnowGravelLoop
                : (overrideTireScreechClip != null ? overrideTireScreechClip : GenerateCarveSkidLoop(1.8f));

            clipNatureForestCreek = forestBirdsChorus != null ? forestBirdsChorus
                : (binauralBirdsLoop != null ? binauralBirdsLoop
                : (overrideForestAmbienceClip != null ? overrideForestAmbienceClip : GenerateForestCreekLoop(3.5f)));
            clipNatureAlpineGust = winterWindLoop != null ? winterWindLoop
                : (overrideAlpineWindClip != null ? overrideAlpineWindClip : GenerateAlpineGustLoop(3.5f));
            clipNatureCanyonWind = canyonBreezeLoop != null ? canyonBreezeLoop : GenerateCanyonWindLoop(3.5f);
            clipBirdChirp = birdChirp1 != null ? birdChirp1
                : (overrideBirdChirp1 != null ? overrideBirdChirp1 : GenerateBirdChirpSfx(0.42f));
            clipHawkCall = mountainCrowCall != null ? mountainCrowCall : GenerateHawkCallSfx(0.85f);

            clipGearSwitch = nearMissWhooshSfx != null ? nearMissWhooshSfx
                : (overrideGearWhooshSfx != null ? overrideGearWhooshSfx : GenerateGearSwitchWhoosh(0.32f));
            clipCleanLanding = landingImpactSfx != null ? landingImpactSfx : GenerateCleanLandingChime(0.45f);
            clipCheckpointDing = overrideCheckpointSfx != null ? overrideCheckpointSfx : GenerateCheckpointDing(0.38f);
            clipWipeout = crashHeavySfx != null ? crashHeavySfx
                : (overrideCrashSfx != null ? overrideCrashSfx : GenerateWipeoutCrash(0.55f));
            clipUiClick = uiClickSfx != null ? uiClickSfx
                : (overrideUiClickSfx != null ? overrideUiClickSfx : GenerateUiClick(0.06f));
            clipJumpHop = mechLatchSfx != null ? mechLatchSfx : GenerateJumpHopSfx(0.24f);
            clipBoostSurge = engineRevUp != null ? engineRevUp
                : (overrideBoostSfx != null ? overrideBoostSfx : GenerateBoostSurgeSfx(0.40f));
            clipSuspensionThud = landingImpactSfx != null ? landingImpactSfx : GenerateSuspensionThudSfx(0.20f);
        }

        private void CreateAudioSources()
        {
            windSource = CreateChildSource("WindLoopSource", clipWind, loop: true, volume: 0.05f, addLpf: true, out windLpf);
            highWindSource = CreateChildSource("HighWindLoopSource", clipHighWind, loop: true, volume: 0f, addLpf: true, out highWindLpf);
            bikeSource = CreateChildSource("BikeLoopSource", clipBike, loop: true, volume: 0f);
            motoSource = CreateChildSource("MotoEngineSource", clipMotoEngine, loop: true, volume: 0f, addLpf: true, out motoLpf);
            motoHighRpmSource = CreateChildSource("MotoHighRpmSource", clipMotoHigh, loop: true, volume: 0f, addLpf: true, out motoHighLpf);
            tireRollSource = CreateChildSource("TireRollSource", clipTireRoll, loop: true, volume: 0f);
            hoverSource = CreateChildSource("HoverLoopSource", clipHover, loop: true, volume: 0f);
            carveSource = CreateChildSource("CarveSkidSource", clipCarveSkid, loop: true, volume: 0f, addLpf: true, out carveLpf);
            natureSource = CreateChildSource("NatureAmbienceSource", clipNatureAlpineGust, loop: true, volume: 0.16f);
            natureDetailSource = CreateChildSource("NatureDetailSource", creekWaterLoop, loop: true, volume: 0f);
            sfxSource = CreateChildSource("OneShotSfxSource", null, loop: false, volume: 1f);
        }

        private AudioSource CreateChildSource(string childName, AudioClip clip, bool loop, float volume)
        {
            return CreateChildSource(childName, clip, loop, volume, addLpf: false, out _);
        }

        private AudioSource CreateChildSource(string childName, AudioClip clip, bool loop, float volume, bool addLpf, out AudioLowPassFilter lpf)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = volume;
            if (addLpf)
            {
                lpf = go.AddComponent<AudioLowPassFilter>();
                lpf.cutoffFrequency = 21500f;
                lpf.lowpassResonanceQ = 1.0f;
            }
            else
            {
                lpf = null;
            }
            return src;
        }

        public void ApplyBiomeNatureLoop(MapId mapId)
        {
            currentBiome = mapId;
            if (natureSource != null)
            {
                AudioClip target = mapId == MapId.PineValley
                    ? clipNatureForestCreek
                    : (mapId == MapId.RedCanyon ? clipNatureCanyonWind : clipNatureAlpineGust);
                if (natureSource.clip != target && target != null)
                {
                    natureSource.clip = target;
                    natureSource.Play();
                }
            }

            if (natureDetailSource != null)
            {
                AudioClip detail = mapId == MapId.PineValley
                    ? (creekWaterLoop != null ? creekWaterLoop : forestRainLoop)
                    : (mapId == MapId.RedCanyon ? canyonCrickets : forestRainLoop);
                if (natureDetailSource.clip != detail && detail != null)
                {
                    natureDetailSource.clip = detail;
                    natureDetailSource.Play();
                }
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // Subtle real outdoor bird/crow calls in both Main Menu and gameplay when unpaused
            if (Time.timeScale > 0.01f && Time.unscaledTime >= nextNatureCallTime)
            {
                nextNatureCallTime = Time.unscaledTime + Random.Range(4.0f, 8.8f);
                float pan = Random.Range(-0.75f, 0.75f);
                if (currentBiome == MapId.PineValley && clipBirdChirp != null)
                {
                    AudioClip chirp = (birdChirp2 != null && Random.value > 0.5f) ? birdChirp2 : clipBirdChirp;
                    PlayOneShotPanned(chirp, Random.Range(0.20f, 0.34f), Random.Range(0.94f, 1.12f), pan);
                }
                else if (clipHawkCall != null)
                {
                    PlayOneShotPanned(clipHawkCall, Random.Range(0.10f, 0.20f), Random.Range(0.88f, 1.10f), pan);
                }
            }

            // Distant real recorded thunder during wet alpine squalls
            float wetness = weatherController != null ? weatherController.CurrentWetness : 0.06f;
            if (Time.timeScale > 0.01f && wetness > 0.24f && distantThunder != null && Time.unscaledTime >= nextThunderTime)
            {
                nextThunderTime = Time.unscaledTime + Random.Range(16f, 30f);
                PlayOneShotPanned(distantThunder, Random.Range(0.16f, 0.28f), Random.Range(0.88f, 1.04f), Random.Range(-0.6f, 0.6f));
            }

            if (playerRb == null)
            {
                if (natureSource != null) natureSource.volume = Mathf.Lerp(natureSource.volume, 0.26f, dt * 3f);
                if (natureDetailSource != null) natureDetailSource.volume = Mathf.Lerp(natureDetailSource.volume, currentBiome == MapId.PineValley ? 0.14f : 0.08f, dt * 3f);
                if (windSource != null) windSource.volume = Mathf.Lerp(windSource.volume, 0.05f, dt * 4f);
                if (highWindSource != null) highWindSource.volume = Mathf.Lerp(highWindSource.volume, 0f, dt * 6f);
                if (bikeSource != null) bikeSource.volume = Mathf.Lerp(bikeSource.volume, 0f, dt * 8f);
                if (motoSource != null) motoSource.volume = Mathf.Lerp(motoSource.volume, 0f, dt * 8f);
                if (motoHighRpmSource != null) motoHighRpmSource.volume = Mathf.Lerp(motoHighRpmSource.volume, 0f, dt * 8f);
                if (tireRollSource != null) tireRollSource.volume = Mathf.Lerp(tireRollSource.volume, 0f, dt * 8f);
                if (hoverSource != null) hoverSource.volume = Mathf.Lerp(hoverSource.volume, 0f, dt * 8f);
                if (carveSource != null) carveSource.volume = Mathf.Lerp(carveSource.volume, 0f, dt * 8f);
                return;
            }

            if (Time.timeScale <= 0.01f)
            {
                if (windSource != null) windSource.volume = Mathf.Lerp(windSource.volume, 0f, dt * 10f);
                if (highWindSource != null) highWindSource.volume = Mathf.Lerp(highWindSource.volume, 0f, dt * 10f);
                if (bikeSource != null) bikeSource.volume = Mathf.Lerp(bikeSource.volume, 0f, dt * 10f);
                if (motoSource != null) motoSource.volume = Mathf.Lerp(motoSource.volume, 0f, dt * 10f);
                if (motoHighRpmSource != null) motoHighRpmSource.volume = Mathf.Lerp(motoHighRpmSource.volume, 0f, dt * 10f);
                if (tireRollSource != null) tireRollSource.volume = Mathf.Lerp(tireRollSource.volume, 0f, dt * 10f);
                if (hoverSource != null) hoverSource.volume = Mathf.Lerp(hoverSource.volume, 0f, dt * 10f);
                if (carveSource != null) carveSource.volume = Mathf.Lerp(carveSource.volume, 0f, dt * 10f);
                if (natureSource != null) natureSource.volume = Mathf.Lerp(natureSource.volume, 0f, dt * 10f);
                if (natureDetailSource != null) natureDetailSource.volume = Mathf.Lerp(natureDetailSource.volume, 0f, dt * 10f);
                return;
            }

            // GoPro helmet visor & 0.10x slow-mo acoustic low-pass muffling
            bool gopro = ActionCamera.Instance != null && ActionCamera.Instance.IsFirstPersonGoPro;
            float targetCutoff = Time.timeScale < 0.45f ? 1350f : (gopro ? 3600f : 21500f);
            UpdateLpf(windLpf, targetCutoff, dt);
            UpdateLpf(highWindLpf, targetCutoff, dt);
            UpdateLpf(motoLpf, targetCutoff, dt);
            UpdateLpf(motoHighLpf, targetCutoff, dt);
            UpdateLpf(carveLpf, targetCutoff, dt);

            // Slow-mo time-warp audio pitch filter during radial wheel / crash tumble!
            float slowMoPitch = Mathf.Lerp(0.46f, 1.0f, Mathf.Clamp01(Time.timeScale));

            float speed = playerRb.linearVelocity.magnitude;
            float speedT = Mathf.Clamp01(speed / Mathf.Max(maxSpeedForAudio, 1f));

            GearType currentGear = gearSwitcher != null ? gearSwitcher.CurrentGear : GearType.DirtMoto;
            ArcadeVehicleBase vehicle = gearSwitcher != null ? gearSwitcher.ActiveVehicle : null;
            bool isGrounded = vehicle != null && vehicle.IsGrounded;
            MobileInputManager input = MobileInputManager.Instance;
            bool isBoosting = input != null && input.BoostHeld;
            bool isBraking = input != null && input.BrakeHeld;
            float steerAbs = input != null ? Mathf.Abs(input.MoveInput.x) : 0f;
            float throttleLoad = (input != null && input.MoveInput.y > 0.1f) ? input.MoveInput.y : 0f;
            if (isBoosting) throttleLoad = 1.15f;

            // One-shot Jump & Boost foley
            if (input != null && input.JumpPressedThisFrame && isGrounded)
            {
                PlayOneShot(clipJumpHop, 0.56f);
            }
            if (isBoosting && !wasBoosting)
            {
                PlayOneShot(clipBoostSurge, 0.52f);
            }
            wasBoosting = isBoosting;

            // Natural suspension landing thud + water/snow splash accent on big landings
            if (!isGrounded)
            {
                peakFallSpeed = Mathf.Max(peakFallSpeed, -playerRb.linearVelocity.y);
            }
            else if (!wasGrounded && peakFallSpeed > 3.2f)
            {
                float vol = Mathf.Clamp01(peakFallSpeed / 14f) * 0.72f;
                PlayOneShot(clipSuspensionThud, vol);
                if (currentBiome == MapId.PineValley && wetness > 0.18f && waterSplashSfx != null)
                {
                    PlayOneShot(waterSplashSfx, vol * 0.35f);
                }
                peakFallSpeed = 0f;
            }
            wasGrounded = isGrounded;

            // Nature beds (layered forest birds + creek/rain + alpine gusts)
            if (natureSource != null)
            {
                float natVol = Mathf.Lerp(0.28f, 0.13f, speedT);
                natureSource.volume = Mathf.Lerp(natureSource.volume, natVol, dt * 3f);
            }
            if (natureDetailSource != null)
            {
                bool useRain = currentBiome == MapId.AlpinePeaks ? (wetness > 0.2f)
                             : (currentBiome == MapId.PineValley ? (wetness > 0.22f && forestRainLoop != null) : false);
                if (currentBiome == MapId.PineValley)
                {
                    AudioClip desired = useRain ? forestRainLoop : (creekWaterLoop != null ? creekWaterLoop : forestRainLoop);
                    if (desired != null && natureDetailSource.clip != desired) { natureDetailSource.clip = desired; natureDetailSource.Play(); }
                }
                float detailVol = currentBiome == MapId.PineValley
                    ? Mathf.Lerp(0.18f, 0.08f, speedT)
                    : (currentBiome == MapId.RedCanyon ? Mathf.Lerp(0.11f, 0.04f, speedT) : (wetness > 0.2f ? wetness * 0.35f : 0f));
                natureDetailSource.volume = Mathf.Lerp(natureDetailSource.volume, detailVol, dt * 3f);
            }

            // Dual-layer real outdoor wind rush
            if (windSource != null)
            {
                float targetWindVol = Mathf.Lerp(0.05f, 0.42f, speedT) * (isGrounded ? 1.0f : 1.24f) * (gopro ? 1.15f : 1.0f);
                float targetWindPitch = (Mathf.Lerp(0.84f, 1.32f, speedT) + (isGrounded ? 0f : 0.10f)) * slowMoPitch * (gopro ? 0.88f : 1.0f);
                windSource.volume = Mathf.Lerp(windSource.volume, Mathf.Clamp01(targetWindVol), dt * 6f);
                windSource.pitch = Mathf.Lerp(windSource.pitch, targetWindPitch, dt * 6f);
            }
            if (highWindSource != null)
            {
                float hwT = Mathf.Clamp01((speed - 14f) / 14f);
                float targetHwVol = (hwT * 0.46f + (isGrounded ? 0f : 0.12f)) * (gopro ? 1.12f : 1.0f);
                highWindSource.volume = Mathf.Lerp(highWindSource.volume, Mathf.Clamp01(targetHwVol), dt * 6f);
                highWindSource.pitch = Mathf.Lerp(highWindSource.pitch, Mathf.Lerp(0.92f, 1.34f, speedT) * slowMoPitch, dt * 6f);
            }

            // Crisp MTB freehub ratchet clicks (louder when coasting off-pedal!)
            if (bikeSource != null)
            {
                bool activeBike = currentGear == GearType.MountainBike && isGrounded && speed > 0.9f;
                bool coasting = throttleLoad < 0.1f;
                float targetBikeVol = activeBike ? Mathf.Lerp(0.08f, coasting ? 0.38f : 0.18f, speedT) : 0f;
                float targetBikePitch = Mathf.Lerp(0.75f, 1.55f, speedT) * slowMoPitch;
                bikeSource.volume = Mathf.Lerp(bikeSource.volume, targetBikeVol, dt * 10f);
                bikeSource.pitch = Mathf.Lerp(bikeSource.pitch, targetBikePitch, dt * 8f);
            }

            // Dual-Layer Real Combustion Engine Crossfade (Low-RPM idle <-> High-RPM roar)
            bool activeMotor = currentGear == GearType.DirtMoto || currentGear == GearType.TrailATV;
            float rpmBlend = Mathf.Clamp01(speedT * 0.65f + throttleLoad * 0.45f);
            if (motoSource != null)
            {
                float baseVol = currentGear == GearType.TrailATV ? 0.24f : 0.26f;
                float targetIdleVol = activeMotor ? baseVol * Mathf.Lerp(1.0f, 0.32f, rpmBlend) : 0f;
                float idlePitch = Mathf.Lerp(currentGear == GearType.TrailATV ? 0.72f : 0.78f, 1.18f, rpmBlend) * slowMoPitch;
                motoSource.volume = Mathf.Lerp(motoSource.volume, targetIdleVol, dt * 10f);
                motoSource.pitch = Mathf.Lerp(motoSource.pitch, idlePitch, dt * 9f);
            }
            if (motoHighRpmSource != null)
            {
                float highGain = currentGear == GearType.TrailATV ? 0.34f : 0.42f;
                float targetHighVol = activeMotor ? highGain * Mathf.SmoothStep(0f, 1f, rpmBlend) : 0f;
                float highPitch = Mathf.Lerp(currentGear == GearType.TrailATV ? 0.78f : 0.84f, 1.44f, rpmBlend) * slowMoPitch;
                motoHighRpmSource.volume = Mathf.Lerp(motoHighRpmSource.volume, targetHighVol, dt * 9f);
                motoHighRpmSource.pitch = Mathf.Lerp(motoHighRpmSource.pitch, highPitch, dt * 9f);
            }

            // Subtle chain clatter when lifting off throttle at high speed on Moto/Bike
            if ((activeMotor || currentGear == GearType.MountainBike) && isGrounded &&
                speed > 12f && prevThrottleLoad > 0.55f && throttleLoad < 0.05f &&
                chainClatterSfx != null && Time.unscaledTime - lastDecelClatterTime > 2.2f)
            {
                lastDecelClatterTime = Time.unscaledTime;
                PlayOneShot(chainClatterSfx, 0.22f);
            }
            prevThrottleLoad = throttleLoad;

            // Continuous grounded tire rolling crunch on snow/gravel/dirt (for ALL wheeled vehicles!)
            bool wheeled = currentGear != GearType.Hoverboard;
            if (tireRollSource != null)
            {
                float targetRollVol = (wheeled && isGrounded && speed > 1.2f) ? Mathf.Lerp(0.05f, 0.26f, speedT) : 0f;
                tireRollSource.volume = Mathf.Lerp(tireRollSource.volume, targetRollVol, dt * 9f);
                tireRollSource.pitch = Mathf.Lerp(0.78f, 1.32f, speedT) * slowMoPitch;
            }

            // Hard tire carving / brake skid granular crunch loop
            if (carveSource != null)
            {
                float carveAmount = wheeled && isGrounded && speed > 2.5f
                    ? Mathf.Clamp01((isBraking ? 0.92f : 0f) + Mathf.Max(0f, steerAbs - 0.30f) * 1.15f) * speedT
                    : 0f;
                carveSource.volume = Mathf.Lerp(carveSource.volume, carveAmount * 0.50f, dt * 12f);
                carveSource.pitch = Mathf.Lerp(0.86f, 1.32f, speedT) * slowMoPitch;
            }

            // Hoverboard dual-sine thruster synth
            if (hoverSource != null)
            {
                bool activeHover = currentGear == GearType.Hoverboard;
                float targetHoverVol = activeHover ? (isBoosting ? 0.42f : Mathf.Lerp(0.14f, 0.30f, speedT)) : 0f;
                float targetHoverPitch = (Mathf.Lerp(0.85f, 1.38f, speedT) + (isBoosting ? 0.28f : 0f)) * slowMoPitch;
                hoverSource.volume = Mathf.Lerp(hoverSource.volume, targetHoverVol, dt * 10f);
                hoverSource.pitch = Mathf.Lerp(hoverSource.pitch, targetHoverPitch, dt * 9f);
            }
        }

        private void HandleGearSwitched(GearType gear)
        {
            if (Time.unscaledTime - startRealtime < 0.35f) return;
            PlayOneShot(clipGearSwitch, 0.72f);
            if ((gear == GearType.DirtMoto || gear == GearType.TrailATV) && overrideEngineStartSfx != null)
            {
                PlayOneShot(overrideEngineStartSfx, 0.55f);
            }
        }

        private void HandleTrickLanded(int flips, int spins, float airTime, float boostBonus) => PlayOneShot(clipCleanLanding, 0.75f);
        private void HandleWipeout(string reason) => PlayOneShot(clipWipeout, 0.85f);
        private void HandleCheckpointCleared(int index, int total, float splitTime) => PlayOneShot(clipCheckpointDing, 0.72f);
        private void HandleRunCompleted(float elapsedSeconds) => PlayOneShot(clipCheckpointDing, 0.92f);
        public void PlayUiClick() => PlayOneShot(clipUiClick, 0.42f);

        public void PlayNearMissWhoosh(float stereoPan = 0f)
        {
            AudioClip c = nearMissWhooshSfx != null ? nearMissWhooshSfx : clipGearSwitch;
            PlayOneShotPanned(c, 0.78f, Random.Range(0.94f, 1.14f), stereoPan);
        }

        public void PlayFlareGateSfx()
        {
            PlayNearMissWhoosh(0f);
            PlayOneShot(clipCheckpointDing, 0.85f);
        }

        public void PlayContractCompletedSfx()
        {
            PlayOneShot(clipCheckpointDing, 0.95f);
        }

        private static void UpdateLpf(AudioLowPassFilter lpf, float targetHz, float dt)
        {
            if (lpf != null)
            {
                lpf.cutoffFrequency = Mathf.Lerp(lpf.cutoffFrequency, targetHz, Mathf.Clamp01(dt * 8f));
            }
        }

        private void PlayOneShot(AudioClip clip, float volume)
        {
            if (sfxSource != null && clip != null) sfxSource.PlayOneShot(clip, volume);
        }

        private void PlayOneShotPanned(AudioClip clip, float volume, float pitch, float pan)
        {
            if (sfxSource == null || clip == null) return;
            sfxSource.pitch = pitch;
            sfxSource.panStereo = Mathf.Clamp(pan, -1f, 1f);
            sfxSource.PlayOneShot(clip, volume);
            sfxSource.pitch = 1f;
            sfxSource.panStereo = 0f;
        }

        public void SetMasterVolume(float volume)
        {
            MasterVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(PrefMasterVolume, MasterVolume);
            PlayerPrefs.Save();
            ApplyListenerVolume();
        }

        public void SetMuted(bool muted)
        {
            IsMuted = muted;
            PlayerPrefs.SetInt(PrefAudioMuted, muted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyListenerVolume();
        }

        public void ToggleMute() => SetMuted(!IsMuted);
        private void ApplyListenerVolume() => AudioListener.volume = IsMuted ? 0f : MasterVolume;

        // ---------------- Procedural Synthesizers ----------------

        private static AudioClip GenerateWindLoop(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] raw = new float[samples];
            System.Random rng = new System.Random(101);
            float b0 = 0f, b1 = 0f, b2 = 0f, lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                b0 = 0.99765f * b0 + white * 0.0990460f;
                b1 = 0.96300f * b1 + white * 0.2965164f;
                b2 = 0.57000f * b2 + white * 1.0526913f;
                float pink = (b0 + b1 + b2 + white * 0.1848f) * 0.11f;
                float t = i / (float)SampleRate;
                float cutoff = 0.08f + 0.06f * Mathf.Sin(2f * Mathf.PI * t / durationSeconds * 2f);
                lp += cutoff * (pink - lp);
                raw[i] = Mathf.Clamp(lp * 2.2f, -0.95f, 0.95f);
            }
            ApplyLoopCrossfade(raw, SampleRate / 5);
            return CreateClip("Proc_WindLoop", raw);
        }

        private static AudioClip GenerateForestCreekLoop(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            System.Random rng = new System.Random(511);
            float lp = 0f, bp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.055f * (white - lp);
                float breeze = lp * (0.55f + 0.35f * Mathf.Sin(2f * Mathf.PI * t / durationSeconds));
                // Babbling water droplets/creek shimmer
                float mod = 0.14f + 0.10f * Mathf.Sin(2f * Mathf.PI * 5.2f * t) * Mathf.Sin(2f * Mathf.PI * 1.3f * t);
                bp += mod * ((white - lp) - bp);
                data[i] = Mathf.Clamp(breeze * 0.85f + bp * 0.55f, -0.95f, 0.95f);
            }
            ApplyLoopCrossfade(data, SampleRate / 4);
            return CreateClip("Proc_ForestCreek", data);
        }

        private static AudioClip GenerateAlpineGustLoop(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            System.Random rng = new System.Random(612);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float gust = 0.45f + 0.45f * Mathf.Sin(2f * Mathf.PI * t / durationSeconds);
                lp += (0.03f + 0.04f * gust) * (white - lp);
                float iceShimmer = Mathf.Sin(2f * Mathf.PI * 1760f * t) * 0.012f * gust;
                data[i] = Mathf.Clamp(lp * 1.85f * gust + iceShimmer, -0.95f, 0.95f);
            }
            ApplyLoopCrossfade(data, SampleRate / 4);
            return CreateClip("Proc_AlpineGust", data);
        }

        private static AudioClip GenerateCanyonWindLoop(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            System.Random rng = new System.Random(713);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hollow = Mathf.Sin(2f * Mathf.PI * 185f * t) * 0.035f;
                float swell = 0.55f + 0.35f * Mathf.Sin(2f * Mathf.PI * t / durationSeconds);
                lp += 0.042f * (white - lp);
                data[i] = Mathf.Clamp(lp * 1.55f * swell + hollow * swell, -0.95f, 0.95f);
            }
            ApplyLoopCrossfade(data, SampleRate / 4);
            return CreateClip("Proc_CanyonWind", data);
        }

        private static AudioClip GenerateBirdChirpSfx(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float u = i / (float)samples;
                float env = u < 0.42f
                    ? Mathf.Sin((u / 0.42f) * Mathf.PI)
                    : (u > 0.50f ? Mathf.Sin(((u - 0.50f) / 0.50f) * Mathf.PI) * 0.85f : 0f);
                float freq = u < 0.42f
                    ? Mathf.Lerp(2100f, 3450f, u / 0.42f)
                    : Mathf.Lerp(3200f, 2450f, (u - 0.50f) / 0.50f);
                phase += 2f * Mathf.PI * freq / SampleRate;
                data[i] = Mathf.Sin(phase) * env * 0.42f;
            }
            return CreateClip("Proc_BirdChirp", data);
        }

        private static AudioClip GenerateHawkCallSfx(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float u = i / (float)samples;
                float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-u * 1.4f);
                float freq = Mathf.Lerp(2650f, 1550f, u) + Mathf.Sin(u * 28f) * 35f;
                phase += 2f * Mathf.PI * freq / SampleRate;
                data[i] = (Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 2f) * 0.18f) * env * 0.35f;
            }
            return CreateClip("Proc_HawkCall", data);
        }

        private static AudioClip GenerateCarveSkidLoop(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            System.Random rng = new System.Random(818);
            float lp = 0f, prev = 0f;
            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.24f * (white - lp);
                float hp = lp - prev * 0.75f;
                prev = lp;
                data[i] = Mathf.Clamp(hp * 1.4f, -0.95f, 0.95f);
            }
            ApplyLoopCrossfade(data, SampleRate / 8);
            return CreateClip("Proc_CarveSkid", data);
        }

        private static AudioClip GenerateBikeTireAndFreehubLoop(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            System.Random rng = new System.Random(202);
            float lp = 0f;
            int clickPeriod = SampleRate / 24;
            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.045f * (white - lp);
                int localClick = i % clickPeriod;
                float click = Mathf.Sin(2f * Mathf.PI * 2450f * (localClick / (float)SampleRate)) * Mathf.Exp(-localClick / 16f) * 0.22f;
                data[i] = Mathf.Clamp(lp * 1.45f + click, -0.95f, 0.95f);
            }
            ApplyLoopCrossfade(data, SampleRate / 10);
            return CreateClip("Proc_BikeLoop", data);
        }

        private static AudioClip GenerateHoverThrusterLoop(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float sub = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.35f;
                float sineA = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.24f;
                float sineB = Mathf.Sin(2f * Mathf.PI * 111.5f * t) * 0.22f;
                float shimmer = Mathf.Sin(2f * Mathf.PI * 220f * t + 0.45f * Mathf.Sin(2f * Mathf.PI * 2.5f * t)) * 0.14f;
                data[i] = Mathf.Clamp(sub + sineA + sineB + shimmer, -0.95f, 0.95f);
            }
            return CreateClip("Proc_HoverLoop", data);
        }

        private static AudioClip GenerateJumpHopSfx(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float u = i / (float)samples;
                float freq = Mathf.Lerp(95f, 235f, u);
                phase += 2f * Mathf.PI * freq / SampleRate;
                data[i] = Mathf.Clamp(Mathf.Sin(phase) * Mathf.Exp(-t * 14f) * 0.58f, -0.95f, 0.95f);
            }
            return CreateClip("Proc_JumpHop", data);
        }

        private static AudioClip GenerateBoostSurgeSfx(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            System.Random rng = new System.Random(909);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float u = i / (float)samples;
                float env = Mathf.Sin(u * Mathf.PI);
                phase += 2f * Mathf.PI * Mathf.Lerp(80f, 310f, u) / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += Mathf.Lerp(0.06f, 0.30f, u) * (white - lp);
                data[i] = Mathf.Clamp((Mathf.Sin(phase) * 0.45f + lp * 0.85f) * env, -0.95f, 0.95f);
            }
            return CreateClip("Proc_BoostSurge", data);
        }

        private static AudioClip GenerateSuspensionThudSfx(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float u = i / (float)samples;
                phase += 2f * Mathf.PI * Mathf.Lerp(115f, 44f, u) / SampleRate;
                data[i] = Mathf.Clamp(Mathf.Sin(phase) * Mathf.Exp(-t * 18f) * 0.72f, -0.95f, 0.95f);
            }
            return CreateClip("Proc_SuspensionThud", data);
        }

        private static AudioClip GenerateGearSwitchWhoosh(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            System.Random rng = new System.Random(303);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float u = i / (float)samples;
                float env = Mathf.Sin(u * Mathf.PI);
                float freq = u < 0.45f ? Mathf.Lerp(280f, 920f, u / 0.45f) : Mathf.Lerp(920f, 460f, (u - 0.45f) / 0.55f);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += Mathf.Lerp(0.08f, 0.42f, env) * (white - lp);
                data[i] = Mathf.Clamp((Mathf.Sin(phase) * 0.35f + lp * 0.9f) * env, -0.95f, 0.95f);
            }
            return CreateClip("Proc_GearSwitchWhoosh", data);
        }

        private static AudioClip GenerateCleanLandingChime(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            float thumpPhase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                thumpPhase += 2f * Mathf.PI * Mathf.Lerp(135f, 42f, Mathf.Clamp01((i / (float)samples) * 3.5f)) / SampleRate;
                float thump = Mathf.Sin(thumpPhase) * Mathf.Exp(-t * 14f) * 0.65f;
                float chime = (t < 0.25f ? Mathf.Sin(2f * Mathf.PI * 587.33f * t) * Mathf.Exp(-t * 9f) * 0.28f : 0f)
                            + (t >= 0.08f ? Mathf.Sin(2f * Mathf.PI * 880f * (t - 0.08f)) * Mathf.Exp(-(t - 0.08f) * 7f) * 0.30f : 0f);
                data[i] = Mathf.Clamp(thump + chime, -0.95f, 0.95f);
            }
            return CreateClip("Proc_CleanLanding", data);
        }

        private static AudioClip GenerateCheckpointDing(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float tone = Mathf.Sin(2f * Mathf.PI * 1046.5f * t) * 0.40f
                           + Mathf.Sin(2f * Mathf.PI * 1568.0f * t) * 0.24f
                           + Mathf.Sin(2f * Mathf.PI * 2093.0f * t) * 0.14f;
                data[i] = Mathf.Clamp(tone * Mathf.Exp(-t * 7.5f), -0.95f, 0.95f);
            }
            return CreateClip("Proc_CheckpointDing", data);
        }

        private static AudioClip GenerateWipeoutCrash(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            System.Random rng = new System.Random(404);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                phase += 2f * Mathf.PI * Mathf.Lerp(110f, 32f, i / (float)samples) / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.24f * (white - lp);
                data[i] = Mathf.Clamp(Mathf.Sin(phase) * Mathf.Exp(-t * 8f) * 0.72f + lp * Mathf.Exp(-t * 5.2f) * 0.88f, -0.95f, 0.95f);
            }
            return CreateClip("Proc_WipeoutCrash", data);
        }

        private static AudioClip GenerateUiClick(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                data[i] = Mathf.Sin(2f * Mathf.PI * 1280f * t) * Mathf.Exp(-t * 68f) * 0.45f;
            }
            return CreateClip("Proc_UiClick", data);
        }

        private static AudioClip GenerateMotoEngineLoop(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            System.Random rng = new System.Random(712);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                phase += 2f * Mathf.PI * 36f / SampleRate; // Idle 4-stroke thump (~2160 RPM fundamental/2)
                float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(phase), 3.0f);
                float exhaustBark = Mathf.Sin(phase * 2.0f) * 0.28f + Mathf.Sin(phase * 3.0f) * 0.16f + pulse * 0.48f;
                float grit = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.22f * (grit - lp);
                data[i] = Mathf.Clamp((exhaustBark * 0.65f + lp * 0.45f * pulse) * (0.88f + 0.12f * Mathf.Sin(t * 2f * Mathf.PI * 1.5f)), -0.95f, 0.95f);
            }
            ApplyLoopCrossfade(data, SampleRate / 12);
            return CreateClip("Proc_MotoEngine", data);
        }

        private static void ApplyLoopCrossfade(float[] data, int fadeSamples)
        {
            int n = data.Length;
            fadeSamples = Mathf.Clamp(fadeSamples, 1, n / 4);
            for (int i = 0; i < fadeSamples; i++)
            {
                float t = i / (float)fadeSamples;
                int tailIdx = n - fadeSamples + i;
                data[i] = data[i] * Mathf.Sin(t * Mathf.PI * 0.5f) + data[tailIdx] * Mathf.Cos(t * Mathf.PI * 0.5f);
            }
        }

        private static AudioClip CreateClip(string clipName, float[] samples)
        {
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, stream: false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
