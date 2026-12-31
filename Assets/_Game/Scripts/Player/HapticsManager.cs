using System;
using System.Collections;
using RidersMobile.UI;
using RidersMobile.World;
using UnityEngine;

namespace RidersMobile.Player
{
    public class HapticsManager : MonoBehaviour
    {
        public static HapticsManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (FindFirstObjectByType<HapticsManager>() == null)
            {
                GameObject go = new GameObject("HapticsManager_Auto");
                go.AddComponent<HapticsManager>();
            }
        }

        private const string PrefHapticsEnabled = "RidersMobile_HapticsEnabled";

        [Header("Scene References (Auto-Resolved if Empty)")]
        [SerializeField] private GearSwitcher gearSwitcher;
        [SerializeField] private TrickSystem trickSystem;
        [SerializeField] private CheckpointSystem checkpointSystem;

        public bool HapticsEnabled { get; private set; } = true;

        private bool eventsSubscribed;
        private bool wasBoostHeld;
        private float lastBoostHapticTime = -999f;
        private float startRealtime;

#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject androidVibrator;
        private AndroidJavaClass vibrationEffectClass;
        private int androidSdkInt;
        private bool androidInitialized;
#endif

        public void Configure(GearSwitcher switcher, TrickSystem tricks, CheckpointSystem checkpoints)
        {
            UnsubscribeEvents();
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
            HapticsEnabled = PlayerPrefs.GetInt(PrefHapticsEnabled, 1) == 1;

            EnsureAndroidVibratePermissionManifestReference();
            InitializeAndroidVibrator();
            ResolveReferences();
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void Start()
        {
            ResolveReferences();
            SubscribeEvents();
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

        private void EnsureAndroidVibratePermissionManifestReference()
        {
            // Keeping a referenced Handheld.Vibrate() call ensures Unity injects
            // <uses-permission android:name="android.permission.VIBRATE" /> into AndroidManifest.xml
            // without requiring a custom manifest override.
#if UNITY_ANDROID
            if (Time.unscaledTime < -9999f)
            {
                Handheld.Vibrate();
            }
#endif
        }

        private void InitializeAndroidVibrator()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass versionClass = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    androidSdkInt = versionClass.GetStatic<int>("SDK_INT");
                }

                using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity != null)
                    {
                        androidVibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    }
                }

                if (androidSdkInt >= 26)
                {
                    vibrationEffectClass = new AndroidJavaClass("android.os.VibrationEffect");
                }

                androidInitialized = androidVibrator != null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[HapticsManager] Android vibrator init failed: {ex.Message}");
                androidInitialized = false;
            }
#endif
        }

        private void ResolveReferences()
        {
            if (gearSwitcher == null) gearSwitcher = FindFirstObjectByType<GearSwitcher>();
            if (trickSystem == null) trickSystem = FindFirstObjectByType<TrickSystem>();
            if (checkpointSystem == null) checkpointSystem = FindFirstObjectByType<CheckpointSystem>();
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
            }

            eventsSubscribed = false;
        }

        private void Update()
        {
            MobileInputManager input = MobileInputManager.Instance;
            if (input == null)
            {
                wasBoostHeld = false;
                return;
            }

            bool boostNow = input.BoostHeld;
            if (boostNow && !wasBoostHeld && Time.unscaledTime - lastBoostHapticTime >= 0.35f)
            {
                lastBoostHapticTime = Time.unscaledTime;
                TriggerMediumPulse();
            }
            wasBoostHeld = boostNow;
        }

        private void HandleGearSwitched(GearType gear)
        {
            if (Time.unscaledTime - startRealtime < 0.35f)
            {
                return;
            }
            TriggerLightTick();
        }

        private void HandleCheckpointCleared(int index, int total, float splitTime)
        {
            TriggerLightTick();
        }

        private void HandleTrickLanded(int flips, int spins, float airTime, float boostBonus)
        {
            TriggerMediumPulse();
        }

        private void HandleWipeout(string reason)
        {
            TriggerHeavyDoublePulse();
        }

        public void SetHapticsEnabled(bool enabled)
        {
            HapticsEnabled = enabled;
            PlayerPrefs.SetInt(PrefHapticsEnabled, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void ToggleHaptics()
        {
            SetHapticsEnabled(!HapticsEnabled);
        }

        public void TriggerLightTick()
        {
            if (!HapticsEnabled)
            {
                return;
            }
            VibrateOneShot(20L, 115);
        }

        public void TriggerMediumPulse()
        {
            if (!HapticsEnabled)
            {
                return;
            }
            VibrateOneShot(45L, 190);
        }

        public void TriggerHeavyDoublePulse()
        {
            if (!HapticsEnabled)
            {
                return;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            if (!androidInitialized || androidVibrator == null)
            {
                return;
            }

            try
            {
                if (androidSdkInt >= 26 && vibrationEffectClass != null)
                {
                    long[] timings = { 0L, 55L, 45L, 75L };
                    int[] amplitudes = { 0, 230, 0, 255 };
                    using (AndroidJavaObject effect = vibrationEffectClass.CallStatic<AndroidJavaObject>(
                               "createWaveform", timings, amplitudes, -1))
                    {
                        androidVibrator.Call("vibrate", effect);
                    }
                    return;
                }
            }
            catch
            {
                // Fall back to two timed pulses below
            }

            StartCoroutine(FallbackDoublePulseRoutine());
#endif
        }

        private void VibrateOneShot(long durationMs, int amplitude)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!androidInitialized || androidVibrator == null)
            {
                return;
            }

            try
            {
                if (androidSdkInt >= 26 && vibrationEffectClass != null)
                {
                    int safeAmp = Mathf.Clamp(amplitude, 1, 255);
                    using (AndroidJavaObject effect = vibrationEffectClass.CallStatic<AndroidJavaObject>(
                               "createOneShot", durationMs, safeAmp))
                    {
                        androidVibrator.Call("vibrate", effect);
                    }
                }
                else
                {
                    androidVibrator.Call("vibrate", durationMs);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[HapticsManager] VibrateOneShot failed: {ex.Message}");
            }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private IEnumerator FallbackDoublePulseRoutine()
        {
            VibrateOneShot(55L, 230);
            yield return new WaitForSecondsRealtime(0.10f);
            VibrateOneShot(75L, 255);
        }
#endif
    }
}
