using RidersMobile.UI;
using UnityEngine;

namespace RidersMobile.Vehicles
{
    /// <summary>
    /// 4x4 All-Terrain Quad ATV with 4-corner raycast suspension, massive hill-climbing
    /// torque for 360° open-world mountain exploration, front steering knuckles, and
    /// 4 independently spinning fat knobby wheels.
    /// </summary>
    public class AtvController : ArcadeVehicleBase
    {
        [Header("4x4 Quad ATV Drive & Steering")]
        [SerializeField] private float throttleAccel = 15.8f;
        [SerializeField] private float coastDownhillAssist = 1.6f;
        [SerializeField] private float brakeDecel = 22.0f;
        [SerializeField] private float boostAccel = 12.2f;
        [SerializeField] private float lateralGrip = 13.5f;
        [SerializeField] private float steerYawRateDeg = 76f;
        [SerializeField] private float jumpVelocityChange = 6.2f;

        [Header("Visual References")]
        [SerializeField] private Transform atvVisualRoot;
        [SerializeField] private Transform steeringPivot;
        [SerializeField] private Transform steerKnuckleL;
        [SerializeField] private Transform steerKnuckleR;
        [SerializeField] private Transform frontLeftWheel;
        [SerializeField] private Transform frontRightWheel;
        [SerializeField] private Transform rearLeftWheel;
        [SerializeField] private Transform rearRightWheel;
        [SerializeField] private float wheelRadius = 0.34f;
        [SerializeField] private float maxBodyRollDeg = 9.5f;
        [SerializeField] private float maxSteerDeg = 26f;

        public override float LateralLandingToleranceDeg => 72f;

        private readonly Vector3[] wheelAnchors =
        {
            new Vector3(-0.56f, 0.72f,  0.72f),
            new Vector3( 0.56f, 0.72f,  0.72f),
            new Vector3(-0.56f, 0.72f, -0.72f),
            new Vector3( 0.56f, 0.72f, -0.72f)
        };

        private float currentSteerInput;
        private float visualRoll;
        private float pitchSmoothed;
        private float heaveSmoothed;
        private float wheelSpinAngle;
        private Vector3 baseVisualLocalPos;
        private bool baseCached;

        private void Reset()
        {
            restLength = 0.76f;
            springTravel = 0.38f;
            springStiffness = 20500f;
            damperStiffness = 2500f;
            maxForcePerRay = 4600f;
            uprightTorque = 860f;
            uprightDamping = 125f;
            maxSpeed = 23.0f;
            boostMaxSpeed = 29.5f;
        }

        public void SetVisualReferences(
            Transform visualRoot,
            Transform steering,
            Transform knuckleL, Transform knuckleR,
            Transform fl, Transform fr, Transform rl, Transform rr)
        {
            atvVisualRoot = visualRoot;
            steeringPivot = steering;
            steerKnuckleL = knuckleL;
            steerKnuckleR = knuckleR;
            frontLeftWheel = fl;
            frontRightWheel = fr;
            rearLeftWheel = rl;
            rearRightWheel = rr;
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
            if (baseCached || atvVisualRoot == null) return;
            baseVisualLocalPos = atvVisualRoot.localPosition;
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
                ApplyLateralGrip(lateralGrip * gripMult * (brakeHeld ? 0.48f : 1f));
                ApplyDrive(move, boosting, brakeHeld, out targetPitch, out targetHeave);
            }
            else if (boosting)
            {
                Rb.AddForce(transform.forward * (boostAccel * 0.30f), ForceMode.Acceleration);
            }

            SuspensionPitchDeg = Mathf.Lerp(SuspensionPitchDeg, targetPitch, 9f * Time.fixedDeltaTime);
            SuspensionOffsetY = Mathf.Lerp(SuspensionOffsetY, targetHeave, 12f * Time.fixedDeltaTime);

