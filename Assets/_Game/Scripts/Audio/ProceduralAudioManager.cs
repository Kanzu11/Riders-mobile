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
        private const int SampleRate = 22050;

        [Header("Scene References (Auto-Resolved if Empty)")]
        [SerializeField] private Rigidbody playerRb;
        [SerializeField] private GearSwitcher gearSwitcher;
        [SerializeField] private TrickSystem trickSystem;
        [SerializeField] private CheckpointSystem checkpointSystem;

        [Header("Optional CC0 1.0 Audio Clip Overrides")]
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
        private AudioSource bikeSource;
        private AudioSource motoSource;
        private AudioSource hoverSource;
        private AudioSource carveSource;
        private AudioSource natureSource;
        private AudioSource sfxSource;

        private AudioClip clipWind;
        private AudioClip clipBike;
        private AudioClip clipMotoEngine;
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
        private MapId currentBiome = MapId.AlpinePeaks;
        private bool eventsSubscribed;
        private bool wasBoosting;
        private bool wasGrounded = true;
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
            if (bikeSource != null && !bikeSource.isPlaying) bikeSource.Play();
            if (motoSource != null && !motoSource.isPlaying) motoSource.Play();
            if (hoverSource != null && !hoverSource.isPlaying) hoverSource.Play();
            if (carveSource != null && !carveSource.isPlaying) carveSource.Play();
            ApplyBiomeNatureLoop(worldStreamer != null ? worldStreamer.ActiveMapId : GameSessionConfig.SelectedMap);
            nextNatureCallTime = Time.unscaledTime + Random.Range(3.0f, 6.0f);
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
            clipWind = GenerateWindLoop(3.0f);
            clipBike = GenerateBikeTireAndFreehubLoop(2.0f);
            clipMotoEngine = GenerateMotoEngineLoop(2.0f);
            clipHover = GenerateHoverThrusterLoop(2.0f);
            clipCarveSkid = GenerateCarveSkidLoop(1.8f);

            clipNatureForestCreek = overrideForestAmbienceClip != null ? overrideForestAmbienceClip : GenerateForestCreekLoop(3.5f);
            clipNatureAlpineGust = overrideAlpineWindClip != null ? overrideAlpineWindClip : GenerateAlpineGustLoop(3.5f);
            clipNatureCanyonWind = GenerateCanyonWindLoop(3.5f);
            clipBirdChirp = overrideBirdChirp1 != null ? overrideBirdChirp1 : GenerateBirdChirpSfx(0.42f);
            clipHawkCall = GenerateHawkCallSfx(0.85f);

            clipGearSwitch = overrideGearWhooshSfx != null ? overrideGearWhooshSfx : GenerateGearSwitchWhoosh(0.32f);
            clipCleanLanding = GenerateCleanLandingChime(0.45f);
            clipCheckpointDing = overrideCheckpointSfx != null ? overrideCheckpointSfx : GenerateCheckpointDing(0.38f);
            clipWipeout = overrideCrashSfx != null ? overrideCrashSfx : GenerateWipeoutCrash(0.55f);
            clipUiClick = overrideUiClickSfx != null ? overrideUiClickSfx : GenerateUiClick(0.06f);
            clipJumpHop = GenerateJumpHopSfx(0.24f);
            clipBoostSurge = overrideBoostSfx != null ? overrideBoostSfx : GenerateBoostSurgeSfx(0.40f);
            clipSuspensionThud = GenerateSuspensionThudSfx(0.20f);
            if (overrideTireScreechClip != null) clipCarveSkid = overrideTireScreechClip;
        }

        private void CreateAudioSources()
        {
            windSource = CreateChildSource("WindLoopSource", clipWind, loop: true, volume: 0.04f);
            bikeSource = CreateChildSource("BikeLoopSource", clipBike, loop: true, volume: 0f);
            motoSource = CreateChildSource("MotoEngineSource", clipMotoEngine, loop: true, volume: 0f);
            hoverSource = CreateChildSource("HoverLoopSource", clipHover, loop: true, volume: 0f);
            carveSource = CreateChildSource("CarveSkidSource", clipCarveSkid, loop: true, volume: 0f);
            natureSource = CreateChildSource("NatureAmbienceSource", clipNatureAlpineGust, loop: true, volume: 0.14f);
            sfxSource = CreateChildSource("OneShotSfxSource", null, loop: false, volume: 1f);
        }

        private AudioSource CreateChildSource(string childName, AudioClip clip, bool loop, float volume)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = volume;
            return src;
        }

        public void ApplyBiomeNatureLoop(MapId mapId)
        {
            currentBiome = mapId;
            if (natureSource == null) return;
            AudioClip target = mapId == MapId.PineValley
                ? clipNatureForestCreek
                : (mapId == MapId.RedCanyon ? clipNatureCanyonWind : clipNatureAlpineGust);
            if (natureSource.clip != target)
            {
                natureSource.clip = target;
                natureSource.Play();
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // Subtle nature bird/hawk calls in both Main Menu and gameplay when unpaused
            if (Time.timeScale > 0.01f && Time.unscaledTime >= nextNatureCallTime)
            {
                nextNatureCallTime = Time.unscaledTime + Random.Range(4.2f, 9.0f);
                if (currentBiome == MapId.PineValley && clipBirdChirp != null)
                {
                    AudioClip chirp = (overrideBirdChirp2 != null && Random.value > 0.5f) ? overrideBirdChirp2 : clipBirdChirp;
                    sfxSource.pitch = Random.Range(0.92f, 1.15f);
                    PlayOneShot(chirp, Random.Range(0.16f, 0.28f));
                    sfxSource.pitch = 1f;
                }
                else if (clipHawkCall != null)
                {
                    sfxSource.pitch = Random.Range(0.88f, 1.12f);
                    PlayOneShot(clipHawkCall, Random.Range(0.10f, 0.18f));
                    sfxSource.pitch = 1f;
                }
            }

            if (playerRb == null)
            {
                if (natureSource != null) natureSource.volume = Mathf.Lerp(natureSource.volume, 0.22f, dt * 3f);
                if (windSource != null) windSource.volume = Mathf.Lerp(windSource.volume, 0.04f, dt * 4f);
                if (bikeSource != null) bikeSource.volume = Mathf.Lerp(bikeSource.volume, 0f, dt * 8f);
                if (hoverSource != null) hoverSource.volume = Mathf.Lerp(hoverSource.volume, 0f, dt * 8f);
                if (carveSource != null) carveSource.volume = Mathf.Lerp(carveSource.volume, 0f, dt * 8f);
                return;
            }

            if (Time.timeScale <= 0.01f)
            {
                if (windSource != null) windSource.volume = Mathf.Lerp(windSource.volume, 0f, dt * 10f);
                if (bikeSource != null) bikeSource.volume = Mathf.Lerp(bikeSource.volume, 0f, dt * 10f);
                if (motoSource != null) motoSource.volume = Mathf.Lerp(motoSource.volume, 0f, dt * 10f);
                if (hoverSource != null) hoverSource.volume = Mathf.Lerp(hoverSource.volume, 0f, dt * 10f);
                if (carveSource != null) carveSource.volume = Mathf.Lerp(carveSource.volume, 0f, dt * 10f);
                if (natureSource != null) natureSource.volume = Mathf.Lerp(natureSource.volume, 0f, dt * 10f);
                return;
            }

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

            // One-shot Jump & Boost foley
            if (input != null && input.JumpPressedThisFrame && isGrounded)
            {
                PlayOneShot(clipJumpHop, 0.62f);
            }
            if (isBoosting && !wasBoosting)
            {
                PlayOneShot(clipBoostSurge, 0.55f);
            }
            wasBoosting = isBoosting;

            // Natural suspension landing thud on every hop/jump
            if (!isGrounded)
            {
                peakFallSpeed = Mathf.Max(peakFallSpeed, -playerRb.linearVelocity.y);
            }
            else if (!wasGrounded && peakFallSpeed > 3.2f)
            {
                float vol = Mathf.Clamp01(peakFallSpeed / 14f) * 0.70f;
                PlayOneShot(clipSuspensionThud, vol);
                peakFallSpeed = 0f;
            }
            wasGrounded = isGrounded;

            // Nature bed
            if (natureSource != null)
            {
                float natVol = Mathf.Lerp(0.24f, 0.12f, speedT);
                natureSource.volume = Mathf.Lerp(natureSource.volume, natVol, dt * 3f);
            }

            // Dynamic wind rush (deeper & more intimate inside-helmet acoustics in 1st-Person GoPro Cam!)
            if (windSource != null)
            {
                bool gopro = ActionCamera.Instance != null && ActionCamera.Instance.IsFirstPersonGoPro;
                float targetWindVol = Mathf.Lerp(0.03f, 0.44f, speedT) * (isGrounded ? 1.0f : 1.25f) * (gopro ? 1.18f : 1.0f);
                float targetWindPitch = (Mathf.Lerp(0.75f, 1.48f, speedT) + (isGrounded ? 0f : 0.12f)) * slowMoPitch * (gopro ? 0.86f : 1.0f);
                windSource.volume = Mathf.Lerp(windSource.volume, Mathf.Clamp01(targetWindVol), dt * 6f);
                windSource.pitch = Mathf.Lerp(windSource.pitch, targetWindPitch, dt * 6f);
            }

            // Tire rolling + freehub hum (MountainBike)
            if (bikeSource != null)
            {
                bool activeBike = currentGear == GearType.MountainBike && isGrounded && speed > 0.8f;
                float targetBikeVol = activeBike ? Mathf.Lerp(0.08f, 0.36f, speedT) : 0f;
                float targetBikePitch = Mathf.Lerp(0.72f, 1.45f, speedT) * slowMoPitch;
                bikeSource.volume = Mathf.Lerp(bikeSource.volume, targetBikeVol, dt * 10f);
                bikeSource.pitch = Mathf.Lerp(bikeSource.pitch, targetBikePitch, dt * 8f);
            }

            // 4-Stroke Enduro Moto / ATV Engine Synth
            if (motoSource != null)
            {
                bool activeMotor = currentGear == GearType.DirtMoto || currentGear == GearType.TrailATV;
                float throttleLoad = (input != null && input.MoveInput.y > 0.1f) ? input.MoveInput.y : 0f;
                if (isBoosting) throttleLoad = 1.2f;
                float baseVol = currentGear == GearType.TrailATV ? 0.24f : 0.28f;
                float targetMotoVol = activeMotor ? Mathf.Clamp01(baseVol + speedT * 0.18f + throttleLoad * 0.14f) : 0f;
                float rpmPitch = Mathf.Lerp(currentGear == GearType.TrailATV ? 0.66f : 0.78f, 2.08f, Mathf.Clamp01(speedT * 0.78f + throttleLoad * 0.26f));
                motoSource.volume = Mathf.Lerp(motoSource.volume, targetMotoVol, dt * 10f);
                motoSource.pitch = Mathf.Lerp(motoSource.pitch, rpmPitch * slowMoPitch, dt * 9f);
            }

            // Tire carving / brake skid granular crunch loop
            if (carveSource != null)
            {
                float carveAmount = isGrounded && speed > 2.5f
                    ? Mathf.Clamp01((isBraking ? 0.9f : 0f) + Mathf.Max(0f, steerAbs - 0.32f) * 1.1f) * speedT
                    : 0f;
                carveSource.volume = Mathf.Lerp(carveSource.volume, carveAmount * 0.48f, dt * 12f);
                carveSource.pitch = Mathf.Lerp(0.82f, 1.28f, speedT) * slowMoPitch;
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
        public void PlayUiClick() => PlayOneShot(clipUiClick, 0.40f);

        private void PlayOneShot(AudioClip clip, float volume)
        {
            if (sfxSource != null && clip != null) sfxSource.PlayOneShot(clip, volume);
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
