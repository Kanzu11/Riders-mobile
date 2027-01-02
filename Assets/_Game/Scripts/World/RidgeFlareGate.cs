using System.Collections.Generic;
using RidersMobile.Audio;
using RidersMobile.Player;
using UnityEngine;

namespace RidersMobile.World
{
    /// <summary>
    /// Red Bull Rampage-style Timber Drop-In Gate flanked by dual smoking orange
    /// mountain flares. Jumping or blasting through awards +500 style bonus,
    /// +35% Adrenaline, and advances Flare Gate career contracts!
    /// </summary>
    public class RidgeFlareGate : MonoBehaviour
    {
        public static readonly List<RidgeFlareGate> ActiveGates = new List<RidgeFlareGate>();

        [SerializeField] private int bonusPoints = 500;
        [SerializeField] private float adrenalineBonus = 0.35f;
        [SerializeField] private ParticleSystem[] flareSmokes;

        private bool collected;
        private CheckpointSystem subscribedCheckpoint;

        public bool IsCollected => collected;

        public void Configure(ParticleSystem[] smokes)
        {
            flareSmokes = smokes;
        }

        private void OnEnable()
        {
            if (!ActiveGates.Contains(this)) ActiveGates.Add(this);
            TrySubscribeReset();
        }

        private void Start()
        {
            TrySubscribeReset();
        }

        private void OnDisable()
        {
            ActiveGates.Remove(this);
            if (subscribedCheckpoint != null)
            {
                subscribedCheckpoint.OnRunResetToPeak -= ResetGate;
                subscribedCheckpoint = null;
            }
        }

        private void TrySubscribeReset()
        {
            if (subscribedCheckpoint != null) return;
            if (CheckpointSystem.Instance != null)
            {
                subscribedCheckpoint = CheckpointSystem.Instance;
                subscribedCheckpoint.OnRunResetToPeak += ResetGate;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (collected) return;
            TrickSystem trick = other.GetComponentInParent<TrickSystem>();
            if (trick == null) return;

            collected = true;
            trick.NotifyExternalStyleBonus("RIDGE FLARE GATE", bonusPoints);
            NearMissFlowController.Instance?.AddAdrenaline(adrenalineBonus);
            CareerProgressionManager.Instance?.ReportFlareGate();
            ProceduralAudioManager.Instance?.PlayFlareGateSfx();
            HapticsManager.Instance?.TriggerMediumPulse();

            if (flareSmokes != null)
            {
                for (int i = 0; i < flareSmokes.Length; i++)
                {
                    if (flareSmokes[i] != null) flareSmokes[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        public void ResetGate()
        {
            collected = false;
            if (flareSmokes != null)
            {
                for (int i = 0; i < flareSmokes.Length; i++)
                {
                    if (flareSmokes[i] != null) flareSmokes[i].Play(true);
                }
            }
        }
    }
}