            if (input != null && CanJumpNow && input.ConsumeJumpBuffer())
            {
                Vector3 jumpDir = (GroundNormal + Vector3.up * 0.65f).normalized;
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
                float hillTorque = slopeForward.y > 0.08f ? 1.40f : 1.0f;
                Rb.AddForce(slopeForward * (throttleAccel * move.y * hillTorque), ForceMode.Acceleration);
                targetPitch = -3.8f * move.y;
                targetHeave = -0.02f * move.y;
            }
            else if (brakeHeld || move.y < -0.1f)
            {
                float brakeAmt = brakeHeld ? 1f : -move.y;
                if (forwardSpeed > 1.2f)
                {
                    Rb.AddForce(-slopeForward * (brakeDecel * brakeAmt), ForceMode.Acceleration);
                    targetPitch = 5.0f * brakeAmt;
                    targetHeave = -0.03f * brakeAmt;
                }
                else
                {
                    Rb.AddForce(slopeForward * (-throttleAccel * 0.45f * brakeAmt), ForceMode.Acceleration);
                }
            }
            else
            {
                if (slopeForward.y < -0.05f) Rb.AddForce(slopeForward * coastDownhillAssist, ForceMode.Acceleration);
                else if (Mathf.Abs(move.x) > 0.2f && forwardSpeed < 9.5f) Rb.AddForce(slopeForward * (throttleAccel * 0.45f), ForceMode.Acceleration);
                Rb.AddForce(-slopeForward * (forwardSpeed * 0.052f), ForceMode.Acceleration);
            }

            if (boosting && !brakeHeld)
            {
                Rb.AddForce(slopeForward * boostAccel, ForceMode.Acceleration);
                targetPitch -= 3.2f;
            }

            float driftBoost = brakeHeld ? 1.42f : 1.0f;
            float speedFactor = Mathf.Clamp01(Rb.linearVelocity.magnitude / 11f + 0.42f);
            float yawDelta = move.x * steerYawRateDeg * driftBoost * speedFactor * Time.fixedDeltaTime;
            Rb.MoveRotation(Quaternion.AngleAxis(yawDelta, GroundNormal) * Rb.rotation);
        }

        private void LateUpdate()
        {
            CacheBasePos();
            float dt = Time.deltaTime;
            pitchSmoothed = Mathf.Lerp(pitchSmoothed, SuspensionPitchDeg, 9f * dt);
            heaveSmoothed = Mathf.Lerp(heaveSmoothed, SuspensionOffsetY, 12f * dt);

            if (atvVisualRoot != null)
            {
                // Quad body rolls subtly outward under cornering load like a real ATV suspension!
                float targetRoll = currentSteerInput * maxBodyRollDeg * (IsGrounded ? 1f : 0.25f);
                visualRoll = Mathf.Lerp(visualRoll, targetRoll, 9f * dt);
                atvVisualRoot.localPosition = baseVisualLocalPos + new Vector3(0f, heaveSmoothed, 0f);
                atvVisualRoot.localRotation = Quaternion.Euler(pitchSmoothed, 0f, visualRoll);
            }

            float steerDeg = currentSteerInput * maxSteerDeg;
            Quaternion steerRot = Quaternion.Euler(0f, steerDeg, 0f);
            if (steeringPivot != null) steeringPivot.localRotation = steerRot;
            if (steerKnuckleL != null) steerKnuckleL.localRotation = steerRot;
            if (steerKnuckleR != null) steerKnuckleR.localRotation = steerRot;

            float fwdSpeed = ForwardSpeed;
            if (Mathf.Abs(fwdSpeed) > 0.08f)
            {
                float circumference = 2f * Mathf.PI * Mathf.Max(wheelRadius, 0.1f);
                wheelSpinAngle += (fwdSpeed / circumference) * 360f * dt;
            }
            Quaternion spin = Quaternion.AngleAxis(wheelSpinAngle, Vector3.right);
            if (frontLeftWheel != null) frontLeftWheel.localRotation = spin;
            if (frontRightWheel != null) frontRightWheel.localRotation = spin;
            if (rearLeftWheel != null) rearLeftWheel.localRotation = spin;
            if (rearRightWheel != null) rearRightWheel.localRotation = spin;
        }

        private void OnDrawGizmosSelected()
        {
            DrawSuspensionGizmos(wheelAnchors, new Color(0.95f, 0.68f, 0.15f, 0.9f));
        }
    }
}
