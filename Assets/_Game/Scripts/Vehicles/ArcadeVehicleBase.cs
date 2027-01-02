using UnityEngine;

namespace RidersMobile.Vehicles
{
    [RequireComponent(typeof(Rigidbody))]
    public abstract class ArcadeVehicleBase : MonoBehaviour
    {
        [Header("Suspension")]
        [SerializeField] protected float restLength = 0.80f;
        [SerializeField] protected float springTravel = 0.35f;
        [SerializeField] protected float springStiffness = 22000f;
        [SerializeField] protected float damperStiffness = 2600f;
        [SerializeField] protected float maxForcePerRay = 4500f;
        [SerializeField] protected float jumpSuppressDuration = 0.18f;
        [SerializeField] protected float coyoteTime = 0.15f;
        [SerializeField] protected LayerMask groundMask = ~0;

        [Header("Upright Alignment (Grounded Only)")]
        [SerializeField] protected float uprightTorque = 650f;
        [SerializeField] protected float uprightDamping = 95f;

        [Header("Speed Limits")]
        [SerializeField] protected float maxSpeed = 48f;
        [SerializeField] protected float boostMaxSpeed = 64f;

        public Rigidbody Rb { get; private set; }
        public bool IsGrounded { get; protected set; }
        public Vector3 GroundNormal { get; protected set; } = Vector3.up;
        public float GroundedRatio { get; protected set; }
        public float CurrentSpeed => Rb != null ? Rb.linearVelocity.magnitude : 0f;
        public float ForwardSpeed => Rb != null ? Vector3.Dot(Rb.linearVelocity, transform.forward) : 0f;
        public float SuspensionPitchDeg { get; protected set; }
        public float SuspensionOffsetY { get; protected set; }
        public float WheeliePitchDeg { get; protected set; }
        public bool IsWheelieActive => WheeliePitchDeg < -12f;
        public abstract float LateralLandingToleranceDeg { get; }

        protected float GetBiomeGripMultiplier()
        {
            if (RidersMobile.World.WorldStreamer.Instance == null) return 1f;
            switch (RidersMobile.World.WorldStreamer.Instance.ActiveMapId)
            {
                case RidersMobile.Player.MapId.AlpinePeaks: return 0.86f; // Drifty packed snow & ice
                case RidersMobile.Player.MapId.PineValley: return 1.12f;  // Tacky forest loam
                default: return 1.00f;
            }
        }
        public bool CanJumpNow => !IsJumpSuppressed && (IsGrounded || (Time.time - lastGroundedTime) <= coyoteTime);
        protected bool IsJumpSuppressed => Time.time < jumpSuppressUntil;

        protected float lastGroundedTime = -999f;
        protected float jumpSuppressUntil = -999f;

        private readonly RaycastHit[] raycastHitsBuffer = new RaycastHit[8];
        private Transform cachedRoot;

        protected virtual void Awake()
        {
            Rb = GetComponent<Rigidbody>();
            cachedRoot = transform.root;
        }

        public virtual void OnGearActivated(Vector3 preservedLinearVelocity, Vector3 preservedAngularVelocity)
        {
            if (Rb == null)
            {
                Rb = GetComponent<Rigidbody>();
            }

            Rb.linearVelocity = preservedLinearVelocity;
            Rb.angularVelocity = preservedAngularVelocity;
        }

        public virtual void ApplySpeedBoost(float bonusSpeed, float maxBoostedSpeed)
        {
            if (Rb == null)
            {
                return;
            }

            Vector3 vel = Rb.linearVelocity;
            Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, GroundNormal).normalized;
            if (flatForward.sqrMagnitude < 0.001f)
            {
                flatForward = transform.forward;
            }

            Vector3 boostDir = vel.sqrMagnitude > 4f ? vel.normalized : flatForward;
            vel += boostDir * bonusSpeed;

            float cap = Mathf.Max(maxBoostedSpeed, boostMaxSpeed);
            if (vel.magnitude > cap)
            {
                vel = vel.normalized * cap;
            }

            Rb.linearVelocity = vel;
        }

        protected void SuppressSuspensionAfterJump()
        {
            jumpSuppressUntil = Time.time + jumpSuppressDuration;
            IsGrounded = false;
            lastGroundedTime = -999f;
        }

