using UnityEngine;

namespace RidersMobile.Audio
{
    public enum SpatialEmitterKind
    {
        CreekWater = 0,
        FlareSizzle = 1,
        RivalDoppler = 2
    }

    /// <summary>
    /// Lightweight 3D spatial AudioSource emitter that automatically pauses when
    /// beyond hearing range so distant chunks and AI rivals consume zero mobile voices.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class WorldSpatialAudioEmitter : MonoBehaviour
    {
        [SerializeField] private SpatialEmitterKind kind = SpatialEmitterKind.CreekWater;
        [SerializeField] private AudioClip explicitClip;
        [SerializeField] private float minDistance = 4.5f;
        [SerializeField] private float maxDistance = 58f;
        [SerializeField] private float targetVolume = 0.55f;
        [SerializeField] private float dopplerLevel = 1.25f;
        [SerializeField] private float basePitch = 1.0f;

        private AudioSource source;
        private Transform listenerTransform;
        private bool isSleeping;

        public void Configure(SpatialEmitterKind emitterKind, float volume = 0.55f, float maxDist = 58f, float doppler = 1.25f, float pitch = 1.0f, AudioClip clip = null)
        {
            kind = emitterKind;
            targetVolume = volume;
            maxDistance = maxDist;
            dopplerLevel = doppler;
            basePitch = pitch;
            if (clip != null) explicitClip = clip;
            ApplySourceSettings();
        }

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            ApplySourceSettings();
        }

        private void ApplySourceSettings()
        {
            if (source == null) source = GetComponent<AudioSource>();
            if (source == null) return;
            source.spatialBlend = 1.0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = dopplerLevel;
            source.loop = true;
            source.playOnAwake = false;
            source.volume = targetVolume;
            source.pitch = basePitch;
            if (explicitClip != null) source.clip = explicitClip;
        }

        private void ResolveClipIfNeeded()
        {
            if (source == null || source.clip != null) return;
            ProceduralAudioManager mgr = ProceduralAudioManager.Instance;
            if (mgr == null) return;

            AudioClip resolved = null;
            switch (kind)
            {
                case SpatialEmitterKind.CreekWater:
                    resolved = mgr.CreekWaterClip;
                    break;
                case SpatialEmitterKind.FlareSizzle:
                    resolved = mgr.FlareCrackleClip;
                    break;
                case SpatialEmitterKind.RivalDoppler:
                    resolved = mgr.EngineHighRpmClip;
                    break;
            }

            if (resolved != null)
            {
                source.clip = resolved;
            }
        }

        private void Update()
        {
            if (source == null) return;

            if (listenerTransform == null)
            {
                Camera cam = Camera.main;
                if (cam != null) listenerTransform = cam.transform;
                else return;
            }

            float wakeRadius = maxDistance + 14f;
            float sqrDist = (transform.position - listenerTransform.position).sqrMagnitude;

            if (sqrDist > wakeRadius * wakeRadius || Time.timeScale <= 0.01f)
            {
                if (!isSleeping && source.isPlaying)
                {
                    source.Pause();
                    isSleeping = true;
                }
                return;
            }

            ResolveClipIfNeeded();
            if (source.clip == null) return;

            if (isSleeping)
            {
                isSleeping = false;
                source.UnPause();
                if (!source.isPlaying) source.Play();
            }
            else if (!source.isPlaying)
            {
                source.Play();
            }

            float slowMoPitch = Mathf.Lerp(0.48f, 1.0f, Mathf.Clamp01(Time.timeScale));
            source.pitch = basePitch * slowMoPitch;
        }
    }
}
