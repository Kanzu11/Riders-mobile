using System;
using RidersMobile.UI;
using RidersMobile.Vehicles;
using UnityEngine;

namespace RidersMobile.Player
{
    [RequireComponent(typeof(Rigidbody))]
    public class TrickSystem : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private Rigidbody rb;
        [SerializeField] private GearSwitcher gearSwitcher;
        [SerializeField] private ActionCamera actionCamera;

        [Header("Airborne Trick Rotation")]
        [SerializeField] private float airEntryDelay = 0.10f;
        [SerializeField] private float flipRateDeg = 280f;
        [SerializeField] private float spinRateDeg = 310f;
        [SerializeField] private float tuckMultiplier = 1.45f;
        [SerializeField] private float airRotationResponse = 9.5f;
        [SerializeField] private float airIdleDamping = 3.5f;

        [Header("Trick Counting Thresholds")]
        [SerializeField] private float flipDegreesThreshold = 290f;
        [SerializeField] private float spinDegreesThreshold = 160f;

        [Header("Landing & Wipeout")]
        [SerializeField] private float maxCleanTiltAngle = 44f;
        [SerializeField] private float crashImpactAngle = 52f;
        [SerializeField] private float minAirTimeForLandingBonus = 0.45f;
        [SerializeField] private float baseLandingBoost = 8f;
        [SerializeField] private float bonusPerTrick = 4f;
        [SerializeField] private float maxLandingBoost = 20f;
        [SerializeField] private float safeCheckpointInterval = 0.40f;
        [SerializeField] private float respawnRollSpeed = 5f;
        [SerializeField] private float respawnCooldown = 0.25f;

        public bool IsAirborne { get; private set; }
        public float AirTime { get; private set; }
        public int CompletedFlips { get; private set; }
        public int CompletedSpins { get; private set; }

        public event Action<int, int, float, float> OnTrickLanded;
        public event Action<string> OnWipeout;
        public event Action OnSummitReset;

        private Vector3 summitSpawnPos;
        private Quaternion summitSpawnRot;
        private Vector3 lastSafePos;
        private Quaternion lastSafeRot;
        private float lastSafeSaveTime;
        private float lastRespawnTime = -999f;

        private float notGroundedTimer;
        private float accumulatedPitchDeg;
        private float accumulatedYawDeg;
        private Quaternion previousRotation;
        private bool inputSubscribed;

        public void Configure(Rigidbody targetRb, GearSwitcher switcher, ActionCamera cam)
        {
            rb = targetRb;
            gearSwitcher = switcher;
            actionCamera = cam;
        }

        private void Awake()
        {
            if (rb == null) rb = GetComponent<Rigidbody>();
            if (gearSwitcher == null) gearSwitcher = GetComponent<GearSwitcher>();
            if (actionCamera == null) actionCamera = FindFirstObjectByType<ActionCamera>();

            summitSpawnPos = transform.position;
            summitSpawnRot = transform.rotation;
            lastSafePos = summitSpawnPos;
            lastSafeRot = summitSpawnRot;
            previousRotation = transform.rotation;
        }

        private void OnEnable()
        {
            TrySubscribeInput();
        }

        private void Start()
        {
            TrySubscribeInput();
        }

        private void Update()
        {
            if (!inputSubscribed)
            {
                TrySubscribeInput();
            }
        }

        private void OnDisable()
        {
            UnsubscribeInput();
        }

        private void TrySubscribeInput()
        {
            if (inputSubscribed || MobileInputManager.Instance == null)
            {
                return;
            }

            MobileInputManager.Instance.OnResetRequested += RespawnAtSummit;
            inputSubscribed = true;
        }

        private void UnsubscribeInput()
        {
            if (!inputSubscribed || MobileInputManager.Instance == null)
            {
                inputSubscribed = false;
                return;
            }

            MobileInputManager.Instance.OnResetRequested -= RespawnAtSummit;
            inputSubscribed = false;
        }

