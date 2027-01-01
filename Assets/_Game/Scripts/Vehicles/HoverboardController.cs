using RidersMobile.UI;
using UnityEngine;

namespace RidersMobile.Vehicles
{
    public class HoverboardController : ArcadeVehicleBase
    {
        [Header("Hoverboard Drive & Carving")]
        [SerializeField] private float thrustAccel = 11.5f;
        [SerializeField] private float coastDownhillAssist = 2.2f;
        [SerializeField] private float brakeDecel = 14.0f;
        [SerializeField] private float lateralGrip = 3.2f;
        [SerializeField] private float steerYawRateDeg = 94f;
        [SerializeField] private float jumpVelocityChange = 7.4f;

        [Header("Gliding & Air Boost")]
        [SerializeField] private float glideLiftFactor = 0.32f;
        [SerializeField] private float airBoostAccel = 12.5f;
        [SerializeField] private float airBoostUpwardAccel = 3.6f;

        [Header("Hoverboard Visual References")]
        [SerializeField] private Transform boardVisualRoot;
        [SerializeField] private Transform leftThrusterVisual;
        [SerializeField] private Transform rightThrusterVisual;
        [SerializeField] private float hoverBobAmplitude = 0.06f;
        [SerializeField] private float hoverBobFrequency = 4.2f;
        [SerializeField] private float maxVisualBankDeg = 28f;

        public override float LateralLandingToleranceDeg => 80f;

        private readonly Vector3[] hoverAnchors =
        {
            new Vector3(-0.38f, 0.70f, 0.82f),
            new Vector3( 0.38f, 0.70f, 0.82f),
            new Vector3(-0.38f, 0.70f, -0.82f),
            new Vector3( 0.38f, 0.70f, -0.82f)
        };

        private float currentSteerInput;
        private bool isBoostingVisual;
        private float visualBank;
        private Vector3 baseBoardLocalPos;
        private Vector3 baseThrusterScale = Vector3.one;
        private bool visualsCached;

        private void Reset()
        {
            restLength = 0.90f;
            springTravel = 0.45f;
            springStiffness = 11500f;
            damperStiffness = 1450f;
            maxForcePerRay = 3200f;
            uprightTorque = 560f;
            uprightDamping = 78f;
            maxSpeed = 22.5f;
            boostMaxSpeed = 28.5f;
        }

        public void SetVisualReferences(Transform boardRoot, Transform leftThruster, Transform rightThruster)
        {
            boardVisualRoot = boardRoot;
            leftThrusterVisual = leftThruster;
            rightThrusterVisual = rightThruster;
            visualsCached = false;
            CacheVisualDefaults();
        }

        protected override void Awake()
        {
            base.Awake();
            CacheVisualDefaults();
        }

        private void CacheVisualDefaults()
        {
            if (visualsCached)
            {
                return;
            }

            if (boardVisualRoot != null)
            {
                baseBoardLocalPos = boardVisualRoot.localPosition;
            }

            if (leftThrusterVisual != null)
            {
                baseThrusterScale = leftThrusterVisual.localScale;
            }

            visualsCached = true;
        }

        private void FixedUpdate()
        {
            SolveSuspension(hoverAnchors);

            MobileInputManager input = MobileInputManager.Instance;
            Vector2 move = input != null ? input.MoveInput : Vector2.zero;
            bool boosting = input != null && input.BoostHeld;
            currentSteerInput = move.x;
            isBoostingVisual = boosting;

            if (IsGrounded)
            {
                ApplyGroundedUprightTorque();
                ApplyLateralGrip(lateralGrip);
                ApplyHoverDriveAndSteer(move, boosting);
            }
            else
            {
                ApplyAirGlideAndBoost(boosting);
            }

            if (input != null && CanJumpNow && input.ConsumeJumpBuffer())
            {
                PerformHoverJump();
            }

            ClampSpeed(boosting);
        }

