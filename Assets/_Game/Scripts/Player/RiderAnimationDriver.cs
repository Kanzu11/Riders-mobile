using RidersMobile.UI;
using RidersMobile.Vehicles;
using UnityEngine;

namespace RidersMobile.Player
{
    /// <summary>
    /// Drives the sculpted GLB rider and bike with Zero-Twist Analytical 2-Bone
    /// Planar Hinge IK (replaces the broken antipodal leg curves in Pedal.anim).
    /// Feet lock directly to the spinning Crank pedals with forward-pointing knees,
    /// hands track the turning Steering handlebars, and level-pedal attack stance
    /// engages automatically when coasting or airborne.
    /// </summary>
    public class RiderAnimationDriver : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Animator riderAnimator;
        [SerializeField] private Transform riderRoot;
        [SerializeField] private Transform bikeVisualRoot;
        [SerializeField] private Transform hoverboardVisualRoot;

        [Header("Showroom Demo Mode (Main Menu)")]
        [SerializeField] private bool showroomDemoMode;
        [SerializeField] private GearType demoGear = GearType.MountainBike;
        [SerializeField] private float demoForwardSpeed = 7.5f;

        [Header("Pedalling & Crank")]
        [SerializeField] private float pedalStartSpeed = 0.35f;
        [SerializeField] private float crankDegPerSecondAtCruise = 235f;
        [SerializeField] private float crankArmRadius = 0.165f;
        [SerializeField] private float pedalHalfWidth = 0.145f;

        [Header("Steering & Lean")]
        [SerializeField] private float maxRiderLeanDeg = 18f;
        [SerializeField] private float maxHandlebarSteerDeg = 22f;
        [SerializeField] private float leanResponse = 7.5f;
        [SerializeField] private float wheelRadius = 0.39f;

        [Header("Airborne Skills")]
        [SerializeField] private float supermanArmSpreadDeg = 55f;
        [SerializeField] private float grabKneeBendDeg = 28f;
        [SerializeField] private float skillBlendResponse = 6f;

        private GearSwitcher gearSwitcher;
        private TrickSystem trickSystem;
        private ArcadeVehicleBase activeVehicle;

        // Bike bones
        private Transform steeringBone;
        private Transform frontWheelBone;
        private Transform rearWheelBone;
        private Transform crankBone;
        private Transform suspensionBone;

        // Rider bones
        private Transform hipsBone;
        private Transform chestBone;
        private Transform leftUpperLeg, leftLowerLeg, leftFoot, leftToe;
        private Transform rightUpperLeg, rightLowerLeg, rightFoot, rightToe;
        private Transform leftUpperArm, leftLowerArm, leftHand;
        private Transform rightUpperArm, rightLowerArm, rightHand;

        // Untwisted bind-pose local rotations cached before Animator overrides them
        private Quaternion lULBind, lLLBind, lFootBind;
        private Quaternion rULBind, rLLBind, rFootBind;
        private Quaternion lUABind, lLABind, rUABind, rLABind;
        private bool bindPoseCached;

        private string currentClip = string.Empty;
        private float wheelSpinAngle;
        private float crankAngle = 90f;
        private float currentLean;
        private float skillBlend;
        private float switchClipUntil = -999f;
        private bool subscribed;

        public void Configure(
            Animator anim,
            Transform riderTf,
            Transform bikeTf,
            Transform hoverTf,
            bool demoMode = false,
            GearType showroomGear = GearType.MountainBike,
            float showroomSpeed = 7.5f)
        {
            riderAnimator = anim;
            riderRoot = riderTf;
            bikeVisualRoot = bikeTf;
            hoverboardVisualRoot = hoverTf;
            showroomDemoMode = demoMode;
            demoGear = showroomGear;
            demoForwardSpeed = showroomSpeed;
        }

        private void Awake()
        {
            gearSwitcher = GetComponent<GearSwitcher>();
            trickSystem = GetComponent<TrickSystem>();
            AutoFindReferences();
            CacheBindPose();
        }

