using RidersMobile.World;
using UnityEngine;
using UnityEngine.UI;

namespace RidersMobile.UI
{
    /// <summary>
    /// Top-center 360° horizon compass ribbon showing cardinal heading plus live
    /// sliding markers for the next checkpoint, nearest Ridge Flare Gate, and
    /// nearest/leading AI rival.
    /// </summary>
    public class CompassBarHUD : MonoBehaviour
    {
        [SerializeField] private Camera mainCamera;
        [SerializeField] private Text headingText;
        [SerializeField] private RectTransform checkpointPip;
        [SerializeField] private Text checkpointPipLabel;
        [SerializeField] private RectTransform flarePip;
        [SerializeField] private RectTransform rivalPip;
        [SerializeField] private float halfTrackWidth = 198f;
        [SerializeField] private float maxAngleHalfRange = 85f;

        private static readonly string[] Cardinals = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        public void Configure(
            Camera cam, Text heading,
            RectTransform cpPip, Text cpLabel,
            RectTransform fPip, RectTransform rPip)
        {
            mainCamera = cam;
            headingText = heading;
            checkpointPip = cpPip;
            checkpointPipLabel = cpLabel;
            flarePip = fPip;
            rivalPip = rPip;
        }

        private void LateUpdate()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
                if (mainCamera == null) return;
            }

            float camYaw = mainCamera.transform.eulerAngles.y;
            Vector3 refPos = mainCamera.transform.position;

            if (headingText != null)
            {
                int idx = Mathf.RoundToInt(Mathf.Repeat(camYaw, 360f) / 45f) % 8;
                int leftIdx = (idx + 7) % 8;
                int rightIdx = (idx + 1) % 8;
                headingText.text = $"{Cardinals[leftIdx]}    •    <b>{Cardinals[idx]} {Mathf.RoundToInt(Mathf.Repeat(camYaw, 360f)):000}°</b>    •    {Cardinals[rightIdx]}";
            }

            // 1. Next Checkpoint Gate marker
            if (checkpointPip != null && CheckpointSystem.Instance != null)
            {
                Vector3 cpPos = CheckpointSystem.Instance.GetNextGatePosition(out bool found);
                checkpointPip.gameObject.SetActive(found);
                if (found)
                {
                    PositionPip(checkpointPip, refPos, camYaw, cpPos, out float dist);
                    if (checkpointPipLabel != null) checkpointPipLabel.text = $"◆ {Mathf.RoundToInt(dist)}m";
                }
            }

            // 2. Nearest uncollected Ridge Flare Gate within 260m
            if (flarePip != null)
            {
                RidgeFlareGate bestGate = null;
                float bestSqr = 260f * 260f;
                var gates = RidgeFlareGate.ActiveGates;
                for (int i = 0; i < gates.Count; i++)
                {
                    RidgeFlareGate g = gates[i];
                    if (g == null || g.IsCollected) continue;
                    float ds = (g.transform.position - refPos).sqrMagnitude;
                    if (ds < bestSqr) { bestSqr = ds; bestGate = g; }
                }
                flarePip.gameObject.SetActive(bestGate != null);
                if (bestGate != null)
                {
                    PositionPip(flarePip, refPos, camYaw, bestGate.transform.position, out _);
                }
            }

            // 3. Nearest active AI Rival
            if (rivalPip != null && AIRivalRidersManager.Instance != null)
            {
                AIRivalRidersManager rm = AIRivalRidersManager.Instance;
                int count = rm.ActiveRivalCount;
                Vector3 nearest = Vector3.zero;
                float bestSqr = 190f * 190f;
                bool hasRival = false;
                for (int i = 0; i < count; i++)
                {
                    if (rm.TryGetRivalPosition(i, out Vector3 rPos))
                    {
                        float ds = (rPos - refPos).sqrMagnitude;
                        if (ds < bestSqr) { bestSqr = ds; nearest = rPos; hasRival = true; }
                    }
                }
                rivalPip.gameObject.SetActive(hasRival);
                if (hasRival)
                {
                    PositionPip(rivalPip, refPos, camYaw, nearest, out _);
                }
            }
        }

        private void PositionPip(RectTransform pip, Vector3 refPos, float camYaw, Vector3 targetPos, out float dist)
        {
            Vector3 delta = targetPos - refPos;
            delta.y = 0f;
            dist = delta.magnitude;
            float bearing = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            float rel = Mathf.DeltaAngle(camYaw, bearing);
            float t = Mathf.Clamp(rel / maxAngleHalfRange, -1f, 1f);
            Vector2 ap = pip.anchoredPosition;
            ap.x = t * halfTrackWidth;
            pip.anchoredPosition = ap;
        }
    }
}
