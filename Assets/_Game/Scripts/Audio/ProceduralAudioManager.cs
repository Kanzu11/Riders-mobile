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

        [Header("Optional AudioClip Overrides")]
        [SerializeField] private AudioClip windLoopOverride;
        [SerializeField] private AudioClip bikeRollingLoopOverride;
        [SerializeField] private AudioClip hoverThrusterLoopOverride;
        [SerializeField] private AudioClip gearSwitchSfxOverride;
        [SerializeField] private AudioClip cleanLandingSfxOverride;
        [SerializeField] private AudioClip checkpointDingSfxOverride;
        [SerializeField] private AudioClip wipeoutCrashSfxOverride;
        [SerializeField] private AudioClip uiClickSfxOverride;

        [Header("Mixing")]
        [SerializeField] private float maxSpeedForAudio = 55f;

        public float MasterVolume { get; private set; } = 0.85f;
        public bool IsMuted { get; private set; }

        private AudioSource windSource;
        private AudioSource bikeSource;
        private AudioSource hoverSource;
        private AudioSource sfxSource;

        private AudioClip clipWind;
        private AudioClip clipBike;
        private AudioClip clipHover;
        private AudioClip clipGearSwitch;
        private AudioClip clipCleanLanding;
        private AudioClip clipCheckpointDing;
        private AudioClip clipWipeout;
        private AudioClip clipUiClick;

        private bool eventsSubscribed;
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
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            startRealtime = Time.unscaledTime;

            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMasterVolume, 0.85f));
            IsMuted = PlayerPrefs.GetInt(PrefAudioMuted, 0) == 1;
            ApplyListenerVolume();

            ResolveReferences();
            EnsureClipsReady();
            CreateAudioSources();
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void Start()
        {
            ResolveReferences();
            SubscribeEvents();

            if (windSource != null && clipWind != null && !windSource.isPlaying) windSource.Play();
            if (bikeSource != null && clipBike != null && !bikeSource.isPlaying) bikeSource.Play();
            if (hoverSource != null && clipHover != null && !hoverSource.isPlaying) hoverSource.Play();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void ResolveReferences()
        {
            if (gearSwitcher == null) gearSwitcher = FindFirstObjectByType<GearSwitcher>();
            if (trickSystem == null) trickSystem = FindFirstObjectByType<TrickSystem>();
            if (checkpointSystem == null) checkpointSystem = FindFirstObjectByType<CheckpointSystem>();
            if (playerRb == null && gearSwitcher != null) playerRb = gearSwitcher.GetComponent<Rigidbody>();
        }

        private void SubscribeEvents()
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

            if (checkpointSystem != null)
            {
                checkpointSystem.OnCheckpointCleared += HandleCheckpointCleared;
                checkpointSystem.OnRunCompleted += HandleRunCompleted;
            }

            eventsSubscribed = true;
        }

        private void UnsubscribeEvents()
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

            if (checkpointSystem != null)
            {
                checkpointSystem.OnCheckpointCleared -= HandleCheckpointCleared;
                checkpointSystem.OnRunCompleted -= HandleRunCompleted;
            }

            eventsSubscribed = false;
        }

        private void EnsureClipsReady()
        {
            clipWind = windLoopOverride != null ? windLoopOverride : GenerateWindLoop(3.0f);
            clipBike = bikeRollingLoopOverride != null ? bikeRollingLoopOverride : GenerateBikeTireAndFreehubLoop(2.0f);
            clipHover = hoverThrusterLoopOverride != null ? hoverThrusterLoopOverride : GenerateHoverThrusterLoop(2.0f);

            clipGearSwitch = gearSwitchSfxOverride != null ? gearSwitchSfxOverride : GenerateGearSwitchWhoosh(0.32f);
            clipCleanLanding = cleanLandingSfxOverride != null ? cleanLandingSfxOverride : GenerateCleanLandingChime(0.45f);
            clipCheckpointDing = checkpointDingSfxOverride != null ? checkpointDingSfxOverride : GenerateCheckpointDing(0.38f);
            clipWipeout = wipeoutCrashSfxOverride != null ? wipeoutCrashSfxOverride : GenerateWipeoutCrash(0.55f);
            clipUiClick = uiClickSfxOverride != null ? uiClickSfxOverride : GenerateUiClick(0.06f);
        }

        private void CreateAudioSources()
        {
            windSource = CreateChildSource("WindLoopSource", clipWind, loop: true, volume: 0.04f);
            bikeSource = CreateChildSource("BikeLoopSource", clipBike, loop: true, volume: 0f);
            hoverSource = CreateChildSource("HoverLoopSource", clipHover, loop: true, volume: 0f);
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

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // Main Menu ambience when no player Rigidbody is present
            if (playerRb == null)
            {
                if (windSource != null)
                {
                    windSource.volume = Mathf.Lerp(windSource.volume, 0.08f, dt * 4f);
                    windSource.pitch = Mathf.Lerp(windSource.pitch, 0.80f, dt * 4f);
                }
                if (bikeSource != null) bikeSource.volume = Mathf.Lerp(bikeSource.volume, 0f, dt * 8f);
                if (hoverSource != null) hoverSource.volume = Mathf.Lerp(hoverSource.volume, 0f, dt * 8f);
                return;
            }

            // Duck continuous loops when paused
            if (Time.timeScale <= 0.01f)
            {
                if (windSource != null) windSource.volume = Mathf.Lerp(windSource.volume, 0f, dt * 10f);
                if (bikeSource != null) bikeSource.volume = Mathf.Lerp(bikeSource.volume, 0f, dt * 10f);
                if (hoverSource != null) hoverSource.volume = Mathf.Lerp(hoverSource.volume, 0f, dt * 10f);
                return;
            }

            float speed = playerRb.linearVelocity.magnitude;
            float speedT = Mathf.Clamp01(speed / Mathf.Max(maxSpeedForAudio, 1f));

            GearType currentGear = gearSwitcher != null ? gearSwitcher.CurrentGear : GearType.MountainBike;
            ArcadeVehicleBase vehicle = gearSwitcher != null ? gearSwitcher.ActiveVehicle : null;
            bool isGrounded = vehicle != null && vehicle.IsGrounded;
            bool isBoosting = MobileInputManager.Instance != null && MobileInputManager.Instance.BoostHeld;

            // 1. Dynamic Wind Rush
            if (windSource != null)
            {
                float targetWindVol = Mathf.Lerp(0.04f, 0.56f, speedT) * (isGrounded ? 1.0f : 1.25f);
                float targetWindPitch = Mathf.Lerp(0.76f, 1.56f, speedT) + (isGrounded ? 0f : 0.14f);
                windSource.volume = Mathf.Lerp(windSource.volume, Mathf.Clamp01(targetWindVol), dt * 6f);
                windSource.pitch = Mathf.Lerp(windSource.pitch, targetWindPitch, dt * 6f);
            }

            // 2. Bike Tire Rolling + Freehub Cadence
            if (bikeSource != null)
            {
                bool activeBike = currentGear == GearType.MountainBike && isGrounded && speed > 1f;
                float targetBikeVol = activeBike ? Mathf.Lerp(0.06f, 0.42f, speedT) : 0f;
                float targetBikePitch = Mathf.Lerp(0.72f, 1.65f, speedT);
                bikeSource.volume = Mathf.Lerp(bikeSource.volume, targetBikeVol, dt * 10f);
                bikeSource.pitch = Mathf.Lerp(bikeSource.pitch, targetBikePitch, dt * 8f);
            }

            // 3. Hoverboard Dual-Sine Thruster Synth
            if (hoverSource != null)
            {
                bool activeHover = currentGear == GearType.Hoverboard;
                float targetHoverVol = activeHover
                    ? (isBoosting ? 0.46f : Mathf.Lerp(0.14f, 0.34f, speedT))
                    : 0f;
                float targetHoverPitch = Mathf.Lerp(0.85f, 1.45f, speedT) + (isBoosting ? 0.32f : 0f);
                hoverSource.volume = Mathf.Lerp(hoverSource.volume, targetHoverVol, dt * 10f);
                hoverSource.pitch = Mathf.Lerp(hoverSource.pitch, targetHoverPitch, dt * 9f);
            }
        }

        private void HandleGearSwitched(GearType gear)
        {
            if (Time.unscaledTime - startRealtime < 0.35f)
            {
                return;
            }
            PlayOneShot(clipGearSwitch, 0.72f);
        }

        private void HandleTrickLanded(int flips, int spins, float airTime, float boostBonus)
        {
            PlayOneShot(clipCleanLanding, 0.85f);
        }

        private void HandleWipeout(string reason)
        {
            PlayOneShot(clipWipeout, 0.90f);
        }

        private void HandleCheckpointCleared(int index, int total, float splitTime)
        {
            PlayOneShot(clipCheckpointDing, 0.75f);
        }

        private void HandleRunCompleted(float elapsedSeconds)
        {
            PlayOneShot(clipCheckpointDing, 0.95f);
        }

        public void PlayUiClick()
        {
            PlayOneShot(clipUiClick, 0.45f);
        }

        private void PlayOneShot(AudioClip clip, float volume)
        {
            if (sfxSource != null && clip != null)
            {
                sfxSource.PlayOneShot(clip, volume);
            }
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

        public void ToggleMute()
        {
            SetMuted(!IsMuted);
        }

        private void ApplyListenerVolume()
        {
            AudioListener.volume = IsMuted ? 0f : MasterVolume;
        }

        // ---------------- Procedural PCM Synthesizers ----------------

        private static AudioClip GenerateWindLoop(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] raw = new float[samples];
            System.Random rng = new System.Random(101);

            float b0 = 0f, b1 = 0f, b2 = 0f;
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Paul Kellet pink noise approximation
                b0 = 0.99765f * b0 + white * 0.0990460f;
                b1 = 0.96300f * b1 + white * 0.2965164f;
                b2 = 0.57000f * b2 + white * 1.0526913f;
                float pink = (b0 + b1 + b2 + white * 0.1848f) * 0.11f;

                // Smooth low-pass sweep LFO
                float t = i / (float)SampleRate;
                float cutoff = 0.08f + 0.06f * Mathf.Sin(2f * Mathf.PI * t / durationSeconds * 2f);
                lp += cutoff * (pink - lp);
                raw[i] = Mathf.Clamp(lp * 2.2f, -0.95f, 0.95f);
            }

            ApplyLoopCrossfade(raw, SampleRate / 5);
            return CreateClip("Proc_WindLoop", raw);
        }

        private static AudioClip GenerateBikeTireAndFreehubLoop(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            System.Random rng = new System.Random(202);

            float lp = 0f;
            int clickPeriod = SampleRate / 24; // ~24 clicks/sec MTB freehub cadence
            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.045f * (white - lp);
                float rumble = lp * 1.45f;

                int localClick = i % clickPeriod;
                float clickEnv = Mathf.Exp(-localClick / 16f);
                float click = Mathf.Sin(2f * Mathf.PI * 2450f * (localClick / (float)SampleRate)) * clickEnv * 0.22f;

                data[i] = Mathf.Clamp(rumble + click, -0.95f, 0.95f);
            }

            ApplyLoopCrossfade(data, SampleRate / 10);
            return CreateClip("Proc_BikeLoop", data);
        }

        private static AudioClip GenerateHoverThrusterLoop(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];

            // Integer cycle counts over 2.0s ensure zero seam click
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

        private static AudioClip GenerateGearSwitchWhoosh(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            System.Random rng = new System.Random(303);

            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float u = i / (float)samples;
                float env = Mathf.Sin(u * Mathf.PI);

                float freq = u < 0.45f
                    ? Mathf.Lerp(280f, 920f, u / 0.45f)
                    : Mathf.Lerp(920f, 460f, (u - 0.45f) / 0.55f);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float synth = Mathf.Sin(phase) * 0.35f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float alpha = Mathf.Lerp(0.08f, 0.42f, env);
                lp += alpha * (white - lp);

                data[i] = Mathf.Clamp((synth + lp * 0.9f) * env, -0.95f, 0.95f);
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
                float u = i / (float)samples;

                // Punchy suspension thump
                float thumpFreq = Mathf.Lerp(135f, 42f, Mathf.Clamp01(u * 3.5f));
                thumpPhase += 2f * Mathf.PI * thumpFreq / SampleRate;
                float thump = Mathf.Sin(thumpPhase) * Mathf.Exp(-t * 14f) * 0.65f;

                // Two-note boost chime (D5 -> A5)
                float chime = 0f;
                if (t < 0.25f)
                {
                    chime += Mathf.Sin(2f * Mathf.PI * 587.33f * t) * Mathf.Exp(-t * 9f) * 0.28f;
                }
                if (t >= 0.08f)
                {
                    float tc = t - 0.08f;
                    chime += Mathf.Sin(2f * Mathf.PI * 880f * tc) * Mathf.Exp(-tc * 7f) * 0.30f;
                }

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
                float env = Mathf.Exp(-t * 7.5f);
                float tone = Mathf.Sin(2f * Mathf.PI * 1046.5f * t) * 0.40f
                           + Mathf.Sin(2f * Mathf.PI * 1568.0f * t) * 0.24f
                           + Mathf.Sin(2f * Mathf.PI * 2093.0f * t) * 0.14f;
                data[i] = Mathf.Clamp(tone * env, -0.95f, 0.95f);
            }

            return CreateClip("Proc_CheckpointDing", data);
        }

        private static AudioClip GenerateWipeoutCrash(float durationSeconds)
        {
            int samples = Mathf.RoundToInt(SampleRate * durationSeconds);
            float[] data = new float[samples];
            System.Random rng = new System.Random(404);

            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float u = i / (float)samples;

                float impactFreq = Mathf.Lerp(110f, 32f, u);
                phase += 2f * Mathf.PI * impactFreq / SampleRate;
                float thud = Mathf.Sin(phase) * Mathf.Exp(-t * 8f) * 0.72f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.24f * (white - lp);
                float crunch = lp * Mathf.Exp(-t * 5.2f) * 0.88f;

                data[i] = Mathf.Clamp(thud + crunch, -0.95f, 0.95f);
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

        private static void ApplyLoopCrossfade(float[] data, int fadeSamples)
        {
            int n = data.Length;
            fadeSamples = Mathf.Clamp(fadeSamples, 1, n / 4);
            for (int i = 0; i < fadeSamples; i++)
            {
                float t = i / (float)fadeSamples;
                float fadeIn = Mathf.Sin(t * Mathf.PI * 0.5f);
                float fadeOut = Mathf.Cos(t * Mathf.PI * 0.5f);
                int tailIdx = n - fadeSamples + i;
                data[i] = data[i] * fadeIn + data[tailIdx] * fadeOut;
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
