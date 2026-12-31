using RidersMobile.Player;
using UnityEngine;

namespace RidersMobile.World
{
    public enum GateVisualState
    {
        Idle = 0,
        NextTarget = 1,
        Cleared = 2
    }

    public class CheckpointGate : MonoBehaviour
    {
        [Header("Checkpoint Metadata")]
        [SerializeField] private int checkpointIndex;
        [SerializeField] private bool isStartGate;
        [SerializeField] private bool isFinishGate;

        [Header("Respawn Pose")]
        [SerializeField] private Vector3 respawnLocalOffset = new Vector3(0f, 1.8f, 1.5f);

        [Header("Visual Feedback (MaterialPropertyBlock)")]
        [SerializeField] private Renderer[] accentRenderers;
        [SerializeField] private Color idleColor = new Color(0.20f, 0.72f, 1.00f, 1f);
        [SerializeField] private Color nextTargetColor = new Color(1.00f, 0.85f, 0.12f, 1f);
        [SerializeField] private Color clearedColor = new Color(0.18f, 0.96f, 0.45f, 1f);

        public int CheckpointIndex => checkpointIndex;
        public bool IsStartGate => isStartGate;
        public bool IsFinishGate => isFinishGate;
        public Vector3 RespawnPosition => transform.TransformPoint(respawnLocalOffset);
        public Quaternion RespawnRotation => transform.rotation;

        private MaterialPropertyBlock propertyBlock;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public void Configure(int index, bool startGate, bool finishGate, Renderer[] renderers)
        {
            checkpointIndex = index;
            isStartGate = startGate;
            isFinishGate = finishGate;
            accentRenderers = renderers;
        }

        private void OnEnable()
        {
            if (CheckpointSystem.Instance != null)
            {
                CheckpointSystem.Instance.RegisterGate(this);
            }
        }

        private void Start()
        {
            if (CheckpointSystem.Instance != null)
            {
                CheckpointSystem.Instance.RegisterGate(this);
            }
        }

        private void OnDisable()
        {
            if (CheckpointSystem.Instance != null)
            {
                CheckpointSystem.Instance.UnregisterGate(this);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            TrickSystem trickSystem = other.GetComponentInParent<TrickSystem>();
            if (trickSystem != null && CheckpointSystem.Instance != null)
            {
                CheckpointSystem.Instance.NotifyGateCrossed(this);
            }
        }

        public void SetVisualState(GateVisualState state)
        {
            if (accentRenderers == null || accentRenderers.Length == 0)
            {
                return;
            }

            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }

            Color targetColor = idleColor;
            float emissionBoost = 0.8f;

            switch (state)
            {
                case GateVisualState.NextTarget:
                    targetColor = nextTargetColor;
                    emissionBoost = 1.6f;
                    break;
                case GateVisualState.Cleared:
                    targetColor = clearedColor;
                    emissionBoost = 1.2f;
                    break;
            }

            for (int i = 0; i < accentRenderers.Length; i++)
            {
                Renderer r = accentRenderers[i];
                if (r == null)
                {
                    continue;
                }

                r.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(BaseColorId, targetColor);
                propertyBlock.SetColor(ColorId, targetColor);
                propertyBlock.SetColor(EmissionColorId, targetColor * emissionBoost);
                r.SetPropertyBlock(propertyBlock);
            }
        }
    }
}