        private void FixedUpdate()
        {
            ArcadeVehicleBase vehicle = gearSwitcher != null ? gearSwitcher.ActiveVehicle : null;
            if (vehicle == null)
            {
                return;
            }

            if (vehicle.IsGrounded)
            {
                if (IsAirborne)
                {
                    EvaluateLanding(vehicle);
                }

                notGroundedTimer = 0f;
                AirTime = 0f;

                if (Time.time - lastSafeSaveTime >= safeCheckpointInterval &&
                    Vector3.Angle(transform.up, vehicle.GroundNormal) < 28f)
                {
                    lastSafePos = transform.position;
                    lastSafeRot = transform.rotation;
                    lastSafeSaveTime = Time.time;
                }
            }
            else
            {
                notGroundedTimer += Time.fixedDeltaTime;

                if (!IsAirborne && notGroundedTimer >= airEntryDelay)
                {
                    IsAirborne = true;
                    AirTime = 0f;
                    CompletedFlips = 0;
                    CompletedSpins = 0;
                    accumulatedPitchDeg = 0f;
                    accumulatedYawDeg = 0f;
                    previousRotation = transform.rotation;
                }

                if (IsAirborne)
                {
                    AirTime += Time.fixedDeltaTime;
                    ApplyAirborneTrickControl();
                    AccumulateTrickRotation();
                }
            }
        }

        private void ApplyAirborneTrickControl()
        {
            MobileInputManager input = MobileInputManager.Instance;
            Vector2 move = input != null ? input.MoveInput : Vector2.zero;
            bool tuck = input != null && input.JumpHeld;

            if (move.sqrMagnitude > 0.01f)
            {
                float tuckFactor = tuck ? tuckMultiplier : 1f;
                float pitchVel = move.y * flipRateDeg * Mathf.Deg2Rad * tuckFactor;
                float yawVel = move.x * spinRateDeg * Mathf.Deg2Rad * tuckFactor;

                Vector3 desiredWorldAngVel = transform.right * pitchVel + transform.up * yawVel;
                rb.angularVelocity = Vector3.Lerp(
                    rb.angularVelocity,
                    desiredWorldAngVel,
                    airRotationResponse * Time.fixedDeltaTime);
            }
            else
            {
                rb.angularVelocity = Vector3.Lerp(
                    rb.angularVelocity,
                    Vector3.zero,
                    airIdleDamping * Time.fixedDeltaTime);
            }
        }

        private void AccumulateTrickRotation()
        {
            Quaternion currentRot = transform.rotation;
            Quaternion localDelta = Quaternion.Inverse(previousRotation) * currentRot;
            previousRotation = currentRot;

            Vector3 deltaEuler = localDelta.eulerAngles;
            float deltaPitch = Mathf.DeltaAngle(0f, deltaEuler.x);
            float deltaYaw = Mathf.DeltaAngle(0f, deltaEuler.y);

            accumulatedPitchDeg += Mathf.Abs(deltaPitch);
            accumulatedYawDeg += Mathf.Abs(deltaYaw);

            CompletedFlips = Mathf.FloorToInt(accumulatedPitchDeg / Mathf.Max(flipDegreesThreshold, 1f));
            CompletedSpins = Mathf.FloorToInt(accumulatedYawDeg / Mathf.Max(spinDegreesThreshold, 1f));
        }

