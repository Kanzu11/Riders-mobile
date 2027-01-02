using System.IO;
using RidersMobile.Audio;
using RidersMobile.Player;
using RidersMobile.Rendering;
using RidersMobile.UI;
using RidersMobile.VFX;
using RidersMobile.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace RidersMobile.Editor
{
    public static class VisualJuiceSetup
    {
        public const string MaterialsDir = "Assets/_Game/Materials";
        public const string PrefabsDir = "Assets/_Game/Prefabs";
        public const string PaletteAssetPath = "Assets/_Game/Prefabs/DefaultAssetSwapPalette.asset";
        public const string VolumeProfilePath = "Assets/_Game/Materials/RidersMobile_VolumeProfile.asset";

        public struct VfxAssets
        {
            public Texture2D softParticleTex;
            public Texture2D snowNormal;
            public Texture2D rockNormal;
            public Texture2D woodNormal;
            public Material vfxAdditiveMat;
            public Material vfxAlphaMat;
            public Material sunShaftMat;
            public Material contactShadowMat;
            public Material volumetricBeamAlpineMat;
            public Material volumetricBeamCanyonMat;
            public Material volumetricBeamPineMat;
            public Material planarIceMat;
            public Material planarWaterMat;
            public Material planarSlickrockMat;
            public Material planarShowroomMat;
            public Sprite bevelButtonSprite;
            public Sprite joystickRingSprite;
            public Sprite circleButtonSprite;
            public Sprite sunHaloSprite;
            public Sprite anamorphicStreakSprite;
            public Sprite lensBokehSprite;
            public Sprite radialWheelRingSprite;
            public Sprite vehicleWheelIconSprite;
            public Sprite speedoArcSprite;
            public Sprite adrenalineRingSprite;
            public Sprite calloutPillSprite;
            public VolumeProfile volumeProfile;
            public AssetSwapPalette palette;
            public ScriptableRendererFeature[] ssaoFeatures;
        }

        public static VfxAssets EnsureAllAssets()
        {
            if (!Directory.Exists(MaterialsDir)) Directory.CreateDirectory(MaterialsDir);
            if (!Directory.Exists(PrefabsDir)) Directory.CreateDirectory(PrefabsDir);

            VfxAssets assets = new VfxAssets
            {
                softParticleTex = EnsureSoftParticleTexture($"{MaterialsDir}/Tex_SoftParticle.png"),
                snowNormal = EnsureNormalTexture($"{MaterialsDir}/Tex_SnowNormal.png", freq: 6f, strength: 0.45f, seed: 11f),
                rockNormal = EnsureNormalTexture($"{MaterialsDir}/Tex_RockNormal.png", freq: 10f, strength: 1.15f, seed: 29f),
                woodNormal = EnsureWoodNormalTexture($"{MaterialsDir}/Tex_WoodNormal.png"),
                palette = EnsureAssetSwapPalette()
            };

            assets.vfxAdditiveMat = EnsureParticleMaterial(
                $"{MaterialsDir}/Mat_VfxAdditive.mat", assets.softParticleTex, additive: true);
            assets.vfxAlphaMat = EnsureParticleMaterial(
                $"{MaterialsDir}/Mat_VfxAlpha.mat", assets.softParticleTex, additive: false);
            assets.sunShaftMat = EnsureSunShaftMaterial(
                $"{MaterialsDir}/Mat_SunShaft.mat", assets.softParticleTex);
            assets.contactShadowMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_ContactShadowAO.mat");
            assets.volumetricBeamAlpineMat = EnsureVolumetricBeamMaterial(
                $"{MaterialsDir}/Mat_VolumetricBeam_Alpine.mat", new Color(0.84f, 0.94f, 1.00f, 0.16f));
            assets.volumetricBeamCanyonMat = EnsureVolumetricBeamMaterial(
                $"{MaterialsDir}/Mat_VolumetricBeam_Canyon.mat", new Color(1.00f, 0.74f, 0.44f, 0.22f));
            assets.volumetricBeamPineMat = EnsureVolumetricBeamMaterial(
                $"{MaterialsDir}/Mat_VolumetricBeam_Pine.mat", new Color(1.00f, 0.94f, 0.68f, 0.20f));

            assets.planarIceMat = EnsurePlanarReflectiveMaterial(
                $"{MaterialsDir}/Mat_Planar_GlacialIce.mat", new Color(0.74f, 0.90f, 1.00f, 0.78f),
                assets.snowNormal, bumpScale: 0.18f, smoothness: 0.95f, minRefl: 0.22f, distortion: 0.016f, edgeSoft: 0.34f);
            assets.planarWaterMat = EnsurePlanarReflectiveMaterial(
                $"{MaterialsDir}/Mat_Planar_MountainWater.mat", new Color(0.18f, 0.40f, 0.46f, 0.76f),
                assets.snowNormal, bumpScale: 0.30f, smoothness: 0.94f, minRefl: 0.16f, distortion: 0.032f, edgeSoft: 0.38f);
            assets.planarSlickrockMat = EnsurePlanarReflectiveMaterial(
                $"{MaterialsDir}/Mat_Planar_OasisWash.mat", new Color(0.56f, 0.34f, 0.22f, 0.68f),
                assets.rockNormal, bumpScale: 0.22f, smoothness: 0.88f, minRefl: 0.18f, distortion: 0.024f, edgeSoft: 0.40f);
            assets.planarShowroomMat = EnsurePlanarReflectiveMaterial(
                $"{MaterialsDir}/Mat_Planar_ShowroomFloor.mat", new Color(0.06f, 0.09f, 0.14f, 0.90f),
                assets.snowNormal, bumpScale: 0.05f, smoothness: 0.97f, minRefl: 0.26f, distortion: 0.008f, edgeSoft: 0.08f);

            assets.bevelButtonSprite = EnsureBevelButtonSprite($"{MaterialsDir}/UI_BevelButton.png");
            assets.joystickRingSprite = EnsureJoystickRingSprite($"{MaterialsDir}/UI_JoystickRing.png");
            assets.circleButtonSprite = EnsureCircleButtonSprite($"{MaterialsDir}/UI_CircleActionBtn.png");
            assets.sunHaloSprite = EnsureSunHaloSprite($"{MaterialsDir}/UI_SunHaloShafts.png");
            assets.anamorphicStreakSprite = EnsureAnamorphicStreakSprite($"{MaterialsDir}/UI_AnamorphicStreak.png");
            assets.lensBokehSprite = EnsureLensBokehSprite($"{MaterialsDir}/UI_LensBokehRing.png");
            assets.radialWheelRingSprite = EnsureRadialWheelRingSprite($"{MaterialsDir}/UI_RadialWheelRing.png");
            assets.vehicleWheelIconSprite = EnsureVehicleWheelIconSprite($"{MaterialsDir}/UI_VehicleWheelIcon.png");
            assets.speedoArcSprite = EnsureArcGaugeSprite($"{MaterialsDir}/UI_SpeedoArc270.png", innerR: 0.72f, outerR: 0.90f, withTicks: true);
            assets.adrenalineRingSprite = EnsureArcGaugeSprite($"{MaterialsDir}/UI_AdrenalineRing.png", innerR: 0.91f, outerR: 0.975f, withTicks: false);
            assets.calloutPillSprite = EnsureCalloutPillSprite($"{MaterialsDir}/UI_CalloutPill.png");

            assets.volumeProfile = EnsureMobileVolumeProfile();
            assets.ssaoFeatures = ConfigureMobileSSAO();

            return assets;
        }

        public static ScriptableRendererFeature[] ConfigureMobileSSAO()
        {
            var features = new System.Collections.Generic.List<ScriptableRendererFeature>();
            string[] rendererPaths =
            {
                "Assets/Settings/Mobile_Renderer.asset",
                "Assets/Settings/PC_Renderer.asset"
            };

            foreach (string path in rendererPaths)
            {
                UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                if (rendererData == null) continue;

                bool isMobile = path.Contains("Mobile_Renderer");
                ScriptableRendererFeature ssao = null;

                foreach (ScriptableRendererFeature existing in rendererData.rendererFeatures)
                {
                    if (existing != null && existing.GetType() == typeof(ScreenSpaceAmbientOcclusion))
                    {
                        ssao = existing;
                        break;
                    }
                }

                if (ssao == null)
                {
                    ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                    ssao.name = "ScreenSpaceAmbientOcclusion";
                    AssetDatabase.AddObjectToAsset(ssao, rendererData);

                    SerializedObject rendererSO = new SerializedObject(rendererData);
                    SerializedProperty featList = rendererSO.FindProperty("m_RendererFeatures");
                    SerializedProperty featMap = rendererSO.FindProperty("m_RendererFeatureMap");

                    int idx = featList.arraySize;
                    featList.InsertArrayElementAtIndex(idx);
                    featList.GetArrayElementAtIndex(idx).objectReferenceValue = ssao;

                    if (featMap != null)
                    {
                        if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out _, out long localId))
                        {
                            featMap.InsertArrayElementAtIndex(featMap.arraySize);
                            featMap.GetArrayElementAtIndex(featMap.arraySize - 1).longValue = localId;
                        }
                    }

                    rendererSO.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(rendererData);
                }

                // Configure mobile-tuned SSAO settings on both renderers (tighter budget on Mobile_Renderer)
                SerializedObject ssaoSO = new SerializedObject(ssao);
                SerializedProperty activeProp = ssaoSO.FindProperty("m_Active");
                if (activeProp != null) activeProp.boolValue = true;

                SerializedProperty settings = ssaoSO.FindProperty("m_Settings");
                if (settings != null)
                {
                    SetIntProp(settings, "AOMethod", 0);                 // BlueNoise
                    SetBoolProp(settings, "Downsample", true);           // Half Resolution
                    SetBoolProp(settings, "AfterOpaque", true);          // After Opaque (fast mobile path)
                    SetIntProp(settings, "Source", 1);                   // DepthNormals
                    SetIntProp(settings, "NormalSamples", 0);            // Low
                    SetIntProp(settings, "Samples", isMobile ? 2 : 2);   // Low = 4 samples (enum: High=0, Med=1, Low=2)
                    SetIntProp(settings, "BlurQuality", 2);              // Low (Kawase)
                    SetFloatProp(settings, "Intensity", 0.45f);
                    SetFloatProp(settings, "Radius", 0.35f);
                    SetFloatProp(settings, "DirectLightingStrength", 0.15f);
                    SetFloatProp(settings, "Falloff", 90f);
                    SetIntProp(settings, "SampleCount", -1);             // Disable legacy migration overwrite
                }

                ssaoSO.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(ssao);
                rendererData.SetDirty();
                features.Add(ssao);

                // Also attach Unity 6 RenderGraph RadialSpeedBlurFeature to the same renderer!
                EnsureRadialSpeedBlurFeature(rendererData);
            }

            // Ensure next-gen URP pipeline settings (3-cascade soft shadows, HDR grading, 1.0 render scale, MSAA)
            string[] rpAssetPaths =
            {
                "Assets/Settings/Mobile_RPAsset.asset",
                "Assets/Settings/PC_RPAsset.asset"
            };
            foreach (string rpPath in rpAssetPaths)
            {
                UniversalRenderPipelineAsset rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(rpPath);
                if (rp == null) continue;
                bool isMobile = rpPath.Contains("Mobile_RPAsset");

                rp.renderScale = 1.0f;
                rp.msaaSampleCount = isMobile ? 2 : 4;
                rp.shadowCascadeCount = 3;
                rp.shadowDistance = 135f;
                rp.colorGradingMode = ColorGradingMode.HighDynamicRange;
                rp.colorGradingLutSize = 32;
                rp.mainLightShadowmapResolution = isMobile ? 2048 : 4096;

                SerializedObject rpSO = new SerializedObject(rp);
                SetIntProp(rpSO, "m_PrefilteringModeScreenSpaceOcclusion", 1); // Select (keeps ON and OFF variants)
                SetIntProp(rpSO, "m_PrefilteringModeMainLightShadows", 1);     // Select (keeps cascades & soft shadows)
                SetBoolProp(rpSO, "m_PrefilterSSAODepthNormals", false);
                SetBoolProp(rpSO, "m_PrefilterSSAOBlueNoise", false);
                SetBoolProp(rpSO, "m_PrefilterSSAOSampleCountLow", false);
                SetBoolProp(rpSO, "m_RequireDepthTexture", true); // Required for soft depth-faded Volumetric Beams!
                SetBoolProp(rpSO, "m_SoftShadowsSupported", true);
                SetIntProp(rpSO, "m_SoftShadowQuality", 2);
                SerializedProperty c3Prop = rpSO.FindProperty("m_Cascade3Split");
                if (c3Prop != null) c3Prop.vector2Value = new Vector2(0.08f, 0.24f);
                rpSO.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(rp);
            }

            return features.ToArray();
        }

        private static void EnsureRadialSpeedBlurFeature(UniversalRendererData rendererData)
        {
            ScriptableRendererFeature blur = null;
            foreach (ScriptableRendererFeature existing in rendererData.rendererFeatures)
            {
                if (existing != null && existing.GetType() == typeof(RadialSpeedBlurFeature))
                {
                    blur = existing;
                    break;
                }
            }

            if (blur == null)
            {
                blur = ScriptableObject.CreateInstance<RadialSpeedBlurFeature>();
                blur.name = "RadialSpeedBlurFeature";
                AssetDatabase.AddObjectToAsset(blur, rendererData);

                SerializedObject rendererSO = new SerializedObject(rendererData);
                SerializedProperty featList = rendererSO.FindProperty("m_RendererFeatures");
                SerializedProperty featMap = rendererSO.FindProperty("m_RendererFeatureMap");

                int idx = featList.arraySize;
                featList.InsertArrayElementAtIndex(idx);
                featList.GetArrayElementAtIndex(idx).objectReferenceValue = blur;

                if (featMap != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(blur, out _, out long localId))
                {
                    featMap.InsertArrayElementAtIndex(featMap.arraySize);
                    featMap.GetArrayElementAtIndex(featMap.arraySize - 1).longValue = localId;
                }

                rendererSO.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(rendererData);
            }

            SerializedObject blurSO = new SerializedObject(blur);
            SetBoolProp(blurSO, "m_Active", true);
            SerializedProperty shaderProp = blurSO.FindProperty("radialBlurShader");
            if (shaderProp != null)
            {
                shaderProp.objectReferenceValue = Shader.Find("RidersMobile/URP_RadialSpeedBlur");
            }
            blurSO.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(blur);
            rendererData.SetDirty();
        }

        private static void SetIntProp(SerializedProperty root, string name, int value)
        {
            SerializedProperty p = root.FindPropertyRelative(name);
            if (p != null) p.intValue = value;
        }

        private static void SetIntProp(SerializedObject root, string name, int value)
        {
            SerializedProperty p = root.FindProperty(name);
            if (p != null) p.intValue = value;
        }

        private static void SetBoolProp(SerializedProperty root, string name, bool value)
        {
            SerializedProperty p = root.FindPropertyRelative(name);
            if (p != null) p.boolValue = value;
        }

        private static void SetBoolProp(SerializedObject root, string name, bool value)
        {
            SerializedProperty p = root.FindProperty(name);
            if (p != null) p.boolValue = value;
        }

        private static void SetFloatProp(SerializedProperty root, string name, float value)
        {
            SerializedProperty p = root.FindPropertyRelative(name);
            if (p != null) p.floatValue = value;
        }

        public static void ApplyNormalAndSheen(Material mat, Texture2D normalMap, float bumpScale, float smoothness, float metallic = 0f)
        {
            if (mat == null) return;
            if (normalMap != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normalMap);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
        }

        public static void SetupGlobalPostProcessing(Camera mainCam, VolumeProfile profile)
        {
            if (mainCam != null)
            {
                UniversalAdditionalCameraData camData = mainCam.GetComponent<UniversalAdditionalCameraData>();
                if (camData == null) camData = mainCam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = true;
            }

            if (profile != null)
            {
                GameObject volGo = new GameObject("GlobalPostProcessVolume");
                Volume vol = volGo.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.priority = 1f;
                vol.sharedProfile = profile;
            }
        }

        public static void SetupPlayerVfxAndAssetSwapper(
            GameObject playerRig,
            Rigidbody playerRb,
            GearSwitcher gearSwitcher,
            TrickSystem trickSystem,
            ActionCamera actionCam,
            WorldStreamer streamer,
            VfxAssets assets)
        {
            if (playerRig == null) return;

            Transform bikeVisual = playerRig.transform.Find("BikeVisual");
            Transform hoverVisual = playerRig.transform.Find("HoverboardVisual");

            // Asset Swapper
            PlayerAssetSwapper swapper = playerRig.GetComponent<PlayerAssetSwapper>();
            if (swapper == null) swapper = playerRig.AddComponent<PlayerAssetSwapper>();
            swapper.Configure(assets.palette, bikeVisual, hoverVisual);

            // Clean old VFX nodes if re-building
            Transform oldVfx = playerRig.transform.Find("VFX_Rig");
            if (oldVfx != null) Object.DestroyImmediate(oldVfx.gameObject);

            GameObject vfxRoot = new GameObject("VFX_Rig");
            vfxRoot.transform.SetParent(playerRig.transform, false);

            // Ground-contact spray particles (snow / canyon dust / forest dirt)
            ParticleSystem groundSpray = CreateParticleSystem(
                "VFX_GroundSpray", vfxRoot.transform, new Vector3(0f, 0.25f, -0.85f),
                assets.vfxAlphaMat, startSize: 0.55f, startLifetime: 0.65f, startSpeed: 3.2f,
                maxParticles: 90, emissionRate: 0f, shapeType: ParticleSystemShapeType.Cone, coneAngle: 28f);
            var sprayMain = groundSpray.main;
            sprayMain.simulationSpace = ParticleSystemSimulationSpace.World;
            sprayMain.gravityModifier = 0.35f;

            // Gear-switch neon burst ring
            ParticleSystem switchBurst = CreateParticleSystem(
                "VFX_GearSwitchBurst", vfxRoot.transform, new Vector3(0f, 0.90f, 0f),
                assets.vfxAdditiveMat, startSize: 0.45f, startLifetime: 0.42f, startSpeed: 8.5f,
                maxParticles: 48, emissionRate: 0f, shapeType: ParticleSystemShapeType.Circle, coneAngle: 0f);
            var burstShape = switchBurst.shape;
            burstShape.radius = 0.65f;
            burstShape.arcMode = ParticleSystemShapeMultiModeValue.Random;
            var burstMain = switchBurst.main;
            burstMain.simulationSpace = ParticleSystemSimulationSpace.World;

            // Hoverboard neon underglow + twin thruster trails
            Light underglow = null;
            TrailRenderer leftTrail = null;
            TrailRenderer rightTrail = null;
            if (hoverVisual != null)
            {
                Transform oldGlow = hoverVisual.Find("VFX_Underglow");
                if (oldGlow != null) Object.DestroyImmediate(oldGlow.gameObject);
                GameObject glowGo = new GameObject("VFX_Underglow");
                glowGo.transform.SetParent(hoverVisual, false);
                glowGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                underglow = glowGo.AddComponent<Light>();
                underglow.type = LightType.Point;
                underglow.color = new Color(0.10f, 0.90f, 1.00f);
                underglow.range = 6.5f;
                underglow.intensity = 2.6f;
                underglow.shadows = LightShadows.None;
                underglow.enabled = false;

                leftTrail = CreateTrail("VFX_ThrusterTrail_L", hoverVisual, new Vector3(-0.24f, 0.22f, -0.92f),
                    assets.vfxAdditiveMat, new Color(0.12f, 0.92f, 1.00f, 0.85f), 0.16f, 0.38f);
                rightTrail = CreateTrail("VFX_ThrusterTrail_R", hoverVisual, new Vector3(0.24f, 0.22f, -0.92f),
                    assets.vfxAdditiveMat, new Color(0.12f, 0.92f, 1.00f, 0.85f), 0.16f, 0.38f);
            }

            // Bike rear tire carving trail
            TrailRenderer bikeTrail = null;
            if (bikeVisual != null)
            {
                bikeTrail = CreateTrail("VFX_BikeTireTrail", bikeVisual, new Vector3(0f, 0.12f, -0.85f),
                    assets.vfxAlphaMat, new Color(0.92f, 0.96f, 1.00f, 0.45f), 0.18f, 0.48f);
            }

            // Camera wind streaks
            ParticleSystem windStreaks = null;
            if (actionCam != null)
            {
                Transform oldWind = actionCam.transform.Find("VFX_WindStreaks");
                if (oldWind != null) Object.DestroyImmediate(oldWind.gameObject);

                windStreaks = CreateParticleSystem(
                    "VFX_WindStreaks", actionCam.transform, new Vector3(0f, 0f, 9f),
                    assets.vfxAdditiveMat, startSize: 0.10f, startLifetime: 0.35f, startSpeed: -32f,
                    maxParticles: 60, emissionRate: 0f, shapeType: ParticleSystemShapeType.Box, coneAngle: 0f);
                var wShape = windStreaks.shape;
                wShape.scale = new Vector3(14f, 8f, 2f);
                var wMain = windStreaks.main;
                wMain.startColor = new Color(0.92f, 0.96f, 1.00f, 0.36f);
                wMain.simulationSpace = ParticleSystemSimulationSpace.Local;
                ParticleSystemRenderer wRend = windStreaks.GetComponent<ParticleSystemRenderer>();
                wRend.renderMode = ParticleSystemRenderMode.Stretch;
                wRend.lengthScale = 5.5f;
                wRend.velocityScale = 0.08f;
            }

            // Grounded dynamic contact-shadow decal (Layer 1 Mobile AO)
            Transform contactShadowTf = null;
            Renderer contactShadowRend = null;
            if (assets.contactShadowMat != null)
            {
                GameObject shadowQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                shadowQuad.name = "VFX_ContactShadow";
                shadowQuad.transform.SetParent(vfxRoot.transform, false);
                shadowQuad.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                shadowQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                shadowQuad.transform.localScale = new Vector3(1.85f, 2.75f, 1f);
                Collider sc = shadowQuad.GetComponent<Collider>();
                if (sc != null) Object.DestroyImmediate(sc);
                contactShadowRend = shadowQuad.GetComponent<Renderer>();
                if (contactShadowRend != null)
                {
                    contactShadowRend.sharedMaterial = assets.contactShadowMat;
                    contactShadowRend.shadowCastingMode = ShadowCastingMode.Off;
                    contactShadowRend.receiveShadows = false;
                }
                contactShadowTf = shadowQuad.transform;
            }

            // Heavy landing shockwave dust ring
            ParticleSystem landingShockwave = CreateParticleSystem(
                "VFX_LandingShockwave", vfxRoot.transform, new Vector3(0f, 0.14f, 0f),
                assets.vfxAlphaMat, startSize: 0.72f, startLifetime: 0.52f, startSpeed: 7.5f,
                maxParticles: 64, emissionRate: 0f, shapeType: ParticleSystemShapeType.Circle, coneAngle: 0f);
            var landShape = landingShockwave.shape;
            landShape.radius = 0.75f;
            landShape.rotation = new Vector3(90f, 0f, 0f);
            var landMain = landingShockwave.main;
            landMain.simulationSpace = ParticleSystemSimulationSpace.World;
            landMain.gravityModifier = 0.15f;

            // Hoverboard ground-disturbance dust vortex
            ParticleSystem hoverVortex = CreateParticleSystem(
                "VFX_HoverVortex", vfxRoot.transform, new Vector3(0f, 0.10f, 0f),
                assets.vfxAlphaMat, startSize: 0.42f, startLifetime: 0.45f, startSpeed: 2.6f,
                maxParticles: 48, emissionRate: 0f, shapeType: ParticleSystemShapeType.Circle, coneAngle: 0f);
            var hvShape = hoverVortex.shape;
            hvShape.radius = 0.90f;
            hvShape.rotation = new Vector3(90f, 0f, 0f);
            var hvMain = hoverVortex.main;
            hvMain.simulationSpace = ParticleSystemSimulationSpace.World;

            // Electric arc sparks burst on mid-air gear switch
            ParticleSystem electricArcBurst = CreateParticleSystem(
                "VFX_ElectricArcBurst", vfxRoot.transform, new Vector3(0f, 0.95f, 0f),
                assets.vfxAdditiveMat, startSize: 0.16f, startLifetime: 0.34f, startSpeed: 12.5f,
                maxParticles: 36, emissionRate: 0f, shapeType: ParticleSystemShapeType.Sphere, coneAngle: 0f);
            var arcMain = electricArcBurst.main;
            arcMain.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystemRenderer arcRend = electricArcBurst.GetComponent<ParticleSystemRenderer>();
            arcRend.renderMode = ParticleSystemRenderMode.Stretch;
            arcRend.lengthScale = 3.2f;

            // Dual ground-conforming Tire Rut / Snow Trench TrailRenderers
            TrailRenderer leftTrack = CreateTrail("VFX_TireTrackL", vfxRoot.transform, new Vector3(0f, 0.08f, -0.72f),
                assets.vfxAlphaMat, new Color(0.08f, 0.09f, 0.11f, 0.42f), 0.22f, 3.2f);
            TrailRenderer rightTrack = CreateTrail("VFX_TireTrackR", vfxRoot.transform, new Vector3(0.54f, 0.08f, -0.72f),
                assets.vfxAlphaMat, new Color(0.08f, 0.09f, 0.11f, 0.42f), 0.28f, 3.2f);

            VehicleVFXController vfx = playerRig.GetComponent<VehicleVFXController>();
            if (vfx == null) vfx = playerRig.AddComponent<VehicleVFXController>();
            vfx.Configure(playerRb, gearSwitcher, trickSystem, actionCam, streamer,
                windStreaks, groundSpray, switchBurst, underglow, leftTrail, rightTrail, bikeTrail,
                contactShadowTf, contactShadowRend, landingShockwave, hoverVortex, electricArcBurst,
                leftTrack, rightTrack);
        }

        public static BiomeParticlesController SetupBiomeParticles(Camera cam, WorldStreamer streamer, VfxAssets assets)
        {
            GameObject host = new GameObject("BiomeAmbientParticles");
            ParticleSystem primary = CreateParticleSystem(
                "Ambient_Primary", host.transform, Vector3.zero,
                assets.vfxAlphaMat, startSize: 0.22f, startLifetime: 2.8f, startSpeed: 0.5f,
                maxParticles: 200, emissionRate: 45f, shapeType: ParticleSystemShapeType.Box, coneAngle: 0f);
            var pShape = primary.shape;
            pShape.scale = new Vector3(36f, 18f, 36f);
            var pMain = primary.main;
            pMain.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem wisps = CreateParticleSystem(
                "Ambient_Wisps", host.transform, new Vector3(0f, -2f, 0f),
                assets.vfxAlphaMat, startSize: 1.85f, startLifetime: 2.4f, startSpeed: 0.9f,
                maxParticles: 32, emissionRate: 12f, shapeType: ParticleSystemShapeType.Box, coneAngle: 0f);
            var wShape = wisps.shape;
            wShape.scale = new Vector3(34f, 8f, 34f);
            var wMain = wisps.main;
            wMain.simulationSpace = ParticleSystemSimulationSpace.World;

            BiomeParticlesController ctrl = host.AddComponent<BiomeParticlesController>();
            ctrl.Configure(cam != null ? cam.transform : null, streamer, primary, wisps);
            return ctrl;
        }

        public static LoadingScreenOverlay BuildLoadingScreenOverlay(Transform canvasTransform, Font uiFont, Sprite bevelSprite, bool waitOnWorldStart)
        {
            GameObject root = CreatePanel("LoadingScreenOverlay", canvasTransform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.03f, 0.06f, 0.11f, 0.97f));
            CanvasGroup group = root.AddComponent<CanvasGroup>();

            CreateLabel("LoadingGameTitle", root.transform, uiFont, "RIDERS MOBILE",
                56, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 155f), new Vector2(900f, 72f));

            Text mapTitle = CreateLabel("LoadingMapTitle", root.transform, uiFont, "ALPINE PEAKS",
                32, TextAnchor.MiddleCenter, new Color(0.18f, 0.88f, 1.00f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 92f), new Vector2(720f, 44f));

            GameObject spinnerGo = CreatePanel("SpinnerEmblem", root.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 16f), new Vector2(54f, 54f), new Color(1.00f, 0.52f, 0.14f, 1f));
            if (bevelSprite != null)
            {
                Image si = spinnerGo.GetComponent<Image>();
                si.sprite = bevelSprite;
                si.type = Image.Type.Sliced;
            }

            GameObject barBg = CreatePanel("ProgressBarBG", root.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -68f), new Vector2(760f, 24f), new Color(0.10f, 0.16f, 0.26f, 1f));
            GameObject barFill = CreatePanel("ProgressBarFill", barBg.transform,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.14f, 0.86f, 1.00f, 1f));
            Image fillImg = barFill.GetComponent<Image>();
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0.05f;

            Text statusText = CreateLabel("LoadingStatus", root.transform, uiFont, "LOADING MOUNTAIN WORLD...",
                22, TextAnchor.MiddleCenter, new Color(0.86f, 0.92f, 1.00f, 0.92f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -112f), new Vector2(760f, 36f));

            Text tipText = CreateLabel("LoadingTip", root.transform, uiFont,
                "TIP: Switch between Bike & Hoverboard mid-air for instant slow-mo trick combos.",
                20, TextAnchor.MiddleCenter, new Color(1.00f, 0.90f, 0.36f, 0.88f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -180f), new Vector2(980f, 40f));

            LoadingScreenOverlay overlay = root.AddComponent<LoadingScreenOverlay>();
            overlay.Configure(group, root, fillImg, mapTitle, statusText, tipText, spinnerGo.GetComponent<RectTransform>(), waitOnWorldStart);
            if (!waitOnWorldStart)
            {
                group.alpha = 0f;
                group.blocksRaycasts = false;
                root.SetActive(false);
            }
            return overlay;
        }

        public static void CreateVolumetricBeamCone(Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            if (mat == null) return;
            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "VolumetricBeam_Cone";
            beam.transform.SetParent(parent);
            beam.transform.SetPositionAndRotation(pos, rot);
            beam.transform.localScale = scale;
            Collider col = beam.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            Renderer r = beam.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        public static void ConfigureRealAudioImporters()
        {
            const string dir = "Assets/_Game/Audio/RealField";
            if (!Directory.Exists(dir)) return;
            foreach (string file in Directory.GetFiles(dir))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".wav" && ext != ".ogg") continue;
                string path = file.Replace('\\', '/');
                AudioImporter imp = AssetImporter.GetAtPath(path) as AudioImporter;
                if (imp == null) continue;
                bool isLoop = path.Contains("_loop") || path.Contains("chorus") || path.Contains("breeze") ||
                              path.Contains("crickets") || path.Contains("rain") || path.Contains("crackle") ||
                              path.Contains("binaural") || path.Contains("roaring") || path.Contains("accel_high");
                AudioImporterSampleSettings s = imp.defaultSampleSettings;
                s.loadType = isLoop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = isLoop ? 0.65f : 0.72f;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                imp.defaultSampleSettings = s;
                imp.forceToMono = !path.Contains("binaural");
                imp.loadInBackground = isLoop;
                imp.SaveAndReimport();
            }
        }

        public static void AttachAudioAndHaptics(
            GameObject host,
            Rigidbody playerRb,
            GearSwitcher gearSwitcher,
            TrickSystem trickSystem,
            CheckpointSystem checkpointSystem,
            ScriptableRendererFeature[] ssaoFeatures = null)
        {
            ConfigureRealAudioImporters();

            ProceduralAudioManager audio = host.GetComponent<ProceduralAudioManager>();
            if (audio == null) audio = host.AddComponent<ProceduralAudioManager>();
            audio.Configure(playerRb, gearSwitcher, trickSystem, checkpointSystem);

            const string rf = "Assets/_Game/Audio/RealField";
            audio.SetRealFieldAudioClips(
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_winter_wind_loop.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_roaring_mountain_wind.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_canyon_breeze.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_forest_birds_chorus.ogg"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_binaural_forest_birds.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_mountain_creek_loop.ogg"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_forest_rain.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_song_thrush_chirp.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_bird_chirps_outdoor.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_mountain_crow_call.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_canyon_crickets.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_distant_thunder.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_flare_crackle.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_engine_idle_loop.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_engine_accel_high.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_engine_rev_up.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_mtb_freehub_loop.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_tire_snow_gravel_loop.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_chain_clatter.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_nearmiss_whoosh.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_landing_impact.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_crash_heavy.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_mech_latch.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_ui_click.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_water_splash.wav"));

            // Keep only crisp neutral UI/checkpoint chime as legacy fallback
            const string cc0Aud = "Assets/_Game/Audio/CC0";
            audio.SetCC0AudioOverrides(
                null, null, null, null, null, null, null,
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_crash_heavy.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_nearmiss_whoosh.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{cc0Aud}/cc0_checkpoint_chime.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{rf}/real_ui_click.wav"));

            HapticsManager haptics = host.GetComponent<HapticsManager>();
            if (haptics == null) haptics = host.AddComponent<HapticsManager>();
            haptics.Configure(gearSwitcher, trickSystem, checkpointSystem);

            GraphicsQualityManager gfx = host.GetComponent<GraphicsQualityManager>();
            if (gfx == null) gfx = host.AddComponent<GraphicsQualityManager>();
            gfx.Configure(ssaoFeatures);
        }

        public static PauseSettingsUI BuildPauseSettingsOverlay(
            Transform canvasTransform,
            Font uiFont,
            Vector2 settingsBtnAnchor,
            Vector2 settingsBtnPos,
            bool pauseTimeWhenOpen,
            bool showMainMenuButton)
        {
            Button openBtn = CreateStyledButton(
                "Btn_Settings", "SETTINGS", uiFont, canvasTransform,
                settingsBtnAnchor, settingsBtnAnchor, settingsBtnPos, new Vector2(148f, 52f),
                new Color(0.14f, 0.18f, 0.28f, 0.86f), 19);

            // Fullscreen dimmed modal backdrop
            GameObject overlay = CreatePanel("PauseSettingsModal", canvasTransform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.02f, 0.04f, 0.08f, 0.78f));

            GameObject card = CreatePanel("Card", overlay.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(580f, showMainMenuButton ? 684f : 614f),
                new Color(0.08f, 0.12f, 0.20f, 0.96f));

            CreateLabel("Title", card.transform, uiFont, "SETTINGS", 34, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(460f, 48f));

            // Volume slider row
            CreateLabel("VolLabel", card.transform, uiFont, "MASTER VOLUME", 20, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.90f, 0.98f, 0.92f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-115f, -124f), new Vector2(260f, 32f));
            Text volValueText = CreateLabel("VolValue", card.transform, uiFont, "85%", 22, TextAnchor.MiddleRight,
                new Color(0.24f, 0.92f, 1.00f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(180f, -124f), new Vector2(120f, 32f));

            Slider volumeSlider = CreateSlider("VolumeSlider", card.transform,
                new Vector2(0.5f, 1f), new Vector2(0f, -168f), new Vector2(460f, 36f));

            // Mute toggle
            Button muteBtn = CreateStyledButton("Btn_MuteToggle", "AUDIO: ON", uiFont, card.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -240f), new Vector2(460f, 58f),
                new Color(0.14f, 0.78f, 0.42f, 0.94f), 23);
            Text muteLabel = muteBtn.GetComponentInChildren<Text>();

            // Haptics toggle
            Button hapticsBtn = CreateStyledButton("Btn_HapticsToggle", "HAPTICS: ON", uiFont, card.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -310f), new Vector2(460f, 58f),
                new Color(0.14f, 0.78f, 0.42f, 0.94f), 23);
            Text hapticsLabel = hapticsBtn.GetComponentInChildren<Text>();

            // Graphics Quality (Ultra / High / Performance) toggle
            Button graphicsBtn = CreateStyledButton("Btn_GraphicsToggle", "GRAPHICS: HIGH", uiFont, card.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -380f), new Vector2(460f, 58f),
                new Color(0.14f, 0.78f, 0.42f, 0.94f), 22);
            Text graphicsLabel = graphicsBtn.GetComponentInChildren<Text>();

            // Motion Blur (Off / Low / High) toggle
            Button blurBtn = CreateStyledButton("Btn_MotionBlurToggle", "MOTION BLUR: HIGH", uiFont, card.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -450f), new Vector2(460f, 58f),
                new Color(0.14f, 0.78f, 0.42f, 0.94f), 22);
            Text blurLabel = blurBtn.GetComponentInChildren<Text>();

            // Resume button
            Button resumeBtn = CreateStyledButton("Btn_Resume", "RESUME", uiFont, card.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, showMainMenuButton ? 116f : 56f), new Vector2(460f, 62f),
                new Color(0.12f, 0.58f, 0.94f, 0.95f), 26);

            Button menuBtn = null;
            if (showMainMenuButton)
            {
                menuBtn = CreateStyledButton("Btn_PauseMainMenu", "MAIN MENU", uiFont, card.transform,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(460f, 54f),
                    new Color(0.18f, 0.22f, 0.32f, 0.92f), 22);
            }

            overlay.SetActive(false);

            PauseSettingsUI ui = canvasTransform.gameObject.AddComponent<PauseSettingsUI>();
            ui.Configure(
                openBtn, overlay, volumeSlider, volValueText,
                muteBtn, muteLabel, muteBtn.GetComponent<Image>(),
                hapticsBtn, hapticsLabel, hapticsBtn.GetComponent<Image>(),
                resumeBtn, menuBtn, pauseTimeWhenOpen,
                graphicsBtn, graphicsLabel, graphicsBtn.GetComponent<Image>(),
                blurBtn, blurLabel, blurBtn.GetComponent<Image>());
            return ui;
        }

        public static void CreateSunShaftQuad(Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            if (mat == null) return;
            GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shaft.name = "SunShaft_Decor";
            shaft.transform.SetParent(parent);
            shaft.transform.SetPositionAndRotation(pos, rot);
            shaft.transform.localScale = scale;
            Collider col = shaft.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            Renderer r = shaft.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        private static ParticleSystem CreateParticleSystem(
            string name, Transform parent, Vector3 localPos, Material mat,
            float startSize, float startLifetime, float startSpeed,
            int maxParticles, float emissionRate, ParticleSystemShapeType shapeType, float coneAngle)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.startSize = startSize;
            main.startLifetime = startLifetime;
            main.startSpeed = startSpeed;
            main.maxParticles = maxParticles;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = emissionRate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = shapeType;
            if (shapeType == ParticleSystemShapeType.Cone) shape.angle = coneAngle;

            ParticleSystemRenderer rend = ps.GetComponent<ParticleSystemRenderer>();
            if (rend != null && mat != null)
            {
                rend.sharedMaterial = mat;
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
            return ps;
        }

        private static TrailRenderer CreateTrail(
            string name, Transform parent, Vector3 localPos, Material mat,
            Color color, float startWidth, float time)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            TrailRenderer tr = go.AddComponent<TrailRenderer>();
            tr.sharedMaterial = mat;
            tr.time = time;
            tr.startWidth = startWidth;
            tr.endWidth = 0.01f;
            tr.startColor = color;
            tr.endColor = new Color(color.r, color.g, color.b, 0f);
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.emitting = false;
            return tr;
        }

        private static AssetSwapPalette EnsureAssetSwapPalette()
        {
            AssetSwapPalette palette = AssetDatabase.LoadAssetAtPath<AssetSwapPalette>(PaletteAssetPath);
            if (palette == null)
            {
                palette = ScriptableObject.CreateInstance<AssetSwapPalette>();
                AssetDatabase.CreateAsset(palette, PaletteAssetPath);
                EditorUtility.SetDirty(palette);
            }
            return palette;
        }

        private static VolumeProfile EnsureMobileVolumeProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);

                Bloom bloom = profile.Add<Bloom>(overrides: true);
                bloom.threshold.value = 1.05f;
                bloom.intensity.value = 0.45f;
                bloom.scatter.value = 0.60f;
                bloom.downscale.value = BloomDownscaleMode.Quarter;
                bloom.highQualityFiltering.value = false;

                Tonemapping tonemapping = profile.Add<Tonemapping>(overrides: true);
                tonemapping.mode.value = TonemappingMode.Neutral;

                ColorAdjustments colorAdj = profile.Add<ColorAdjustments>(overrides: true);
                colorAdj.contrast.value = 12f;
                colorAdj.saturation.value = 10f;

                Vignette vignette = profile.Add<Vignette>(overrides: true);
                vignette.intensity.value = 0.16f;
            }

            // Remove any broken null entries from previous builds before ensuring sub-assets
            if (profile.components != null)
            {
                for (int i = profile.components.Count - 1; i >= 0; i--)
                {
                    if (profile.components[i] == null)
                    {
                        profile.components.RemoveAt(i);
                    }
                }
            }

            // ACES Filmic Tonemapping for cinematic HDR highlight roll-off
            if (!profile.TryGet(out Tonemapping tm) || tm == null)
            {
                tm = profile.Add<Tonemapping>(overrides: true);
                AssetDatabase.AddObjectToAsset(tm, profile);
            }
            tm.mode.overrideState = true;
            tm.mode.value = TonemappingMode.ACES;
            EditorUtility.SetDirty(tm);

            // Warm cinematic Bloom
            if (!profile.TryGet(out Bloom bl) || bl == null)
            {
                bl = profile.Add<Bloom>(overrides: true);
                AssetDatabase.AddObjectToAsset(bl, profile);
            }
            bl.threshold.overrideState = true;
            bl.threshold.value = 0.92f;
            bl.intensity.overrideState = true;
            bl.intensity.value = 0.62f;
            bl.scatter.overrideState = true;
            bl.scatter.value = 0.72f;
            bl.tint.overrideState = true;
            bl.tint.value = new Color(1.0f, 0.96f, 0.90f);
            bl.downscale.overrideState = true;
            bl.downscale.value = BloomDownscaleMode.Quarter;
            bl.highQualityFiltering.overrideState = true;
            bl.highQualityFiltering.value = false;
            EditorUtility.SetDirty(bl);

            // Punchy HDR Color Adjustments
            if (!profile.TryGet(out ColorAdjustments ca) || ca == null)
            {
                ca = profile.Add<ColorAdjustments>(overrides: true);
                AssetDatabase.AddObjectToAsset(ca, profile);
            }
            ca.postExposure.overrideState = true;
            ca.postExposure.value = 0.16f;
            ca.contrast.overrideState = true;
            ca.contrast.value = 16f;
            ca.saturation.overrideState = true;
            ca.saturation.value = 12f;
            EditorUtility.SetDirty(ca);

            // Subtle cinema vignette
            if (!profile.TryGet(out Vignette vig) || vig == null)
            {
                vig = profile.Add<Vignette>(overrides: true);
                AssetDatabase.AddObjectToAsset(vig, profile);
            }
            vig.intensity.overrideState = true;
            vig.intensity.value = 0.18f;
            vig.smoothness.overrideState = true;
            vig.smoothness.value = 0.42f;
            EditorUtility.SetDirty(vig);

            // High-speed Chromatic Aberration (driven dynamically by SpeedMotionBlurController)
            if (!profile.TryGet(out ChromaticAberration chroma) || chroma == null)
            {
                chroma = profile.Add<ChromaticAberration>(overrides: true);
                AssetDatabase.AddObjectToAsset(chroma, profile);
            }
            chroma.intensity.overrideState = true;
            chroma.intensity.value = 0f;
            EditorUtility.SetDirty(chroma);

            // Ensure CameraOnly MotionBlur override is persisted as a proper sub-asset inside VolumeProfile
            if (!profile.TryGet(out MotionBlur mb) || mb == null)
            {
                mb = profile.Add<MotionBlur>(overrides: true);
                AssetDatabase.AddObjectToAsset(mb, profile);
            }
            mb.mode.overrideState = true;
            mb.mode.value = MotionBlurMode.CameraOnly;
            mb.quality.overrideState = true;
            mb.quality.value = MotionBlurQuality.Low;
            mb.clamp.overrideState = true;
            mb.clamp.value = 0.05f;
            mb.intensity.overrideState = true;
            mb.intensity.value = 0f;

            EditorUtility.SetDirty(mb);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static Material EnsureVolumetricBeamMaterial(string path, Color beamColor)
        {
            Shader shader = Shader.Find("RidersMobile/URP_VolumetricLightBeam")
                         ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BeamColor")) mat.SetColor("_BeamColor", beamColor);
            if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", 2.1f);
            if (mat.HasProperty("_DepthFadeDistance")) mat.SetFloat("_DepthFadeDistance", 5.5f);
            if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", 1.0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsurePlanarReflectiveMaterial(
            string path, Color tint, Texture2D normalMap, float bumpScale,
            float smoothness, float minRefl, float distortion, float edgeSoft)
        {
            Shader shader = Shader.Find("RidersMobile/URP_PlanarReflectiveSurface")
                         ?? Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (normalMap != null && mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", normalMap);
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_MinReflection")) mat.SetFloat("_MinReflection", minRefl);
            if (mat.HasProperty("_Distortion")) mat.SetFloat("_Distortion", distortion);
            if (mat.HasProperty("_EdgeSoftness")) mat.SetFloat("_EdgeSoftness", edgeSoft);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Sprite EnsureBevelButtonSprite(string path)
        {
            const int size = 64;
            const int radius = 14;
            if (!File.Exists(path))
            {
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
                Color[] px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    float ny = y / (float)(size - 1);
                    for (int x = 0; x < size; x++)
                    {
                        float dx = Mathf.Max(0f, Mathf.Abs(x - (size - 1) * 0.5f) - ((size - 1) * 0.5f - radius));
                        float dy = Mathf.Max(0f, Mathf.Abs(y - (size - 1) * 0.5f) - ((size - 1) * 0.5f - radius));
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float alpha = Mathf.Clamp01(radius - d + 0.5f);

                        // Subtle top specular highlight & lower bevel lip for tactile depth
                        float shade = Mathf.Lerp(0.76f, 1.00f, ny);
                        if (ny > 0.90f) shade = 1.18f;
                        else if (ny < 0.12f) shade = 0.62f;
                        if (d > radius - 2.2f && d <= radius + 0.2f) shade = Mathf.Min(shade + 0.22f, 1.25f);

                        px[y * size + x] = new Color(Mathf.Clamp01(shade), Mathf.Clamp01(shade), Mathf.Clamp01(shade), alpha);
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && (imp.textureType != TextureImporterType.Sprite || imp.spriteBorder.x < 16f))
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spriteBorder = new Vector4(18, 18, 18, 18);
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite EnsureJoystickRingSprite(string path)
        {
            const int size = 256;
            if (!File.Exists(path))
            {
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color[] px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    float ny = (y / (float)(size - 1)) * 2f - 1f;
                    for (int x = 0; x < size; x++)
                    {
                        float nx = (x / (float)(size - 1)) * 2f - 1f;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        float fill = r < 0.94f ? 0.34f : 0f;
                        float rim = Mathf.Clamp01(1f - Mathf.Abs(r - 0.92f) / 0.045f) * 0.85f;
                        float inner = Mathf.Clamp01(1f - Mathf.Abs(r - 0.38f) / 0.025f) * 0.25f;
                        float tick = ((Mathf.Abs(nx) < 0.03f && r > 0.72f && r < 0.86f) ||
                                      (Mathf.Abs(ny) < 0.03f && r > 0.72f && r < 0.86f)) ? 0.55f : 0f;
                        float a = Mathf.Clamp01(fill + rim + inner + tick);
                        Color col = (rim > 0.1f || tick > 0.1f) ? new Color(0.88f, 0.95f, 1f, a) : new Color(0.06f, 0.10f, 0.16f, a);
                        px[y * size + x] = col;
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && imp.textureType != TextureImporterType.Sprite)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite EnsureCircleButtonSprite(string path)
        {
            const int size = 256;
            if (!File.Exists(path))
            {
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color[] px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    float ny = (y / (float)(size - 1)) * 2f - 1f;
                    for (int x = 0; x < size; x++)
                    {
                        float nx = (x / (float)(size - 1)) * 2f - 1f;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        float body = Mathf.Clamp01((0.92f - r) / 0.04f);
                        float rim = Mathf.Clamp01(1f - Mathf.Abs(r - 0.87f) / 0.05f);
                        float sheen = Mathf.Lerp(0.74f, 1.15f, Mathf.Clamp01((ny + 1f) * 0.5f));
                        float lum = Mathf.Clamp01(sheen + rim * 0.25f);
                        px[y * size + x] = new Color(lum, lum, lum, body * 0.92f);
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && imp.textureType != TextureImporterType.Sprite)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite EnsureSunHaloSprite(string path)
        {
            const int size = 256;
            if (!File.Exists(path))
            {
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
                Color[] px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    float u = (y / (float)(size - 1)) * 2f - 1f;
                    for (int x = 0; x < size; x++)
                    {
                        float v = (x / (float)(size - 1)) * 2f - 1f;
                        float r = Mathf.Sqrt(u * u + v * v);
                        float ang = Mathf.Atan2(u, v);
                        float rays = 0.65f + 0.35f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(ang * 10f), 2f);
                        float core = Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f);
                        float a = core * rays;
                        px[y * size + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && imp.textureType != TextureImporterType.Sprite)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite EnsureAnamorphicStreakSprite(string path)
        {
            const int w = 512, h = 64;
            if (!File.Exists(path))
            {
                Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                Color[] px = new Color[w * h];
                for (int y = 0; y < h; y++)
                {
                    float ny = (y / (float)(h - 1)) * 2f - 1f;
                    float vFade = Mathf.Exp(-ny * ny * 18f);
                    for (int x = 0; x < w; x++)
                    {
                        float nx = (x / (float)(w - 1)) * 2f - 1f;
                        float hFade = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(nx)), 2.4f);
                        float a = vFade * hFade;
                        px[y * w + x] = new Color(1f, 0.94f, 0.80f, a);
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            return ConfigureSimpleSprite(path);
        }

        private static Sprite EnsureLensBokehSprite(string path)
        {
            const int size = 128;
            if (!File.Exists(path))
            {
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color[] px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    float ny = (y / (float)(size - 1)) * 2f - 1f;
                    for (int x = 0; x < size; x++)
                    {
                        float nx = (x / (float)(size - 1)) * 2f - 1f;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        float disc = Mathf.Clamp01((0.88f - r) / 0.14f) * 0.45f;
                        float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.78f) / 0.12f) * 0.65f;
                        px[y * size + x] = new Color(1f, 0.95f, 0.86f, Mathf.Clamp01(disc + ring));
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            return ConfigureSimpleSprite(path);
        }

        private static Sprite EnsureRadialWheelRingSprite(string path)
        {
            const int size = 512;
            if (!File.Exists(path))
            {
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color[] px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    float ny = (y / (float)(size - 1)) * 2f - 1f;
                    for (int x = 0; x < size; x++)
                    {
                        float nx = (x / (float)(size - 1)) * 2f - 1f;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        float band = Mathf.Clamp01(1f - Mathf.Abs(r - 0.66f) / 0.28f);
                        float body = band > 0.05f ? 0.56f : 0f;
                        float outerRim = Mathf.Clamp01(1f - Mathf.Abs(r - 0.92f) / 0.024f);
                        float innerRim = Mathf.Clamp01(1f - Mathf.Abs(r - 0.39f) / 0.022f);
                        // 4 diagonal quadrant dividers
                        float diag = Mathf.Min(Mathf.Abs(nx - ny), Mathf.Abs(nx + ny));
                        float div = (r > 0.40f && r < 0.91f && diag < 0.018f) ? 0.42f : 0f;
                        float rim = Mathf.Max(outerRim, innerRim);
                        float a = Mathf.Clamp01(Mathf.Max(body, rim * 0.95f) + div * 0.35f);
                        Color col = (rim > 0.2f || div > 0.2f)
                            ? new Color(0.28f, 0.88f, 1.00f, a)
                            : new Color(0.03f, 0.06f, 0.12f, a * 0.88f);
                        px[y * size + x] = col;
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            return ConfigureSimpleSprite(path);
        }

        private static Sprite EnsureVehicleWheelIconSprite(string path)
        {
            const int size = 256;
            if (!File.Exists(path))
            {
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color[] px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    float ny = (y / (float)(size - 1)) * 2f - 1f;
                    for (int x = 0; x < size; x++)
                    {
                        float nx = (x / (float)(size - 1)) * 2f - 1f;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        float bg = Mathf.Clamp01((0.92f - r) / 0.04f);
                        float rim = Mathf.Clamp01(1f - Mathf.Abs(r - 0.86f) / 0.055f);
                        // Crisp 4-node steering/vehicle wheel emblem in center
                        float innerRing = Mathf.Clamp01(1f - Mathf.Abs(r - 0.44f) / 0.06f);
                        float hub = Mathf.Clamp01((0.18f - r) / 0.04f);
                        float spokeH = (Mathf.Abs(ny) < 0.06f && r < 0.48f) ? 1f : 0f;
                        float spokeV = (Mathf.Abs(nx) < 0.06f && r < 0.48f) ? 1f : 0f;
                        float icon = Mathf.Clamp01(Mathf.Max(innerRing, Mathf.Max(hub, Mathf.Max(spokeH, spokeV))));
                        Color baseCol = Color.Lerp(new Color(0.54f, 0.24f, 0.94f, bg * 0.90f), new Color(1f, 1f, 1f, 0.98f), Mathf.Max(rim * 0.45f, icon * 0.82f));
                        baseCol.a = Mathf.Max(bg * 0.88f, icon * 0.95f);
                        px[y * size + x] = baseCol;
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            return ConfigureSimpleSprite(path);
        }

        private static Sprite ConfigureSimpleSprite(string path)
        {
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && imp.textureType != TextureImporterType.Sprite)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Material EnsureParticleMaterial(string path, Texture2D tex, bool additive)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (tex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureSunShaftMaterial(string path, Texture2D tex)
        {
            Material mat = EnsureParticleMaterial(path, tex, additive: true);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", new Color(1.00f, 0.94f, 0.78f, 0.08f));
            }
            if (mat.HasProperty("_Cull"))
            {
                mat.SetFloat("_Cull", 0f); // Double-sided
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D EnsureSoftParticleTexture(string path)
        {
            if (!File.Exists(path))
            {
                const int size = 64;
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color[] px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x / (float)(size - 1)) * 2f - 1f;
                        float v = (y / (float)(size - 1)) * 2f - 1f;
                        float d = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                        float a = d * d;
                        px[y * size + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D EnsureNormalTexture(string path, float freq, float strength, float seed)
        {
            if (!File.Exists(path))
            {
                const int size = 128;
                float[,] h = new float[size, size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float nx = x / (float)size * freq;
                        float ny = y / (float)size * freq;
                        float v = Mathf.PerlinNoise(nx + seed, ny + seed) * 0.65f
                                + Mathf.PerlinNoise(nx * 2f + seed + 7f, ny * 2f + seed + 13f) * 0.35f;
                        h[x, y] = v;
                    }
                }
                SaveHeightToNormalPng(h, size, strength, path);
            }

            ConfigureAsNormalMap(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D EnsureWoodNormalTexture(string path)
        {
            if (!File.Exists(path))
            {
                const int size = 128;
                float[,] h = new float[size, size];
                for (int y = 0; y < size; y++)
                {
                    float plank = (y % 16 == 0) ? 0f : 0.65f;
                    for (int x = 0; x < size; x++)
                    {
                        float grain = Mathf.PerlinNoise(x * 0.08f + 3f, y * 0.55f + 5f) * 0.35f;
                        h[x, y] = plank + grain;
                    }
                }
                SaveHeightToNormalPng(h, size, 0.9f, path);
            }

            ConfigureAsNormalMap(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void SaveHeightToNormalPng(float[,] h, int size, float strength, string path)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int ym = (y - 1 + size) % size;
                int yp = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xm = (x - 1 + size) % size;
                    int xp = (x + 1) % size;
                    float dx = (h[xm, y] - h[xp, y]) * strength;
                    float dy = (h[x, ym] - h[x, yp]) * strength;
                    Vector3 n = new Vector3(dx, dy, 1f).normalized;
                    px[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        private static Sprite EnsureArcGaugeSprite(string path, float innerR, float outerR, bool withTicks)
        {
            if (!File.Exists(path))
            {
                const int size = 256;
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color[] px = new Color[size * size];
                Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
                float maxR = size * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), center) / maxR;
                        float edgeIn = Mathf.Clamp01((d - innerR) / 0.025f);
                        float edgeOut = Mathf.Clamp01((outerR - d) / 0.025f);
                        float a = edgeIn * edgeOut;
                        if (withTicks && a > 0.05f)
                        {
                            float ang = Mathf.Atan2(y - center.y, x - center.x) * Mathf.Rad2Deg;
                            float mod = Mathf.Abs(Mathf.Repeat(ang + 180f, 22.5f) - 11.25f);
                            if (mod > 9.6f && d < innerR + 0.06f) a *= 0.45f;
                        }
                        px[y * size + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && imp.textureType != TextureImporterType.Sprite)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite EnsureCalloutPillSprite(string path)
        {
            if (!File.Exists(path))
            {
                const int w = 128, h = 48;
                Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                Color[] px = new Color[w * h];
                for (int y = 0; y < h; y++)
                {
                    float ny = y / (float)(h - 1);
                    float skew = (ny - 0.5f) * 14f;
                    for (int x = 0; x < w; x++)
                    {
                        float sx = x - skew;
                        if (sx < 4f || sx > w - 4f) { px[y * w + x] = Color.clear; continue; }
                        bool leftAccent = sx < 11f;
                        float a = (y < 2 || y >= h - 2) ? 0.5f : (leftAccent ? 1.0f : 0.72f);
                        px[y * w + x] = leftAccent ? new Color(1f, 1f, 1f, a) : new Color(0.05f, 0.09f, 0.16f, a);
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && imp.textureType != TextureImporterType.Sprite)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.spriteBorder = new Vector4(16f, 8f, 16f, 8f);
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void ConfigureAsNormalMap(string path)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        private static Slider CreateSlider(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            GameObject sliderGo = new GameObject(name);
            sliderGo.transform.SetParent(parent, false);
            RectTransform rt = sliderGo.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            GameObject bg = CreatePanel("Background", sliderGo.transform,
                new Vector2(0f, 0.3f), new Vector2(1f, 0.7f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.16f, 0.22f, 0.34f, 1f));
            bg.GetComponent<Image>().raycastTarget = false;

            GameObject fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(sliderGo.transform, false);
            RectTransform faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.3f);
            faRt.anchorMax = new Vector2(1f, 0.7f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            GameObject fill = CreatePanel("Fill", fillArea.transform,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.14f, 0.86f, 1.00f, 1f));

            GameObject handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(sliderGo.transform, false);
            RectTransform haRt = handleArea.AddComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(16f, 0f);
            haRt.offsetMax = new Vector2(-16f, 0f);

            GameObject handle = CreatePanel("Handle", handleArea.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(36f, 36f), Color.white);

            Slider slider = sliderGo.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.85f;
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.direction = Slider.Direction.LeftToRight;
            return slider;
        }

        private static Button CreateStyledButton(
            string name, string label, Font font, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color bgColor, int fontSize)
        {
            GameObject go = CreatePanel(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), pos, size, bgColor);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            go.AddComponent<TactileButtonAnimator>();
            Text txt = CreateLabel("Label", go.transform, font, label, fontSize, TextAnchor.MiddleCenter, Color.white,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            txt.raycastTarget = false;
            return btn;
        }

        private static GameObject CreatePanel(
            string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 pos, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private static Text CreateLabel(
            string name, Transform parent, Font font, string content, int fontSize,
            TextAnchor align, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Text txt = go.AddComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = align;
            txt.color = color;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }
    }
}