        private void Start()
        {
            AutoFindReferences();
            CacheBindPose();
            if (riderAnimator != null)
            {
                riderAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                riderAnimator.applyRootMotion = false;
                string startClip = showroomDemoMode
                    ? (demoGear == GearType.MountainBike ? "RidePose" : "HoverboardBalance")
                    : (gearSwitcher != null && gearSwitcher.CurrentGear == GearType.Hoverboard ? "HoverboardBalance" : "RidePose");

                int hash = Animator.StringToHash(startClip);
                if (riderAnimator.HasState(0, hash))
                {
                    riderAnimator.Play(hash, 0, 0f);
                    currentClip = startClip;
                }
            }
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
                    if (animators[i].transform.name.Contains("rider")) { riderAnimator = animators[i]; break; }
                }
                if (riderAnimator == null && animators.Length > 0) riderAnimator = animators[0];
            }

            if (riderRoot == null && riderAnimator != null) riderRoot = riderAnimator.transform;
            if (bikeVisualRoot == null) bikeVisualRoot = FindDeep(transform, "BikeVisual") ?? FindDeep(transform, "mountain_bike");
            if (hoverboardVisualRoot == null) hoverboardVisualRoot = FindDeep(transform, "HoverboardVisual") ?? FindDeep(transform, "hoverboard");
            if (motoVisualRoot == null) motoVisualRoot = FindDeep(transform, "MotoVisual") ?? FindDeep(transform, "DirtMoto_Model");
            if (atvVisualRoot == null) atvVisualRoot = FindDeep(transform, "AtvVisual") ?? FindDeep(transform, "TrailATV_Model");

            if (motoVisualRoot != null)
            {
                motoSteering = FindDeep(motoVisualRoot, "Steering");
                motoGripL = FindDeep(motoVisualRoot, "GripL");
                motoGripR = FindDeep(motoVisualRoot, "GripR");
                motoPegL = FindDeep(motoVisualRoot, "FootPegL");
                motoPegR = FindDeep(motoVisualRoot, "FootPegR");
            }
            if (atvVisualRoot != null)
            {
                atvSteering = FindDeep(atvVisualRoot, "Steering");
                atvGripL = FindDeep(atvVisualRoot, "GripL");
                atvGripR = FindDeep(atvVisualRoot, "GripR");
                atvPegL = FindDeep(atvVisualRoot, "FootPegL");
                atvPegR = FindDeep(atvVisualRoot, "FootPegR");
            }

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
                hipsBone = FindBoneAny(riderRoot, "Hips", "mixamorig:Hips");
                chestBone = FindBoneAny(riderRoot, "Chest", "Spine2", "mixamorig:Spine2", "Spine1");
                leftUpperLeg = FindBoneAny(riderRoot, "LeftUpperLeg", "LeftUpLeg", "mixamorig:LeftUpLeg");
                leftLowerLeg = FindBoneAny(riderRoot, "LeftLowerLeg", "LeftLeg", "mixamorig:LeftLeg");
                leftFoot = FindBoneAny(riderRoot, "LeftFoot", "mixamorig:LeftFoot");
                leftToe = FindBoneAny(riderRoot, "LeftToe", "LeftToeBase", "mixamorig:LeftToeBase");
                rightUpperLeg = FindBoneAny(riderRoot, "RightUpperLeg", "RightUpLeg", "mixamorig:RightUpLeg");
                rightLowerLeg = FindBoneAny(riderRoot, "RightLowerLeg", "RightLeg", "mixamorig:RightLeg");
                rightFoot = FindBoneAny(riderRoot, "RightFoot", "mixamorig:RightFoot");
                rightToe = FindBoneAny(riderRoot, "RightToe", "RightToeBase", "mixamorig:RightToeBase");
                leftUpperArm = FindBoneAny(riderRoot, "LeftUpperArm", "LeftArm", "mixamorig:LeftArm");
                leftLowerArm = FindBoneAny(riderRoot, "LeftLowerArm", "LeftForeArm", "mixamorig:LeftForeArm");
                leftHand = FindBoneAny(riderRoot, "LeftHand", "mixamorig:LeftHand");
                rightUpperArm = FindBoneAny(riderRoot, "RightUpperArm", "RightArm", "mixamorig:RightArm");
                rightLowerArm = FindBoneAny(riderRoot, "RightLowerArm", "RightForeArm", "mixamorig:RightForeArm");
                rightHand = FindBoneAny(riderRoot, "RightHand", "mixamorig:RightHand");
            }
        }

        public void RebindRiderCharacter(Transform newRiderRoot, Animator newAnim)
        {
            riderRoot = newRiderRoot;
            riderAnimator = newAnim;
            bindPoseCached = false;
            currentClip = string.Empty;
            AutoFindReferences();
            CacheBindPose();
        }

        private void CacheBindPose()
        {
            if (bindPoseCached || leftUpperLeg == null || rightUpperLeg == null) return;
            lULBind = leftUpperLeg.localRotation;
            lLLBind = leftLowerLeg != null ? leftLowerLeg.localRotation : Quaternion.identity;
            lFootBind = leftFoot != null ? leftFoot.localRotation : Quaternion.identity;
            rULBind = rightUpperLeg.localRotation;
            rLLBind = rightLowerLeg != null ? rightLowerLeg.localRotation : Quaternion.identity;
            rFootBind = rightFoot != null ? rightFoot.localRotation : Quaternion.identity;

            lUABind = leftUpperArm != null ? leftUpperArm.localRotation : Quaternion.identity;
            lLABind = leftLowerArm != null ? leftLowerArm.localRotation : Quaternion.identity;
            rUABind = rightUpperArm != null ? rightUpperArm.localRotation : Quaternion.identity;
            rLABind = rightLowerArm != null ? rightLowerArm.localRotation : Quaternion.identity;
            bindPoseCached = true;
        }

        private void HandleGearSwitched(GearType gear)
        {
            if (showroomDemoMode) return;
            if (gear == GearType.MountainBike)
            {
                PlayClip("RidePose", 0.12f);
                switchClipUntil = -999f;
            }
            else if (gear == GearType.Hoverboard)
            {
                PlayClip("SwitchToHoverboard", 0.08f);
                switchClipUntil = Time.time + 0.9f;
            }
            else
            {
                // DirtMoto & TrailATV use athletic attack stance
                PlayClip("RidePose", 0.10f);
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
            if (showroomDemoMode)
            {
                UpdateShowroomDemo();
                return;
            }

            if (gearSwitcher == null) gearSwitcher = GetComponent<GearSwitcher>();
            activeVehicle = gearSwitcher != null ? gearSwitcher.ActiveVehicle : null;
            if (activeVehicle == null) return;

            MobileInputManager input = MobileInputManager.Instance;
            Vector2 move = input != null ? input.MoveInput : Vector2.zero;
            bool boosting = input != null && input.BoostHeld;
            bool isBike = gearSwitcher.CurrentGear == GearType.MountainBike;
            bool airborne = trickSystem != null ? trickSystem.IsAirborne : !activeVehicle.IsGrounded;
            float forwardSpeed = activeVehicle.ForwardSpeed;

            if (Time.time >= switchClipUntil)
            {
                // Always use clean RidePose for bike upper body (analytical IK drives cycling legs!)
                if (isBike)
                {
                    PlayClip("RidePose", 0.16f);
                    if (riderAnimator != null) riderAnimator.speed = 1f;
                }
                else
                {
                    PlayClip(airborne ? "HoverboardPose" : "HoverboardBalance", 0.20f);
                    if (riderAnimator != null) riderAnimator.speed = airborne ? 1f : 1f + Mathf.Abs(move.x) * 0.45f;
                }
            }

            UpdateLeanAndSteering(isBike, move, airborne, Time.deltaTime);
            if (isBike) UpdateBikeBones(move, forwardSpeed, airborne, Time.deltaTime);
            float targetSkill = airborne && boosting ? 1f : 0f;
            skillBlend = Mathf.Lerp(skillBlend, targetSkill, skillBlendResponse * Time.deltaTime);
        }

        private void UpdateShowroomDemo()
        {
            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;
            bool isBike = demoGear == GearType.MountainBike;
            float carve = Mathf.Sin(t * 0.95f) * 0.35f;
            Vector2 demoMove = new Vector2(carve, 1f);

            if (isBike)
            {
                PlayClip("RidePose", 0.15f);
                if (riderAnimator != null) riderAnimator.speed = 1f;
                UpdateLeanAndSteering(true, demoMove, airborne: false, dt);
                UpdateBikeBones(demoMove, demoForwardSpeed, airborne: false, dt);
            }
            else
            {
                PlayClip("HoverboardBalance", 0.20f);
                if (riderAnimator != null) riderAnimator.speed = 1.0f;
                UpdateLeanAndSteering(false, demoMove, airborne: false, dt);
                float bob = Mathf.Sin(t * 2.8f) * 0.045f;
                if (hoverboardVisualRoot != null) hoverboardVisualRoot.localPosition = new Vector3(0f, bob, 0f);
                if (riderRoot != null)
                {
                    Vector3 rp = riderRoot.localPosition;
                    rp.y = bob;
                    riderRoot.localPosition = rp;
                }
            }
        }

        private void UpdateLeanAndSteering(bool isBike, Vector2 move, bool airborne, float dt)
        {
            float targetLean = -move.x * maxRiderLeanDeg * (airborne ? 0.45f : 1f);
            currentLean = Mathf.Lerp(currentLean, targetLean, leanResponse * dt);

            if (riderRoot != null)
            {
                riderRoot.localRotation = Quaternion.Euler(0f, 0f, currentLean);
            }

            if (isBike && steeringBone != null)
            {
                steeringBone.localRotation = Quaternion.AngleAxis(move.x * maxHandlebarSteerDeg, Vector3.up);
            }
        }

        private void UpdateBikeBones(Vector2 move, float forwardSpeed, bool airborne, float dt)
        {
            float circumference = 2f * Mathf.PI * Mathf.Max(wheelRadius, 0.1f);
            wheelSpinAngle += (forwardSpeed / circumference) * 360f * dt;
            Quaternion wheelRot = Quaternion.AngleAxis(wheelSpinAngle, Vector3.right);
            if (frontWheelBone != null) frontWheelBone.localRotation = wheelRot;
            if (rearWheelBone != null) rearWheelBone.localRotation = wheelRot;

            bool pedalling = showroomDemoMode || (!airborne && forwardSpeed > pedalStartSpeed && move.y > -0.1f && forwardSpeed < 16f);
            if (pedalling)
            {
                float cadenceScale = Mathf.Clamp(forwardSpeed / 8.5f, 0.48f, 1.35f);
                crankAngle += crankDegPerSecondAtCruise * cadenceScale * dt;
            }
            else
            {
                // Level-pedal attack stance (90° or 270° horizontal) when coasting fast or airborne
                float targetLevel = Mathf.Repeat(crankAngle, 360f) < 180f ? 90f : 270f;
                crankAngle = Mathf.LerpAngle(crankAngle, targetLevel, Mathf.Clamp01(dt * 6f));
            }

            if (crankBone != null)
            {
                crankBone.localRotation = Quaternion.AngleAxis(crankAngle, Vector3.right);
            }

            if (suspensionBone != null && activeVehicle != null)
            {
                float compression = activeVehicle.IsGrounded ? Mathf.Clamp01(activeVehicle.GroundedRatio) * 3.5f : -2.5f;
                suspensionBone.localRotation = Quaternion.AngleAxis(compression, Vector3.right);
            }
        }

        [Header("Extra Vehicle Roots")]
        [SerializeField] private Transform motoVisualRoot;
        [SerializeField] private Transform atvVisualRoot;

        // Extra vehicle bones (DirtMoto / TrailATV)
        private Transform motoSteering, motoGripL, motoGripR, motoPegL, motoPegR;
        private Transform atvSteering, atvGripL, atvGripR, atvPegL, atvPegR;

        // Procedural spring-damper rider body suspension
        private float spineSpringPos;
        private float spineSpringVel;
        private float lastVertVel;

        public void SetExtraVehicleRoots(Transform motoTf, Transform atvTf)
        {
            motoVisualRoot = motoTf;
            atvVisualRoot = atvTf;
            AutoFindReferences();
        }

        private void LateUpdate()
        {
            GearType activeGear = showroomDemoMode
                ? demoGear
                : (gearSwitcher != null ? gearSwitcher.CurrentGear : GearType.MountainBike);

            // Spring-damper spine/hips compression for alive landing absorption
            float vertVel = (!showroomDemoMode && activeVehicle != null && activeVehicle.Rb != null)
                ? activeVehicle.Rb.linearVelocity.y : 0f;
            float accelY = Mathf.Clamp((vertVel - lastVertVel) / Mathf.Max(0.01f, Time.deltaTime), -40f, 40f);
            lastVertVel = vertVel;
            float springForce = -spineSpringPos * 120f - spineSpringVel * 14f - accelY * 0.025f;
            spineSpringVel += springForce * Time.deltaTime;
            spineSpringPos = Mathf.Clamp(spineSpringPos + spineSpringVel * Time.deltaTime, -0.10f, 0.06f);

            if (activeGear == GearType.MountainBike && bikeVisualRoot != null && bindPoseCached && crankBone != null)
            {
                ApplyBikeCyclingAndHandlebarIK();
            }
            else if (activeGear == GearType.DirtMoto && motoVisualRoot != null && bindPoseCached)
            {
                ApplyMotorVehicleIK(motoVisualRoot, motoSteering, motoPegL, motoPegR, motoGripL, motoGripR, hipY: 0.90f, hipZ: -0.22f);
            }
            else if (activeGear == GearType.TrailATV && atvVisualRoot != null && bindPoseCached)
            {
                ApplyMotorVehicleIK(atvVisualRoot, atvSteering, atvPegL, atvPegR, atvGripL, atvGripR, hipY: 0.92f, hipZ: -0.24f);
            }

            bool isBoard = activeGear == GearType.Hoverboard;
            if (skillBlend > 0.01f && !showroomDemoMode)
            {
                if (!isBoard)
                {
                    RotateBone(leftUpperArm, Vector3.forward, supermanArmSpreadDeg * skillBlend);
                    RotateBone(rightUpperArm, Vector3.forward, -supermanArmSpreadDeg * skillBlend);
                }
                else
                {
                    RotateBone(leftLowerLeg, Vector3.right, grabKneeBendDeg * skillBlend);
                    RotateBone(rightLowerLeg, Vector3.right, grabKneeBendDeg * skillBlend);
                }
            }

            if (chestBone != null && (Mathf.Abs(currentLean) > 0.1f || Mathf.Abs(spineSpringPos) > 0.002f))
            {
                RotateBone(chestBone, Vector3.up, -currentLean * 0.30f);
                RotateBone(chestBone, Vector3.right, -spineSpringPos * 140f);
            }

            // Apply stylish mid-air Moto Whip / Tabletop yaw & roll onto active bike/moto visual root!
            if (!showroomDemoMode && trickSystem != null && Mathf.Abs(trickSystem.CurrentWhipAngleDeg) > 0.5f)
            {
                float whip = trickSystem.CurrentWhipAngleDeg;
                Transform activeVis = activeGear == GearType.DirtMoto ? motoVisualRoot
                                    : (activeGear == GearType.MountainBike ? bikeVisualRoot : null);
                if (activeVis != null)
                {
                    activeVis.localRotation *= Quaternion.Euler(0f, whip, -whip * 0.42f);
                }
            }
        }

        private void ApplyMotorVehicleIK(
            Transform vehRoot, Transform steer, Transform pegL, Transform pegR,
            Transform gripL, Transform gripR, float hipY, float hipZ)
        {
            Vector3 vFwd = vehRoot.forward;
            Vector3 vUp = vehRoot.up;
            Vector3 vRight = vehRoot.right;

            if (hipsBone != null)
            {
                // World-space hip placement works identically at 1.0 OR Mixamo 0.01 Armature scales!
                hipsBone.position = vehRoot.TransformPoint(new Vector3(0f, hipY + spineSpringPos, hipZ));
            }

            if (pegL != null)
                SolveZeroTwistLimbIK(leftUpperLeg, leftLowerLeg, leftFoot, lULBind, lLLBind, lFootBind, pegL.position, (vFwd + vUp * 0.45f + vRight * 0.12f).normalized);
            if (pegR != null)
                SolveZeroTwistLimbIK(rightUpperLeg, rightLowerLeg, rightFoot, rULBind, rLLBind, rFootBind, pegR.position, (vFwd + vUp * 0.45f - vRight * 0.12f).normalized);

            AlignFootToPedal(leftFoot, leftToe, vFwd, vRight, 2f);
            AlignFootToPedal(rightFoot, rightToe, vFwd, vRight, 2f);

            if (steer != null && skillBlend < 0.1f)
            {
                Vector3 lGrip = gripL != null ? gripL.position : steer.TransformPoint(new Vector3(0.34f, 0.14f, -0.06f));
                Vector3 rGrip = gripR != null ? gripR.position : steer.TransformPoint(new Vector3(-0.34f, 0.14f, -0.06f));
                if (leftUpperArm != null && leftLowerArm != null && leftHand != null)
                    SolveZeroTwistLimbIK(leftUpperArm, leftLowerArm, leftHand, lUABind, lLABind, leftHand.localRotation, lGrip, (-vFwd * 0.55f + vRight * 0.75f - vUp * 0.30f).normalized);
                if (rightUpperArm != null && rightLowerArm != null && rightHand != null)
                    SolveZeroTwistLimbIK(rightUpperArm, rightLowerArm, rightHand, rUABind, rLABind, rightHand.localRotation, rGrip, (-vFwd * 0.55f - vRight * 0.75f - vUp * 0.30f).normalized);
            }
        }

        private void ApplyBikeCyclingAndHandlebarIK()
        {
            Vector3 bikeFwd = bikeVisualRoot.forward;
            Vector3 bikeUp = bikeVisualRoot.up;
            Vector3 bikeRight = bikeVisualRoot.right;

            // Seat rider cleanly above the saddle in world-space (works safely on 1.0 AND Mixamo 0.01 Armature scales!)
            if (hipsBone != null)
            {
                float bob = Mathf.Sin(crankAngle * Mathf.Deg2Rad * 2f) * 0.014f;
                hipsBone.position = bikeVisualRoot.TransformPoint(new Vector3(0f, 0.90f + bob, -0.15f));
            }

            // Detect lateral handedness dynamically so both rider_character.glb and +Z Mixamo rigs never cross limbs
            float leftSign = (leftUpperLeg != null && rightUpperLeg != null && Vector3.Dot(leftUpperLeg.position - rightUpperLeg.position, bikeRight) < 0f) ? -1f : 1f;
            Vector3 leftPedalTarget = crankBone.TransformPoint(new Vector3(leftSign * pedalHalfWidth, 0f, crankArmRadius));
            Vector3 rightPedalTarget = crankBone.TransformPoint(new Vector3(-leftSign * pedalHalfWidth, 0f, -crankArmRadius));

            // Forward-pointing knee poles guarantee zero twist & zero hyperextension!
            Vector3 leftKneePole = (bikeFwd + bikeUp * 0.45f + bikeRight * 0.06f).normalized;
            Vector3 rightKneePole = (bikeFwd + bikeUp * 0.45f - bikeRight * 0.06f).normalized;

            SolveZeroTwistLimbIK(leftUpperLeg, leftLowerLeg, leftFoot, lULBind, lLLBind, lFootBind, leftPedalTarget, leftKneePole);
            SolveZeroTwistLimbIK(rightUpperLeg, rightLowerLeg, rightFoot, rULBind, rLLBind, rFootBind, rightPedalTarget, rightKneePole);

            // Keep feet flat/horizontal in bike sagittal plane with subtle natural ankle flex
            float leftAnkleFlex = Mathf.Sin(crankAngle * Mathf.Deg2Rad) * 9f;
            float rightAnkleFlex = Mathf.Sin((crankAngle + 180f) * Mathf.Deg2Rad) * 9f;
            AlignFootToPedal(leftFoot, leftToe, bikeFwd, bikeRight, leftAnkleFlex);
            AlignFootToPedal(rightFoot, rightToe, bikeFwd, bikeRight, rightAnkleFlex);

            // Track hands smoothly to turning handlebar grips when not doing airborne superman skill
            if (steeringBone != null && skillBlend < 0.1f)
            {
                Vector3 leftGrip = steeringBone.TransformPoint(new Vector3(0.30f, 0.05f, -0.04f));
                Vector3 rightGrip = steeringBone.TransformPoint(new Vector3(-0.30f, 0.05f, -0.04f));
                Vector3 leftElbowPole = (-bikeFwd * 0.6f + bikeRight * 0.7f - bikeUp * 0.35f).normalized;
                Vector3 rightElbowPole = (-bikeFwd * 0.6f - bikeRight * 0.7f - bikeUp * 0.35f).normalized;

                if (leftUpperArm != null && leftLowerArm != null && leftHand != null)
                {
                    SolveZeroTwistLimbIK(leftUpperArm, leftLowerArm, leftHand, lUABind, lLABind, leftHand.localRotation, leftGrip, leftElbowPole);
                }
                if (rightUpperArm != null && rightLowerArm != null && rightHand != null)
                {
                    SolveZeroTwistLimbIK(rightUpperArm, rightLowerArm, rightHand, rUABind, rLABind, rightHand.localRotation, rightGrip, rightElbowPole);
                }
            }
        }

        private static void SolveZeroTwistLimbIK(
            Transform upper, Transform lower, Transform endBone,
            Quaternion upperBind, Quaternion lowerBind, Quaternion endBind,
            Vector3 targetWorldPos, Vector3 poleWorldDir)
        {
            if (upper == null || lower == null || endBone == null) return;

            // Reset to untwisted bind pose before applying minimal-arc planar swing
            upper.localRotation = upperBind;
            lower.localRotation = lowerBind;
            endBone.localRotation = endBind;

            Vector3 rootPos = upper.position;
            float l1 = Vector3.Distance(rootPos, lower.position);
            float l2 = Vector3.Distance(lower.position, endBone.position);
            if (l1 < 0.01f || l2 < 0.01f) return;

            Vector3 toTarget = targetWorldPos - rootPos;
            float rawDist = toTarget.magnitude;
            if (rawDist < 0.001f) return;
            Vector3 dirToTarget = toTarget / rawDist;

            float d = Mathf.Clamp(rawDist, Mathf.Abs(l1 - l2) + 0.02f, (l1 + l2) * 0.992f);

            // Compute hinge bend direction strictly inside the sagittal plane
            Vector3 planeNormal = Vector3.Cross(poleWorldDir, dirToTarget);
            if (planeNormal.sqrMagnitude < 0.0001f) planeNormal = Vector3.Cross(Vector3.right, dirToTarget);
            planeNormal.Normalize();

            Vector3 bendDir = Vector3.Cross(dirToTarget, planeNormal).normalized;
            if (Vector3.Dot(bendDir, poleWorldDir) < 0f) bendDir = -bendDir;

            float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));
            Vector3 midTargetPos = rootPos + (dirToTarget * cosA + bendDir * sinA) * l1;

            Vector3 curUpperDir = (lower.position - rootPos).normalized;
            Vector3 newUpperDir = (midTargetPos - rootPos).normalized;
            if (curUpperDir.sqrMagnitude > 0.001f && newUpperDir.sqrMagnitude > 0.001f)
            {
                upper.rotation = Quaternion.FromToRotation(curUpperDir, newUpperDir) * upper.rotation;
            }

            Vector3 curLowerDir = (endBone.position - lower.position).normalized;
            Vector3 newLowerDir = (targetWorldPos - lower.position).normalized;
            if (curLowerDir.sqrMagnitude > 0.001f && newLowerDir.sqrMagnitude > 0.001f)
            {
                lower.rotation = Quaternion.FromToRotation(curLowerDir, newLowerDir) * lower.rotation;
            }
        }

        private static void AlignFootToPedal(Transform foot, Transform toe, Vector3 bikeFwd, Vector3 bikeRight, float pitchDeg)
        {
            if (foot == null || toe == null) return;
            Vector3 curToeDir = (toe.position - foot.position).normalized;
            Vector3 desiredFwd = (Quaternion.AngleAxis(pitchDeg, bikeRight) * bikeFwd).normalized;
            if (curToeDir.sqrMagnitude > 0.001f && desiredFwd.sqrMagnitude > 0.001f)
            {
                foot.rotation = Quaternion.FromToRotation(curToeDir, desiredFwd) * foot.rotation;
            }
        }

        private static void RotateBone(Transform bone, Vector3 localAxis, float degrees)
        {
            if (bone == null) return;
            bone.localRotation *= Quaternion.AngleAxis(degrees, localAxis);
        }

        private static Transform FindBoneAny(Transform root, params string[] names)
        {
            if (root == null || names == null) return null;
            for (int n = 0; n < names.Length; n++)
            {
                Transform exact = FindDeep(root, names[n]);
                if (exact != null) return exact;
            }
            // Fallback: suffix match after ':' (handles prefixed Mixamo skeletons like mixamorig1:Hips)
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                string bn = all[i].name;
                int colon = bn.LastIndexOf(':');
                string stripped = colon >= 0 ? bn.Substring(colon + 1) : bn;
                for (int n = 0; n < names.Length; n++)
                {
                    if (stripped == names[n]) return all[i];
                }
            }
            return null;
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
    }
}