        protected void SolveSuspension(Vector3[] localAnchors)
        {
            if (Rb == null || localAnchors == null || localAnchors.Length == 0)
            {
                return;
            }

            if (IsJumpSuppressed)
            {
                IsGrounded = false;
                GroundedRatio = 0f;
                GroundNormal = Vector3.up;
                return;
            }

            float maxRayDist = restLength + springTravel;
            Vector3 downDir = -transform.up;
            int hits = 0;
            Vector3 normalSum = Vector3.zero;

            for (int i = 0; i < localAnchors.Length; i++)
            {
                Vector3 worldAnchor = transform.TransformPoint(localAnchors[i]);
                bool foundHit = TryRaycastIgnoringSelf(worldAnchor, downDir, maxRayDist, out RaycastHit bestHit);

                if (foundHit)
                {
                    hits++;
                    normalSum += bestHit.normal;

                    float compression = restLength - bestHit.distance;
                    if (compression > 0f)
                    {
                        float springVel = Vector3.Dot(transform.up, Rb.GetPointVelocity(worldAnchor));
                        float force = Mathf.Clamp(
                            compression * springStiffness - springVel * damperStiffness,
                            0f,
                            maxForcePerRay);

                        Rb.AddForceAtPosition(transform.up * force, worldAnchor, ForceMode.Force);
                    }
                }
            }

            GroundedRatio = hits / (float)localAnchors.Length;
            IsGrounded = hits > 0;

            if (IsGrounded)
            {
                GroundNormal = normalSum.normalized;
                lastGroundedTime = Time.time;
            }
            else
            {
                GroundNormal = Vector3.up;
            }
        }

        private bool TryRaycastIgnoringSelf(Vector3 origin, Vector3 direction, float maxDistance, out RaycastHit closestHit)
        {
            int count = Physics.RaycastNonAlloc(
                origin,
                direction,
                raycastHitsBuffer,
                maxDistance,
                groundMask,
                QueryTriggerInteraction.Ignore);

            bool found = false;
            float closestDist = float.MaxValue;
            closestHit = default;

            if (cachedRoot == null)
            {
                cachedRoot = transform.root;
            }

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = raycastHitsBuffer[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(cachedRoot))
                {
                    continue;
                }

                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    closestHit = hit;
                    found = true;
                }
            }

            return found;
        }

        protected void ApplyGroundedUprightTorque()
        {
            if (!IsGrounded || Rb == null)
            {
                return;
            }

            Vector3 alignAxis = Vector3.Cross(transform.up, GroundNormal);
            Vector3 torque = alignAxis * uprightTorque - Rb.angularVelocity * uprightDamping;
            Rb.AddTorque(torque, ForceMode.Force);
        }

        protected void ApplyLateralGrip(float gripStrength)
        {
            if (!IsGrounded || Rb == null)
            {
                return;
            }

            Vector3 rightOnSlope = Vector3.ProjectOnPlane(transform.right, GroundNormal).normalized;
            float lateralSpeed = Vector3.Dot(Rb.linearVelocity, rightOnSlope);
            Vector3 correction = -rightOnSlope * (lateralSpeed * gripStrength);
            Rb.AddForce(correction, ForceMode.Acceleration);
        }

        protected void ClampSpeed(bool boosting)
        {
            float cap = boosting ? boostMaxSpeed : maxSpeed;
            if (Rb.linearVelocity.sqrMagnitude > cap * cap)
            {
                Rb.linearVelocity = Rb.linearVelocity.normalized * cap;
            }
        }

        protected void DrawSuspensionGizmos(Vector3[] localAnchors, Color rayColor)
        {
            if (localAnchors == null)
            {
                return;
            }

            Gizmos.color = rayColor;
            float maxRayDist = restLength + springTravel;
            for (int i = 0; i < localAnchors.Length; i++)
            {
                Vector3 origin = transform.TransformPoint(localAnchors[i]);
                Gizmos.DrawWireSphere(origin, 0.06f);
                Gizmos.DrawLine(origin, origin - transform.up * maxRayDist);
            }
        }
    }
}
