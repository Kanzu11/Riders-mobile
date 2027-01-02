using RidersMobile.Player;
using RidersMobile.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RidersMobile.UI
{
    public class GearShowcaseCamera : MonoBehaviour
    {
        [Header("Showcase Targets")]
        [SerializeField] private Camera showcaseCam;
        [SerializeField] private Transform turntablePlatform;
        [SerializeField] private Transform bikeFocusPoint;
        [SerializeField] private Transform hoverboardFocusPoint;
        [SerializeField] private GameObject bikeShowcaseRig;
        [SerializeField] private GameObject hoverShowcaseRig;
        [SerializeField] private GameObject motoShowcaseRig;
        [SerializeField] private GameObject atvShowcaseRig;
        [SerializeField] private Light keyLight;
        [SerializeField] private Renderer podiumAccentRenderer;

        [Header("Close-Up Professional Framing")]
        [SerializeField] private Vector3 cameraOffset = new Vector3(0.32f, 1.12f, -2.55f);
        [SerializeField] private float autoSpinSpeedDeg = 16f;
        [SerializeField] private float dragOrbitSensitivity = 0.35f;
        [SerializeField] private float focusLerpSpeed = 6f;
        [SerializeField] private float bikeFov = 37f;
        [SerializeField] private float hoverboardFov = 35f;

        [Header("Map Preview Colors")]
        [SerializeField] private Color alpineSky = new Color(0.50f, 0.72f, 0.94f, 1f);
        [SerializeField] private Color alpineSun = new Color(1.00f, 0.97f, 0.92f, 1f);
        [SerializeField] private Color canyonSky = new Color(0.92f, 0.56f, 0.36f, 1f);
        [SerializeField] private Color canyonSun = new Color(1.00f, 0.82f, 0.58f, 1f);
        [SerializeField] private Color pineSky = new Color(0.42f, 0.68f, 0.56f, 1f);
        [SerializeField] private Color pineSun = new Color(0.98f, 0.95f, 0.78f, 1f);

        [Header("HDRI Skyboxes")]
        [SerializeField] private Material alpineSkybox;
        [SerializeField] private Material canyonSkybox;
        [SerializeField] private Material pineSkybox;

        private GearType focusedGear = GearType.MountainBike;
        private Vector3 smoothedFocusPos;
        private float targetFov = 46f;
        private Color targetSkyColor;
        private Color targetSunColor;
        private Quaternion targetSunRot = Quaternion.Euler(40f, -32f, 0f);
        private float targetSunIntensity = 1.5f;
        private Color targetPodiumColor;
        private MapId? currentPreviewMap;
        private float userYawVelocity;
        private bool isDragging;
        private float lastPointerX;
        private MaterialPropertyBlock accentBlock;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public void Configure(
            Camera cam,
            Transform turntable,
            Transform bikeFocus,
            Transform hoverFocus,
            Light sun,
            Renderer accentRend,
            Material alpineSky = null,
            Material canyonSky = null,
            Material pineSky = null)
        {
            showcaseCam = cam;
            turntablePlatform = turntable;
            bikeFocusPoint = bikeFocus;
            hoverboardFocusPoint = hoverFocus;
            keyLight = sun;
            podiumAccentRenderer = accentRend;
            alpineSkybox = alpineSky;
            canyonSkybox = canyonSky;
            pineSkybox = pineSky;
        }

        private void Awake()
        {
            if (showcaseCam == null) showcaseCam = GetComponent<Camera>();
            targetSkyColor = alpineSky;
            targetSunColor = alpineSun;
            targetPodiumColor = new Color(1.00f, 0.45f, 0.10f, 1f);

            Transform initialFocus = GetCurrentFocusTransform();
            if (initialFocus != null)
            {
                smoothedFocusPos = initialFocus.position;
            }
        }

        public void SetShowcaseRigs(GameObject bikeRig, GameObject hoverRig, GameObject motoRig = null, GameObject atvRig = null)
        {
            bikeShowcaseRig = bikeRig;
            hoverShowcaseRig = hoverRig;
            motoShowcaseRig = motoRig;
            atvShowcaseRig = atvRig;
        }

        public void SetFocusedGear(GearType gear)
        {
            focusedGear = gear;
            switch (gear)
            {
                case GearType.Hoverboard:
                    targetFov = hoverboardFov;
                    targetPodiumColor = new Color(0.10f, 0.88f, 1.00f, 1f);
                    break;
                case GearType.DirtMoto:
                    targetFov = 38f;
                    targetPodiumColor = new Color(1.00f, 0.28f, 0.18f, 1f);
                    break;
                case GearType.TrailATV:
                    targetFov = 42f;
                    targetPodiumColor = new Color(1.00f, 0.68f, 0.14f, 1f);
                    break;
                default:
                    targetFov = bikeFov;
                    targetPodiumColor = new Color(0.68f, 0.34f, 1.00f, 1f);
                    break;
            }

            if (bikeShowcaseRig != null) bikeShowcaseRig.SetActive(gear == GearType.MountainBike);
            if (hoverShowcaseRig != null) hoverShowcaseRig.SetActive(gear == GearType.Hoverboard);
            if (motoShowcaseRig != null) motoShowcaseRig.SetActive(gear == GearType.DirtMoto);
            if (atvShowcaseRig != null) atvShowcaseRig.SetActive(gear == GearType.TrailATV);
        }

        public void ApplyMapThemePreview(MapId mapId)
        {
            ProceduralHDRISkyGenerator.BiomeSkyPreset preset = ProceduralHDRISkyGenerator.GetPreset(mapId);
            targetSunRot = Quaternion.Euler(preset.sunEulerAngles);
            targetSunColor = preset.sunColor;
            targetSunIntensity = preset.sunIntensity;
            targetSkyColor = preset.fogColor;

            Material chosenSky = null;
            switch (mapId)
            {
                case MapId.RedCanyon:
                    chosenSky = canyonSkybox;
                    break;
                case MapId.PineValley:
                    chosenSky = pineSkybox;
                    break;
                default:
                    chosenSky = alpineSkybox;
                    break;
            }

            if (chosenSky != null)
            {
                bool changed = !currentPreviewMap.HasValue || currentPreviewMap.Value != mapId || RenderSettings.skybox != chosenSky;
                currentPreviewMap = mapId;
                RenderSettings.skybox = chosenSky;
                if (showcaseCam != null)
                {
                    showcaseCam.clearFlags = CameraClearFlags.Skybox;
                }
                if (changed)
                {
                    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
                    RenderSettings.ambientIntensity = 1.0f;
                    RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
                    RenderSettings.defaultReflectionResolution = 128;
                    RenderSettings.reflectionIntensity = 1.0f;
                    DynamicGI.UpdateEnvironment();
                }
            }
            else if (showcaseCam != null)
            {
                showcaseCam.clearFlags = CameraClearFlags.SolidColor;
            }
        }

        private Transform GetCurrentFocusTransform()
        {
            return focusedGear == GearType.Hoverboard ? hoverboardFocusPoint : bikeFocusPoint;
        }

        private float punchZoomOffset;

        public void NotifyShowroomPunch()
        {
            punchZoomOffset = -0.38f;
        }

        public void ApplyLiveryToShowroom(int liveryIndex)
        {
            if (bikeShowcaseRig != null) CareerProgressionManager.ApplyLiveryToRig(bikeShowcaseRig, liveryIndex);
            if (hoverShowcaseRig != null) CareerProgressionManager.ApplyLiveryToRig(hoverShowcaseRig, liveryIndex);
            if (motoShowcaseRig != null) CareerProgressionManager.ApplyLiveryToRig(motoShowcaseRig, liveryIndex);
            if (atvShowcaseRig != null) CareerProgressionManager.ApplyLiveryToRig(atvShowcaseRig, liveryIndex);
        }

        public void ApplyRiderIndexToShowroom(int riderIndex)
        {
            foreach (GameObject rig in new[] { bikeShowcaseRig, hoverShowcaseRig, motoShowcaseRig, atvShowcaseRig })
            {
                if (rig == null) continue;
                RiderCharacterSwitcher sw = rig.GetComponent<RiderCharacterSwitcher>();
                if (sw != null) sw.ApplyRiderIndex(riderIndex);
            }
        }

        private void LateUpdate()
        {
            HandlePointerDrag();

            if (turntablePlatform != null)
            {
                float spinDelta = (isDragging ? userYawVelocity : autoSpinSpeedDeg + userYawVelocity) * Time.unscaledDeltaTime;
                turntablePlatform.Rotate(0f, spinDelta, 0f, Space.World);
                userYawVelocity = Mathf.Lerp(userYawVelocity, 0f, Mathf.Clamp01(Time.unscaledDeltaTime * 5f));
            }

            Transform focus = GetCurrentFocusTransform();
            if (focus != null)
            {
                punchZoomOffset = Mathf.Lerp(punchZoomOffset, 0f, Mathf.Clamp01(Time.unscaledDeltaTime * 4.5f));
                smoothedFocusPos = Vector3.Lerp(smoothedFocusPos, focus.position, Mathf.Clamp01(Time.unscaledDeltaTime * focusLerpSpeed));
                Vector3 desiredPos = smoothedFocusPos + cameraOffset + new Vector3(0f, 0f, punchZoomOffset);
                transform.position = Vector3.Lerp(transform.position, desiredPos, Mathf.Clamp01(Time.unscaledDeltaTime * focusLerpSpeed));
                transform.LookAt(smoothedFocusPos + Vector3.up * 0.15f);
            }

            if (showcaseCam != null)
            {
                showcaseCam.fieldOfView = Mathf.Lerp(showcaseCam.fieldOfView, targetFov, Mathf.Clamp01(Time.unscaledDeltaTime * 5f));
                showcaseCam.backgroundColor = Color.Lerp(showcaseCam.backgroundColor, targetSkyColor, Mathf.Clamp01(Time.unscaledDeltaTime * 3.5f));
                RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, targetSkyColor, Mathf.Clamp01(Time.unscaledDeltaTime * 3.5f));
            }

            if (keyLight != null)
            {
                keyLight.color = Color.Lerp(keyLight.color, targetSunColor, Mathf.Clamp01(Time.unscaledDeltaTime * 3.5f));
                keyLight.intensity = Mathf.Lerp(keyLight.intensity, targetSunIntensity, Mathf.Clamp01(Time.unscaledDeltaTime * 3.5f));
                keyLight.transform.rotation = Quaternion.Slerp(keyLight.transform.rotation, targetSunRot, Mathf.Clamp01(Time.unscaledDeltaTime * 3.5f));
            }

            if (podiumAccentRenderer != null)
            {
                if (accentBlock == null) accentBlock = new MaterialPropertyBlock();
                podiumAccentRenderer.GetPropertyBlock(accentBlock);
                accentBlock.SetColor(BaseColorId, targetPodiumColor);
                accentBlock.SetColor(EmissionColorId, targetPodiumColor * 1.4f);
                podiumAccentRenderer.SetPropertyBlock(accentBlock);
            }
        }

        private void HandlePointerDrag()
        {
            Pointer pointer = Pointer.current;
            if (pointer == null)
            {
                isDragging = false;
                return;
            }

            Vector2 pos = pointer.position.ReadValue();
            bool pressed = pointer.press.isPressed;

            if (pointer.press.wasPressedThisFrame && pos.x > Screen.width * 0.42f)
            {
                isDragging = true;
                lastPointerX = pos.x;
            }
            else if (pressed && isDragging)
            {
                float dx = pos.x - lastPointerX;
                lastPointerX = pos.x;
                userYawVelocity = -dx * dragOrbitSensitivity * 60f;
            }
            else if (!pressed)
            {
                isDragging = false;
            }
        }
    }
}
