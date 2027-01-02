using RidersMobile.UI;
using UnityEngine;

namespace RidersMobile.Vehicles
{
    public class BikeController : ArcadeVehicleBase
    {
        [Header("Bike Drive & Steering")]
        [SerializeField] private float throttleAccel = 10.5f;
        [SerializeField] private float coastDownhillAssist = 1.8f;
        [SerializeField] private float brakeDecel = 19.0f;
        [SerializeField] private float boostAccel = 10.5f;
        [SerializeField] private float lateralGrip = 11.5f;
        [SerializeField] private float steerYawRateDeg = 84f;
        [SerializeField] private float jumpVelocityChange = 6.8f;

        [Header("Bike Visual References")]
        [SerializeField] private Transform bikeVisualRoot;
        [SerializeField] private Transform handlebarPivot;
        [SerializeField] private Transform frontWheelVisual;
        [SerializeField] private Transform rearWheelVisual;
        [SerializeField] private float wheelRadius = 0.35f;
        [SerializeField] private float maxVisualLeanDeg = 22f;
        [SerializeField] private float maxHandlebarSteerDeg = 26f;

        public override float LateralLandingToleranceDeg => 60f;

        private readonly Vector3[] wheelAnchors =
        {
            new Vector3(0f, 0.70f, 0.80f),
            new Vector3(0f, 0.70f, -0.80f)
        };

        private float currentSteerInput;
        private float visualLean;
        private float wheelSpinAngle;

        private void Reset()
        {
            restLength = 0.78f;
            springTravel = 0.35f;
            springStiffness = 22000f;
            damperStiffness = 2600f;
            maxForcePerRay = 4800f;
            uprightTorque = 700f;
            uprightDamping = 105f;
            maxSpeed = 20.5f;
            boostMaxSpeed = 26.0f;
        }

        public void SetVisualReferences(Transform visualRoot, Transform handlebars, Transform frontWheel, Transform rearWheel)
        {
            bikeVisualRoot = visualRoot;
            handlebarPivot = handlebars;
            frontWheelVisual = frontWheel;
            rearWheelVisual = rearWheel;
        }

        private void FixedUpdate()
        {
            SolveSuspension(wheelAnchors);

            MobileInputManager input = MobileInputManager.Instance;
            Vector2 move = input != null ? input.MoveInput : Vector2.zero;
            bool boosting = input != null && input.BoostHeld;
            bool brakeHeld = input != null && input.BrakeHeld;
            currentSteerInput = move.x;

            if (IsGrounded)
            {
                ApplyGroundedUprightTorque();
                ApplyLateralGrip(lateralGrip);
                ApplyBikeDriveAndSteer(move, boosting, brakeHeld);
            }
            else if (boosting)
            {
                Rb.AddForce(transform.forward * (boostAccel * 0.35f), ForceMode.Acceleration);
            }

            float targetWheelie = 0f;
            if (IsGrounded)
            {
                if (boosting && move.y > 0.35f && ForwardSpeed > 4.0f) targetWheelie = -22f;
                else if (brakeHeld && ForwardSpeed > 7.5f) targetWheelie = 11f;
            }
            WheeliePitchDeg = Mathf.Lerp(WheeliePitchDeg, targetWheelie, 6.5f * Time.fixedDeltaTime);

            if (input != null && CanJumpNow && input.ConsumeJumpBuffer())
            {
                PerformBunnyHop();
            }

            ClampSpeed(boosting);
        }

        private void ApplyBikeDriveAndSteer(Vector2 move, bool boosting, bool brakeHeld)
        {
            Vector3 slopeForward = Vector3.ProjectOnPlane(transform.forward, GroundNormal).normalized;
            if (slopeForward.sqrMagnitude < 0.001f)
            {
                slopeForward = transform.forward;
            }

            float forwardSpeed = Vector3.Dot(Rb.linearVelocity, slopeForward);

            if (move.y > 0.05f && !brakeHeld)
            {
                Rb.AddForce(slopeForward * (throttleAccel * move.y), ForceMode.Acceleration);
            }
            else if (brakeHeld || move.y < -0.1f)
            {
                float brakeAmount = brakeHeld ? 1f : -move.y;
                if (forwardSpeed > 1.2f)
                {
                    Rb.AddForce(-slopeForward * (brakeDecel * brakeAmount), ForceMode.Acceleration);
                }
                else
                {
                    Rb.AddForce(slopeForward * (throttleAccel * -0.35f * brakeAmount), ForceMode.Acceleration);
                }
            }
            else
            {
                if (slopeForward.y < -0.04f)
                {
                    Rb.AddForce(slopeForward * coastDownhillAssist, ForceMode.Acceleration);
                }
                else if (Mathf.Abs(move.x) > 0.2f && forwardSpeed < 9.5f)
                {
                    // Gentle auto-pedal cruise when steering across flat open-world meadows
                    Rb.AddForce(slopeForward * (throttleAccel * 0.45f), ForceMode.Acceleration);
                }
                // Realistic rolling resistance on flats/uphills
                Rb.AddForce(-slopeForward * (forwardSpeed * 0.045f), ForceMode.Acceleration);
            }

            if (boosting && !brakeHeld)
            {
                Rb.AddForce(slopeForward * boostAccel, ForceMode.Acceleration);
            }

            float driftBoost = brakeHeld ? 1.28f : 1.0f;
            float speedFactor = Mathf.Clamp01(Rb.linearVelocity.magnitude / 10f + 0.35f);
            float yawDelta = move.x * steerYawRateDeg * driftBoost * speedFactor * Time.fixedDeltaTime;
            Quaternion yawRot = Quaternion.AngleAxis(yawDelta, GroundNormal);
            Rb.MoveRotation(yawRot * Rb.rotation);
        }

        private void PerformBunnyHop()
        {
            Vector3 jumpDir = (GroundNormal + Vector3.up * 0.65f).normalized;
            Rb.AddForce(jumpDir * jumpVelocityChange, ForceMode.VelocityChange);
            SuppressSuspensionAfterJump();
        }

        private void LateUpdate()
        {
            if (bikeVisualRoot != null)
            {
                float targetLean = -currentSteerInput * maxVisualLeanDeg * (IsGrounded ? 1f : 0.35f);
                visualLean = Mathf.Lerp(visualLean, targetLean, 10f * Time.deltaTime);
                bikeVisualRoot.localRotation = Quaternion.Euler(WheeliePitchDeg, 0f, visualLean);
            }

            if (handlebarPivot != null)
            {
                float targetSteer = currentSteerInput * maxHandlebarSteerDeg;
                handlebarPivot.localRotation = Quaternion.Euler(-16f, targetSteer, 0f);
            }

            float fwdSpeed = ForwardSpeed;
            if (Mathf.Abs(fwdSpeed) > 0.1f)
            {
                float circumference = 2f * Mathf.PI * Mathf.Max(wheelRadius, 0.1f);
                wheelSpinAngle += (fwdSpeed / circumference) * 360f * Time.deltaTime;
            }

            if (frontWheelVisual != null)
            {
                frontWheelVisual.localRotation = Quaternion.Euler(wheelSpinAngle, 0f, 90f);
            }

            if (rearWheelVisual != null)
            {
                rearWheelVisual.localRotation = Quaternion.Euler(wheelSpinAngle, 0f, 90f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            DrawSuspensionGizmos(wheelAnchors, new Color(1f, 0.6f, 0.15f, 0.9f));
        }
    }
}
