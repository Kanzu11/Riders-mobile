using RidersMobile.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RidersMobile.Rendering
{
    /// <summary>
    /// Mobile-optimized, distance-culled Planar Reflection using a native URP
    /// RenderGraph child camera (0.25x resolution, capped 384x384, zero shadows,
    /// oblique clip plane) with automatic sleep when >90m away, behind the
    /// camera, or in Performance quality tier.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class MobilePlanarReflection : MonoBehaviour
    {
        [Header("Planar Reflection Settings")]
        [SerializeField] private float maxRenderDistance = 90f;
        [SerializeField] private float clipPlaneOffset = 0.05f;
        [SerializeField] private int highMaxResolution = 320;
        [SerializeField] private int ultraMaxResolution = 384;
        [SerializeField] private LayerMask reflectionLayers = ~0;

        private Camera targetMainCam;
        private Camera reflectionCam;
        private RenderTexture reflectionRT;
        private Renderer surfaceRenderer;
        private MaterialPropertyBlock propBlock;
        private int allocatedSize;
        private bool reflectionActiveThisFrame;

        private static readonly int ReflectionTexId = Shader.PropertyToID("_PlanarReflectionTex");
        private static readonly int ReflectionActiveId = Shader.PropertyToID("_ReflectionActive");

        private void Awake()
        {
            surfaceRenderer = GetComponent<Renderer>();
            propBlock = new MaterialPropertyBlock();
            // Exclude UI & Ignore Raycast layers by default
            reflectionLayers &= ~(1 << 2);
            reflectionLayers &= ~(1 << 5);
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            SetReflectionActiveFlag(false);
            if (reflectionCam != null) reflectionCam.enabled = false;
            ReleaseRenderTexture();
        }

        private void OnDestroy()
        {
            ReleaseRenderTexture();
            if (reflectionCam != null)
            {
                Destroy(reflectionCam.gameObject);
                reflectionCam = null;
            }
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (reflectionCam != null && cam == reflectionCam)
            {
                GL.invertCulling = true;
            }
        }

        private void OnEndCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (reflectionCam != null && cam == reflectionCam)
            {
                GL.invertCulling = false;
            }
        }

        private void LateUpdate()
        {
            if (surfaceRenderer == null)
            {
                return;
            }

            GraphicsQualityTier tier = GraphicsQualityManager.Instance != null
                ? GraphicsQualityManager.Instance.QualityTier
                : (GraphicsQualityTier)PlayerPrefs.GetInt("RidersMobile_QualityTier", (int)GraphicsQualityTier.High);

            if (tier == GraphicsQualityTier.Performance)
            {
                SleepReflection();
                return;
            }

            if (targetMainCam == null || !targetMainCam.isActiveAndEnabled)
            {
                targetMainCam = Camera.main;
                if (targetMainCam == null)
                {
                    SleepReflection();
                    return;
                }
            }

            Vector3 camPos = targetMainCam.transform.position;
            Vector3 toSurface = transform.position - camPos;
            float distSqr = toSurface.sqrMagnitude;
            float activeDist = tier == GraphicsQualityTier.Ultra ? maxRenderDistance * 1.25f : maxRenderDistance;

            // Auto-sleep if beyond render radius
            if (distSqr > activeDist * activeDist)
            {
                SleepReflection();
                return;
            }

            // Auto-sleep if behind main camera (when not immediately standing on top of surface)
            if (distSqr > 324f && Vector3.Dot(targetMainCam.transform.forward, toSurface.normalized) < -0.25f)
            {
                SleepReflection();
                return;
            }

            int cap = tier == GraphicsQualityTier.Ultra ? ultraMaxResolution : highMaxResolution;
            int desiredSize = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(Screen.width, Screen.height) * 0.25f), 128, cap);
            EnsureResources(desiredSize);

            UpdateReflectionCameraPose(targetMainCam);
            reflectionCam.enabled = true;
            SetReflectionActiveFlag(true);
        }

        private void SleepReflection()
        {
            if (reflectionCam != null && reflectionCam.enabled)
            {
                reflectionCam.enabled = false;
            }
            if (reflectionActiveThisFrame)
            {
                SetReflectionActiveFlag(false);
            }
        }

        private void EnsureResources(int size)
        {
            if (reflectionRT == null || allocatedSize != size)
            {
                ReleaseRenderTexture();
                RenderTextureFormat fmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float)
                    ? RenderTextureFormat.RGB111110Float
                    : RenderTextureFormat.ARGBHalf;

                reflectionRT = new RenderTexture(size, size, 16, fmt)
                {
                    name = $"PlanarRefl_{name}_{size}",
                    antiAliasing = 1,
                    useMipMap = false,
                    autoGenerateMips = false,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                reflectionRT.Create();
                allocatedSize = size;
            }

            if (reflectionCam == null)
            {
                GameObject camGo = new GameObject($"_PlanarReflCam_{name}")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                reflectionCam = camGo.AddComponent<Camera>();
                reflectionCam.enabled = false;
                reflectionCam.depth = -10f; // Render BEFORE Main Camera in URP RenderGraph frame
                reflectionCam.allowMSAA = false;
                reflectionCam.allowHDR = true;
                reflectionCam.useOcclusionCulling = false;
                reflectionCam.cullingMask = reflectionLayers;

                UniversalAdditionalCameraData urpData = camGo.AddComponent<UniversalAdditionalCameraData>();
                urpData.renderShadows = false;
                urpData.renderPostProcessing = false;
                urpData.requiresColorOption = CameraOverrideOption.Off;
                urpData.requiresDepthOption = CameraOverrideOption.Off;
            }

            if (reflectionCam.targetTexture != reflectionRT)
            {
                reflectionCam.targetTexture = reflectionRT;
            }
        }

        private Vector3 GetPlaneNormal()
        {
            // Support both Unity Plane (normal = +up) and rotated Quad (normal = -forward)
            Vector3 n = Mathf.Abs(transform.up.y) >= Mathf.Abs(transform.forward.y)
                ? transform.up
                : -transform.forward;
            if (n.y < 0f) n = -n;
            return n.normalized;
        }

        private void UpdateReflectionCameraPose(Camera mainCam)
        {
            Vector3 planePos = transform.position;
            Vector3 planeNormal = GetPlaneNormal();

            // Reflect camera matrix across the surface plane
            float d = -Vector3.Dot(planeNormal, planePos) - clipPlaneOffset;
            Vector4 reflectionPlane = new Vector4(planeNormal.x, planeNormal.y, planeNormal.z, d);
            Matrix4x4 reflectionMat = Matrix4x4.zero;
            CalculateReflectionMatrix(ref reflectionMat, reflectionPlane);

            reflectionCam.ResetProjectionMatrix();
            reflectionCam.fieldOfView = mainCam.fieldOfView;
            reflectionCam.aspect = mainCam.aspect;
            reflectionCam.nearClipPlane = mainCam.nearClipPlane;
            reflectionCam.farClipPlane = Mathf.Min(mainCam.farClipPlane, 420f);
            reflectionCam.clearFlags = mainCam.clearFlags;
            reflectionCam.backgroundColor = mainCam.backgroundColor;

            reflectionCam.worldToCameraMatrix = mainCam.worldToCameraMatrix * reflectionMat;
            Vector3 reflectedPos = reflectionMat.MultiplyPoint(mainCam.transform.position);
            Vector3 reflectedFwd = reflectionMat.MultiplyVector(mainCam.transform.forward);
            Vector3 reflectedUp = reflectionMat.MultiplyVector(mainCam.transform.up);
            reflectionCam.transform.SetPositionAndRotation(reflectedPos, Quaternion.LookRotation(reflectedFwd, reflectedUp));

            // Oblique near-clip plane prevents terrain beneath the surface from leaking into reflection
            Vector4 clipPlaneCS = CameraSpacePlane(reflectionCam, planePos, planeNormal, 1.0f);
            reflectionCam.projectionMatrix = reflectionCam.CalculateObliqueMatrix(clipPlaneCS);
        }

        private void SetReflectionActiveFlag(bool active)
        {
            reflectionActiveThisFrame = active;
            if (surfaceRenderer == null)
            {
                return;
            }
            if (propBlock == null) propBlock = new MaterialPropertyBlock();
            surfaceRenderer.GetPropertyBlock(propBlock);
            propBlock.SetFloat(ReflectionActiveId, active && reflectionRT != null ? 1f : 0f);
            if (reflectionRT != null)
            {
                propBlock.SetTexture(ReflectionTexId, reflectionRT);
            }
            surfaceRenderer.SetPropertyBlock(propBlock);
        }

        private void ReleaseRenderTexture()
        {
            if (reflectionCam != null)
            {
                reflectionCam.targetTexture = null;
            }
            if (reflectionRT != null)
            {
                reflectionRT.Release();
                Destroy(reflectionRT);
                reflectionRT = null;
                allocatedSize = 0;
            }
        }

        private Vector4 CameraSpacePlane(Camera cam, Vector3 pos, Vector3 normal, float sideSign)
        {
            Vector3 offsetPos = pos + normal * clipPlaneOffset;
            Matrix4x4 m = cam.worldToCameraMatrix;
            Vector3 cpos = m.MultiplyPoint(offsetPos);
            Vector3 cnormal = m.MultiplyVector(normal).normalized * sideSign;
            return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
        }

        private static void CalculateReflectionMatrix(ref Matrix4x4 mat, Vector4 plane)
        {
            mat.m00 = 1f - 2f * plane[0] * plane[0];
            mat.m01 = -2f * plane[0] * plane[1];
            mat.m02 = -2f * plane[0] * plane[2];
            mat.m03 = -2f * plane[3] * plane[0];

            mat.m10 = -2f * plane[1] * plane[0];
            mat.m11 = 1f - 2f * plane[1] * plane[1];
            mat.m12 = -2f * plane[1] * plane[2];
            mat.m13 = -2f * plane[3] * plane[1];

            mat.m20 = -2f * plane[2] * plane[0];
            mat.m21 = -2f * plane[2] * plane[1];
            mat.m22 = 1f - 2f * plane[2] * plane[2];
            mat.m23 = -2f * plane[3] * plane[2];

            mat.m30 = 0f;
            mat.m31 = 0f;
            mat.m32 = 0f;
            mat.m33 = 1f;
        }
    }
}
