using RidersMobile.Audio;
using RidersMobile.Vehicles;
using RidersMobile.World;
using UnityEngine;

namespace RidersMobile.Player
{
    /// <summary>
    /// High-speed adrenaline & Flow State gameplay loop:
    ///   - Detects close near-misses against GPU-instanced trees/boulders, colliders & AI rivals
    ///   - Charges the Adrenaline ring -> activates 6.5s FLOW STATE (2x score + overdrive speed)
    ///   - Tracks live airborne jump distance (meters) and celebrates new personal records
    /// </summary>
    public class NearMissFlowController : MonoBehaviour
    {
        public static NearMissFlowController Instance { get; private set; }

        [Header("References")]
        [SerializeField] private Rigidbody playerRb;
        [SerializeField] private GearSwitcher gearSwitcher;
        [SerializeField] private TrickSystem trickSystem;

        [Header("Near-Miss Tuning")]
        [SerializeField] private float minSkimSpeed = 13.0f; // ~47 KM/H
        [SerializeField] private float rivalSkimRadius = 3.9f;
        [SerializeField] private float obstacleSkimRadius = 2.85f;
        [SerializeField] private float skimCooldownSec = 1.0f;

        [Header("Flow State Tuning")]
        [SerializeField] private float flowDurationSec = 6.5f;
        [SerializeField] private float flowAssistAccel = 9.5f;

        public float Adrenaline01 { get; private set; }
        public bool IsFlowStateActive { get; private set; }
        public float FlowStateRemaining01 { get; private set; }
        public float CurrentAirJumpMeters { get; private set; }

        private readonly Collider[] hitBuffer = new Collider[12];
        private float lastSkimTime = -99f;
        private float flowTimer;
        private bool wasAirborne;
        private Vector3 takeoffPos;
        private bool eventsSubscribed;

        public void Configure(Rigidbody rb, GearSwitcher switcher, TrickSystem tricks)
        {
            Unsubscribe();
            playerRb = rb;
            gearSwitcher = switcher;
            trickSystem = tricks;
            Subscribe();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            if (playerRb == null) playerRb = GetComponent<Rigidbody>();
            if (gearSwitcher == null) gearSwitcher = GetComponent<GearSwitcher>();
            if (trickSystem == null) trickSystem = GetComponent<TrickSystem>();
        }

        private void OnEnable() => Subscribe();

        private void Start()
        {
            // Apply saved Pro Livery automatically when dropping into the mountain
            if (CareerProgressionManager.Instance != null)
            {
                CareerProgressionManager.ApplyLiveryToRig(gameObject, CareerProgressionManager.Instance.SelectedLiveryIndex);
            }
            Subscribe();
        }

        private void OnDisable() => Unsubscribe();

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Subscribe()
        {
            if (eventsSubscribed || trickSystem == null) return;
            trickSystem.OnTrickLanded += HandleTrickLanded;
            trickSystem.OnWipeout += HandleWipeout;
            trickSystem.OnSummitReset += HandleReset;
            eventsSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (!eventsSubscribed || trickSystem == null) return;
            trickSystem.OnTrickLanded -= HandleTrickLanded;
            trickSystem.OnWipeout -= HandleWipeout;
            trickSystem.OnSummitReset -= HandleReset;
            eventsSubscribed = false;
        }

        public void AddAdrenaline(float amount)
        {
            if (amount <= 0f) return;
            if (IsFlowStateActive)
            {
                flowTimer = Mathf.Min(flowDurationSec, flowTimer + amount * 1.8f);
                FlowStateRemaining01 = Mathf.Clamp01(flowTimer / flowDurationSec);
                Adrenaline01 = FlowStateRemaining01;
                return;
            }

            Adrenaline01 = Mathf.Clamp01(Adrenaline01 + amount);
            if (Adrenaline01 >= 0.999f)
            {
                IsFlowStateActive = true;
                flowTimer = flowDurationSec;
                FlowStateRemaining01 = 1f;
                trickSystem?.NotifyExternalStyleBonus("FLOW STATE — 2X SCORE & OVERDRIVE", 300);
                HapticsManager.Instance?.TriggerMediumPulse();
                ProceduralAudioManager.Instance?.PlayNearMissWhoosh(0f);
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0.01f || playerRb == null) return;

            float dt = Time.deltaTime;
            if (IsFlowStateActive)
            {
                flowTimer -= dt;
                if (flowTimer <= 0f)
                {
                    IsFlowStateActive = false;
                    flowTimer = 0f;
                    FlowStateRemaining01 = 0f;
                    Adrenaline01 = 0f;
                }
                else
                {
                    FlowStateRemaining01 = Mathf.Clamp01(flowTimer / flowDurationSec);
                    Adrenaline01 = FlowStateRemaining01;
                }
            }

            TrackJumpDistance();
            CheckNearMisses();
        }

        private void FixedUpdate()
        {
            if (!IsFlowStateActive || playerRb == null || gearSwitcher == null) return;
            ArcadeVehicleBase vehicle = gearSwitcher.ActiveVehicle;
            if (vehicle == null || !vehicle.IsGrounded) return;

            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, vehicle.GroundNormal);
            if (fwd.sqrMagnitude < 0.01f) fwd = transform.forward;
            fwd.Normalize();

            float speed = playerRb.linearVelocity.magnitude;
            if (speed < 34f)
            {
                playerRb.AddForce(fwd * flowAssistAccel, ForceMode.Acceleration);
            }
        }

