using RidersMobile.UI;
using RidersMobile.Vehicles;
using UnityEngine;

namespace RidersMobile.Player
{
    /// <summary>
    /// Drives the GLB rider and bike from live gameplay state:
    /// pedalling cadence from forward speed, steering lean and handlebar
    /// turn, wheel and crank spin, hoverboard balance sway, gear-switch
    /// clip, and airborne skill poses layered on the bones after the
    /// Animator has posed the skeleton.
    /// Rider clips expected in the AnimatorController, named exactly as in
    /// rider_character.glb: Idle, RidePose, Pedal, HoverboardPose,
    /// HoverboardBalance, SwitchToHoverboard.
    /// Bike bones expected from mountain_bike.glb: Steering, FrontWheel,
    /// RearWheel, Crank, Suspension.
    /// </summary>
    public class RiderAnimationDriver : MonoBehaviour
    {
        [Header("References (auto-found when empty)")]
        [SerializeField] private Animator riderAnimator;
        [SerializeField] private Transform riderRoot;
        [SerializeField] private Transform bikeVisualRoot;
        [SerializeField] private Transform hoverboardVisualRoot;

        [Header("Pedalling")]
        [SerializeField] private float pedalStartSpeed = 1.2f;
        [SerializeField] private float pedalSpeedScale = 0.16f;
        [SerializeField] private float maxPedalAnimSpeed = 2.6f;
        [SerializeField] private float crankDegPerSecondAtFullCadence = 420f;

        [Header("Steering And Lean")]
        [SerializeField] private float maxRiderLeanDeg = 20f;
        [SerializeField] private float maxHandlebarSteerDeg = 26f;
        [SerializeField] private float leanResponse = 8f;
        [SerializeField] private float wheelRadius = 0.39f;

        [Header("Airborne Skills")]
        [SerializeField] private float supermanArmSpreadDeg = 65f;
        [SerializeField] private float grabKneeBendDeg = 35f;
        [SerializeField] private float skillBlendResponse = 6f;

        private GearSwitcher gearSwitcher;
        private TrickSystem trickSystem;
        private ArcadeVehicleBase activeVehicle;

        private Transform steeringBone;
        private Transform frontWheelBone;
        private Transform rearWheelBone;
        private Transform crankBone;
        private Transform suspensionBone;

        private Transform leftUpperArm;
        private Transform rightUpperArm;
        private Transform leftLowerLeg;
        private Transform rightLowerLeg;
        private Transform chestBone;

        private string currentClip = string.Empty;
        private float wheelSpinAngle;
        private float crankAngle;
        private float currentLean;
        private float skillBlend;
        private float switchClipUntil = -999f;
        private bool subscribed;

        private void Awake()
        {
            gearSwitcher = GetComponent<GearSwitcher>();
            trickSystem = GetComponent<TrickSystem>();
            AutoFindReferences();
        }

        private void OnEnable()
        {
            if (gearSwitcher != null && !subscribed)
            {
                gearSwitcher.OnGearSwitched += HandleGearSwitched;
                subscribed = true;
            }
        }

        private void OnDisable()
        {
            if (gearSwitcher != null && subscribed)
            {
                gearSwitcher.OnGearSwitched -= HandleGearSwitched;
                subscribed = false;
            }
        }

        private void AutoFindReferences()
        {
            if (riderAnimator == null)
            {
                Animator[] animators = GetComponentsInChildren<Animator>(true);
                for (int i = 0; i < animators.Length; i++)
                {
                    if (animators[i].transform.name.Contains("rider"))
                    {
                        riderAnimator = animators[i];
                        break;
                    }
                }
                if (riderAnimator == null && animators.Length > 0)
                {
                    riderAnimator = animators[0];
                }
            }

            if (riderRoot == null && riderAnimator != null)
            {
                riderRoot = riderAnimator.transform;
            }
            if (bikeVisualRoot == null) bikeVisualRoot = FindDeep(transform, "BikeVisual");
            if (hoverboardVisualRoot == null) hoverboardVisualRoot = FindDeep(transform, "HoverboardVisual");

            if (bikeVisualRoot != null)
            {
                steeringBone = FindDeep(bikeVisualRoot, "Steering");
                frontWheelBone = FindDeep(bikeVisualRoot, "FrontWheel");
                rearWheelBone = FindDeep(bikeVisualRoot, "RearWheel");
                crankBone = FindDeep(bikeVisualRoot, "Crank");
                suspensionBone = FindDeep(bikeVisualRoot, "Suspension");
            }

            if (riderRoot != null)
            {
                leftUpperArm = FindDeep(riderRoot, "LeftUpperArm");
                rightUpperArm = FindDeep(riderRoot, "RightUpperArm");
                leftLowerLeg = FindDeep(riderRoot, "LeftLowerLeg");
                rightLowerLeg = FindDeep(riderRoot, "RightLowerLeg");
                chestBone = FindDeep(riderRoot, "Chest");
            }
        }