        private void EvaluateLanding(ArcadeVehicleBase vehicle)
        {
            float landingAirTime = AirTime;
            int flips = CompletedFlips;
            int spins = CompletedSpins;

            IsAirborne = false;
            AirTime = 0f;
            CompletedFlips = 0;
            CompletedSpins = 0;
            accumulatedPitchDeg = 0f;
            accumulatedYawDeg = 0f;

            float tiltAngle = Vector3.Angle(transform.up, vehicle.GroundNormal);
            bool badTilt = tiltAngle > maxCleanTiltAngle;

            bool badLateral = false;
            Vector3 flatVel = Vector3.ProjectOnPlane(rb.linearVelocity, vehicle.GroundNormal);
            if (flatVel.magnitude > 10f)
            {
                Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, vehicle.GroundNormal).normalized;
                if (flatForward.sqrMagnitude > 0.001f)
                {
                    float lateralAngle = Vector3.Angle(flatForward, flatVel.normalized);
                    // Allow clean 180°/switch landings or drifting within tolerance
                    float effectiveAngle = Mathf.Min(lateralAngle, 180f - lateralAngle);
                    badLateral = effectiveAngle > vehicle.LateralLandingToleranceDeg;
                }
            }

            if (badTilt || badLateral)
            {
                TriggerWipeout(badTilt ? "BAD LANDING ANGLE" : "SIDEWAYS SLAM");
                return;
            }

            // Clean landing! Settle residual angular momentum smoothly
            rb.angularVelocity *= 0.25f;

            if (landingAirTime >= minAirTimeForLandingBonus || flips + spins > 0)
            {
                float bonus = Mathf.Clamp(
                    baseLandingBoost + (flips + spins) * bonusPerTrick,
                    0f,
                    maxLandingBoost);

                vehicle.ApplySpeedBoost(bonus, 72f);

                if (actionCamera != null)
                {
                    actionCamera.TriggerFovPunch(11f, 0.4f);
                }

                OnTrickLanded?.Invoke(flips, spins, landingAirTime, bonus);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (Time.time - lastRespawnTime < respawnCooldown || collision.contactCount == 0)
            {
                return;
            }

            // Ignore gentle ground grazes unless angled upside-down or heavily tilted into a surface
            ContactPoint contact = collision.GetContact(0);
            float contactAngle = Vector3.Angle(transform.up, contact.normal);
            if (contactAngle > crashImpactAngle && rb.linearVelocity.magnitude > 4f)
            {
                TriggerWipeout("CRASHED");
            }
        }

        public void TriggerWipeout(string reason)
        {
            if (Time.time - lastRespawnTime < respawnCooldown)
            {
                return;
            }

            RespawnAtPose(lastSafePos + Vector3.up * 1.1f, lastSafeRot);
            OnWipeout?.Invoke(reason);
        }

        public void SetSummitPose(Vector3 position, Quaternion rotation, bool respawnNow = false)
        {
            summitSpawnPos = position;
            summitSpawnRot = rotation;
            lastSafePos = position;
            lastSafeRot = rotation;
            if (respawnNow)
            {
                RespawnAtPose(position, rotation);
            }
        }

        public void SetSafeCheckpoint(Vector3 position, Quaternion rotation)
        {
            lastSafePos = position;
            lastSafeRot = rotation;
        }

        public void RespawnAtSummit()
        {
            if (RidersMobile.World.WorldStreamer.Instance != null &&
                RidersMobile.World.CheckpointSystem.Instance != null)
            {
                RidersMobile.World.CheckpointSystem.Instance.TeleportToPeak();
                return;
            }

            lastSafePos = summitSpawnPos;
            lastSafeRot = summitSpawnRot;
            RespawnAtPose(summitSpawnPos, summitSpawnRot);
            OnSummitReset?.Invoke();
        }

        private void RespawnAtPose(Vector3 position, Quaternion rotation)
        {
            lastRespawnTime = Time.time;
            IsAirborne = false;
            notGroundedTimer = 0f;
            AirTime = 0f;
            CompletedFlips = 0;
            CompletedSpins = 0;
            accumulatedPitchDeg = 0f;
            accumulatedYawDeg = 0f;

            rb.position = position;
            rb.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            previousRotation = rotation;

            rb.angularVelocity = Vector3.zero;
            rb.linearVelocity = (rotation * Vector3.forward) * respawnRollSpeed;
        }
    }
}