        private void ApplyHoverDriveAndSteer(Vector2 move, bool boosting)
        {
            Vector3 slopeForward = Vector3.ProjectOnPlane(transform.forward, GroundNormal).normalized;
            if (slopeForward.sqrMagnitude < 0.001f)
            {
                slopeForward = transform.forward;
            }

            float forwardSpeed = Vector3.Dot(Rb.linearVelocity, slopeForward);

            if (move.y > 0.05f)
            {
                Rb.AddForce(slopeForward * (thrustAccel * move.y), ForceMode.Acceleration);
            }
            else if (move.y < -0.1f)
            {
                if (forwardSpeed > 1.5f)
                {
                    Rb.AddForce(-slopeForward * (brakeDecel * -move.y), ForceMode.Acceleration);
                }
                else
                {
                    Rb.AddForce(slopeForward * (thrustAccel * 0.35f * move.y), ForceMode.Acceleration);
                }
            }
            else if (slopeForward.y < -0.04f)
            {
                Rb.AddForce(slopeForward * coastDownhillAssist, ForceMode.Acceleration);
            }

            if (boosting)
            {
                Rb.AddForce(slopeForward * airBoostAccel, ForceMode.Acceleration);
            }

            float speedFactor = Mathf.Clamp01(Rb.linearVelocity.magnitude / 14f + 0.45f);
            float yawDelta = move.x * steerYawRateDeg * speedFactor * Time.fixedDeltaTime;
            Quaternion yawRot = Quaternion.AngleAxis(yawDelta, GroundNormal);
            Rb.MoveRotation(yawRot * Rb.rotation);
        }

        private void ApplyAirGlideAndBoost(bool boosting)
        {
            if (Rb.linearVelocity.y < 0f)
            {
                float lift = Mathf.Abs(Physics.gravity.y) * glideLiftFactor;
                Rb.AddForce(Vector3.up * lift, ForceMode.Acceleration);
            }

            if (boosting)
            {
                Vector3 boostForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                if (boostForward.sqrMagnitude < 0.001f)
                {
                    boostForward = transform.forward;
                }

                Rb.AddForce(boostForward * airBoostAccel + Vector3.up * airBoostUpwardAccel, ForceMode.Acceleration);
            }
        }

        private void PerformHoverJump()
        {
            Vector3 jumpDir = (GroundNormal + Vector3.up * 0.72f).normalized;
            Rb.AddForce(jumpDir * jumpVelocityChange, ForceMode.VelocityChange);
            SuppressSuspensionAfterJump();
        }

        private void LateUpdate()
        {
            CacheVisualDefaults();

            if (boardVisualRoot != null)
            {
                float bob = IsGrounded ? Mathf.Sin(Time.time * hoverBobFrequency) * hoverBobAmplitude : 0f;
                boardVisualRoot.localPosition = baseBoardLocalPos + new Vector3(0f, bob, 0f);

                float targetBank = -currentSteerInput * maxVisualBankDeg * (IsGrounded ? 1f : 0.4f);
                visualBank = Mathf.Lerp(visualBank, targetBank, 9f * Time.deltaTime);
                boardVisualRoot.localRotation = Quaternion.Euler(0f, 0f, visualBank);
            }

            float pulse = isBoostingVisual
                ? 1.55f + Mathf.Sin(Time.time * 28f) * 0.25f
                : 1.0f + Mathf.Sin(Time.time * 8f) * 0.08f;
            Vector3 targetScale = baseThrusterScale * pulse;

            if (leftThrusterVisual != null)
            {
                leftThrusterVisual.localScale = Vector3.Lerp(leftThrusterVisual.localScale, targetScale, 16f * Time.deltaTime);
            }

            if (rightThrusterVisual != null)
            {
                rightThrusterVisual.localScale = Vector3.Lerp(rightThrusterVisual.localScale, targetScale, 16f * Time.deltaTime);
            }
        }

        private void OnDrawGizmosSelected()
        {
            DrawSuspensionGizmos(hoverAnchors, new Color(0.15f, 0.92f, 1f, 0.9f));
        }
    }
}
