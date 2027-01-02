using RidersMobile.UI;
using UnityEngine;

namespace RidersMobile.Vehicles
{
    /// <summary>
    /// 450cc Enduro Dirt Motorcycle with independent front/rear suspension pitch,
    /// throttle squat, brake nose-dive, spinning circular knobby wheels, and
    /// biome-reactive rear-wheel drift grip.
    /// </summary>
    public class MotoController : ArcadeVehicleBase
    {
        [Header("Enduro Moto Drive & Steering")]
        [SerializeField] private float throttleAccel = 14.8f;
        [SerializeField] private float coastDownhillAssist = 2.0f;
        [SerializeField] private float brakeDecel = 21.0f;
        [SerializeField] private float boostAccel = 13.5f;
        [SerializeField] private float lateralGrip = 12.2f;
        [SerializeField] private float steerYawRateDeg = 88f;
        [SerializeField] private float jumpVelocityChange = 7.3f;

        [Header("Visual References")]
        [SerializeField] private Transform motoVisualRoot;
        [SerializeField] private Transform steeringPivot;
        [SerializeField] private Transform frontWheelVisual;
        [SerializeField] private Transform rearWheelVisual;
        [SerializeField] private float wheelRadius = 0.37f;
        [SerializeField] private float maxVisualLeanDeg = 26f;
        [SerializeField] private float maxHandlebarSteerDeg = 24f;

        public override float LateralLandingToleranceDeg => 62f;

        private readonly Vector3[] wheelAnchors =
        {
            new Vector3(0f, 0.72f, 0.74f),
            new Vector3(0f, 0.72f, -0.72f)
        };

        private float currentSteerInput;
        private float visualLean;
        private float wheelSpinAngle;
        private float pitchSmoothed;
        private float heaveSmoothed;
        private Vector3 baseVisualLocalPos;
        private bool baseCached;

        private void Reset()
        {
            restLength = 0.78f;
            springTravel = 0.38f;
            springStiffness = 24000f;
            damperStiffness = 2900f;
            maxForcePerRay = 5200f;
            uprightTorque = 740f;
            uprightDamping = 112f;
            maxSpeed = 24.5f;
            boostMaxSpeed = 31.0f;
        }

        public void SetVisualReferences(Transform visualRoot, Transform steering, Transform frontWheel, Transform rearWheel)
        {
            motoVisualRoot = visualRoot;
            steeringPivot = steering;
            frontWheelVisual = frontWheel;
            rearWheelVisual = rearWheel;
            baseCached = false;
            CacheBasePos();
        }

        protected override void Awake()
        {
            base.Awake();
            CacheBasePos();
        }

        private void CacheBasePos()
        {
            if (baseCached || motoVisualRoot == null) return;
            baseVisualLocalPos = motoVisualRoot.localPosition;
            baseCached = true;
        }

        private void FixedUpdate()
        {
            SolveSuspension(wheelAnchors);

            MobileInputManager input = MobileInputManager.Instance;
            Vector2 move = input != null ? input.MoveInput : Vector2.zero;
            bool boosting = input != null && input.BoostHeld;
            bool brakeHeld = input != null && input.BrakeHeld;
            currentSteerInput = move.x;

            float gripMult = GetBiomeGripMultiplier();
            float targetPitch = 0f;
            float targetHeave = 0f;

            if (IsGrounded)
            {
                ApplyGroundedUprightTorque();
                ApplyLateralGrip(lateralGrip * gripMult * (brakeHeld ? 0.55f : 1f));
                ApplyDrive(move, boosting, brakeHeld, out targetPitch, out targetHeave);
            }
            else if (boosting)
            {
                Rb.AddForce(transform.forward * (boostAccel * 0.42f), ForceMode.Acceleration);
                targetPitch = -4.5f;
            }

            SuspensionPitchDeg = Mathf.Lerp(SuspensionPitchDeg, targetPitch, 10f * Time.fixedDeltaTime);
            SuspensionOffsetY = Mathf.Lerp(SuspensionOffsetY, targetHeave, 12f * Time.fixedDeltaTime);

            // Balanced rear-wheel Wheelie (Boost + Push forward/up) & front-wheel Stoppie (Brake hard at speed)!
            float targetWheelie = 0f;
            if (IsGrounded)
            {
                if (boosting && move.y > 0.35f && ForwardSpeed > 4.5f) targetWheelie = -25f;
                else if (brakeHeld && ForwardSpeed > 8.5f) targetWheelie = 13f;
            }
            WheeliePitchDeg = Mathf.Lerp(WheeliePitchDeg, targetWheelie, 6.5f * Time.fixedDeltaTime);

            if (input != null && CanJumpNow && input.ConsumeJumpBuffer())
            {
                Vector3 jumpDir = (GroundNormal + Vector3.up * 0.68f).normalized;
                Rb.AddForce(jumpDir * jumpVelocityChange, ForceMode.VelocityChange);
                SuppressSuspensionAfterJump();
            }

            ClampSpeed(boosting);
        }

