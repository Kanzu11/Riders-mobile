using System.Collections.Generic;
using System.IO;
using RidersMobile.Player;
using RidersMobile.UI;
using RidersMobile.Vehicles;
using RidersMobile.World;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RidersMobile.Editor
{
    public static class PrototypeSceneBuilder
    {
        private const string GameRoot = "Assets/_Game";
        private const string MaterialsDir = "Assets/_Game/Materials";
        private const string PrefabsDir = "Assets/_Game/Prefabs";
        private const string ScenesDir = "Assets/_Game/Scenes";
        private const string ScenePath = "Assets/_Game/Scenes/PrototypeMountain.unity";
        private const string PlayerPrefabPath = "Assets/_Game/Prefabs/PlayerRig.prefab";

        [MenuItem("Tools/Build Prototype Scene")]
        public static void BuildPrototypeScene()
        {
            EnsureDirectories();
            EnsureProjectVersionFile();
            ConfigurePlayerSettings();

            // Create URP materials & zero-friction physics material
            PhysicsMaterial zeroFriction = CreateOrUpdatePhysicsMaterial(
                $"{MaterialsDir}/PM_ZeroFriction.physicMaterial");

            Material matSnow = CreateOrUpdateLitMaterial("Mat_SnowSlope", new Color(0.90f, 0.94f, 0.98f), 0.25f);
            Material matCliff = CreateOrUpdateLitMaterial("Mat_RockCliff", new Color(0.24f, 0.27f, 0.32f), 0.12f);
            Material matRamp = CreateOrUpdateLitMaterial("Mat_JumpRamp", new Color(1.00f, 0.45f, 0.10f), 0.35f);
            Material matSideRail = CreateOrUpdateLitMaterial("Mat_SideRail", new Color(0.76f, 0.84f, 0.92f), 0.20f);
            Material matGate = CreateOrUpdateLitMaterial("Mat_SlalomGate", new Color(0.92f, 0.22f, 0.18f), 0.30f);
            Material matBikeFrame = CreateOrUpdateLitMaterial("Mat_BikeFrame", new Color(0.98f, 0.42f, 0.08f), 0.65f);
            Material matBikeTire = CreateOrUpdateLitMaterial("Mat_BikeTire", new Color(0.11f, 0.12f, 0.14f), 0.20f);
            Material matHoverboard = CreateOrUpdateLitMaterial(
                "Mat_Hoverboard",
                new Color(0.08f, 0.85f, 1.00f),
                0.78f,
                emissionColor: new Color(0.05f, 0.65f, 0.95f) * 1.4f);
            Material matRider = CreateOrUpdateLitMaterial("Mat_Rider", new Color(0.16f, 0.19f, 0.28f), 0.40f);
            Material matFinish = CreateOrUpdateLitMaterial("Mat_FinishArch", new Color(0.15f, 0.92f, 0.42f), 0.45f);

            // Fresh empty scene
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lighting & alpine atmosphere
            SetupLightingAndEnvironment();

            // Build Greybox Mountain
            Vector3 summitSpawnPos = BuildGreyboxMountain(matSnow, matCliff, matRamp, matSideRail, matGate, matFinish, zeroFriction);

            // Build & save PlayerRig prefab at origin so local offsets are never polluted by spawn pose, then place instance at summit
            GameObject playerRig = BuildPlayerRig(
                Vector3.zero,
                Quaternion.identity,
                matBikeFrame,
                matBikeTire,
                matHoverboard,
                matRider,
                zeroFriction);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAssetAndConnect(
                playerRig,
                PlayerPrefabPath,
                InteractionMode.AutomatedAction);
            if (savedPrefab == null)
            {
                Debug.LogWarning("[PrototypeSceneBuilder] Failed to save PlayerRig prefab; keeping scene instance.");
            }
            playerRig.transform.SetPositionAndRotation(summitSpawnPos, Quaternion.Euler(10f, 0f, 0f));

            // Build Main Camera + ActionCamera
            GearSwitcher gearSwitcher = playerRig.GetComponent<GearSwitcher>();
            TrickSystem trickSystem = playerRig.GetComponent<TrickSystem>();
            Rigidbody playerRb = playerRig.GetComponent<Rigidbody>();
            ActionCamera actionCamera = BuildActionCamera(playerRig.transform, playerRb, gearSwitcher);

            // Cross-wire ActionCamera into GearSwitcher & TrickSystem
            gearSwitcher.Configure(
                playerRb,
                playerRig.GetComponent<BikeController>(),
                playerRig.GetComponent<HoverboardController>(),
                playerRig.transform.Find("BikeVisual")?.gameObject,
                playerRig.transform.Find("HoverboardVisual")?.gameObject,
                actionCamera);
            trickSystem.Configure(playerRb, gearSwitcher, actionCamera);

            // Build EventSystem & Mobile HUD Canvas
            BuildEventSystem();
            BuildMobileHud(playerRb, gearSwitcher, trickSystem);

            // Save scene & register as Build Settings index 0
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved)
            {
                Debug.LogError($"[PrototypeSceneBuilder] Failed to save scene at {ScenePath}");
                return;
            }

            RegisterSceneInBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[PrototypeSceneBuilder] Successfully built {ScenePath} and added it to Build Settings (index 0).");
        }

        private static void EnsureDirectories()
        {
            string[] dirs =
            {
                $"{GameRoot}/Scripts/Player",
                $"{GameRoot}/Scripts/Vehicles",
                $"{GameRoot}/Scripts/World",
                $"{GameRoot}/Scripts/UI",
                PrefabsDir,
                ScenesDir,
                MaterialsDir,
                "Assets/Editor"
            };

            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
            }
        }

        private static void EnsureProjectVersionFile()
        {
            string versionPath = "ProjectSettings/ProjectVersion.txt";
            if (!File.Exists(versionPath))
            {
                string content =
                    $"m_EditorVersion: {Application.unityVersion}\n" +
                    $"m_EditorVersionWithRevision: {Application.unityVersion}\n";
                File.WriteAllText(versionPath, content);
                Debug.Log($"[PrototypeSceneBuilder] Created {versionPath} for {Application.unityVersion}");
            }
        }

        private static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "KanzuStudios";
            PlayerSettings.productName = "Riders Mobile";
            PlayerSettings.bundleVersion = "1.1.0";
            PlayerSettings.Android.bundleVersionCode = 12;

            // Upgrade skinning to 4 bones & Force Anisotropic filtering across all quality tiers
            QualitySettings.skinWeights = SkinWeights.FourBones;
            UnityEngine.Object[] qsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (qsAssets != null && qsAssets.Length > 0)
            {
                SerializedObject qsSO = new SerializedObject(qsAssets[0]);
                SerializedProperty levels = qsSO.FindProperty("m_QualitySettings");
                if (levels != null && levels.isArray)
                {
                    for (int i = 0; i < levels.arraySize; i++)
                    {
                        SerializedProperty lvl = levels.GetArrayElementAtIndex(i);
                        SerializedProperty sw = lvl.FindPropertyRelative("skinWeights");
                        if (sw != null) sw.intValue = 4;
                        SerializedProperty aniso = lvl.FindPropertyRelative("anisotropicTextures");
                        if (aniso != null) aniso.intValue = 2; // ForceEnable
                    }
                    qsSO.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // Landscape auto-rotation (both left & right landscape, never portrait)
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // Package ID & SDK levels proven compatible with Android 13 (API 33)
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.kanzu.ridersmobile");
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;

            // Standard Activity entry point (UnityPlayerActivity) instead of GameActivity
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.Android.androidTVCompatibility = false;

            // Universal fat APK supporting both 32-bit (armeabi-v7a) and 64-bit (arm64-v8a) Android 13 devices
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.buildApkPerCpuArchitecture = false;

            // OpenGLES3 primary + Vulkan fallback for broad Android 13 GPU stability
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3, GraphicsDeviceType.Vulkan });

            // Embed a valid launcher icon so Android package browsers & home screen show the app icon cleanly
            Texture2D iconTex = CreateOrUpdateAppIcon();
            if (iconTex != null)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { iconTex }, IconKind.Any);
            }
        }

        private static Texture2D CreateOrUpdateAppIcon()
        {
            string iconPath = $"{MaterialsDir}/AppIcon.png";
            if (!File.Exists(iconPath))
            {
                const int size = 512;
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
                Color[] pixels = new Color[size * size];

                Color bgTop = new Color(0.08f, 0.14f, 0.24f, 1f);
                Color bgBottom = new Color(0.03f, 0.06f, 0.11f, 1f);
                Color peakDark = new Color(0.16f, 0.24f, 0.36f, 1f);
                Color peakLight = new Color(0.86f, 0.93f, 1.00f, 1f);
                Color accentOrange = new Color(1.00f, 0.45f, 0.10f, 1f);
                Color accentCyan = new Color(0.12f, 0.88f, 1.00f, 1f);

                for (int y = 0; y < size; y++)
                {
                    float ny = y / (float)(size - 1);
                    for (int x = 0; x < size; x++)
                    {
                        float nx = x / (float)(size - 1);
                        Color c = Color.Lerp(bgBottom, bgTop, ny);

                        // Background mountain silhouette
                        float m1 = 0.68f - Mathf.Abs(nx - 0.50f) * 1.15f;
                        if (ny < m1)
                        {
                            c = nx < 0.50f ? peakDark : Color.Lerp(peakDark, peakLight, 0.68f);
                            if (ny > m1 - 0.14f && ny > 0.45f)
                            {
                                c = peakLight;
                            }
                        }

                        // Secondary ridge
                        float m2 = 0.50f - Mathf.Abs(nx - 0.22f) * 1.25f;
                        if (ny < m2)
                        {
                            c = Color.Lerp(peakDark, accentCyan, 0.18f);
                        }

                        // Diagonal orange & cyan speed slash across lower third
                        float slashPos = ny + (nx - 0.5f) * 0.42f;
                        if (slashPos > 0.23f && slashPos < 0.31f && nx > 0.10f && nx < 0.90f)
                        {
                            c = accentOrange;
                        }
                        else if (slashPos > 0.17f && slashPos < 0.21f && nx > 0.18f && nx < 0.86f)
                        {
                            c = accentCyan;
                        }

                        pixels[y * size + x] = c;
                    }
                }

                tex.SetPixels(pixels);
                tex.Apply();
                byte[] pngBytes = tex.EncodeToPNG();
                Object.DestroyImmediate(tex);
                File.WriteAllBytes(iconPath, pngBytes);
                AssetDatabase.ImportAsset(iconPath, ImportAssetOptions.ForceUpdate);
            }

            TextureImporter importer = AssetImporter.GetAtPath(iconPath) as TextureImporter;
            if (importer != null)
            {
                bool changed = false;
                if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
                if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
                if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
                if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }
                if (changed)
                {
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
        }

        private static PhysicsMaterial CreateOrUpdatePhysicsMaterial(string path)
        {
            PhysicsMaterial pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (pm == null)
            {
                pm = new PhysicsMaterial("PM_ZeroFriction");
                AssetDatabase.CreateAsset(pm, path);
            }

            pm.dynamicFriction = 0f;
            pm.staticFriction = 0f;
            pm.bounciness = 0f;
            pm.frictionCombine = PhysicsMaterialCombine.Minimum;
            pm.bounceCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(pm);
            return pm;
        }

        private static Material CreateOrUpdateLitMaterial(
            string name,
            Color baseColor,
            float smoothness,
            Color? emissionColor = null)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null)
            {
                litShader = Shader.Find("Standard");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(litShader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != litShader)
            {
                mat.shader = litShader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (emissionColor.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor.Value);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void SetupLightingAndEnvironment()
        {
            GameObject sunGo = new GameObject("Directional Light");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.90f);
            sun.intensity = 1.45f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(42f, -32f, 0f);

            RenderSettings.sun = sun;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.76f, 0.86f, 0.96f);
            RenderSettings.fogStartDistance = 180f;
            RenderSettings.fogEndDistance = 680f;
            RenderSettings.ambientLight = new Color(0.55f, 0.64f, 0.78f);
        }

        private static Vector3 BuildGreyboxMountain(
            Material matSnow,
            Material matCliff,
            Material matRamp,
            Material matSideRail,
            Material matGate,
            Material matFinish,
            PhysicsMaterial zeroFriction)
        {
            GameObject root = new GameObject("GreyboxMountain");

            // 1. Summit Start Platform (tilted 10° forward so rider rolls smoothly into the run)
            Vector3 summitStart = new Vector3(0f, 152f, -12f);
            Vector3 summitEnd = PlaceSlopeSegment(
                "SummitPlatform", root.transform, summitStart,
                width: 36f, length: 24f, thickness: 4f, pitchDeg: 10f,
                matSnow, zeroFriction);

            // 2. Upper Steep Downhill Slope (26° pitch, 150m long)
            Vector3 upperEnd = PlaceSlopeSegment(
                "UpperDownhillSlope", root.transform, summitEnd,
                width: 38f, length: 150f, thickness: 4f, pitchDeg: 26f,
                matSnow, zeroFriction);
            PlaceSideBerms("UpperBerms", root.transform, summitEnd, 38f, 150f, 26f, matSideRail, zeroFriction);
            PlaceSlalomGates("UpperGates", root.transform, summitEnd, 38f, 140f, 26f, 25f, matGate);

            // 3. Cliff Jump Ramp #1 (Big Air Kicker launching upward at -12° off the cliff lip)
            Vector3 ramp1Start = upperEnd + new Vector3(0f, -0.15f, -0.5f);
            Vector3 ramp1Lip = PlaceSlopeSegment(
                "CliffJumpRamp_01", root.transform, ramp1Start,
                width: 20f, length: 18f, thickness: 3.5f, pitchDeg: -12f,
                matRamp, zeroFriction);

            // Dramatic 45m dark-rock cliff wall directly under Ramp #1 lip
            CreateBox("CliffFace_01", root.transform,
                new Vector3(0f, ramp1Lip.y - 24f, ramp1Lip.z + 1f),
                new Vector3(58f, 48f, 14f), Quaternion.identity, matCliff, zeroFriction);

            // Side alpine rock pillars framing the big-air gap
            CreateBox("CliffPillar_L1", root.transform,
                new Vector3(-32f, ramp1Lip.y - 12f, ramp1Lip.z + 16f),
                new Vector3(14f, 64f, 22f), Quaternion.Euler(0f, 10f, 0f), matCliff, zeroFriction);
            CreateBox("CliffPillar_R1", root.transform,
                new Vector3(32f, ramp1Lip.y - 12f, ramp1Lip.z + 16f),
                new Vector3(14f, 64f, 22f), Quaternion.Euler(0f, -10f, 0f), matCliff, zeroFriction);

            // 4. Mid-Mountain Steep Landing Slope (positioned 30m forward & 24m below Ramp #1 lip)
            Vector3 midStart = new Vector3(0f, ramp1Lip.y - 24f, ramp1Lip.z + 30f);
            Vector3 midEnd = PlaceSlopeSegment(
                "MidLandingSlope", root.transform, midStart,
                width: 46f, length: 165f, thickness: 5f, pitchDeg: 28f,
                matSnow, zeroFriction);
            PlaceSideBerms("MidBerms", root.transform, midStart, 46f, 165f, 28f, matSideRail, zeroFriction);
            PlaceSlalomGates("MidGates", root.transform, midStart, 46f, 150f, 28f, 28f, matGate);

            // 5. Cliff Jump Ramp #2 (Canyon Mega Kicker)
            Vector3 ramp2Start = midEnd + new Vector3(0f, -0.15f, -0.5f);
            Vector3 ramp2Lip = PlaceSlopeSegment(
                "CliffJumpRamp_02", root.transform, ramp2Start,
                width: 24f, length: 20f, thickness: 4f, pitchDeg: -14f,
                matRamp, zeroFriction);

            CreateBox("CliffFace_02", root.transform,
                new Vector3(0f, ramp2Lip.y - 28f, ramp2Lip.z + 1f),
                new Vector3(68f, 56f, 16f), Quaternion.identity, matCliff, zeroFriction);

            // 6. Lower Sweeping Runout Slope
            Vector3 lowerStart = new Vector3(0f, ramp2Lip.y - 28f, ramp2Lip.z + 34f);
            Vector3 lowerEnd = PlaceSlopeSegment(
                "LowerRunoutSlope", root.transform, lowerStart,
                width: 56f, length: 135f, thickness: 5f, pitchDeg: 20f,
                matSnow, zeroFriction);
            PlaceSideBerms("LowerBerms", root.transform, lowerStart, 56f, 135f, 20f, matSideRail, zeroFriction);

            // 7. Alpine Finish Bowl + Arch
            Vector3 finishEnd = PlaceSlopeSegment(
                "FinishBowl", root.transform, lowerEnd,
                width: 120f, length: 110f, thickness: 5f, pitchDeg: 2f,
                matSnow, zeroFriction);
            CreateFinishArch(root.transform, lowerEnd + new Vector3(0f, 0f, 18f), 26f, 12f, matFinish);

            // Backdrop snow mountains for sense of scale
            CreateBox("BackdropPeak_L", root.transform,
                new Vector3(-135f, 40f, 260f), new Vector3(130f, 260f, 280f),
                Quaternion.Euler(14f, 22f, -12f), matCliff, null, withCollider: false);
            CreateBox("BackdropPeak_R", root.transform,
                new Vector3(145f, 35f, 290f), new Vector3(140f, 280f, 300f),
                Quaternion.Euler(16f, -18f, 10f), matCliff, null, withCollider: false);
            CreateBox("BackdropPeak_Far", root.transform,
                new Vector3(0f, -20f, finishEnd.z + 140f), new Vector3(380f, 180f, 120f),
                Quaternion.Euler(-18f, 0f, 0f), matCliff, null, withCollider: false);

            // 8. Out-of-Bounds Safety Net below the entire course
            GameObject oobGo = new GameObject("OutOfBoundsZone");
            oobGo.transform.SetParent(root.transform);
            oobGo.transform.position = new Vector3(0f, finishEnd.y - 80f, 260f);
            BoxCollider oobCol = oobGo.AddComponent<BoxCollider>();
            oobCol.isTrigger = true;
            oobCol.size = new Vector3(1200f, 40f, 1800f);
            oobGo.AddComponent<OutOfBoundsZone>();

            // Return summit spawn point slightly above the start platform
            Vector3 spawnPos = summitStart + new Vector3(0f, 2.2f, 5f);
            return spawnPos;
        }

        private static Vector3 PlaceSlopeSegment(
            string name,
            Transform parent,
            Vector3 startTopCenter,
            float width,
            float length,
            float thickness,
            float pitchDeg,
            Material mat,
            PhysicsMaterial physMat)
        {
            Quaternion rot = Quaternion.Euler(pitchDeg, 0f, 0f);
            Vector3 fwd = rot * Vector3.forward;
            Vector3 up = rot * Vector3.up;

            Vector3 topCenter = startTopCenter + fwd * (length * 0.5f);
            Vector3 boxCenter = topCenter - up * (thickness * 0.5f);

            CreateBox(name, parent, boxCenter, new Vector3(width, thickness, length), rot, mat, physMat);
            return startTopCenter + fwd * length;
        }

        private static void PlaceSideBerms(
            string name,
            Transform parent,
            Vector3 startTopCenter,
            float width,
            float length,
            float pitchDeg,
            Material mat,
            PhysicsMaterial physMat)
        {
            GameObject group = new GameObject(name);
            group.transform.SetParent(parent);

            Quaternion slopeRot = Quaternion.Euler(pitchDeg, 0f, 0f);
            Vector3 fwd = slopeRot * Vector3.forward;
            Vector3 up = slopeRot * Vector3.up;
            Vector3 centerTop = startTopCenter + fwd * (length * 0.5f);

            float bermHeight = 3.2f;
            float bermWidth = 3.0f;
            float offsetX = width * 0.5f + bermWidth * 0.35f;

            CreateBox($"{name}_Left", group.transform,
                centerTop + new Vector3(-offsetX, 0f, 0f) + up * (bermHeight * 0.35f),
                new Vector3(bermWidth, bermHeight, length),
                slopeRot * Quaternion.Euler(0f, 0f, -22f),
                mat, physMat);

            CreateBox($"{name}_Right", group.transform,
                centerTop + new Vector3(offsetX, 0f, 0f) + up * (bermHeight * 0.35f),
                new Vector3(bermWidth, bermHeight, length),
                slopeRot * Quaternion.Euler(0f, 0f, 22f),
                mat, physMat);
        }

        private static void PlaceSlalomGates(
            string name,
            Transform parent,
            Vector3 startTopCenter,
            float width,
            float usableLength,
            float pitchDeg,
            float spacing,
            Material mat)
        {
            GameObject group = new GameObject(name);
            group.transform.SetParent(parent);

            Quaternion slopeRot = Quaternion.Euler(pitchDeg, 0f, 0f);
            Vector3 fwd = slopeRot * Vector3.forward;
            float gateX = width * 0.42f;
            int idx = 0;

            for (float dist = spacing; dist < usableLength; dist += spacing)
            {
                Vector3 pos = startTopCenter + fwd * dist;
                CreateBox($"{name}_L{idx}", group.transform,
                    pos + new Vector3(-gateX, 2.2f, 0f),
                    new Vector3(0.55f, 4.4f, 0.55f), Quaternion.identity, mat, null, withCollider: false);
                CreateBox($"{name}_R{idx}", group.transform,
                    pos + new Vector3(gateX, 2.2f, 0f),
                    new Vector3(0.55f, 4.4f, 0.55f), Quaternion.identity, mat, null, withCollider: false);
                idx++;
            }
        }

        private static void CreateFinishArch(Transform parent, Vector3 basePos, float width, float height, Material mat)
        {
            GameObject arch = new GameObject("FinishArch");
            arch.transform.SetParent(parent);
            CreateBox("Post_L", arch.transform, basePos + new Vector3(-width * 0.5f, height * 0.5f, 0f),
                new Vector3(1.6f, height, 1.6f), Quaternion.identity, mat, null, withCollider: false);
            CreateBox("Post_R", arch.transform, basePos + new Vector3(width * 0.5f, height * 0.5f, 0f),
                new Vector3(1.6f, height, 1.6f), Quaternion.identity, mat, null, withCollider: false);
            CreateBox("Crossbar", arch.transform, basePos + new Vector3(0f, height, 0f),
                new Vector3(width + 2f, 2.2f, 2.2f), Quaternion.identity, mat, null, withCollider: false);
        }

        private static GameObject CreateBox(
            string name,
            Transform parent,
            Vector3 position,
            Vector3 scale,
            Quaternion rotation,
            Material mat,
            PhysicsMaterial physMat,
            bool withCollider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = scale;

            Renderer rend = go.GetComponent<Renderer>();
            if (rend != null && mat != null)
            {
                rend.sharedMaterial = mat;
            }

            Collider col = go.GetComponent<Collider>();
            if (!withCollider && col != null)
            {
                Object.DestroyImmediate(col);
            }
            else if (col != null && physMat != null)
            {
                col.sharedMaterial = physMat;
            }

            return go;
        }

        private static GameObject BuildPlayerRig(
            Vector3 position,
            Quaternion rotation,
            Material matBikeFrame,
            Material matBikeTire,
            Material matHoverboard,
            Material matRider,
            PhysicsMaterial zeroFriction)
        {
            GameObject rig = new GameObject("PlayerRig");
            rig.transform.SetPositionAndRotation(position, rotation);

            Rigidbody rb = rig.AddComponent<Rigidbody>();
            rb.mass = 75f;
            rb.linearDamping = 0.14f;
            rb.angularDamping = 1.8f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.centerOfMass = new Vector3(0f, 0.55f, 0f);

            // Body protective capsule (above suspension ray contact height)
            GameObject bodyColGo = new GameObject("BodyCollider");
            bodyColGo.transform.SetParent(rig.transform, false);
            CapsuleCollider bodyCol = bodyColGo.AddComponent<CapsuleCollider>();
            bodyCol.center = new Vector3(0f, 0.90f, 0f);
            bodyCol.radius = 0.42f;
            bodyCol.height = 1.35f;
            bodyCol.direction = 2; // Z-axis
            bodyCol.sharedMaterial = zeroFriction;

            // --- Bike Visual Assembly ---
            GameObject bikeVisual = new GameObject("BikeVisual");
            bikeVisual.transform.SetParent(rig.transform, false);

            GameObject frontWheel = CreatePrimitiveNoCollider("FrontWheel", PrimitiveType.Cylinder,
                bikeVisual.transform, new Vector3(0f, 0.35f, 0.80f), Quaternion.Euler(0f, 0f, 90f),
                new Vector3(0.70f, 0.08f, 0.70f), matBikeTire);
            GameObject rearWheel = CreatePrimitiveNoCollider("RearWheel", PrimitiveType.Cylinder,
                bikeVisual.transform, new Vector3(0f, 0.35f, -0.80f), Quaternion.Euler(0f, 0f, 90f),
                new Vector3(0.70f, 0.08f, 0.70f), matBikeTire);

            // Frame tubes
            CreatePrimitiveNoCollider("TopTube", PrimitiveType.Cube, bikeVisual.transform,
                new Vector3(0f, 0.86f, 0.05f), Quaternion.Euler(-8f, 0f, 0f),
                new Vector3(0.10f, 0.10f, 1.05f), matBikeFrame);
            CreatePrimitiveNoCollider("DownTube", PrimitiveType.Cube, bikeVisual.transform,
                new Vector3(0f, 0.62f, 0.20f), Quaternion.Euler(36f, 0f, 0f),
                new Vector3(0.11f, 0.10f, 1.05f), matBikeFrame);
            CreatePrimitiveNoCollider("RearStay", PrimitiveType.Cube, bikeVisual.transform,
                new Vector3(0f, 0.56f, -0.45f), Quaternion.Euler(-22f, 0f, 0f),
                new Vector3(0.18f, 0.09f, 0.82f), matBikeFrame);

            // Handlebar pivot & fork
            GameObject barPivot = new GameObject("HandlebarPivot");
            barPivot.transform.SetParent(bikeVisual.transform, false);
            barPivot.transform.localPosition = new Vector3(0f, 0.92f, 0.55f);
            barPivot.transform.localRotation = Quaternion.Euler(-16f, 0f, 0f);
            CreatePrimitiveNoCollider("Fork", PrimitiveType.Cube, barPivot.transform,
                new Vector3(0f, -0.32f, 0.10f), Quaternion.identity,
                new Vector3(0.22f, 0.66f, 0.08f), matBikeFrame);
            CreatePrimitiveNoCollider("Handlebars", PrimitiveType.Cube, barPivot.transform,
                new Vector3(0f, 0.06f, 0f), Quaternion.identity,
                new Vector3(0.84f, 0.06f, 0.06f), matBikeTire);

            // Rider silhouette (Bike stance)
            CreatePrimitiveNoCollider("BikeRiderTorso", PrimitiveType.Capsule, bikeVisual.transform,
                new Vector3(0f, 1.32f, -0.08f), Quaternion.Euler(28f, 0f, 0f),
                new Vector3(0.42f, 0.36f, 0.32f), matRider);
            CreatePrimitiveNoCollider("BikeRiderHelmet", PrimitiveType.Sphere, bikeVisual.transform,
                new Vector3(0f, 1.72f, 0.16f), Quaternion.identity,
                new Vector3(0.32f, 0.32f, 0.34f), matBikeFrame);

            // --- Hoverboard Visual Assembly ---
            GameObject hoverVisual = new GameObject("HoverboardVisual");
            hoverVisual.transform.SetParent(rig.transform, false);

            GameObject boardDeck = CreatePrimitiveNoCollider("BoardDeck", PrimitiveType.Cube,
                hoverVisual.transform, new Vector3(0f, 0.30f, 0f), Quaternion.identity,
                new Vector3(0.68f, 0.10f, 1.95f), matHoverboard);
            GameObject leftThruster = CreatePrimitiveNoCollider("Thruster_L", PrimitiveType.Cylinder,
                boardDeck.transform, new Vector3(-0.32f, -0.55f, -0.35f), Quaternion.identity,
                new Vector3(0.34f, 0.60f, 0.22f), matHoverboard);
            GameObject rightThruster = CreatePrimitiveNoCollider("Thruster_R", PrimitiveType.Cylinder,
                boardDeck.transform, new Vector3(0.32f, -0.55f, -0.35f), Quaternion.identity,
                new Vector3(0.34f, 0.60f, 0.22f), matHoverboard);

            // Rider silhouette (Surfer stance)
            CreatePrimitiveNoCollider("HoverRiderLegs", PrimitiveType.Cube, hoverVisual.transform,
                new Vector3(0f, 0.72f, 0f), Quaternion.Euler(0f, 25f, 0f),
                new Vector3(0.38f, 0.70f, 0.24f), matRider);
            CreatePrimitiveNoCollider("HoverRiderTorso", PrimitiveType.Capsule, hoverVisual.transform,
                new Vector3(0f, 1.28f, -0.04f), Quaternion.Euler(12f, 25f, 0f),
                new Vector3(0.42f, 0.36f, 0.32f), matRider);
            CreatePrimitiveNoCollider("HoverRiderHelmet", PrimitiveType.Sphere, hoverVisual.transform,
                new Vector3(0f, 1.72f, 0.04f), Quaternion.identity,
                new Vector3(0.32f, 0.32f, 0.34f), matHoverboard);

            hoverVisual.SetActive(false);

            // Gameplay Components
            BikeController bike = rig.AddComponent<BikeController>();
            bike.SetVisualReferences(bikeVisual.transform, barPivot.transform, frontWheel.transform, rearWheel.transform);

            HoverboardController hover = rig.AddComponent<HoverboardController>();
            hover.SetVisualReferences(hoverVisual.transform, leftThruster.transform, rightThruster.transform);
            hover.enabled = false;

            GearSwitcher switcher = rig.AddComponent<GearSwitcher>();
            switcher.Configure(rb, bike, hover, bikeVisual, hoverVisual, null);

            TrickSystem tricks = rig.AddComponent<TrickSystem>();
            tricks.Configure(rb, switcher, null);

            return rig;
        }

        private static GameObject CreatePrimitiveNoCollider(
            string name,
            PrimitiveType type,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }

            Renderer rend = go.GetComponent<Renderer>();
            if (rend != null && mat != null)
            {
                rend.sharedMaterial = mat;
            }

            return go;
        }

        private static ActionCamera BuildActionCamera(Transform target, Rigidbody targetRb, GearSwitcher gearSwitcher)
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = target.position + new Vector3(0f, 3.5f, -8f);
            camGo.transform.LookAt(target.position + new Vector3(0f, 1.2f, 4f));

            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 1200f;
            cam.fieldOfView = 62f;

            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            ActionCamera actionCam = camGo.AddComponent<ActionCamera>();
            actionCam.Configure(target, targetRb, gearSwitcher, cam);
            return actionCam;
        }

        private static void BuildEventSystem()
        {
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }

        private static void BuildMobileHud(Rigidbody playerRb, GearSwitcher gearSwitcher, TrickSystem trickSystem)
        {
            Font uiFont = LoadSafeUiFont();

            GameObject canvasGo = new GameObject("MobileHUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            MobileInputManager inputManager = canvasGo.AddComponent<MobileInputManager>();
            GameplayHud hud = canvasGo.AddComponent<GameplayHud>();

            // Left Virtual Joystick
            GameObject joyBg = CreateUiPanel("VirtualJoystick", canvasGo.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(220f, 220f), new Vector2(260f, 260f),
                new Color(0.05f, 0.08f, 0.12f, 0.42f));

            GameObject joyHandle = CreateUiPanel("Handle", joyBg.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(110f, 110f),
                new Color(1f, 1f, 1f, 0.72f));
            joyHandle.GetComponent<Image>().raycastTarget = false;

            VirtualJoystick joystick = joyBg.AddComponent<VirtualJoystick>();
            joystick.Configure(joyBg.GetComponent<RectTransform>(), joyHandle.GetComponent<RectTransform>(), 85f, 0.08f);

            // Right Action Buttons
            MobileActionButton jumpBtn = CreateActionButton(
                "Btn_JumpTrick", "JUMP /\nTRICK\n<size=18>[SPACE]</size>", uiFont, canvasGo.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-200f, 190f),
                new Vector2(210f, 210f), new Color(1.00f, 0.48f, 0.10f, 0.72f));

            MobileActionButton boostBtn = CreateActionButton(
                "Btn_Boost", "BOOST\n<size=18>[SHIFT]</size>", uiFont, canvasGo.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-415f, 165f),
                new Vector2(165f, 165f), new Color(0.10f, 0.80f, 1.00f, 0.72f));

            MobileActionButton switchBtn = CreateActionButton(
                "Btn_SwitchGear", "SWITCH GEAR\n<size=18>[TAB]</size>", uiFont, canvasGo.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-200f, 385f),
                new Vector2(210f, 108f), new Color(0.62f, 0.28f, 0.96f, 0.76f));

            MobileActionButton resetBtn = CreateActionButton(
                "Btn_ResetSummit", "RESET TOP [R]", uiFont, canvasGo.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(130f, -64f),
                new Vector2(210f, 64f), new Color(0.12f, 0.15f, 0.20f, 0.72f), fontSize: 22);

            inputManager.Configure(joystick, jumpBtn, boostBtn, switchBtn, resetBtn);

            // Top-Left Gear Badge
            Text gearText = CreateUiText("GearText", canvasGo.transform, uiFont,
                "GEAR: MOUNTAIN BIKE", 28, TextAnchor.MiddleLeft, new Color(1f, 0.56f, 0.14f, 1f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(260f, -126f), new Vector2(460f, 48f));

            // Top-Right Speedometer
            Text speedText = CreateUiText("SpeedText", canvasGo.transform, uiFont,
                "000 <size=26>KM/H</size>", 52, TextAnchor.MiddleRight, Color.white,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-190f, -72f), new Vector2(320f, 80f));

            // Top-Center Trick & Feedback Banner
            Text trickText = CreateUiText("TrickText", canvasGo.transform, uiFont,
                string.Empty, 32, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.28f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(760f, 52f));

            Text bannerText = CreateUiText("BannerText", canvasGo.transform, uiFont,
                string.Empty, 36, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -135f), new Vector2(920f, 64f));

            // Subtle bottom-center Play Mode hint
            CreateUiText("ControlsHint", canvasGo.transform, uiFont,
                "WASD: Steer / Flip / Spin   |   SPACE: Jump / Trick Tuck   |   SHIFT: Boost   |   TAB: Switch Gear   |   R: Summit",
                20, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.72f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(1100f, 36f));

            hud.Configure(playerRb, gearSwitcher, trickSystem, speedText, gearText, trickText, bannerText);
        }

        private static MobileActionButton CreateActionButton(
            string name,
            string label,
            Font font,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor,
            int fontSize = 26)
        {
            GameObject btnGo = CreateUiPanel(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), anchoredPos, size, bgColor);
            Text labelText = CreateUiText("Label", btnGo.transform, font, label, fontSize, TextAnchor.MiddleCenter, Color.white,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            labelText.raycastTarget = false;
            labelText.supportRichText = true;

            MobileActionButton actionButton = btnGo.AddComponent<MobileActionButton>();
            actionButton.Configure(btnGo.GetComponent<RectTransform>(), btnGo.GetComponent<Image>());
            return actionButton;
        }

        private static GameObject CreateUiPanel(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private static Text CreateUiText(
            string name,
            Transform parent,
            Font font,
            string content,
            int fontSize,
            TextAnchor alignment,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 anchoredPos,
            Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Text txt = go.AddComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = alignment;
            txt.color = color;
            txt.supportRichText = true;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            Shadow shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            shadow.effectDistance = new Vector2(2f, -2f);

            return txt;
        }

        private static Font LoadSafeUiFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont("Arial", 24);
            }
            return font;
        }

        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(scenePath, true)
            };

            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (existing.path != scenePath && File.Exists(existing.path))
                {
                    scenes.Add(existing);
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