        private void TrackJumpDistance()
        {
            if (trickSystem == null) return;
            bool air = trickSystem.IsAirborne;

            if (air && !wasAirborne)
            {
                takeoffPos = transform.position;
                CurrentAirJumpMeters = 0f;
            }
            else if (air)
            {
                if (trickSystem.AirTime > 0.22f)
                {
                    Vector2 a = new Vector2(takeoffPos.x, takeoffPos.z);
                    Vector2 b = new Vector2(transform.position.x, transform.position.z);
                    CurrentAirJumpMeters = Vector2.Distance(a, b);
                }
            }
            else if (!air && wasAirborne)
            {
                CurrentAirJumpMeters = 0f;
            }

            wasAirborne = air;
        }

        private void CheckNearMisses()
        {
            if (Time.time - lastSkimTime < skimCooldownSec) return;
            float speed = playerRb.linearVelocity.magnitude;
            if (speed < minSkimSpeed) return;

            Vector3 pPos = transform.position;

            // 1. Check nearby AI Rivals first (highest excitement!)
            AIRivalRidersManager rivals = AIRivalRidersManager.Instance;
            if (rivals != null)
            {
                int count = rivals.ActiveRivalCount;
                for (int i = 0; i < count; i++)
                {
                    if (rivals.TryGetRivalPosition(i, out Vector3 rPos))
                    {
                        float dSqr = (rPos - pPos).sqrMagnitude;
                        if (dSqr > 0.25f && dSqr <= rivalSkimRadius * rivalSkimRadius)
                        {
                            FireNearMiss("RIVAL PASS", 320, 0.28f, rPos);
                            return;
                        }
                    }
                }
            }

            // 2. Check GPU-instanced forest trees & boulders (zero PhysX overhead!)
            DenseWorldFoliageRenderer foliage = DenseWorldFoliageRenderer.Instance;
            if (foliage != null && foliage.TryCheckNearTreeOrRock(pPos, obstacleSkimRadius, out Vector3 obsPos, out bool isTree))
            {
                FireNearMiss(isTree ? "TREE SKIM" : "BOULDER SKIM", isTree ? 200 : 220, 0.22f, obsPos);
                return;
            }

            // 3. Check scene prop/landmark colliders (ignore terrain & self)
            int hits = Physics.OverlapSphereNonAlloc(pPos + Vector3.up * 0.8f, obstacleSkimRadius, hitBuffer);
            for (int i = 0; i < hits; i++)
            {
                Collider col = hitBuffer[i];
                if (col == null || col.isTrigger) continue;
                if (col.transform.IsChildOf(transform) || col.transform == transform) continue;
                string n = col.gameObject.name;
                if (n.Contains("Tree") || n.Contains("Pine") || n.Contains("Rock") ||
                    n.Contains("Boulder") || n.Contains("Tower") || n.Contains("Arch") ||
                    n.Contains("Lift") || n.Contains("Post") || n.Contains("Lodge"))
                {
                    FireNearMiss("CLOSE SKIM", 200, 0.22f, col.bounds.center);
                    return;
                }
            }
        }

        private void FireNearMiss(string label, int pts, float adrenalineGain, Vector3 obstacleWorldPos)
        {
            lastSkimTime = Time.time;
            float pan = 0f;
            Vector3 toObs = obstacleWorldPos - transform.position;
            if (toObs.sqrMagnitude > 0.01f)
            {
                pan = Mathf.Clamp(Vector3.Dot(transform.right, toObs.normalized), -0.85f, 0.85f);
            }

            AddAdrenaline(adrenalineGain);
            trickSystem?.NotifyExternalStyleBonus(label, pts);
            ProceduralAudioManager.Instance?.PlayNearMissWhoosh(pan);
            HapticsManager.Instance?.TriggerLightTick();
            CareerProgressionManager.Instance?.ReportNearMiss();
        }

        private void HandleTrickLanded(int flips, int spins, float airTime, float boostBonus)
        {
            // Charge adrenaline on clean landings
            AddAdrenaline(0.18f + (flips + spins) * 0.14f);

            // Report & celebrate long horizontal jumps
            Vector2 a = new Vector2(takeoffPos.x, takeoffPos.z);
            Vector2 b = new Vector2(transform.position.x, transform.position.z);
            float dist = Vector2.Distance(a, b);
            if (dist >= 22f)
            {
                bool isRecord = CareerProgressionManager.Instance != null && CareerProgressionManager.Instance.ReportJumpDistance(dist);
                if (isRecord)
                {
                    trickSystem?.NotifyExternalStyleBonus($"NEW JUMP RECORD: {dist:0.0}m", 450);
                }
                else
                {
                    trickSystem?.NotifyExternalStyleBonus($"{dist:0.0}m BIG JUMP", 280);
                }
            }
        }

        private void HandleWipeout(string reason)
        {
            IsFlowStateActive = false;
            flowTimer = 0f;
            FlowStateRemaining01 = 0f;
            Adrenaline01 = Mathf.Max(0f, Adrenaline01 - 0.35f);
            CurrentAirJumpMeters = 0f;
        }

        private void HandleReset()
        {
            IsFlowStateActive = false;
            flowTimer = 0f;
            FlowStateRemaining01 = 0f;
            Adrenaline01 = 0f;
            CurrentAirJumpMeters = 0f;
        }
    }
}
