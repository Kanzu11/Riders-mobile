using RidersMobile.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RidersMobile.Player
{
    public class ActionCamera : MonoBehaviour
    {
        public static ActionCamera Instance { get; private set; }

        [Header("Target References")]
        [SerializeField] private Transform target;
        [SerializeField] private Rigidbody targetRb;
        [SerializeField] private GearSwitcher gearSwitcher;
        [SerializeField] private Camera cam;

        public bool IsFirstPersonGoPro { get; private set; }
        public event System.Action<bool> OnCameraModeChanged;

        private Transform riderHeadBone;
        [SerializeField] private GameObject goProVisorOverlay;

        [Header("Follow Framing")]
        [SerializeField] private Vector3 groundOffset = new Vector3(0f, 2.05f, -4.6f);
        [SerializeField] private Vector3 airExtraOffset = new Vector3(0f, 1.15f, -2.4f);
        [SerializeField] private float lookAheadDistance = 4.2f;
        [SerializeField] private float targetHeightOffset = 1.08f;
        [SerializeField] private float positionSmoothTime = 0.07f;
        [SerializeField] private float offsetBlendSpeed = 5.5f;
        [SerializeField] private float rotationLerpSpeed = 10f;

        [Header("Collision Protection")]
        [SerializeField] private float probeRadius = 0.35f;
        [SerializeField] private float minWallDistance = 1.5f;
        [SerializeField] private LayerMask collisionMask = ~0;

        [Header("Dynamic FOV")]
        [SerializeField] private float baseFov = 58f;
        [SerializeField] private float maxSpeedFov = 72f;
        [SerializeField] private float maxSpeedForFov = 25f;
        [SerializeField] private float fovSmoothSpeed = 7.5f;

        private Vector3 positionVelocity;
        private Vector3 currentOffset;
        private Vector3 smoothedHeading = Vector3.forward;
        private float fovPunchValue;
        private float fovPunchDecaySpeed;
        private float shakeIntensity;
        private float shakeTimer;
        private float shakeDuration = 0.25f;
        private readonly RaycastHit[] sphereHitsBuffer = new RaycastHit[8];

        public void Configure(Transform followTarget, Rigidbody followRb, GearSwitcher switcher, Camera targetCamera)
        {
            target = followTarget;
            targetRb = followRb;
            gearSwitcher = switcher;
            cam = targetCamera;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { } else Instance = this;
            if (cam == null) cam = GetComponent<Camera>();
            if (gearSwitcher == null) gearSwitcher = FindFirstObjectByType<GearSwitcher>();
            if (target == null && gearSwitcher != null) target = gearSwitcher.transform;
            if (targetRb == null && target != null) targetRb = target.GetComponent<Rigidbody>();
            FindRiderHeadBone();

            currentOffset = groundOffset;
            if (target != null)
            {
                Vector3 initForward = Vector3.ProjectOnPlane(target.forward, Vector3.up).normalized;
                if (initForward.sqrMagnitude > 0.001f)
                {
                    smoothedHeading = initForward;
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void SetGoProVisorOverlay(GameObject overlay)
        {
            goProVisorOverlay = overlay;
            if (goProVisorOverlay != null) goProVisorOverlay.SetActive(IsFirstPersonGoPro);
        }

        public void ToggleCameraMode()
        {
            IsFirstPersonGoPro = !IsFirstPersonGoPro;
            if (cam != null) cam.nearClipPlane = IsFirstPersonGoPro ? 0.07f : 0.30f;
            if (goProVisorOverlay != null) goProVisorOverlay.SetActive(IsFirstPersonGoPro);
            OnCameraModeChanged?.Invoke(IsFirstPersonGoPro);
        }

        private void FindRiderHeadBone()
        {
            if (target == null) return;
            Transform[] all = target.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == "Head") { riderHeadBone = all[i]; return; }
            }
        }

        public void TriggerFovPunch(float amount, float duration = 0.35f)
        {
            fovPunchValue = Mathf.Max(fovPunchValue, amount);
            fovPunchDecaySpeed = fovPunchValue / Mathf.Max(duration, 0.05f);
        }

        public void TriggerCameraShake(float intensity, float duration = 0.25f)
        {
            shakeIntensity = Mathf.Max(shakeIntensity, intensity);
            shakeDuration = Mathf.Max(duration, 0.05f);
            shakeTimer = shakeDuration;
        }

        private void LateUpdate()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.cKey.wasPressedThisFrame || kb.vKey.wasPressedThisFrame))
            {
                ToggleCameraMode();
            }

            if (target == null)
            {
                return;
            }

            ArcadeVehicleBase vehicle = gearSwitcher != null ? gearSwitcher.ActiveVehicle : null;
            bool isGrounded = vehicle == null || vehicle.IsGrounded;
            Vector3 velocity = targetRb != null ? targetRb.linearVelocity : Vector3.zero;

            if (IsFirstPersonGoPro)
            {
                UpdateGoProHelmetCam(isGrounded, velocity);
                return;
            }
            Vector3 desiredHeading = velocity.sqrMagnitude > 4f
                ? new Vector3(velocity.x, 0f, velocity.z).normalized
                : Vector3.ProjectOnPlane(target.forward, Vector3.up).normalized;

            if (desiredHeading.sqrMagnitude > 0.001f)
            {
                smoothedHeading = Vector3.Slerp(
                    smoothedHeading,
                    desiredHeading,
                    Mathf.Clamp01(Time.unscaledDeltaTime * 5.5f));
            }

            Quaternion headingRotation = Quaternion.LookRotation(smoothedHeading, Vector3.up);
            Vector3 targetOffset = isGrounded ? groundOffset : groundOffset + airExtraOffset;
            currentOffset = Vector3.Lerp(currentOffset, targetOffset, Mathf.Clamp01(Time.unscaledDeltaTime * offsetBlendSpeed));

            Vector3 pivot = target.position + Vector3.up * targetHeightOffset;
            Vector3 desiredPos = pivot + headingRotation * currentOffset;
            desiredPos = ResolveCameraCollision(pivot, desiredPos);

            transform.position = Vector3.SmoothDamp(
                transform.position,
                desiredPos,
                ref positionVelocity,
                positionSmoothTime,
                Mathf.Infinity,
                Time.unscaledDeltaTime);

            Vector3 lookPoint = pivot + smoothedHeading * lookAheadDistance + Vector3.up * (isGrounded ? 0.3f : -0.4f);
            Quaternion targetRot = Quaternion.LookRotation((lookPoint - transform.position).normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRot,
                Mathf.Clamp01(Time.unscaledDeltaTime * rotationLerpSpeed));

            if (shakeTimer > 0f)
            {
                shakeTimer = Mathf.Max(0f, shakeTimer - Time.unscaledDeltaTime);
                float falloff = shakeDuration > 0.001f ? shakeTimer / shakeDuration : 0f;
                float t = Time.unscaledTime * 42f;
                float ox = (Mathf.PerlinNoise(t, 0.17f) - 0.5f) * 2f * shakeIntensity * falloff;
                float oy = (Mathf.PerlinNoise(0.31f, t) - 0.5f) * 2f * shakeIntensity * falloff;
                transform.position += transform.right * ox + transform.up * oy;
                if (shakeTimer <= 0f)
                {
                    shakeIntensity = 0f;
                }
            }

            UpdateDynamicFov(velocity.magnitude);
        }

        private void UpdateGoProHelmetCam(bool isGrounded, Vector3 velocity)
        {
            if (riderHeadBone == null) FindRiderHeadBone();
            Vector3 headPos = riderHeadBone != null
                ? riderHeadBone.position
                : (target.position + target.up * 1.48f);
            Vector3 mountPos = headPos + target.forward * 0.24f + target.up * 0.03f;
            transform.position = mountPos;

            // Horizon-stabilized GoPro gimbal when grounded, follows full rotation on airborne flips!
            Vector3 fwdFlat = Vector3.ProjectOnPlane(target.forward, Vector3.up);
            if (fwdFlat.sqrMagnitude < 0.001f) fwdFlat = target.forward;
            Quaternion gimbalRot = Quaternion.LookRotation(fwdFlat.normalized, Vector3.up) * Quaternion.Euler(7f, 0f, 0f);
            Quaternion airRot = target.rotation * Quaternion.Euler(6f, 0f, 0f);
            Quaternion desiredRot = isGrounded ? gimbalRot : Quaternion.Slerp(gimbalRot, airRot, 0.72f);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, Mathf.Clamp01(Time.unscaledDeltaTime * 16f));

            if (shakeTimer > 0f)
            {
                shakeTimer = Mathf.Max(0f, shakeTimer - Time.unscaledDeltaTime);
                float falloff = shakeDuration > 0.001f ? shakeTimer / shakeDuration : 0f;
                float t = Time.unscaledTime * 50f;
                transform.position += transform.up * ((Mathf.PerlinNoise(0.31f, t) - 0.5f) * 0.14f * shakeIntensity * falloff);
            }

            if (cam != null)
            {
                float speedT = Mathf.Clamp01(velocity.magnitude / Mathf.Max(maxSpeedForFov, 1f));
                float targetFov = Mathf.Lerp(78f, 92f, speedT) + fovPunchValue;
                if (fovPunchValue > 0f) fovPunchValue = Mathf.Max(0f, fovPunchValue - fovPunchDecaySpeed * Time.unscaledDeltaTime);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, Mathf.Clamp01(Time.unscaledDeltaTime * fovSmoothSpeed));
            }
        }

        private Vector3 ResolveCameraCollision(Vector3 pivot, Vector3 desiredPos)
        {
            Vector3 toCam = desiredPos - pivot;
            float dist = toCam.magnitude;
            if (dist < 0.1f)
            {
                return desiredPos;
            }

            Vector3 dir = toCam / dist;
            int count = Physics.SphereCastNonAlloc(
                pivot,
                probeRadius,
                dir,
                sphereHitsBuffer,
                dist,
                collisionMask,
                QueryTriggerInteraction.Ignore);

            float closestDist = dist;
            Transform rootToIgnore = target.root;

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = sphereHitsBuffer[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(rootToIgnore))
                {
                    continue;
                }

                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                }
            }

            if (closestDist < dist)
            {
                return pivot + dir * Mathf.Max(minWallDistance, closestDist - 0.15f);
            }

            return desiredPos;
        }

        private void UpdateDynamicFov(float speed)
        {
            if (cam == null)
            {
                return;
            }

            if (fovPunchValue > 0f)
            {
                fovPunchValue = Mathf.Max(0f, fovPunchValue - fovPunchDecaySpeed * Time.unscaledDeltaTime);
            }

            float speedT = Mathf.Clamp01(speed / Mathf.Max(maxSpeedForFov, 1f));
            float targetFov = Mathf.Lerp(baseFov, maxSpeedFov, speedT) + fovPunchValue;
            cam.fieldOfView = Mathf.Lerp(
                cam.fieldOfView,
                targetFov,
                Mathf.Clamp01(Time.unscaledDeltaTime * fovSmoothSpeed));
        }
    }
}