        private void ApplyDrive(Vector2 move, bool boosting, bool brakeHeld, out float targetPitch, out float targetHeave)
        {
            targetPitch = 0f;
            targetHeave = 0f;

            Vector3 slopeForward = Vector3.ProjectOnPlane(transform.forward, GroundNormal).normalized;
            if (slopeForward.sqrMagnitude < 0.001f) slopeForward = transform.forward;
            float forwardSpeed = Vector3.Dot(Rb.linearVelocity, slopeForward);

            if (move.y > 0.05f && !brakeHeld)
            {
                // Effortless steep hill climbing across all 360° mountain slopes!
                float hillBoost = slopeForward.y > 0.08f ? 1.25f : 1.0f;
                Rb.AddForce(slopeForward * (throttleAccel * move.y * hillBoost), ForceMode.Acceleration);
                targetPitch = -4.8f * move.y;
                targetHeave = -0.025f * move.y;
            }
            else if (brakeHeld || move.y < -0.1f)
            {
                float brakeAmt = brakeHeld ? 1f : -move.y;
                if (forwardSpeed > 1.2f)
                {
                    Rb.AddForce(-slopeForward * (brakeDecel * brakeAmt), ForceMode.Acceleration);
                    targetPitch = 6.2f * brakeAmt; // Nose dive under front disc brake!
                    targetHeave = -0.04f * brakeAmt;
                }
                else
                {
                    Rb.AddForce(slopeForward * (-throttleAccel * 0.32f * brakeAmt), ForceMode.Acceleration);
                }
            }
            else
            {
                if (slopeForward.y < -0.04f)
                {
                    Rb.AddForce(slopeForward * coastDownhillAssist, ForceMode.Acceleration);
                }
                else if (Mathf.Abs(move.x) > 0.2f && forwardSpeed < 10.5f)
                {
                    Rb.AddForce(slopeForward * (throttleAccel * 0.48f), ForceMode.Acceleration);
                }
                Rb.AddForce(-slopeForward * (forwardSpeed * 0.042f), ForceMode.Acceleration);
            }

            if (boosting && !brakeHeld)
            {
                Rb.AddForce(slopeForward * boostAccel, ForceMode.Acceleration);
                targetPitch -= 4.2f;
            }

            float driftBoost = brakeHeld ? 1.34f : 1.0f;
            float speedFactor = Mathf.Clamp01(Rb.linearVelocity.magnitude / 10f + 0.38f);
            float yawDelta = move.x * steerYawRateDeg * driftBoost * speedFactor * Time.fixedDeltaTime;
            Rb.MoveRotation(Quaternion.AngleAxis(yawDelta, GroundNormal) * Rb.rotation);
        }

        private void LateUpdate()
        {
            CacheBasePos();
            float dt = Time.deltaTime;
            pitchSmoothed = Mathf.Lerp(pitchSmoothed, SuspensionPitchDeg, 10f * dt);
            heaveSmoothed = Mathf.Lerp(heaveSmoothed, SuspensionOffsetY, 12f * dt);

            if (motoVisualRoot != null)
            {
                float targetLean = -currentSteerInput * maxVisualLeanDeg * (IsGrounded ? 1f : 0.35f);
                visualLean = Mathf.Lerp(visualLean, targetLean, 10f * dt);
                motoVisualRoot.localPosition = baseVisualLocalPos + new Vector3(0f, heaveSmoothed, 0f);
                motoVisualRoot.localRotation = Quaternion.Euler(pitchSmoothed + WheeliePitchDeg, 0f, visualLean);
            }

            if (steeringPivot != null)
            {
                steeringPivot.localRotation = Quaternion.Euler(0f, currentSteerInput * maxHandlebarSteerDeg, 0f);
            }

            float fwdSpeed = ForwardSpeed;
            if (Mathf.Abs(fwdSpeed) > 0.08f)
            {
                float circumference = 2f * Mathf.PI * Mathf.Max(wheelRadius, 0.1f);
                wheelSpinAngle += (fwdSpeed / circumference) * 360f * dt;
            }
            Quaternion spin = Quaternion.AngleAxis(wheelSpinAngle, Vector3.right);
            if (frontWheelVisual != null) frontWheelVisual.localRotation = spin;
            if (rearWheelVisual != null) rearWheelVisual.localRotation = spin;
        }

        private void OnDrawGizmosSelected()
        {
            DrawSuspensionGizmos(wheelAnchors, new Color(1f, 0.25f, 0.18f, 0.9f));
        }
    }
}