        private static Transform FindDeep(Transform root, string targetName)
        {
            if (root == null) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        private void HandleGearSwitched(GearType gear)
        {
            if (gear == GearType.Hoverboard)
            {
                PlayClip("SwitchToHoverboard", 0.08f);
                switchClipUntil = Time.time + 0.9f;
            }
            else
            {
                PlayClip("RidePose", 0.12f);
                switchClipUntil = -999f;
            }
        }

        private void PlayClip(string clipName, float crossFade = 0.18f)
        {
            if (riderAnimator == null || currentClip == clipName) return;
            int hash = Animator.StringToHash(clipName);
            if (!riderAnimator.HasState(0, hash)) return;
            riderAnimator.CrossFade(hash, crossFade, 0);
            currentClip = clipName;
        }

        private void Update()
        {
            if (gearSwitcher == null) gearSwitcher = GetComponent<GearSwitcher>();
            activeVehicle = gearSwitcher != null ? gearSwitcher.ActiveVehicle : null;
            if (activeVehicle == null) return;

            MobileInputManager input = MobileInputManager.Instance;
            Vector2 move = input != null ? input.MoveInput : Vector2.zero;
            bool boosting = input != null && input.BoostHeld;
            bool isBike = gearSwitcher.CurrentGear == GearType.MountainBike;
            bool airborne = trickSystem != null
                ? trickSystem.IsAirborne
                : !activeVehicle.IsGrounded;
            float forwardSpeed = activeVehicle.ForwardSpeed;

            UpdateRiderClip(isBike, airborne, move, forwardSpeed);
            UpdateLeanAndSteering(isBike, move, airborne);
            if (isBike)
            {
                UpdateBikeBones(move, forwardSpeed, airborne);
            }
            UpdateSkillBlend(airborne, boosting);
        }

        private void UpdateRiderClip(bool isBike, bool airborne, Vector2 move, float forwardSpeed)
        {
            if (riderAnimator == null) return;

            if (Time.time < switchClipUntil)
            {
                riderAnimator.speed = 1f;
                return;
            }

            if (!isBike)
            {
                PlayClip(airborne ? "HoverboardPose" : "HoverboardBalance", 0.22f);
                riderAnimator.speed = airborne ? 1f : 1f + Mathf.Abs(move.x) * 0.6f;
                return;
            }

            bool pedalling = !airborne
                && forwardSpeed > pedalStartSpeed
                && move.y > -0.1f;
            if (pedalling)
            {
                PlayClip("Pedal", 0.16f);
                riderAnimator.speed = Mathf.Clamp(
                    forwardSpeed * pedalSpeedScale, 0.6f, maxPedalAnimSpeed);
            }
            else
            {
                PlayClip(airborne ? "RidePose" : "RidePose", 0.2f);
                riderAnimator.speed = 1f;
            }
        }

        private void UpdateLeanAndSteering(bool isBike, Vector2 move, bool airborne)
        {
            float targetLean = -move.x * maxRiderLeanDeg * (airborne ? 0.45f : 1f);
            currentLean = Mathf.Lerp(
                currentLean, targetLean, leanResponse * Time.deltaTime);

            if (riderRoot != null)
            {
                // Lean the whole rider into the turn. The Animator owns the
                // bones below this root, so this composes with every clip.
                riderRoot.localRotation = Quaternion.Euler(0f, 0f, currentLean);
            }

            if (isBike && steeringBone != null)
            {
                float steer = move.x * maxHandlebarSteerDeg;
                steeringBone.localRotation =
                    Quaternion.AngleAxis(steer, Vector3.up);
            }
        }

        private void UpdateBikeBones(Vector2 move, float forwardSpeed, bool airborne)
        {
            float circumference = 2f * Mathf.PI * Mathf.Max(wheelRadius, 0.1f);
            wheelSpinAngle += (forwardSpeed / circumference) * 360f * Time.deltaTime;
            Quaternion wheelRot = Quaternion.AngleAxis(wheelSpinAngle, Vector3.right);
            if (frontWheelBone != null) frontWheelBone.localRotation = wheelRot;
            if (rearWheelBone != null) rearWheelBone.localRotation = wheelRot;

            bool pedalling = !airborne && forwardSpeed > pedalStartSpeed && move.y > -0.1f;
            if (pedalling)
            {
                float cadence = Mathf.Clamp01(forwardSpeed / 16f);
                crankAngle += crankDegPerSecondAtFullCadence * cadence * Time.deltaTime;
            }
            if (crankBone != null)
            {
                crankBone.localRotation = Quaternion.AngleAxis(crankAngle, Vector3.right);
            }

            if (suspensionBone != null)
            {
                float compression = activeVehicle.IsGrounded
                    ? Mathf.Clamp01(activeVehicle.GroundedRatio) * 4f
                    : -3f;
                suspensionBone.localRotation =
                    Quaternion.AngleAxis(compression, Vector3.right);
            }
        }

        private void UpdateSkillBlend(bool airborne, bool boosting)
        {
            float target = airborne && boosting ? 1f : 0f;
            skillBlend = Mathf.Lerp(
                skillBlend, target, skillBlendResponse * Time.deltaTime);
        }

        private void LateUpdate()
        {
            // Skill layer, applied after the Animator poses the skeleton.
            // Airborne + boost: superman arm spread on the bike, board grab
            // knee bend on the hoverboard. Chest twists into steering.
            if (skillBlend > 0.01f)
            {
                bool isBike = gearSwitcher != null
                    && gearSwitcher.CurrentGear == GearType.MountainBike;
                if (isBike)
                {
                    RotateBone(leftUpperArm, Vector3.forward,
                        supermanArmSpreadDeg * skillBlend);
                    RotateBone(rightUpperArm, Vector3.forward,
                        -supermanArmSpreadDeg * skillBlend);
                }
                else
                {
                    RotateBone(leftLowerLeg, Vector3.right,
                        grabKneeBendDeg * skillBlend);
                    RotateBone(rightLowerLeg, Vector3.right,
                        grabKneeBendDeg * skillBlend);
                    RotateBone(rightUpperArm, Vector3.forward,
                        -supermanArmSpreadDeg * 0.7f * skillBlend);
                }
            }

            if (chestBone != null && Mathf.Abs(currentLean) > 0.1f)
            {
                RotateBone(chestBone, Vector3.up, -currentLean * 0.35f);
            }
        }

        private static void RotateBone(Transform bone, Vector3 localAxis, float degrees)
        {
            if (bone == null) return;
            bone.localRotation *= Quaternion.AngleAxis(degrees, localAxis);
        }
    }
}
