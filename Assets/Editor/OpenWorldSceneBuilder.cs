using System.Collections.Generic;
using System.IO;
using RidersMobile.CameraFX;
using RidersMobile.Player;
using RidersMobile.Rendering;
using RidersMobile.UI;
using RidersMobile.Vehicles;
using RidersMobile.World;
using UnityEditor;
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
    public static class OpenWorldSceneBuilder
    {
        private const string MaterialsDir = "Assets/_Game/Materials";
        private const string PrefabsDir = "Assets/_Game/Prefabs";
        private const string ScenesDir = "Assets/_Game/Scenes";
        private const string ChunksDir = "Assets/_Game/Scenes/Chunks";
        private const string PlayerPrefabPath = "Assets/_Game/Prefabs/PlayerRig.prefab";
        private const string MainMenuScenePath = "Assets/_Game/Scenes/MainMenu.unity";
        private const string OpenWorldCoreScenePath = "Assets/_Game/Scenes/OpenWorldCore.unity";
        private const string PrototypeScenePath = "Assets/_Game/Scenes/PrototypeMountain.unity";

        private static Sprite s_BevelButtonSprite;

        private struct BiomePalette
        {
            public MapId mapId;
            public string displayName;
            public string prefix;
            public Material terrainMat;
            public Material slopeMat;
            public Material cliffMat;
            public Material bermMat;
            public Material rampMat;
            public Material propAccentMat;
            public Material propTrunkMat;
            public Material skyboxMat;
            public Vector3 sunEulerAngles;
            public Color skyColor;
            public Color fogColor;
            public float fogDensity;
            public Color sunColor;
            public float sunIntensity;
            public Color ambientColor;
            public float pitchBase;
            public float slopeWidth;
        }

        [MenuItem("Tools/Build Multi-Map Open World")]
        public static void BuildMultiMapOpenWorld()
        {
            // Ensure all GLB models are decoded & imported before wiring PlayerRig and scenes
            RidersMobile.EditorTools.GlbRiderSetup.DecodeMissingModelsSync();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // Ensure base PlayerRig prefab, AppIcon, and Android 13 PlayerSettings are built first
            PrototypeSceneBuilder.BuildPrototypeScene();

            // Explicitly enforce v1.1.0 / versionCode 12
            PlayerSettings.bundleVersion = "1.1.0";
            PlayerSettings.Android.bundleVersionCode = 12;

            // Wire rigged GLB bike, +Z hoverboard, animated rider_character & environment prefabs
            RidersMobile.EditorTools.GlbRiderSetup.Setup();
            RidersMobile.EditorTools.GlbRiderSetup.BuildEnvironmentPrefabs();
            RidersMobile.EditorTools.MixamoCharacterIntegrator.IntegrateAll();
            RidersMobile.EditorTools.RealisticVehicleBuilder.BuildAndWireAllVehiclesIntoPlayerRig();
            RidersMobile.EditorTools.DenseFoliageAssetBuilder.EnsureAll();

            if (!Directory.Exists(ChunksDir))
            {
                Directory.CreateDirectory(ChunksDir);
            }

            PhysicsMaterial zeroFriction = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>($"{MaterialsDir}/PM_ZeroFriction.physicMaterial");
            if (zeroFriction == null)
            {
                zeroFriction = new PhysicsMaterial("PM_ZeroFriction")
                {
                    dynamicFriction = 0f,
                    staticFriction = 0f,
                    bounciness = 0f,
                    frictionCombine = PhysicsMaterialCombine.Minimum,
                    bounceCombine = PhysicsMaterialCombine.Minimum
                };
                AssetDatabase.CreateAsset(zeroFriction, $"{MaterialsDir}/PM_ZeroFriction.physicMaterial");
            }

            // Shared emissive checkpoint & vehicle materials
            Material matCheckpoint = CreateOrUpdateLitMaterial("Mat_CheckpointGate", new Color(0.18f, 0.80f, 1.00f), 0.55f, new Color(0.18f, 0.80f, 1.00f) * 1.1f);
            Material matBikeFrame = CreateOrUpdateLitMaterial("Mat_BikeFrame", new Color(0.98f, 0.42f, 0.08f), 0.65f);
            Material matBikeTire = CreateOrUpdateLitMaterial("Mat_BikeTire", new Color(0.11f, 0.12f, 0.14f), 0.20f);
            Material matHoverboard = CreateOrUpdateLitMaterial("Mat_Hoverboard", new Color(0.08f, 0.85f, 1.00f), 0.78f, new Color(0.05f, 0.65f, 0.95f) * 1.4f);
            Material matRider = CreateOrUpdateLitMaterial("Mat_Rider", new Color(0.16f, 0.19f, 0.28f), 0.40f);
            Material matPodium = CreateOrUpdateLitMaterial("Mat_ShowcasePodium", new Color(0.07f, 0.09f, 0.13f), 0.85f);
            Material matPodiumRing = CreateOrUpdateLitMaterial("Mat_ShowcaseRing", new Color(1.00f, 0.45f, 0.10f), 0.80f, new Color(1.00f, 0.45f, 0.10f) * 1.5f);

            // Generate 512x512 procedural PBR maps, BiomeTriplanarLit materials & ContactShadow AO decal
            ProceduralPBRTextureGenerator.GeneratedPBRAssets pbrAssets = ProceduralPBRTextureGenerator.GenerateAll();

            // Generate 1024x512 HDRI panoramic sky EXRs & Skybox/Panoramic materials
            ProceduralHDRISkyGenerator.GeneratedSkyAssets skyAssets = ProceduralHDRISkyGenerator.GenerateAll();

            ProceduralHDRISkyGenerator.BiomeSkyPreset alpineSkyPreset = ProceduralHDRISkyGenerator.GetPreset(MapId.AlpinePeaks);
            ProceduralHDRISkyGenerator.BiomeSkyPreset canyonSkyPreset = ProceduralHDRISkyGenerator.GetPreset(MapId.RedCanyon);
            ProceduralHDRISkyGenerator.BiomeSkyPreset pineSkyPreset = ProceduralHDRISkyGenerator.GetPreset(MapId.PineValley);

            // Build 3 biome palettes
            BiomePalette[] biomes =
            {
                new BiomePalette
                {
                    mapId = MapId.AlpinePeaks,
                    displayName = "ALPINE PEAKS",
                    prefix = "AlpinePeaks",
                    terrainMat = pbrAssets.alpineTerrainMat,
                    slopeMat = CreateOrUpdateLitMaterial("Mat_SnowSlope", new Color(0.95f, 0.98f, 1.00f), 0.65f),
                    cliffMat = CreateOrUpdateLitMaterial("Mat_RockCliff", new Color(0.62f, 0.68f, 0.76f), 0.28f),
                    bermMat = CreateOrUpdateLitMaterial("Mat_SideRail", new Color(0.76f, 0.85f, 0.94f), 0.40f),
                    rampMat = CreateOrUpdateLitMaterial("Mat_JumpRamp", new Color(1.00f, 0.45f, 0.10f), 0.35f),
                    propAccentMat = CreateOrUpdateLitMaterial("Mat_AlpineIce", new Color(0.56f, 0.86f, 1.00f), 0.85f),
                    propTrunkMat = CreateOrUpdateLitMaterial("Mat_SlalomGate", new Color(0.92f, 0.22f, 0.18f), 0.30f),
                    skyboxMat = skyAssets.alpineSkybox,
                    sunEulerAngles = alpineSkyPreset.sunEulerAngles,
                    skyColor = alpineSkyPreset.horizonColor,
                    fogColor = alpineSkyPreset.fogColor,
                    fogDensity = alpineSkyPreset.fogDensity,
                    sunColor = alpineSkyPreset.sunColor,
                    sunIntensity = alpineSkyPreset.sunIntensity,
                    ambientColor = new Color(0.55f, 0.64f, 0.78f, 1f),
                    pitchBase = 26f,
                    slopeWidth = 40f
                },
                new BiomePalette
                {
                    mapId = MapId.RedCanyon,
                    displayName = "RED CANYON",
                    prefix = "RedCanyon",
                    terrainMat = pbrAssets.canyonTerrainMat,
                    slopeMat = CreateOrUpdateLitMaterial("Mat_CanyonSlope", new Color(1.00f, 0.84f, 0.72f), 0.16f),
                    cliffMat = CreateOrUpdateLitMaterial("Mat_CanyonCliff", new Color(0.62f, 0.30f, 0.20f), 0.14f),
                    bermMat = CreateOrUpdateLitMaterial("Mat_CanyonBerm", new Color(0.89f, 0.58f, 0.32f), 0.14f),
                    rampMat = CreateOrUpdateLitMaterial("Mat_CanyonRamp", new Color(1.00f, 0.68f, 0.10f), 0.35f),
                    propAccentMat = CreateOrUpdateLitMaterial("Mat_CanyonSandstone", new Color(0.68f, 0.26f, 0.16f), 0.12f),
                    propTrunkMat = CreateOrUpdateLitMaterial("Mat_CanyonBanner", new Color(0.98f, 0.84f, 0.22f), 0.30f),
                    skyboxMat = skyAssets.canyonSkybox,
                    sunEulerAngles = canyonSkyPreset.sunEulerAngles,
                    skyColor = canyonSkyPreset.horizonColor,
                    fogColor = canyonSkyPreset.fogColor,
                    fogDensity = canyonSkyPreset.fogDensity,
                    sunColor = canyonSkyPreset.sunColor,
                    sunIntensity = canyonSkyPreset.sunIntensity,
                    ambientColor = new Color(0.68f, 0.48f, 0.38f, 1f),
                    pitchBase = 28f,
                    slopeWidth = 44f
                },
                new BiomePalette
                {
                    mapId = MapId.PineValley,
                    displayName = "PINE VALLEY",
                    prefix = "PineValley",
                    terrainMat = pbrAssets.pineTerrainMat,
                    slopeMat = CreateOrUpdateLitMaterial("Mat_PineSlope", new Color(0.58f, 0.84f, 0.52f), 0.16f),
                    cliffMat = CreateOrUpdateLitMaterial("Mat_PineCliff", new Color(0.54f, 0.60f, 0.56f), 0.22f),
                    bermMat = CreateOrUpdateLitMaterial("Mat_PineBerm", new Color(0.32f, 0.42f, 0.26f), 0.14f),
                    rampMat = CreateOrUpdateLitMaterial("Mat_WoodRamp", new Color(0.62f, 0.39f, 0.19f), 0.22f),
                    propAccentMat = CreateOrUpdateLitMaterial("Mat_PineFoliage", new Color(0.11f, 0.30f, 0.18f), 0.15f),
                    propTrunkMat = CreateOrUpdateLitMaterial("Mat_TreeTrunk", new Color(0.29f, 0.20f, 0.13f), 0.10f),
                    skyboxMat = skyAssets.pineSkybox,
                    sunEulerAngles = pineSkyPreset.sunEulerAngles,
                    skyColor = pineSkyPreset.horizonColor,
                    fogColor = pineSkyPreset.fogColor,
                    fogDensity = pineSkyPreset.fogDensity,
                    sunColor = pineSkyPreset.sunColor,
                    sunIntensity = pineSkyPreset.sunIntensity,
                    ambientColor = new Color(0.46f, 0.58f, 0.50f, 1f),
                    pitchBase = 24f,
                    slopeWidth = 46f
                }
            };

            // Re-apply albedo-alpha PBR smoothness + Sobel normal maps to newly touched URP/Lit materials
            pbrAssets = ProceduralPBRTextureGenerator.GenerateAll();

            // Upgrade HDRI skies, 1K PBR terrain sets & 3D nature prefabs with real CC0 1.0 Poly Haven assets
            RidersMobile.EditorTools.CC0OpenAssetsIntegrator.IntegrateAll();

            // Configure mobile VFX, Post-Processing, Motion Blur, Planar/Volumetric mats & URP SSAO/RadialBlur Features
            VisualJuiceSetup.VfxAssets vfxAssets = VisualJuiceSetup.EnsureAllAssets();
            vfxAssets.contactShadowMat = pbrAssets.contactShadowMat;
            s_BevelButtonSprite = vfxAssets.bevelButtonSprite;

            // Upgrade Pine Foliage material to fast backlit URP_FoliageSSS
            Shader foliageSss = Shader.Find("RidersMobile/URP_FoliageSSS");
            if (foliageSss != null && biomes[2].propAccentMat != null)
            {
                biomes[2].propAccentMat.shader = foliageSss;
                if (biomes[2].propAccentMat.HasProperty("_SSSColor"))
                    biomes[2].propAccentMat.SetColor("_SSSColor", new Color(0.478f, 0.839f, 0.271f));
                EditorUtility.SetDirty(biomes[2].propAccentMat);
            }

            VisualJuiceSetup.ApplyNormalAndSheen(biomes[0].bermMat, pbrAssets.snow.normalMap, 0.40f, 0.55f, 0.02f);
            VisualJuiceSetup.ApplyNormalAndSheen(biomes[0].propAccentMat, pbrAssets.iceTrail.normalMap, 0.25f, 0.88f, 0.12f);
            VisualJuiceSetup.ApplyNormalAndSheen(biomes[1].bermMat, pbrAssets.sandstone.normalMap, 0.65f, 0.20f, 0.02f);
            VisualJuiceSetup.ApplyNormalAndSheen(biomes[2].rampMat, vfxAssets.woodNormal, 0.75f, 0.28f, 0.02f);

            List<MapWorldDefinition> mapDefinitions = new List<MapWorldDefinition>();
            List<string> chunkScenePaths = new List<string>();

            foreach (BiomePalette biome in biomes)
            {
                MapWorldDefinition def = BuildBiomeChunks(biome, matCheckpoint, zeroFriction, vfxAssets, chunkScenePaths);
                mapDefinitions.Add(def);
            }

            // Build persistent OpenWorldCore scene
            BuildOpenWorldCoreScene(mapDefinitions, vfxAssets, skyAssets);

            // Build MainMenu scene with 3D Gear Showcase Camera + live HDRI Skybox switching
            BuildMainMenuScene(matBikeFrame, matBikeTire, matHoverboard, matRider, matPodium, matPodiumRing, biomes, vfxAssets, skyAssets);

            // Register all 15 scenes in Build Settings (MainMenu at index 0, OpenWorldCore at index 1)
            List<EditorBuildSettingsScene> buildScenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(MainMenuScenePath, true),
                new EditorBuildSettingsScene(OpenWorldCoreScenePath, true)
            };

            foreach (string chunkPath in chunkScenePaths)
            {
                buildScenes.Add(new EditorBuildSettingsScene(chunkPath, true));
            }

            if (File.Exists(PrototypeScenePath))
            {
                buildScenes.Add(new EditorBuildSettingsScene(PrototypeScenePath, true));
            }

            EditorBuildSettings.scenes = buildScenes.ToArray();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[OpenWorldSceneBuilder] Built v1.1.0 Summit Legends Edition: Fixed Switcher, Pro Carbon DH MTB, Super-High Peaks, Poly Haven 3D World & Mixamo Riders/Spectators ({buildScenes.Count} scenes).");
        }

        private static MapWorldDefinition BuildBiomeChunks(
            BiomePalette biome,
            Material matCheckpoint,
            PhysicsMaterial zeroFriction,
            VisualJuiceSetup.VfxAssets vfxAssets,
            List<string> outChunkPaths)
        {
            MapWorldDefinition def = new MapWorldDefinition
            {
                mapId = biome.mapId,
                displayName = biome.displayName,
                skyBackgroundColor = biome.skyColor,
                skyboxMaterial = biome.skyboxMat,
                fogColor = biome.fogColor,
                fogStartDistance = 160f,
                fogEndDistance = 1200f,
                fogDensity = biome.fogDensity * 0.68f,
                sunEulerAngles = biome.sunEulerAngles,
                sunLightColor = biome.sunColor,
                sunIntensity = biome.sunIntensity,
                ambientLightColor = biome.ambientColor,
                chunks = new List<WorldChunkDescriptor>()
            };

            ProceduralBiomeTerrain.EvaluatePoint(biome.mapId, 0f, -9f, out Vector3 spawnSurf, out _);
            def.peakSpawnPosition = spawnSurf + Vector3.up * 2.35f;
            def.peakSpawnEuler = new Vector3(10f, 0f, 0f);

            // --- Chunk 0: Summit + Upper Carving Corridor + Gates 0 (Start) & 1 ---
            {
                Scene chunkScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                GameObject root = new GameObject($"{biome.prefix}_Chunk0");

                ProceduralBiomeTerrain.GetChunkZRange(0, out float zStart, out float zEnd);
                ProceduralBiomeTerrain.CreateChunkTerrainObject(
                    root.transform, biome.mapId, biome.prefix, 0, biome.terrainMat, zeroFriction);

                PlaceCheckpointOnTerrain(biome.mapId, "Checkpoint_0", root.transform, 6f, 26f, 0, isStart: true, isFinish: false, matCheckpoint);
                PlaceCheckpointOnTerrain(biome.mapId, "Checkpoint_1", root.transform, 128f, 26f, 1, isStart: false, isFinish: false, matCheckpoint);

                PlaceBiomePropsOnTerrain("UpperProps", root.transform, zStart + 14f, zEnd - 10f, 15f, biome, vfxAssets.contactShadowMat, seedOffset: 10);
                RidersMobile.EditorTools.AlpineLandmarkBuilder.BuildSummitLodge(root.transform, biome.mapId);
                PlaceSummitCampfireAndProps(root.transform, biome.mapId, vfxAssets.vfxAdditiveMat);
                RidersMobile.EditorTools.AlpineLandmarkBuilder.BuildRidgeFlareGate(root.transform, biome.mapId, -10.5f, 88f, vfxAssets.vfxAlphaMat);
                if (biome.mapId != MapId.RedCanyon)
                {
                    RidersMobile.EditorTools.AlpineLandmarkBuilder.BuildGondolaLiftLine(root.transform, biome.mapId, zStart, zEnd);
                }

                // Biome hero planar reflection & volumetric light shafts
                if (biome.mapId == MapId.AlpinePeaks)
                {
                    PlacePlanarReflectivePatch("GlacialIceSheet_01", root.transform, biome.mapId, 68f, new Vector2(18f, 26f), vfxAssets.planarIceMat);
                }
                else if (biome.mapId == MapId.PineValley)
                {
                    PlaceVolumetricSunBeams(root.transform, biome, 75f, vfxAssets.volumetricBeamPineMat, count: 2);
                }

                ProceduralBiomeTerrain.EvaluatePoint(biome.mapId, 0f, (zStart + zEnd) * 0.5f, out Vector3 center, out _);
                SaveChunk(chunkScene, biome.prefix, 0, center, 340f, 450f, def, outChunkPaths);
            }

            // --- Chunk 1: Cliff Kicker #1 + Dramatic Drop + Mid Landing Corridor + Gates 2 & 3 ---
            {
                Scene chunkScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                GameObject root = new GameObject($"{biome.prefix}_Chunk1");

                ProceduralBiomeTerrain.GetChunkZRange(1, out float zStart, out float zEnd);
                ProceduralBiomeTerrain.CreateChunkTerrainObject(
                    root.transform, biome.mapId, biome.prefix, 1, biome.terrainMat, zeroFriction);

                Vector3 lipPos = PlaceTerrainKickerRamp(
                    "CliffRamp_01", root.transform, biome,
                    rampStartZ: zStart + 1f, rampEndZ: ProceduralBiomeTerrain.Cliff1LipZ,
                    width: 22f, lipBoost: 1.55f, zeroFriction, vfxAssets.contactShadowMat);

                PlaceBiomePropsOnTerrain("MidProps", root.transform, ProceduralBiomeTerrain.Cliff1LandZ + 10f, zEnd - 10f, 16f, biome, vfxAssets.contactShadowMat, seedOffset: 40);
                PlaceGiantFlankingCliffs(root.transform, biome.mapId, ProceduralBiomeTerrain.Cliff1LipZ + 4f, seed: 1);
                RidersMobile.EditorTools.AlpineLandmarkBuilder.BuildBiomeTowerLandmark(root.transform, biome.mapId);
                RidersMobile.EditorTools.AlpineLandmarkBuilder.BuildRidgeFlareGate(root.transform, biome.mapId, 11.0f, 296f, vfxAssets.vfxAlphaMat);
                if (biome.mapId != MapId.RedCanyon)
                {
                    RidersMobile.EditorTools.AlpineLandmarkBuilder.BuildGondolaLiftLine(root.transform, biome.mapId, zStart, zEnd);
                }

                Material beamMat1 = GetBiomeVolumetricMat(biome.mapId, vfxAssets);
                PlaceVolumetricSunBeams(root.transform, biome, ProceduralBiomeTerrain.Cliff1LipZ + 18f, beamMat1, count: 2);
                if (biome.mapId == MapId.AlpinePeaks)
                {
                    PlacePlanarReflectivePatch("GlacialIceSheet_02", root.transform, biome.mapId, 286f, new Vector2(20f, 28f), vfxAssets.planarIceMat);
                }
                else if (biome.mapId == MapId.PineValley)
                {
                    PlacePlanarReflectivePatch("RainPuddle_01", root.transform, biome.mapId, 272f, new Vector2(14f, 18f), vfxAssets.planarWaterMat);
                }

                PlaceCheckpointOnTerrain(biome.mapId, "Checkpoint_2", root.transform, 250f, 28f, 2, false, false, matCheckpoint);
                PlaceCheckpointOnTerrain(biome.mapId, "Checkpoint_3", root.transform, 338f, 28f, 3, false, false, matCheckpoint);

                ProceduralBiomeTerrain.EvaluatePoint(biome.mapId, 0f, (zStart + zEnd) * 0.5f, out Vector3 center, out _);
                SaveChunk(chunkScene, biome.prefix, 1, center, 340f, 450f, def, outChunkPaths);
            }

            // --- Chunk 2: Mega Kicker #2 + Landmark Arch + High-Speed Flow Corridor + Gates 4 & 5 ---
            {
                Scene chunkScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                GameObject root = new GameObject($"{biome.prefix}_Chunk2");

                ProceduralBiomeTerrain.GetChunkZRange(2, out float zStart, out float zEnd);
                ProceduralBiomeTerrain.CreateChunkTerrainObject(
                    root.transform, biome.mapId, biome.prefix, 2, biome.terrainMat, zeroFriction);

                Vector3 lipPos = PlaceTerrainKickerRamp(
                    "MegaKicker_02", root.transform, biome,
                    rampStartZ: zStart + 1f, rampEndZ: ProceduralBiomeTerrain.Cliff2LipZ,
                    width: 26f, lipBoost: 1.95f, zeroFriction, vfxAssets.contactShadowMat);

                CreateBiomeLandmarkArch(root.transform, lipPos + new Vector3(0f, -6f, 20f), biome);
                PlaceGiantFlankingCliffs(root.transform, biome.mapId, ProceduralBiomeTerrain.Cliff2LipZ + 6f, seed: 2);
                PlaceBiomePropsOnTerrain("FlowProps", root.transform, ProceduralBiomeTerrain.Cliff2LandZ + 12f, zEnd - 14f, 24f, biome, vfxAssets.contactShadowMat, seedOffset: 70);
                RidersMobile.EditorTools.AlpineLandmarkBuilder.BuildRidgeFlareGate(root.transform, biome.mapId, -11.0f, 496f, vfxAssets.vfxAlphaMat);

                Material beamMat2 = GetBiomeVolumetricMat(biome.mapId, vfxAssets);
                PlaceVolumetricSunBeams(root.transform, biome, ProceduralBiomeTerrain.Cliff2LipZ + 20f, beamMat2, count: 3);
                if (biome.mapId == MapId.PineValley)
                {
                    PlacePlanarReflectivePatch("MountainCreek_01", root.transform, biome.mapId, 488f, new Vector2(26f, 16f), vfxAssets.planarWaterMat);
                }
                else if (biome.mapId == MapId.RedCanyon)
                {
                    PlacePlanarReflectivePatch("SlickrockOasis_01", root.transform, biome.mapId, 476f, new Vector2(20f, 24f), vfxAssets.planarSlickrockMat);
                }

                PlaceCheckpointOnTerrain(biome.mapId, "Checkpoint_4", root.transform, 450f, 30f, 4, false, false, matCheckpoint);
                PlaceCheckpointOnTerrain(biome.mapId, "Checkpoint_5", root.transform, 536f, 30f, 5, false, false, matCheckpoint);

                ProceduralBiomeTerrain.EvaluatePoint(biome.mapId, 0f, (zStart + zEnd) * 0.5f, out Vector3 center, out _);
                SaveChunk(chunkScene, biome.prefix, 2, center, 340f, 450f, def, outChunkPaths);
            }

            // --- Chunk 3: Sweeping Runout + Finish Valley Bowl + Gates 6 & 7 (Finish) ---
            {
                Scene chunkScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                GameObject root = new GameObject($"{biome.prefix}_Chunk3");

                ProceduralBiomeTerrain.GetChunkZRange(3, out float zStart, out float zEnd);
                ProceduralBiomeTerrain.CreateChunkTerrainObject(
                    root.transform, biome.mapId, biome.prefix, 3, biome.terrainMat, zeroFriction);

                PlaceCheckpointOnTerrain(biome.mapId, "Checkpoint_6", root.transform, 626f, 32f, 6, false, false, matCheckpoint);
                PlaceCheckpointOnTerrain(biome.mapId, "Checkpoint_7_FINISH", root.transform, 706f, 36f, 7, false, true, matCheckpoint);

                PlaceBiomePropsOnTerrain("ValleyProps", root.transform, zStart + 20f, zEnd - 18f, 28f, biome, vfxAssets.contactShadowMat, seedOffset: 100);
                PlaceFinishArenaBarriers(root.transform, biome.mapId);
                RidersMobile.EditorTools.AlpineLandmarkBuilder.BuildRidgeFlareGate(root.transform, biome.mapId, 10.5f, 658f, vfxAssets.vfxAlphaMat);

                // Finish bowl planar reflective showcase patch
                Material bowlReflMat = biome.mapId == MapId.AlpinePeaks
                    ? vfxAssets.planarIceMat
                    : (biome.mapId == MapId.RedCanyon ? vfxAssets.planarSlickrockMat : vfxAssets.planarWaterMat);
                PlacePlanarReflectivePatch("FinishBowl_ReflectiveSurface", root.transform, biome.mapId, 728f, new Vector2(30f, 32f), bowlReflMat);

                if (biome.mapId == MapId.PineValley)
                {
                    PlaceVolumetricSunBeams(root.transform, biome, 670f, vfxAssets.volumetricBeamPineMat, count: 2);
                }

                ProceduralBiomeTerrain.EvaluatePoint(biome.mapId, 0f, zEnd, out Vector3 bowlEnd, out _);
                GameObject oobGo = new GameObject("OutOfBoundsZone");
                oobGo.transform.SetParent(root.transform);
                oobGo.transform.position = new Vector3(0f, bowlEnd.y - 350f, 380f);
                BoxCollider oobCol = oobGo.AddComponent<BoxCollider>();
                oobCol.isTrigger = true;
                oobCol.size = new Vector3(2400f, 40f, 2400f);
                oobGo.AddComponent<OutOfBoundsZone>();

                ProceduralBiomeTerrain.EvaluatePoint(biome.mapId, 0f, (zStart + zEnd) * 0.5f, out Vector3 center, out _);
                SaveChunk(chunkScene, biome.prefix, 3, center, 360f, 480f, def, outChunkPaths);
            }

            return def;
        }

        private static void PlaceCheckpointOnTerrain(
            MapId biome,
            string name,
            Transform parent,
            float worldZ,
            float width,
            int index,
            bool isStart,
            bool isFinish,
            Material accentMat)
        {
            float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(biome, worldZ);
            ProceduralBiomeTerrain.EvaluatePoint(biome, cx, worldZ, out Vector3 pos, out _);
            ProceduralBiomeTerrain.EvaluatePoint(biome, cx, worldZ + 3f, out Vector3 fwdPos, out _);
            Vector3 slopeFwd = (fwdPos - pos);
            slopeFwd.x = 0f;
            if (slopeFwd.sqrMagnitude < 0.001f) slopeFwd = Vector3.forward;
            Quaternion rot = Quaternion.LookRotation(slopeFwd.normalized, Vector3.up);
            CreateCheckpointGate(name, parent, pos, rot, width, index, isStart, isFinish, accentMat);
        }

        private static Vector3 PlaceTerrainKickerRamp(
            string name,
            Transform parent,
            BiomePalette biome,
            float rampStartZ,
            float rampEndZ,
            float width,
            float lipBoost,
            PhysicsMaterial zeroFriction,
            Material contactShadowMat)
        {
            // Terrain mesh itself forms a 100% continuous snag-free takeoff lip!
            // Place thin flush visual lane strips ONLY (withCollider: false) so bike can NEVER snag an edge.
            ProceduralBiomeTerrain.EvaluatePoint(biome.mapId, 0f, rampStartZ, out Vector3 startPos, out Vector3 startNormal);
            ProceduralBiomeTerrain.EvaluatePoint(biome.mapId, 0f, rampEndZ, out Vector3 endPos, out Vector3 endNormal);
            Vector3 rampVec = endPos - startPos;
            float rampLen = rampVec.magnitude;
            Quaternion rampRot = Quaternion.LookRotation(rampVec.normalized, (startNormal + endNormal).normalized);

            Vector3 stripCenter = (startPos + endPos) * 0.5f + ((startNormal + endNormal).normalized) * 0.03f;
            CreateBox($"{name}_VisualStrip", parent, stripCenter, new Vector3(width * 0.88f, 0.14f, rampLen), rampRot, biome.rampMat, null, withCollider: false);

            // Side guide marker posts for crisp approach readability from afar
            CreateBox($"{name}_GuideL", parent, endPos + new Vector3(-width * 0.50f, 1.4f, -1f), new Vector3(0.45f, 2.8f, 0.45f), Quaternion.identity, biome.rampMat, null, withCollider: false);
            CreateBox($"{name}_GuideR", parent, endPos + new Vector3( width * 0.50f, 1.4f, -1f), new Vector3(0.45f, 2.8f, 0.45f), Quaternion.identity, biome.rampMat, null, withCollider: false);

            if (contactShadowMat != null)
            {
                PlaceContactShadowQuad(parent, (startPos + endPos) * 0.5f, startNormal, new Vector2(width * 1.05f, rampLen * 1.05f), contactShadowMat);
            }

            return endPos;
        }

        private static void SaveChunk(
            Scene chunkScene,
            string prefix,
            int chunkIndex,
            Vector3 boundsCenter,
            float loadRadius,
            float unloadRadius,
            MapWorldDefinition def,
            List<string> outChunkPaths)
        {
            string sceneName = $"{prefix}_Chunk{chunkIndex}";
            string scenePath = $"{ChunksDir}/{sceneName}.unity";
            EditorSceneManager.MarkSceneDirty(chunkScene);
            EditorSceneManager.SaveScene(chunkScene, scenePath);
            outChunkPaths.Add(scenePath);

            def.chunks.Add(new WorldChunkDescriptor
            {
                sceneName = sceneName,
                chunkIndex = chunkIndex,
                boundsCenter = boundsCenter,
                loadRadius = loadRadius,
                unloadRadius = unloadRadius
            });
        }

        private static void BuildOpenWorldCoreScene(
            List<MapWorldDefinition> mapDefinitions,
            VisualJuiceSetup.VfxAssets vfxAssets,
            ProceduralHDRISkyGenerator.GeneratedSkyAssets skyAssets)
        {
            Scene coreScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            ProceduralHDRISkyGenerator.BiomeSkyPreset initialPreset = ProceduralHDRISkyGenerator.GetPreset(MapId.AlpinePeaks);
            if (skyAssets.alpineSkybox != null)
            {
                RenderSettings.skybox = skyAssets.alpineSkybox;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
            RenderSettings.defaultReflectionResolution = 128;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = initialPreset.fogColor;
            RenderSettings.fogDensity = initialPreset.fogDensity;

            // Directional Sun Light
            GameObject sunGo = new GameObject("Directional Light");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = initialPreset.sunColor;
            sun.intensity = initialPreset.sunIntensity;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(initialPreset.sunEulerAngles);
            RenderSettings.sun = sun;

            // PlayerRig Prefab Instance
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            GameObject playerRig = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            ProceduralBiomeTerrain.EvaluatePoint(MapId.AlpinePeaks, 0f, -9f, out Vector3 coreSpawnSurf, out _);
            playerRig.transform.SetPositionAndRotation(coreSpawnSurf + Vector3.up * 2.35f, Quaternion.Euler(10f, 0f, 0f));

            Rigidbody playerRb = playerRig.GetComponent<Rigidbody>();
            GearSwitcher gearSwitcher = playerRig.GetComponent<GearSwitcher>();
            TrickSystem trickSystem = playerRig.GetComponent<TrickSystem>();

            // ActionCamera
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = playerRig.transform.position + new Vector3(0f, 3.5f, -8f);
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = skyAssets.alpineSkybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = initialPreset.horizonColor;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 3800f;
            cam.fieldOfView = 62f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
            ActionCamera actionCam = camGo.AddComponent<ActionCamera>();
            actionCam.Configure(playerRig.transform, playerRb, gearSwitcher, cam);

            gearSwitcher.ConfigureAllVehicles(
                playerRb,
                playerRig.GetComponent<BikeController>(),
                playerRig.GetComponent<HoverboardController>(),
                playerRig.GetComponent<MotoController>(),
                playerRig.GetComponent<AtvController>(),
                playerRig.transform.Find("BikeVisual")?.gameObject,
                playerRig.transform.Find("HoverboardVisual")?.gameObject,
                playerRig.transform.Find("MotoVisual")?.gameObject,
                playerRig.transform.Find("AtvVisual")?.gameObject,
                actionCam);
            RagdollCrashController ragdollCtrl = playerRig.GetComponent<RagdollCrashController>();
            if (ragdollCtrl != null)
            {
                ragdollCtrl.Configure(playerRb, gearSwitcher, playerRig.transform.Find("rider_character"), actionCam);
            }
            trickSystem.Configure(playerRb, gearSwitcher, actionCam);

            // Near-Miss Adrenaline / Flow State 2X + Live Jump Distance Record Tracker
            NearMissFlowController flowCtrl = playerRig.GetComponent<NearMissFlowController>();
            if (flowCtrl == null) flowCtrl = playerRig.AddComponent<NearMissFlowController>();
            flowCtrl.Configure(playerRb, gearSwitcher, trickSystem);

            // Add 3D Spatial Mountain Creek emitter in Pine Valley & Alpine streams
            GameObject creekHost = new GameObject("SpatialAudio_MountainCreek");
            creekHost.transform.SetParent(null);
            creekHost.transform.position = new Vector3(0f, coreSpawnSurf.y - 4f, 488f);
            creekHost.AddComponent<AudioSource>();
            var creekEmitter = creekHost.AddComponent<RidersMobile.Audio.WorldSpatialAudioEmitter>();
            creekEmitter.Configure(RidersMobile.Audio.SpatialEmitterKind.CreekWater, volume: 0.62f, maxDist: 75f, doppler: 0.2f);

            // WorldStreamer & CheckpointSystem
            GameObject systemsGo = new GameObject("WorldSystems");
            // One-shot zero-runtime-cost HDR Biome Reflection Probe (renders ONLY on load / biome switch!)
            GameObject rpGo = new GameObject("BiomeReflectionProbe");
            rpGo.transform.position = coreSpawnSurf + Vector3.up * 6f;
            ReflectionProbe rp = rpGo.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Realtime;
            rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            rp.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            rp.resolution = 128;
            rp.hdr = true;
            rp.shadowDistance = 0f;
            rp.size = new Vector3(2800f, 1800f, 2800f);

            WorldStreamer streamer = systemsGo.AddComponent<WorldStreamer>();
            streamer.Configure(playerRig.transform, playerRb, gearSwitcher, trickSystem, sun, cam, mapDefinitions);

            CheckpointSystem checkpoints = systemsGo.AddComponent<CheckpointSystem>();
            checkpoints.Configure(streamer, trickSystem, playerRb, totalCheckpoints: 8);

            // EventSystem (New Input System)
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // Visual Juice: Global Post-Processing, Speed Motion Blur, Biome Ambient VFX, Player VFX, Audio, Haptics & Graphics Quality
            VisualJuiceSetup.SetupGlobalPostProcessing(cam, vfxAssets.volumeProfile);
            Volume globalVol = Object.FindFirstObjectByType<Volume>();
            SpeedMotionBlurController blurCtrl = camGo.AddComponent<SpeedMotionBlurController>();
            blurCtrl.Configure(playerRb, trickSystem, globalVol);

            VisualJuiceSetup.SetupPlayerVfxAndAssetSwapper(playerRig, playerRb, gearSwitcher, trickSystem, actionCam, streamer, vfxAssets);
            VisualJuiceSetup.SetupBiomeParticles(cam, streamer, vfxAssets);
            VisualJuiceSetup.AttachAudioAndHaptics(systemsGo, playerRb, gearSwitcher, trickSystem, checkpoints, vfxAssets.ssaoFeatures);

            // Ultra-dense GPU-instanced 360° forests, boulders & tire-reactive wind grass (4 draw calls!)
            RidersMobile.EditorTools.DenseFoliageAssetBuilder.FoliageAssets fa = RidersMobile.EditorTools.DenseFoliageAssetBuilder.EnsureAll();
            DenseWorldFoliageRenderer denseFoliage = systemsGo.AddComponent<DenseWorldFoliageRenderer>();
            denseFoliage.Configure(
                playerRig.transform, streamer,
                fa.pineGreenMesh, fa.pineSnowyMesh, fa.boulderMesh, fa.grassTuftMesh,
                fa.pineGreenMat, fa.pineSnowyMat, fa.boulderMat,
                fa.grassAlpineMat, fa.grassCanyonMat, fa.grassPineMat);

            // Real 3D Sunken Snow/Mud Terrain Deformation, Dynamic Cloud Shadows/Weather & AI Rival Freeriders
            SnowMudDeformationManager deformMgr = systemsGo.AddComponent<SnowMudDeformationManager>();
            deformMgr.Configure(playerRig.transform, gearSwitcher, ragdollCtrl, trickSystem);

            systemsGo.AddComponent<DynamicWeatherController>();

            // Attach Mixamo Rider Character Switcher on PlayerRig
            GameObject[] mixamoCharPrefabs =
            {
                AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.MixamoCharacterIntegrator.PrefabMichelle),
                AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.MixamoCharacterIntegrator.PrefabSoldier),
                AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.MixamoCharacterIntegrator.PrefabXbot)
            };
            RiderCharacterSwitcher riderSwitcher = playerRig.GetComponent<RiderCharacterSwitcher>() ?? playerRig.AddComponent<RiderCharacterSwitcher>();
            Transform defaultRiderTf = playerRig.transform.Find("rider_character");
            riderSwitcher.Configure(defaultRiderTf != null ? defaultRiderTf.gameObject : null, mixamoCharPrefabs, playerRig.GetComponent<RiderAnimationDriver>());

            // Colossal 360° Super-High Mountain Horizon Ring (+550m..+1480m peaks!)
            RidersMobile.EditorTools.SuperHighMountainRangeBuilder.BuildInActiveScene(
                playerRig.transform, streamer,
                AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_Terrain_AlpinePeaks.mat"),
                AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_Terrain_RedCanyon.mat"),
                AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_Terrain_PineValley.mat"));

            AIRivalRidersManager rivalsMgr = systemsGo.AddComponent<AIRivalRidersManager>();
            rivalsMgr.Configure(
                playerRig.transform, streamer,
                AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.RealisticVehicleBuilder.MotoPrefabPath),
                AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.RealisticVehicleBuilder.BikePrefabPath),
                AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.RealisticVehicleBuilder.AtvPrefabPath),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Imported/Hoverboard_Wrapper.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/rider_character.glb"),
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Game/Models/GLB/RiderAnimator.controller"),
                AssetDatabase.LoadAssetAtPath<Material>(RidersMobile.EditorTools.GlbRiderSetup.HeroRiderMatPath));
            rivalsMgr.SetRivalCharacterPrefabs(new[]
            {
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/rider_character.glb"),
                mixamoCharPrefabs[0], mixamoCharPrefabs[1], mixamoCharPrefabs[2]
            });

            // Animated cheering Mixamo Spectators at Summit Lodge, Jump Ridges & Finish Bowl
            SpectatorCrowdManager crowdMgr = systemsGo.AddComponent<SpectatorCrowdManager>();
            crowdMgr.Configure(
                playerRig.transform, streamer, mixamoCharPrefabs,
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(RidersMobile.EditorTools.MixamoCharacterIntegrator.SpectatorControllerPath));

            // Low-consumption 360° omnidirectional infinite mountain ring buffer
            InfiniteMountainStreamer infStreamer = systemsGo.AddComponent<InfiniteMountainStreamer>();
            PhysicsMaterial zeroFrictionMat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>($"{MaterialsDir}/PM_ZeroFriction.physicMaterial");
            infStreamer.Configure(
                playerRig.transform, streamer, trickSystem, zeroFrictionMat,
                AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_Terrain_AlpinePeaks.mat"),
                AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_Terrain_RedCanyon.mat"),
                AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_Terrain_PineValley.mat"),
                AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_JumpRamp.mat"),
                AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_CanyonRamp.mat"),
                AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Mat_WoodRamp.mat"),
                vfxAssets.contactShadowMat,
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/Prefabs/pine_tree_green.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/Prefabs/pine_tree_snowy.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabBoulderAlpine)
                    ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/Prefabs/rock_alpine.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabBoulderCanyon)
                    ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/Prefabs/rock_canyon.prefab"));

            // Mobile HUD Canvas (Controls + Speed + TrickScoreHUD + Sun Shafts + Loading Screen + Settings)
            BuildOpenWorldHud(playerRb, gearSwitcher, trickSystem, checkpoints, streamer, cam, sun, vfxAssets);

            EditorSceneManager.MarkSceneDirty(coreScene);
            EditorSceneManager.SaveScene(coreScene, OpenWorldCoreScenePath);
        }

        private static void BuildOpenWorldHud(
            Rigidbody playerRb,
            GearSwitcher gearSwitcher,
            TrickSystem trickSystem,
            CheckpointSystem checkpointSystem,
            WorldStreamer worldStreamer,
            Camera mainCam,
            Light sun,
            VisualJuiceSetup.VfxAssets vfxAssets)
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
            GameplayHud gameplayHud = canvasGo.AddComponent<GameplayHud>();
            TrickScoreHUD scoreHud = canvasGo.AddComponent<TrickScoreHUD>();

            // Safe Area container protects notches, punch-holes & curved mobile edges
            GameObject safeGo = new GameObject("SafeAreaRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            RectTransform safeRt = safeGo.AddComponent<RectTransform>();
            safeRt.anchorMin = Vector2.zero;
            safeRt.anchorMax = Vector2.one;
            safeRt.offsetMin = Vector2.zero;
            safeRt.offsetMax = Vector2.zero;
            safeGo.AddComponent<SafeAreaFitter>();
            Transform hudRoot = safeGo.transform;

            // Left Circular Analog Joystick
            GameObject joyBg = CreateUiPanel("VirtualJoystick", hudRoot,
                Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f),
                new Vector2(185f, 175f), new Vector2(250f, 250f), new Color(1f, 1f, 1f, 0.85f));
            if (vfxAssets.joystickRingSprite != null) joyBg.GetComponent<Image>().sprite = vfxAssets.joystickRingSprite;
            GameObject joyHandle = CreateUiPanel("Handle", joyBg.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(96f, 96f), new Color(0.95f, 0.98f, 1f, 0.88f));
            if (vfxAssets.circleButtonSprite != null) joyHandle.GetComponent<Image>().sprite = vfxAssets.circleButtonSprite;
            joyHandle.GetComponent<Image>().raycastTarget = false;
            VirtualJoystick joystick = joyBg.AddComponent<VirtualJoystick>();
            joystick.Configure(joyBg.GetComponent<RectTransform>(), joyHandle.GetComponent<RectTransform>(), 80f, 0.08f);

            // Right Ergonomic Circular 4-Button Thumb Arc (clean mobile labels, zero PC clutter!)
            MobileActionButton jumpBtn = CreateCircleActionButton("Btn_JumpTrick", "JUMP", uiFont,
                hudRoot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-142f, 152f),
                new Vector2(182f, 182f), new Color(1.00f, 0.48f, 0.12f, 0.88f), vfxAssets.circleButtonSprite, 29);
            MobileActionButton boostBtn = CreateCircleActionButton("Btn_Boost", "BOOST", uiFont,
                hudRoot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-330f, 224f),
                new Vector2(138f, 138f), new Color(0.10f, 0.80f, 1.00f, 0.86f), vfxAssets.circleButtonSprite, 22);
            MobileActionButton brakeBtn = CreateCircleActionButton("Btn_Brake", "BRAKE", uiFont,
                hudRoot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-336f, 90f),
                new Vector2(130f, 130f), new Color(0.90f, 0.28f, 0.24f, 0.84f), vfxAssets.circleButtonSprite, 20);
            MobileActionButton switchBtn = CreateCircleActionButton("Btn_SwitchGear", "CHANGE", uiFont,
                hudRoot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-142f, 344f),
                new Vector2(142f, 142f), new Color(1f, 1f, 1f, 0.94f),
                vfxAssets.vehicleWheelIconSprite != null ? vfxAssets.vehicleWheelIconSprite : vfxAssets.circleButtonSprite, 17);
            Text swLbl = switchBtn.GetComponentInChildren<Text>();
            if (swLbl != null)
            {
                swLbl.rectTransform.anchoredPosition = new Vector2(0f, -44f);
                swLbl.color = new Color(1f, 1f, 1f, 0.96f);
            }

            inputManager.Configure(joystick, jumpBtn, boostBtn, switchBtn, null, brakeBtn);

            // Slow-Mo Circular Vehicle Selector Wheel (Hold-Drag-Release OR Tap-to-Open!)
            BuildVehicleRadialWheelOverlay(hudRoot, uiFont, gearSwitcher, switchBtn, vfxAssets);

            // Top-Left: Menu + Peak buttons + Map & Gear status
            Button menuBtn = CreateStandardButton("Btn_MainMenu", "MENU", uiFont, hudRoot,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(92f, -46f),
                new Vector2(136f, 54f), new Color(0.10f, 0.14f, 0.22f, 0.86f), 20);
            Button peakBtn = CreateStandardButton("Btn_TeleportPeak", "PEAK RESET", uiFont, hudRoot,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(252f, -46f),
                new Vector2(164f, 54f), new Color(0.12f, 0.56f, 0.92f, 0.90f), 19);

            Text mapChunkText = CreateUiText("MapChunkText", hudRoot, uiFont, "ALPINE PEAKS  |  OPEN WORLD",
                20, TextAnchor.MiddleLeft, new Color(0.86f, 0.94f, 1f, 0.92f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(246f, -96f), new Vector2(440f, 32f));
            Text gearText = CreateUiText("GearText", hudRoot, uiFont, "GEAR: MOUNTAIN BIKE",
                22, TextAnchor.MiddleLeft, new Color(1f, 0.56f, 0.14f, 1f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(246f, -128f), new Vector2(440f, 32f));

            // Top-Center: 360° Horizon Compass Ribbon + Mode/Rank Timer + Live Trick Combo + Fill Bar + Banners
            GameObject compassBg = CreateUiPanel("CompassBarBG", hudRoot,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(468f, 36f), new Color(0.03f, 0.06f, 0.12f, 0.66f));
            compassBg.GetComponent<Image>().raycastTarget = false;
            if (s_BevelButtonSprite != null) { compassBg.GetComponent<Image>().sprite = s_BevelButtonSprite; compassBg.GetComponent<Image>().type = Image.Type.Sliced; }
            Text compassHeading = CreateUiText("CompassHeadingText", compassBg.transform, uiFont, "NW  •  <b>N 000°</b>  •  NE",
                17, TextAnchor.MiddleCenter, new Color(0.92f, 0.96f, 1f, 0.95f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            compassHeading.supportRichText = true;

            GameObject cpPipGo = CreateUiPanel("CompassPip_Checkpoint", compassBg.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -18f), new Vector2(72f, 20f), new Color(0.06f, 0.68f, 0.92f, 0.90f));
            cpPipGo.GetComponent<Image>().raycastTarget = false;
            Text cpPipLbl = CreateUiText("Lbl", cpPipGo.transform, uiFont, "◆ 0m", 13, TextAnchor.MiddleCenter, Color.white,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            GameObject flarePipGo = CreateUiPanel("CompassPip_Flare", compassBg.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -18f), new Vector2(14f, 14f), new Color(1.00f, 0.36f, 0.12f, 0.95f));
            flarePipGo.GetComponent<Image>().raycastTarget = false;

            GameObject rivalPipGo = CreateUiPanel("CompassPip_Rival", compassBg.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -18f), new Vector2(12f, 12f), new Color(1.00f, 0.22f, 0.22f, 0.95f));
            rivalPipGo.GetComponent<Image>().raycastTarget = false;

            CompassBarHUD compassHud = compassBg.AddComponent<CompassBarHUD>();
            compassHud.Configure(mainCam, compassHeading,
                cpPipGo.GetComponent<RectTransform>(), cpPipLbl,
                flarePipGo.GetComponent<RectTransform>(), rivalPipGo.GetComponent<RectTransform>());

            Text modeTimerText = CreateUiText("ModeTimerText", hudRoot, uiFont, "FREE-ROAM  |  CP 0/8",
                22, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(760f, 32f));
            Text comboText = CreateUiText("ComboText", hudRoot, uiFont, string.Empty,
                32, TextAnchor.MiddleCenter, new Color(1f, 0.90f, 0.22f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(720f, 44f));

            GameObject fillBg = CreateUiPanel("ComboBarBG", hudRoot,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -142f), new Vector2(320f, 10f), new Color(0f, 0f, 0f, 0.35f));
            fillBg.GetComponent<Image>().raycastTarget = false;
            GameObject fillGo = CreateUiPanel("ComboBarFill", fillBg.transform,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.18f, 0.94f, 1f, 1f));
            Image fillImg = fillGo.GetComponent<Image>();
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0f;
            fillImg.raycastTarget = false;

            Text statusBannerText = CreateUiText("StatusBannerText", hudRoot, uiFont, string.Empty,
                30, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -178f), new Vector2(880f, 44f));
            Text trickText = CreateUiText("TrickAirText", hudRoot, uiFont, string.Empty,
                24, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.28f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -216f), new Vector2(760f, 36f));

            // Top-Right Flagship 270° Radial Speedometer + Adrenaline Flow Ring + Adjacent Score Pill
            GameObject dialRoot = CreateUiPanel("RadialSpeedoDial", hudRoot,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(-104f, -104f), new Vector2(174f, 174f), new Color(0.03f, 0.06f, 0.12f, 0.68f));
            if (vfxAssets.circleButtonSprite != null) dialRoot.GetComponent<Image>().sprite = vfxAssets.circleButtonSprite;
            dialRoot.GetComponent<Image>().raycastTarget = false;

            // Adrenaline / Flow 2X outer arc
            GameObject adrTrack = CreateUiPanel("AdrenalineArcFill", dialRoot.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(170f, 170f), new Color(0.12f, 0.91f, 1.00f, 0.96f));
            adrTrack.transform.localEulerAngles = new Vector3(0f, 0f, -135f);
            Image adrArcImg = adrTrack.GetComponent<Image>();
            if (vfxAssets.adrenalineRingSprite != null) adrArcImg.sprite = vfxAssets.adrenalineRingSprite;
            adrArcImg.type = Image.Type.Filled;
            adrArcImg.fillMethod = Image.FillMethod.Radial360;
            adrArcImg.fillOrigin = (int)Image.Origin360.Bottom;
            adrArcImg.fillClockwise = true;
            adrArcImg.fillAmount = 0f;
            adrArcImg.raycastTarget = false;

            // Main 270° Speedometer arc
            GameObject spdTrack = CreateUiPanel("SpeedArcFill", dialRoot.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(158f, 158f), new Color(0.92f, 0.96f, 1f, 1f));
            spdTrack.transform.localEulerAngles = new Vector3(0f, 0f, -135f);
            Image spdArcImg = spdTrack.GetComponent<Image>();
            if (vfxAssets.speedoArcSprite != null) spdArcImg.sprite = vfxAssets.speedoArcSprite;
            spdArcImg.type = Image.Type.Filled;
            spdArcImg.fillMethod = Image.FillMethod.Radial360;
            spdArcImg.fillOrigin = (int)Image.Origin360.Bottom;
            spdArcImg.fillClockwise = true;
            spdArcImg.fillAmount = 0.05f;
            spdArcImg.raycastTarget = false;

            Text speedValueDial = CreateUiText("SpeedDialValue", dialRoot.transform, uiFont, "000",
                46, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(126f, 56f));
            CreateUiText("SpeedDialUnit", dialRoot.transform, uiFont, "KM/H",
                14, TextAnchor.MiddleCenter, new Color(0.76f, 0.86f, 0.96f, 0.85f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(96f, 20f));
            Text vehBadge = CreateUiText("VehicleBadge", dialRoot.transform, uiFont, "MOTO 450",
                14, TextAnchor.MiddleCenter, new Color(1.00f, 0.56f, 0.16f, 0.95f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -48f), new Vector2(110f, 20f));
            Text flowBadge = CreateUiText("Flow2XBadge", dialRoot.transform, uiFont, "FLOW 2X!",
                16, TextAnchor.MiddleCenter, new Color(1.00f, 0.86f, 0.18f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -94f), new Vector2(130f, 24f));
            flowBadge.gameObject.SetActive(false);

            SpeedometerArcHUD speedoHud = dialRoot.AddComponent<SpeedometerArcHUD>();
            speedoHud.Configure(playerRb, gearSwitcher, spdArcImg, adrArcImg, speedValueDial, vehBadge, flowBadge);

            // Compact score pill tucked cleanly to the left of the radial dial
            GameObject scorePill = CreateUiPanel("TopRightScorePill", hudRoot,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-202f, -24f), new Vector2(268f, 94f), new Color(0.03f, 0.06f, 0.12f, 0.54f));
            scorePill.GetComponent<Image>().raycastTarget = false;
            if (s_BevelButtonSprite != null) { scorePill.GetComponent<Image>().sprite = s_BevelButtonSprite; scorePill.GetComponent<Image>().type = Image.Type.Sliced; }

            Text speedText = CreateUiText("SpeedText_HiddenLegacy", hudRoot, uiFont, string.Empty,
                1, TextAnchor.MiddleRight, new Color(1f, 1f, 1f, 0f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-999f, 999f), new Vector2(1f, 1f));
            Text scoreText = CreateUiText("ScoreText", scorePill.transform, uiFont, "SCORE  0",
                24, TextAnchor.MiddleRight, new Color(0.28f, 1f, 0.56f, 1f),
                new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(-14f, 0f), new Vector2(-14f, 0f));
            Text bestRunText = CreateUiText("BestRunText", scorePill.transform, uiFont, "BEST: 0  |  MAX: 1x",
                16, TextAnchor.MiddleRight, new Color(0.92f, 0.94f, 0.98f, 0.86f),
                new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(-14f, 0f));

            gameplayHud.Configure(playerRb, gearSwitcher, trickSystem, speedText, gearText, trickText, statusBannerText);
            scoreHud.Configure(
                trickSystem, gearSwitcher, checkpointSystem, worldStreamer,
                scoreText, comboText, bestRunText, modeTimerText, mapChunkText, statusBannerText,
                fillImg, peakBtn, menuBtn);

            VisualJuiceSetup.BuildPauseSettingsOverlay(
                hudRoot, uiFont,
                new Vector2(0f, 1f), new Vector2(422f, -46f),
                pauseTimeWhenOpen: true, showMainMenuButton: true);

            // 1st-Person GoPro Helmet Cam Toggle Button + Visor Frame Overlay
            Button camToggleBtn = CreateStandardButton("Btn_CameraMode", "GOPRO CAM", uiFont, hudRoot,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(582f, -46f),
                new Vector2(146f, 52f), new Color(0.10f, 0.22f, 0.34f, 0.88f), 17);
            ActionCamera actionCamRef = mainCam != null ? mainCam.GetComponent<ActionCamera>() : null;
            if (actionCamRef != null)
            {
                UnityEditor.Events.UnityEventTools.AddPersistentListener(camToggleBtn.onClick, actionCamRef.ToggleCameraMode);
            }

            GameObject goProOverlay = CreateUiPanel("GoProVisorOverlay", canvasGo.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            goProOverlay.GetComponent<Image>().raycastTarget = false;
            goProOverlay.transform.SetAsFirstSibling();
            // Subtle action-cam corner bars + tiny red REC indicator dot
            CreateUiPanel("GoProTopShade", goProOverlay.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 34f), new Color(0f, 0f, 0f, 0.42f)).GetComponent<Image>().raycastTarget = false;
            CreateUiPanel("GoProBotShade", goProOverlay.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 34f), new Color(0f, 0f, 0f, 0.42f)).GetComponent<Image>().raycastTarget = false;
            CreateUiText("GoProTag", goProOverlay.transform, uiFont, "● REC  GOPRO 4K/60",
                16, TextAnchor.MiddleCenter, new Color(1f, 0.26f, 0.22f, 0.90f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -17f), new Vector2(260f, 26f));
            goProOverlay.SetActive(false);
            if (actionCamRef != null) actionCamRef.SetGoProVisorOverlay(goProOverlay);

            // Cinematic Multi-Element Sun Flare & God-Ray Shafts Overlay
            AttachCinemaSunFlareOverlay(canvasGo.transform, mainCam, sun, vfxAssets);

            // Polished Loading Screen covering initial chunk stream on frame 0
            VisualJuiceSetup.BuildLoadingScreenOverlay(canvasGo.transform, uiFont, vfxAssets.bevelButtonSprite, waitOnWorldStart: true);
        }

        private static void BuildMainMenuScene(
            Material matBikeFrame,
            Material matBikeTire,
            Material matHoverboard,
            Material matRider,
            Material matPodium,
            Material matPodiumRing,
            BiomePalette[] biomes,
            VisualJuiceSetup.VfxAssets vfxAssets,
            ProceduralHDRISkyGenerator.GeneratedSkyAssets skyAssets)
        {
            Scene menuScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            ProceduralHDRISkyGenerator.BiomeSkyPreset alpinePreset = ProceduralHDRISkyGenerator.GetPreset(MapId.AlpinePeaks);
            if (skyAssets.alpineSkybox != null)
            {
                RenderSettings.skybox = skyAssets.alpineSkybox;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
            RenderSettings.defaultReflectionResolution = 128;

            // Lighting & Fog
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = alpinePreset.fogColor;
            RenderSettings.fogDensity = 0.0085f;

            GameObject sunGo = new GameObject("ShowcaseKeyLight");
            Light keyLight = sunGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.intensity = alpinePreset.sunIntensity;
            keyLight.color = alpinePreset.sunColor;
            sunGo.transform.rotation = Quaternion.Euler(alpinePreset.sunEulerAngles);
            RenderSettings.sun = keyLight;

            // 3-Point Studio Lighting for Crisp Close-Up Hero Renders
            GameObject rimGo = new GameObject("RimLight");
            Light rimLight = rimGo.AddComponent<Light>();
            rimLight.type = LightType.Point;
            rimLight.intensity = 10f;
            rimLight.range = 14f;
            rimLight.color = new Color(0.28f, 0.82f, 1f, 1f);
            rimGo.transform.position = new Vector3(1.1f, 2.8f, 2.4f);

            GameObject fillGo = new GameObject("StudioFillLight");
            Light fillLight = fillGo.AddComponent<Light>();
            fillLight.type = LightType.Point;
            fillLight.intensity = 5.5f;
            fillLight.range = 12f;
            fillLight.color = new Color(1.0f, 0.94f, 0.86f, 1f);
            fillGo.transform.position = new Vector3(0.4f, 1.8f, -2.6f);

            // Sleek Carbon Studio Podium Stage (NO giant orange top disc!)
            GameObject stageRoot = new GameObject("ShowcaseStage");
            stageRoot.transform.position = new Vector3(1.15f, 0f, 0f);

            GameObject turntable = new GameObject("ShowcaseTurntable");
            turntable.transform.SetParent(stageRoot.transform, false);

            CreatePrimitiveNoCollider("PodiumBase", PrimitiveType.Cylinder, turntable.transform,
                new Vector3(0f, -0.14f, 0f), Quaternion.identity, new Vector3(4.2f, 0.14f, 4.2f), matPodium);
            // Outer thin glowing rim sits slightly BELOW top surface so only the edge ring glows!
            GameObject ring = CreatePrimitiveNoCollider("PodiumAccentRing", PrimitiveType.Cylinder, turntable.transform,
                new Vector3(0f, -0.055f, 0f), Quaternion.identity, new Vector3(4.36f, 0.032f, 4.36f), matPodiumRing);

            // Glossy planar-reflective showroom disc directly on top of carbon podium
            if (vfxAssets.planarShowroomMat != null)
            {
                GameObject reflDisc = GameObject.CreatePrimitive(PrimitiveType.Quad);
                reflDisc.name = "ShowroomReflectiveFloor";
                reflDisc.transform.SetParent(stageRoot.transform, false);
                reflDisc.transform.localPosition = new Vector3(0f, 0.008f, 0f);
                reflDisc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                reflDisc.transform.localScale = new Vector3(6.8f, 6.8f, 1f);
                Collider rc = reflDisc.GetComponent<Collider>();
                if (rc != null) Object.DestroyImmediate(rc);
                Renderer rr = reflDisc.GetComponent<Renderer>();
                rr.sharedMaterial = vfxAssets.planarShowroomMat;
                rr.shadowCastingMode = ShadowCastingMode.Off;
                reflDisc.AddComponent<MobilePlanarReflection>();
            }

            // Soft volumetric overhead showroom spotlight
            VisualJuiceSetup.CreateVolumetricBeamCone(
                stageRoot.transform,
                stageRoot.transform.position + new Vector3(0f, 4.8f, 0f),
                Quaternion.Euler(6f, 0f, 5f),
                new Vector3(3.8f, 5.2f, 3.8f),
                vfxAssets.volumetricBeamAlpineMat);

            // Load GLBs, Vehicle Prefabs & Hero PBR materials DIRECTLY by path
            GameObject directBikePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.RealisticVehicleBuilder.BikePrefabPath);
            GameObject directHoverPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Imported/Hoverboard_Wrapper.prefab")
                                        ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/Prefabs/hoverboard_oriented.prefab");
            GameObject directMotoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.RealisticVehicleBuilder.MotoPrefabPath);
            GameObject directAtvPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.RealisticVehicleBuilder.AtvPrefabPath);
            GameObject directRiderGlb = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/rider_character.glb");
            Material heroRiderMat = AssetDatabase.LoadAssetAtPath<Material>(RidersMobile.EditorTools.GlbRiderSetup.HeroRiderMatPath);
            RuntimeAnimatorController rCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Game/Models/GLB/RiderAnimator.controller");

            // Scenic 3D Super-High Alpine Mountain Vista + Pine Forest framing the panoramic HDRI horizon!
            BuildShowroomMountainVista(biomes[0].terrainMat, vfxAssets.contactShadowMat);

            // One-shot zero-runtime-cost Showroom HDR Reflection Probe for crisp vehicle clear-coat reflections!
            GameObject menuRpGo = new GameObject("BiomeReflectionProbe");
            menuRpGo.transform.position = stageRoot.transform.position + Vector3.up * 1.4f;
            ReflectionProbe menuRp = menuRpGo.AddComponent<ReflectionProbe>();
            menuRp.mode = ReflectionProbeMode.Realtime;
            menuRp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            menuRp.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            menuRp.resolution = 128;
            menuRp.hdr = true;
            menuRp.shadowDistance = 0f;
            menuRp.size = new Vector3(40f, 20f, 40f);

            // 1. SOLO CENTER-STAGE Pro Carbon Downhill MTB + Rider Rig
            GameObject bikeShowcase = BuildShowroomRig(
                "BikeShowcase", turntable.transform, new Vector3(0f, 0.02f, 0f), 142f,
                directBikePrefab, "DownhillMTB_Model", null, directRiderGlb, heroRiderMat, rCtrl,
                GearType.MountainBike, 1f);
            bikeShowcase.SetActive(false);

            GameObject bikeFocus = new GameObject("BikeFocusPoint");
            bikeFocus.transform.SetParent(turntable.transform, false);
            bikeFocus.transform.localPosition = new Vector3(0f, 0.90f, 0f);

            // 2. SOLO CENTER-STAGE High-Poly 12MB Hoverboard + Rider Rig
            GameObject hoverShowcase = BuildShowroomRig(
                "HoverShowcase", turntable.transform, new Vector3(0f, 0.14f, 0f), 148f,
                directHoverPrefab, "hoverboard", null, directRiderGlb, heroRiderMat, rCtrl,
                GearType.Hoverboard, 1.12f);
            if (hoverShowcase != null)
            {
                GameObject hGlowGo = new GameObject("HoverGlow");
                hGlowGo.transform.SetParent(hoverShowcase.transform, false);
                hGlowGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                Light hGlow = hGlowGo.AddComponent<Light>();
                hGlow.type = LightType.Point;
                hGlow.color = new Color(0.10f, 0.90f, 1.00f);
                hGlow.intensity = 4.5f;
                hGlow.range = 6.0f;
            }
            hoverShowcase.SetActive(false);

            GameObject hoverFocus = new GameObject("HoverFocusPoint");
            hoverFocus.transform.SetParent(turntable.transform, false);
            hoverFocus.transform.localPosition = new Vector3(0f, 0.92f, 0f);

            // 3. SOLO CENTER-STAGE 450cc Enduro Dirt Moto + Rider Rig (DEFAULT HERO!)
            GameObject motoShowcase = BuildShowroomRig(
                "MotoShowcase", turntable.transform, new Vector3(0f, 0.02f, 0f), 142f,
                directMotoPrefab, "DirtMoto_Model", null, directRiderGlb, heroRiderMat, rCtrl,
                GearType.DirtMoto, 1f);
            if (motoShowcase != null) motoShowcase.SetActive(true);

            // 4. SOLO CENTER-STAGE 4x4 Quad ATV + Rider Rig
            GameObject atvShowcase = BuildShowroomRig(
                "AtvShowcase", turntable.transform, new Vector3(0f, 0.02f, 0f), 140f,
                directAtvPrefab, "TrailATV_Model", null, directRiderGlb, heroRiderMat, rCtrl,
                GearType.TrailATV, 1f);
            if (atvShowcase != null) atvShowcase.SetActive(false);

            // Close-Up Professional Main Menu Showcase Camera
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = skyAssets.alpineSkybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.50f, 0.72f, 0.94f, 1f);
            cam.fieldOfView = 38f;
            cam.farClipPlane = 3800f;
            camGo.transform.position = stageRoot.transform.position + new Vector3(0.32f, 2.02f, -2.55f);
            camGo.transform.LookAt(bikeFocus.transform.position);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            GearShowcaseCamera showcaseCam = camGo.AddComponent<GearShowcaseCamera>();
            showcaseCam.Configure(
                cam, turntable.transform, bikeFocus.transform, hoverFocus.transform, keyLight, ring.GetComponent<Renderer>(),
                skyAssets.alpineSkybox, skyAssets.canyonSkybox, skyAssets.pineSkybox);
            showcaseCam.SetShowcaseRigs(bikeShowcase, hoverShowcase, motoShowcase, atvShowcase);

            // EventSystem (New Input System)
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // Post-Processing, Ambient Procedural Audio, Haptics & Graphics Quality Manager in Main Menu
            VisualJuiceSetup.SetupGlobalPostProcessing(cam, vfxAssets.volumeProfile);
            GameObject menuServices = new GameObject("MenuServices");
            VisualJuiceSetup.AttachAudioAndHaptics(menuServices, null, null, null, null, vfxAssets.ssaoFeatures);

            // Main Menu UI Canvas
            Font uiFont = LoadSafeUiFont();
            GameObject canvasGo = new GameObject("MainMenu_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            MainMenuController controller = canvasGo.AddComponent<MainMenuController>();

            // Safe Area container protects notch/camera cutouts & keeps menu cleanly spaced
            GameObject menuSafe = new GameObject("SafeAreaRoot");
            menuSafe.transform.SetParent(canvasGo.transform, false);
            RectTransform msRt = menuSafe.AddComponent<RectTransform>();
            msRt.anchorMin = Vector2.zero;
            msRt.anchorMax = Vector2.one;
            msRt.offsetMin = Vector2.zero;
            msRt.offsetMax = Vector2.zero;
            menuSafe.AddComponent<SafeAreaFitter>();

            // Left frosted control panel (compact, ZERO overlapping boxes on any aspect ratio!)
            GameObject panel = CreateUiPanel("MenuPanel", menuSafe.transform,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(28f, 0f), new Vector2(640f, -48f), new Color(0.05f, 0.08f, 0.14f, 0.82f));

            CreateUiText("GameTitle", panel.transform, uiFont, "RIDERS MOBILE",
                52, TextAnchor.MiddleLeft, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -66f), new Vector2(-72f, 64f));
            CreateUiText("Subtitle", panel.transform, uiFont, "EXTREME OPEN-WORLD FREERIDE  •  4 VEHICLES  •  MASS RUSH",
                16, TextAnchor.MiddleLeft, new Color(0.24f, 0.90f, 1f, 1f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -110f), new Vector2(-72f, 28f));

            // Map Selector
            CreateUiText("LblMap", panel.transform, uiFont, "SELECT MOUNTAIN MAP",
                18, TextAnchor.MiddleLeft, new Color(0.85f, 0.90f, 0.98f, 0.82f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -158f), new Vector2(-72f, 26f));

            Button alpineBtn = CreateStandardButton("Btn_AlpinePeaks", "ALPINE PEAKS", uiFont, panel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(126f, -208f), new Vector2(180f, 56f),
                new Color(1.00f, 0.48f, 0.12f, 0.95f), 19);
            Button canyonBtn = CreateStandardButton("Btn_RedCanyon", "RED CANYON", uiFont, panel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(320f, -208f), new Vector2(180f, 56f),
                new Color(0.10f, 0.14f, 0.22f, 0.85f), 19);
            Button pineBtn = CreateStandardButton("Btn_PineValley", "PINE VALLEY", uiFont, panel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(514f, -208f), new Vector2(180f, 56f),
                new Color(0.10f, 0.14f, 0.22f, 0.85f), 19);

            Text mapTitleText = CreateUiText("SelectedMapTitle", panel.transform, uiFont, "ALPINE PEAKS",
                26, TextAnchor.MiddleLeft, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -264f), new Vector2(-72f, 34f));
            Text mapDescText = CreateUiText("SelectedMapDesc", panel.transform, uiFont, "",
                17, TextAnchor.MiddleLeft, new Color(0.84f, 0.90f, 0.96f, 0.86f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -300f), new Vector2(-72f, 38f));
            mapDescText.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Mode Selector
            CreateUiText("LblMode", panel.transform, uiFont, "SELECT GAME MODE",
                18, TextAnchor.MiddleLeft, new Color(0.85f, 0.90f, 0.98f, 0.82f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -358f), new Vector2(-72f, 26f));

            Button freeBtn = CreateStandardButton("Btn_FreeRoam", "FREE-ROAM", uiFont, panel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(126f, -406f), new Vector2(178f, 54f),
                new Color(0.14f, 0.80f, 1.00f, 0.95f), 19);
            Button trialBtn = CreateStandardButton("Btn_TimeTrial", "TIME-TRIAL", uiFont, panel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(320f, -406f), new Vector2(178f, 54f),
                new Color(0.10f, 0.14f, 0.22f, 0.85f), 19);
            Button massRushBtn = CreateStandardButton("Btn_MassRush", "MASS RUSH", uiFont, panel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(514f, -406f), new Vector2(178f, 54f),
                new Color(0.10f, 0.14f, 0.22f, 0.85f), 19);

            Text modeDescText = CreateUiText("ModeDesc", panel.transform, uiFont, "",
                17, TextAnchor.MiddleLeft, new Color(0.84f, 0.90f, 0.96f, 0.86f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -456f), new Vector2(-72f, 36f));
            modeDescText.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Starting Vehicle Selector (2x2 Grid for ALL 4 Realistic Vehicles!)
            CreateUiText("LblGear", panel.transform, uiFont, "SELECT VEHICLE (OR CHANGE IN SLOW-MO)",
                17, TextAnchor.MiddleLeft, new Color(0.85f, 0.90f, 0.98f, 0.82f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -502f), new Vector2(-72f, 26f));

            Button motoBtn = CreateStandardButton("Btn_MotoGear", "ENDURO MOTO", uiFont, panel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(174f, -550f), new Vector2(276f, 52f),
                new Color(1.00f, 0.28f, 0.18f, 0.95f), 19);
            Button atvBtn = CreateStandardButton("Btn_AtvGear", "4x4 QUAD ATV", uiFont, panel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(466f, -550f), new Vector2(276f, 52f),
                new Color(0.10f, 0.14f, 0.22f, 0.85f), 19);
            Button bikeBtn = CreateStandardButton("Btn_BikeGear", "CARBON DH BIKE", uiFont, panel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(174f, -612f), new Vector2(276f, 52f),
                new Color(0.10f, 0.14f, 0.22f, 0.85f), 19);
            Button hoverBtn = CreateStandardButton("Btn_HoverboardGear", "PRO HOVERBOARD", uiFont, panel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(466f, -612f), new Vector2(276f, 52f),
                new Color(0.10f, 0.14f, 0.22f, 0.85f), 19);

            // Best Run Stats Box (cleanly anchored above Drop In, NEVER overlaps Vehicle Grid!)
            GameObject statsBox = CreateUiPanel("BestStatsBox", panel.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 128f), new Vector2(-72f, 76f), new Color(0.02f, 0.04f, 0.08f, 0.65f));
            Text bestStatsText = CreateUiText("BestStatsText", statsBox.transform, uiFont,
                "BEST SCORE: 0  |  MAX COMBO: 1x\nBEST TIME: --:--.--  |  CLEARED RUNS: 0",
                18, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.36f, 1f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Launch Button
            Button playBtn = CreateStandardButton("Btn_DropIn", "DROP IN  ▶", uiFont, panel.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 62f),
                new Vector2(568f, 78f), new Color(0.16f, 0.86f, 0.42f, 0.96f), 32);
            Text playLabel = playBtn.GetComponentInChildren<Text>();

            // Top-Right Career Rank & Active Mountain Contracts Card (below Btn_Settings)
            GameObject careerCard = CreateUiPanel("CareerCard", menuSafe.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-34f, -92f), new Vector2(420f, 178f), new Color(0.04f, 0.07f, 0.13f, 0.78f));
            if (s_BevelButtonSprite != null) { careerCard.GetComponent<Image>().sprite = s_BevelButtonSprite; careerCard.GetComponent<Image>().type = Image.Type.Sliced; }
            Text careerRankText = CreateUiText("CareerRankText", careerCard.transform, uiFont, "LVL 1  —  ROOKIE  (0 XP)",
                18, TextAnchor.MiddleLeft, new Color(1f, 0.88f, 0.24f, 1f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -24f), new Vector2(-36f, 26f));
            GameObject xpBg = CreateUiPanel("CareerXpBG", careerCard.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -46f), new Vector2(-36f, 10f), new Color(0.12f, 0.18f, 0.28f, 1f));
            GameObject xpFillGo = CreateUiPanel("CareerXpFill", xpBg.transform,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.14f, 0.88f, 1f, 1f));
            Image careerXpFill = xpFillGo.GetComponent<Image>();
            careerXpFill.type = Image.Type.Filled;
            careerXpFill.fillMethod = Image.FillMethod.Horizontal;
            careerXpFill.fillAmount = 0.05f;
            CreateUiText("ContractsHeader", careerCard.transform, uiFont, "ACTIVE MOUNTAIN CONTRACTS",
                14, TextAnchor.MiddleLeft, new Color(0.72f, 0.86f, 1f, 0.85f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -72f), new Vector2(-36f, 20f));
            Text contractsText = CreateUiText("ContractsText", careerCard.transform, uiFont,
                "• 5 TREE/RIVAL SKIMS (0/5) +350XP\n• CLEAR A 38m JUMP (0/38m) +400XP\n• HOLD 3s WHEELIE (0/3) +320XP",
                15, TextAnchor.UpperLeft, new Color(0.92f, 0.96f, 1f, 0.92f),
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(18f, -54f), new Vector2(-36f, -108f));
            contractsText.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Rider Character Selector Button (cycles Pro Freerider + 3 Mixamo-rigged characters!)
            Button cycleRiderBtn = CreateStandardButton("Btn_CycleRider", "RIDER: PRO FREERIDER  ⟳", uiFont, menuSafe.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-214f, 370f), new Vector2(360f, 44f),
                new Color(0.08f, 0.14f, 0.24f, 0.88f), 16);
            Text cycleRiderLbl = cycleRiderBtn.GetComponentInChildren<Text>();

            // Bottom-Right 5-Swatch Pro Livery Picker (directly above VehicleSpecCard)
            GameObject liveryCard = CreateUiPanel("LiveryPickerCard", menuSafe.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-34f, 258f), new Vector2(360f, 82f), new Color(0.04f, 0.07f, 0.13f, 0.78f));
            if (s_BevelButtonSprite != null) { liveryCard.GetComponent<Image>().sprite = s_BevelButtonSprite; liveryCard.GetComponent<Image>().type = Image.Type.Sliced; }
            Text liveryNameText = CreateUiText("LiveryNameText", liveryCard.transform, uiFont, "LIVERY: RED BULL CRIMSON",
                14, TextAnchor.MiddleLeft, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -18f), new Vector2(-36f, 20f));
            Button[] swatchBtns = new Button[CareerProgressionManager.Liveries.Length];
            Image[] swatchRings = new Image[CareerProgressionManager.Liveries.Length];
            for (int li = 0; li < CareerProgressionManager.Liveries.Length; li++)
            {
                float sx = 46f + li * 66f;
                GameObject ringGo = CreateUiPanel($"LiveryRing_{li}", liveryCard.transform,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f),
                    new Vector2(sx, 28f), new Vector2(46f, 46f), li == 0 ? new Color(1f, 0.88f, 0.22f, 1f) : new Color(1f, 1f, 1f, 0.35f));
                if (vfxAssets.circleButtonSprite != null) ringGo.GetComponent<Image>().sprite = vfxAssets.circleButtonSprite;
                swatchRings[li] = ringGo.GetComponent<Image>();

                Button swBtn = CreateStandardButton($"Btn_Livery_{li}", li == 0 ? string.Empty : $"L{CareerProgressionManager.Liveries[li].unlockLevel}",
                    uiFont, ringGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(36f, 36f), CareerProgressionManager.Liveries[li].primary, 12);
                if (vfxAssets.circleButtonSprite != null) swBtn.GetComponent<Image>().sprite = vfxAssets.circleButtonSprite;
                swatchBtns[li] = swBtn;
            }

            // Bottom-Right Sleek Animated Vehicle Spec Bars Card
            GameObject specCard = CreateUiPanel("VehicleSpecCard", menuSafe.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-34f, 72f), new Vector2(360f, 178f), new Color(0.04f, 0.07f, 0.13f, 0.78f));
            if (s_BevelButtonSprite != null) { specCard.GetComponent<Image>().sprite = s_BevelButtonSprite; specCard.GetComponent<Image>().type = Image.Type.Sliced; }
            Text specTitle = CreateUiText("SpecVehicleTitle", specCard.transform, uiFont, "ENDURO MOTO",
                20, TextAnchor.MiddleLeft, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -24f), new Vector2(-36f, 28f));
            Image spdFill = CreateSpecBarRow(specCard.transform, uiFont, "SPEED", -58f, new Color(1f, 0.38f, 0.22f));
            Image gripFill = CreateSpecBarRow(specCard.transform, uiFont, "GRIP", -88f, new Color(0.24f, 0.88f, 0.48f));
            Image airFill = CreateSpecBarRow(specCard.transform, uiFont, "AIR", -118f, new Color(0.16f, 0.84f, 1f));
            Image suspFill = CreateSpecBarRow(specCard.transform, uiFont, "SUSP", -148f, new Color(1f, 0.76f, 0.20f));

            // Subtle drag hint beneath spec card
            CreateUiText("DragHint", menuSafe.transform, uiFont, "DRAG TO SPIN SHOWCASE  ↔",
                17, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.80f),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-214f, 40f), new Vector2(360f, 28f));

            controller.Configure(
                alpineBtn, alpineBtn.GetComponent<Image>(),
                canyonBtn, canyonBtn.GetComponent<Image>(),
                pineBtn, pineBtn.GetComponent<Image>(),
                freeBtn, freeBtn.GetComponent<Image>(),
                trialBtn, trialBtn.GetComponent<Image>(),
                bikeBtn, bikeBtn.GetComponent<Image>(),
                hoverBtn, hoverBtn.GetComponent<Image>(),
                playBtn, playLabel,
                mapTitleText, mapDescText, modeDescText, bestStatsText,
                showcaseCam);
            controller.ConfigureExtras(
                motoBtn, motoBtn.GetComponent<Image>(),
                atvBtn, atvBtn.GetComponent<Image>(),
                specTitle, spdFill, gripFill, airFill, suspFill);
            controller.ConfigureShowroomV100(
                massRushBtn, massRushBtn.GetComponent<Image>(),
                careerRankText, careerXpFill, contractsText,
                liveryNameText, swatchBtns, swatchRings);
            controller.ConfigureRiderSelector(cycleRiderBtn, cycleRiderLbl);

            AttachCinemaSunFlareOverlay(canvasGo.transform, cam, keyLight, vfxAssets);

            VisualJuiceSetup.BuildPauseSettingsOverlay(
                menuSafe.transform, uiFont,
                new Vector2(1f, 1f), new Vector2(-102f, -46f),
                pauseTimeWhenOpen: false, showMainMenuButton: false);

            // Async Loading Screen overlay (hidden until DROP IN is tapped)
            VisualJuiceSetup.BuildLoadingScreenOverlay(canvasGo.transform, uiFont, vfxAssets.bevelButtonSprite, waitOnWorldStart: false);

            EditorSceneManager.MarkSceneDirty(menuScene);
            EditorSceneManager.SaveScene(menuScene, MainMenuScenePath);
        }

        private static Material GetBiomeVolumetricMat(MapId mapId, VisualJuiceSetup.VfxAssets assets)
        {
            switch (mapId)
            {
                case MapId.RedCanyon: return assets.volumetricBeamCanyonMat;
                case MapId.PineValley: return assets.volumetricBeamPineMat;
                default: return assets.volumetricBeamAlpineMat;
            }
        }

        private static void PlacePlanarReflectivePatch(
            string name, Transform parent, MapId biome, float worldZ, Vector2 size, Material mat)
        {
            if (mat == null) return;
            float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(biome, worldZ);
            ProceduralBiomeTerrain.EvaluatePoint(biome, cx, worldZ, out Vector3 pos, out Vector3 normal);

            GameObject patch = GameObject.CreatePrimitive(PrimitiveType.Quad);
            patch.name = name;
            patch.transform.SetParent(parent);
            patch.transform.position = pos + normal * 0.14f;
            Vector3 upHint = Mathf.Abs(Vector3.Dot(normal, Vector3.forward)) > 0.9f ? Vector3.right : Vector3.forward;
            // Align quad local +Y to surface normal? Note: Quad local forward is -Z, so rotate X +90 so +Z points down and -Z points UP
            patch.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.right, normal).normalized, normal) * Quaternion.Euler(90f, 0f, 0f);
            patch.transform.localScale = new Vector3(size.x, size.y, 1f);

            Collider col = patch.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);

            Renderer rend = patch.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial = mat;
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }

            patch.AddComponent<MobilePlanarReflection>();
        }

        private static void PlaceVolumetricSunBeams(Transform parent, BiomePalette biome, float centerZ, Material beamMat, int count)
        {
            if (beamMat == null) return;
            Vector3 sunDir = ProceduralHDRISkyGenerator.GetSunDirection(ProceduralHDRISkyGenerator.GetPreset(biome.mapId));
            Quaternion beamRot = Quaternion.FromToRotation(Vector3.up, sunDir);

            for (int i = 0; i < count; i++)
            {
                float z = centerZ + (i - (count - 1) * 0.5f) * 28f;
                float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(biome.mapId, z);
                float sideX = (i % 2 == 0 ? -1f : 1f) * 8f;
                ProceduralBiomeTerrain.EvaluatePoint(biome.mapId, cx + sideX, z, out Vector3 surfPos, out _);
                VisualJuiceSetup.CreateVolumetricBeamCone(
                    parent,
                    surfPos + sunDir * 22f,
                    beamRot,
                    new Vector3(9.5f, 32f, 9.5f),
                    beamMat);
            }
        }

        private static void BuildVehicleRadialWheelOverlay(
            Transform hudRoot, Font uiFont, GearSwitcher gearSwitcher, MobileActionButton trigBtn, VisualJuiceSetup.VfxAssets vfxAssets)
        {
            GameObject root = CreateUiPanel("VehicleRadialWheelModal", hudRoot,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.01f, 0.03f, 0.07f, 0.56f));
            CanvasGroup group = root.AddComponent<CanvasGroup>();

            GameObject dial = CreateUiPanel("RadialDial", root.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(620f, 620f), new Color(1f, 1f, 1f, 0.96f));
            if (vfxAssets.radialWheelRingSprite != null) dial.GetComponent<Image>().sprite = vfxAssets.radialWheelRingSprite;
            dial.GetComponent<Image>().raycastTarget = false;

            Button centerClose = CreateStandardButton("Btn_RadialResume", "RESUME", uiFont, dial.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(180f, 180f),
                new Color(0.06f, 0.11f, 0.19f, 0.92f), 20);
            if (vfxAssets.circleButtonSprite != null) centerClose.GetComponent<Image>().sprite = vfxAssets.circleButtonSprite;

            Text previewLbl = CreateUiText("RadialPreviewLabel", dial.transform, uiFont, "ENDURO MOTO",
                22, TextAnchor.MiddleCenter, new Color(0.28f, 0.92f, 1f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -34f), new Vector2(220f, 32f));

            Button motoBtn = CreateRadialNode("Node_Moto", "MOTO\n450cc", uiFont, dial.transform, new Vector2(0f, 206f), vfxAssets.circleButtonSprite, new Color(1f, 0.28f, 0.18f, 0.95f));
            Button atvBtn = CreateRadialNode("Node_ATV", "4x4\nATV", uiFont, dial.transform, new Vector2(206f, 0f), vfxAssets.circleButtonSprite, new Color(1f, 0.68f, 0.14f, 0.95f));
            Button hoverBtn = CreateRadialNode("Node_Hover", "HOVER\nBOARD", uiFont, dial.transform, new Vector2(0f, -206f), vfxAssets.circleButtonSprite, new Color(0.12f, 0.88f, 1f, 0.95f));
            Button bikeBtn = CreateRadialNode("Node_Bike", "CARBON\nBIKE", uiFont, dial.transform, new Vector2(-206f, 0f), vfxAssets.circleButtonSprite, new Color(0.68f, 0.34f, 1f, 0.95f));

            CreateUiText("RadialHint", root.transform, uiFont, "SLOW-MO 0.10x  •  TAP OR FLICK VEHICLE",
                20, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.86f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -354f), new Vector2(640f, 34f));

            VehicleRadialWheelUI wheelUI = hudRoot.gameObject.AddComponent<VehicleRadialWheelUI>();
            wheelUI.Configure(
                gearSwitcher, root, group, dial.GetComponent<RectTransform>(), previewLbl, trigBtn,
                motoBtn, motoBtn.GetComponent<Image>(),
                atvBtn, atvBtn.GetComponent<Image>(),
                hoverBtn, hoverBtn.GetComponent<Image>(),
                bikeBtn, bikeBtn.GetComponent<Image>(),
                centerClose);
            root.SetActive(false);
        }

        private static Button CreateRadialNode(string name, string label, Font font, Transform parent, Vector2 pos, Sprite circleSprite, Color bgCol)
        {
            Button btn = CreateStandardButton(name, label, font, parent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(154f, 154f), bgCol, 22);
            if (circleSprite != null) btn.GetComponent<Image>().sprite = circleSprite;
            return btn;
        }

        private static void AttachCinemaSunFlareOverlay(Transform canvasTransform, Camera cam, Light sun, VisualJuiceSetup.VfxAssets vfxAssets)
        {
            if (vfxAssets.sunHaloSprite == null) return;
            GameObject haloGo = new GameObject("SunShaftsHaloOverlay");
            haloGo.transform.SetParent(canvasTransform, false);
            haloGo.transform.SetAsFirstSibling();
            RectTransform haloRt = haloGo.AddComponent<RectTransform>();
            haloRt.pivot = new Vector2(0.5f, 0.5f);
            haloRt.sizeDelta = new Vector2(880f, 880f);
            Image haloImg = haloGo.AddComponent<Image>();
            haloImg.sprite = vfxAssets.sunHaloSprite;
            haloImg.raycastTarget = false;
            haloImg.color = new Color(1f, 0.96f, 0.85f, 0f);

            RectTransform streakRt = null;
            Image streakImg = null;
            if (vfxAssets.anamorphicStreakSprite != null)
            {
                GameObject sGo = new GameObject("SunAnamorphicStreak");
                sGo.transform.SetParent(canvasTransform, false);
                sGo.transform.SetAsFirstSibling();
                streakRt = sGo.AddComponent<RectTransform>();
                streakRt.pivot = new Vector2(0.5f, 0.5f);
                streakRt.sizeDelta = new Vector2(1600f, 110f);
                streakImg = sGo.AddComponent<Image>();
                streakImg.sprite = vfxAssets.anamorphicStreakSprite;
                streakImg.raycastTarget = false;
                streakImg.color = new Color(1f, 0.95f, 0.82f, 0f);
            }

            RectTransform[] gRects = new RectTransform[3];
            Image[] gImgs = new Image[3];
            if (vfxAssets.lensBokehSprite != null)
            {
                float[] sizes = { 120f, 190f, 88f };
                for (int i = 0; i < 3; i++)
                {
                    GameObject gGo = new GameObject($"SunBokehGhost_{i}");
                    gGo.transform.SetParent(canvasTransform, false);
                    gGo.transform.SetAsFirstSibling();
                    gRects[i] = gGo.AddComponent<RectTransform>();
                    gRects[i].pivot = new Vector2(0.5f, 0.5f);
                    gRects[i].sizeDelta = new Vector2(sizes[i], sizes[i]);
                    gImgs[i] = gGo.AddComponent<Image>();
                    gImgs[i].sprite = vfxAssets.lensBokehSprite;
                    gImgs[i].raycastTarget = false;
                    gImgs[i].color = new Color(1f, 0.95f, 0.85f, 0f);
                }
            }

            SunShaftsController shaftCtrl = canvasTransform.gameObject.AddComponent<SunShaftsController>();
            shaftCtrl.Configure(cam, sun, haloRt, haloImg, streakRt, streakImg, gRects, gImgs);
        }

        private static GameObject BuildShowroomRig(
            string rigName, Transform parent, Vector3 localPos, float yawDeg,
            GameObject vehiclePrefab, string vehicleName, Material vehicleOverrideMat,
            GameObject riderPrefab, Material riderMat, RuntimeAnimatorController rCtrl,
            GearType gearType, float vehicleScale)
        {
            GameObject rig = new GameObject(rigName);
            rig.transform.SetParent(parent, false);
            rig.transform.localPosition = localPos;
            rig.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            Transform vehTf = null;
            if (vehiclePrefab != null)
            {
                GameObject veh = (GameObject)PrefabUtility.InstantiatePrefab(vehiclePrefab, rig.transform);
                veh.name = vehicleName;
                veh.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                veh.transform.localScale = Vector3.one * vehicleScale;
                if (vehicleOverrideMat != null)
                    RidersMobile.EditorTools.GlbRiderSetup.ApplyHeroMaterial(veh, vehicleOverrideMat);
                vehTf = veh.transform;
            }

            Animator rAnim = null;
            Transform rTf = null;
            if (riderPrefab != null)
            {
                GameObject r = (GameObject)PrefabUtility.InstantiatePrefab(riderPrefab, rig.transform);
                r.name = "rider_character";
                r.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                if (riderMat != null) RidersMobile.EditorTools.GlbRiderSetup.ApplyHeroMaterial(r, riderMat);
                rTf = r.transform;
                rAnim = r.GetComponentInChildren<Animator>(true);
                if (rAnim != null && rCtrl != null)
                {
                    rAnim.runtimeAnimatorController = rCtrl;
                    rAnim.applyRootMotion = false;
                    rAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
            }

            RiderAnimationDriver demo = rig.AddComponent<RiderAnimationDriver>();
            demo.Configure(
                rAnim, rTf,
                gearType == GearType.MountainBike ? vehTf : null,
                gearType == GearType.Hoverboard ? vehTf : null,
                demoMode: true, showroomGear: gearType, showroomSpeed: 8.0f);
            if (gearType == GearType.DirtMoto) demo.SetExtraVehicleRoots(vehTf, null);
            else if (gearType == GearType.TrailATV) demo.SetExtraVehicleRoots(null, vehTf);

            WindClothDriver wind = rig.AddComponent<WindClothDriver>();
            wind.Configure(null, rTf, demoBreeze: true);

            GameObject[] mixamoCharPrefabs =
            {
                AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.MixamoCharacterIntegrator.PrefabMichelle),
                AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.MixamoCharacterIntegrator.PrefabSoldier),
                AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.MixamoCharacterIntegrator.PrefabXbot)
            };
            RiderCharacterSwitcher rsw = rig.AddComponent<RiderCharacterSwitcher>();
            rsw.Configure(rTf != null ? rTf.gameObject : null, mixamoCharPrefabs, demo);
            return rig;
        }

        private static void BuildShowroomMountainVista(Material terrainMat, Material contactShadowMat)
        {
            GameObject vistaRoot = new GameObject("ShowroomMountainVista");
            // Create a sweeping curved alpine ridge ring far behind the turntable (Z=+18..+110m) so sky & sun shine right over peaks!
            const int cols = 48, rows = 16;
            Vector3[] verts = new Vector3[(cols + 1) * (rows + 1)];
            Color[] colors = new Color[(cols + 1) * (rows + 1)];
            int[] tris = new int[cols * rows * 6];
            int idx = 0;
            for (int r = 0; r <= rows; r++)
            {
                float tr = r / (float)rows;
                for (int c = 0; c <= cols; c++)
                {
                    float tc = c / (float)cols;
                    float ang = Mathf.Lerp(-88f, 88f, tc) * Mathf.Deg2Rad;
                    float rad = Mathf.Lerp(18f, 480f, tr);
                    float x = Mathf.Sin(ang) * rad;
                    float z = Mathf.Cos(ang) * rad;
                    float spire = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(ang * 4.5f + 0.4f)), 2.0f) * 140f * tr;
                    float h = -1.6f + tr * tr * 220f + spire + Mathf.PerlinNoise(x * 0.012f + 9f, z * 0.012f + 3f) * (150f * tr);
                    verts[idx] = new Vector3(x, h, z);
                    float rock = Mathf.Clamp01(tr * 0.9f);
                    colors[idx] = new Color(1f - rock * 0.55f, rock * 0.55f, 0f, 0.9f);
                    idx++;
                }
            }
            int t = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int a = r * (cols + 1) + c;
                    int b = a + cols + 1;
                    tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                    tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
                }
            }
            Mesh m = new Mesh { name = "ShowroomVista_Mesh" };
            m.vertices = verts; m.colors = colors; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateBounds();
            string mPath = "Assets/_Game/Models/ProceduralTerrain/ShowroomVista_Mesh.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(mPath);
            if (existing != null) { EditorUtility.CopySerialized(m, existing); Object.DestroyImmediate(m); m = existing; }
            else AssetDatabase.CreateAsset(m, mPath);

            GameObject ringGo = new GameObject("VistaRidgeMesh");
            ringGo.transform.SetParent(vistaRoot.transform, false);
            ringGo.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = ringGo.AddComponent<MeshRenderer>();
            if (terrainMat != null) mr.sharedMaterial = terrainMat;

            // Scatter 16 scenic snowy GLB pines + photogrammetry CC0 boulders flanking the background vista
            GameObject pine = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/Prefabs/pine_tree_snowy.prefab");
            GameObject cc0Rock = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabBoulderAlpine);
            if (pine != null)
            {
                for (int i = 0; i < 16; i++)
                {
                    float ang = Mathf.Lerp(-68f, 68f, i / 15f) * Mathf.Deg2Rad;
                    if (Mathf.Abs(ang) < 0.18f) continue;
                    float rad = 16f + (i % 3) * 8f;
                    float x = Mathf.Sin(ang) * rad;
                    float z = Mathf.Cos(ang) * rad;
                    float y = -0.8f + Mathf.Pow(rad / 128f, 2f) * 16f;
                    GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(pine, vistaRoot.transform);
                    tree.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0f, i * 47f, 0f));
                    tree.transform.localScale = Vector3.one * (1.25f + (i % 4) * 0.25f);
                }
            }
            if (cc0Rock != null)
            {
                for (int i = 0; i < 6; i++)
                {
                    float ang = Mathf.Lerp(-55f, 55f, i / 5f) * Mathf.Deg2Rad;
                    float rad = 13f + (i % 2) * 5f;
                    float x = Mathf.Sin(ang) * rad;
                    float z = Mathf.Cos(ang) * rad;
                    GameObject rock = (GameObject)PrefabUtility.InstantiatePrefab(cc0Rock, vistaRoot.transform);
                    rock.transform.SetPositionAndRotation(new Vector3(x, -0.9f, z), Quaternion.Euler(0f, i * 63f, 0f));
                    rock.transform.localScale = Vector3.one * (2.2f + (i % 3) * 0.6f);
                }
            }
        }

        private static Image CreateSpecBarRow(Transform parent, Font font, string label, float yOffset, Color fillCol)
        {
            CreateUiText("Lbl_" + label, parent, font, label, 15, TextAnchor.MiddleLeft,
                new Color(0.84f, 0.90f, 0.98f, 0.90f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, yOffset), new Vector2(68f, 22f));
            GameObject bg = CreateUiPanel("Bg_" + label, parent,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                new Vector2(86f, yOffset), new Vector2(-108f, 12f), new Color(1f, 1f, 1f, 0.14f));
            bg.GetComponent<Image>().raycastTarget = false;
            GameObject fill = CreateUiPanel("Fill_" + label, bg.transform,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, fillCol);
            Image fi = fill.GetComponent<Image>();
            fi.type = Image.Type.Filled;
            fi.fillMethod = Image.FillMethod.Horizontal;
            fi.fillAmount = 0.8f;
            fi.raycastTarget = false;
            return fi;
        }

        private static void PlaceBiomePropsOnTerrain(
            string groupName,
            Transform parent,
            float zStart,
            float zEnd,
            float stepZ,
            BiomePalette biome,
            Material contactShadowMat,
            int seedOffset)
        {
            GameObject group = new GameObject(groupName);
            group.transform.SetParent(parent);
            int seed = seedOffset;

            // Scatter lush natural open-world glades across the wide 600m mountain expanse
            for (float z = zStart; z < zEnd; z += stepZ)
            {
                float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(biome.mapId, z);
                float[] offsets = { -250f, -210f, -172f, -135f, -98f, -66f, -38f, -24f, 24f, 40f, 70f, 104f, 142f, 180f, 218f, 256f };
                for (int i = 0; i < offsets.Length; i++)
                {
                    if (((seed + i * 7) % 4) == 0) { seed++; continue; } // Natural open meadows & sightlines
                    float jitterX = ((seed * 17) % 21) - 10f;
                    float jitterZ = ((seed * 13) % 15) - 7f;
                    float x = Mathf.Clamp(cx + offsets[i] + jitterX, -ProceduralBiomeTerrain.HalfWidth + 14f, ProceduralBiomeTerrain.HalfWidth - 14f);
                    float pz = z + jitterZ;

                    ProceduralBiomeTerrain.EvaluatePoint(biome.mapId, x, pz, out Vector3 p, out Vector3 n);
                    PlaceSingleBiomeProp(group.transform, p, n, biome, contactShadowMat, seed++);
                }
            }
        }

        private static MobileActionButton CreateCircleActionButton(
            string name, string label, Font font, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size,
            Color bgColor, Sprite circleSprite, int fontSize)
        {
            GameObject btnGo = CreateUiPanel(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), anchoredPos, size, bgColor);
            if (circleSprite != null)
            {
                Image img = btnGo.GetComponent<Image>();
                img.sprite = circleSprite;
                img.type = Image.Type.Simple;
            }
            Text labelText = CreateUiText("Label", btnGo.transform, font, label, fontSize, TextAnchor.MiddleCenter, Color.white,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            labelText.raycastTarget = false;
            MobileActionButton btn = btnGo.AddComponent<MobileActionButton>();
            btn.Configure(btnGo.GetComponent<RectTransform>(), btnGo.GetComponent<Image>());
            return btn;
        }

        private static void PlaceWoodRampDecor(string name, Transform parent, Vector3 startTop, float width, float length, Quaternion rot)
        {
            GameObject rampPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/Prefabs/jump_ramp_wood.prefab");
            if (rampPrefab == null) return;
            Vector3 fwd = rot * Vector3.forward;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(rampPrefab, parent);
            inst.name = name;
            inst.transform.SetPositionAndRotation(startTop + fwd * (length * 0.45f), rot);
            if (TryComputePropBounds(inst, out Bounds b) && b.size.z > 0.05f && b.size.x > 0.05f)
            {
                inst.transform.localScale = new Vector3(width / b.size.x * 0.9f, 1.0f, length / b.size.z * 0.9f);
            }
        }

        private static bool TryComputePropBounds(GameObject root, out Bounds result)
        {
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends == null || rends.Length == 0)
            {
                result = new Bounds(Vector3.zero, Vector3.one);
                return false;
            }
            result = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) result.Encapsulate(rends[i].bounds);
            return true;
        }

        private static void PlaceContactShadowQuad(Transform parent, Vector3 groundPos, Vector3 groundNormal, Vector2 size, Material contactShadowMat)
        {
            if (contactShadowMat == null) return;
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "ContactShadow_AO";
            quad.transform.SetParent(parent);
            quad.transform.position = groundPos + groundNormal * 0.06f;
            Vector3 upHint = Mathf.Abs(Vector3.Dot(groundNormal, Vector3.forward)) > 0.9f ? Vector3.right : Vector3.forward;
            quad.transform.rotation = Quaternion.LookRotation(-groundNormal, upHint);
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);

            Collider col = quad.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);

            Renderer rend = quad.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial = contactShadowMat;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
        }

        private static void PlaceSummitCampfireAndProps(Transform parent, MapId biome, Material fireParticleMat)
        {
            var pitPf = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabStoneFirePit);
            var barrelPf = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabBarrel);
            if (pitPf != null)
            {
                ProceduralBiomeTerrain.EvaluatePoint(biome, -14.5f, 5.2f, out Vector3 gp, out _);
                GameObject pit = InstantiateScaledPropReturn(pitPf, parent, gp, Quaternion.identity, 2.1f, false);
                if (fireParticleMat != null)
                {
                    GameObject fGo = new GameObject("Campfire_Flames");
                    fGo.transform.SetParent(pit.transform, false);
                    fGo.transform.position = gp + Vector3.up * 0.35f;
                    ParticleSystem ps = fGo.AddComponent<ParticleSystem>();
                    var main = ps.main;
                    main.loop = true; main.playOnAwake = true;
                    main.startLifetime = 0.85f; main.startSpeed = 1.9f; main.startSize = 0.55f;
                    main.startColor = new Color(1.0f, 0.48f, 0.12f, 0.85f);
                    main.maxParticles = 24;
                    var em = ps.emission; em.rateOverTime = 16f;
                    var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 18f; sh.radius = 0.32f;
                    var pr = ps.GetComponent<ParticleSystemRenderer>();
                    pr.sharedMaterial = fireParticleMat; pr.shadowCastingMode = ShadowCastingMode.Off;

                    Light fLight = fGo.AddComponent<Light>();
                    fLight.type = LightType.Point; fLight.color = new Color(1f, 0.55f, 0.22f);
                    fLight.intensity = 6.5f; fLight.range = 14f; fLight.shadows = LightShadows.None;

                    fGo.AddComponent<AudioSource>();
                    fGo.AddComponent<RidersMobile.Audio.WorldSpatialAudioEmitter>().Configure(
                        RidersMobile.Audio.SpatialEmitterKind.FlareSizzle, volume: 0.38f, maxDist: 36f, doppler: 0.2f);
                }
            }
            if (barrelPf != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    ProceduralBiomeTerrain.EvaluatePoint(biome, -19.2f + i * 1.1f, 0.5f + (i % 2) * 0.9f, out Vector3 bp, out _);
                    InstantiateScaledProp(barrelPf, parent, bp, Quaternion.Euler(0f, i * 67f, 0f), 1.1f, isHeightBased: true);
                }
            }
        }

        private static void PlaceGiantFlankingCliffs(Transform parent, MapId biome, float worldZ, int seed)
        {
            string pfPath = biome == MapId.RedCanyon
                ? RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabCanyonCliff
                : RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabRockFace;
            GameObject cliffPf = AssetDatabase.LoadAssetAtPath<GameObject>(pfPath);
            if (cliffPf == null) return;

            float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(biome, worldZ);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = cx + side * (58f + (seed % 2) * 14f);
                ProceduralBiomeTerrain.EvaluatePoint(biome, x, worldZ, out Vector3 gp, out _);
                InstantiateScaledProp(cliffPf, parent, gp + Vector3.down * 4f,
                    Quaternion.Euler(0f, side < 0 ? 78f : -82f, 0f), 36f + (seed * 6f), isHeightBased: false);
            }
        }

        private static void PlaceFinishArenaBarriers(Transform parent, MapId biome)
        {
            var barPf = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabRoadBarrier);
            if (barPf == null) return;
            for (float z = 694f; z <= 718f; z += 6f)
            {
                float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(biome, z);
                for (int side = -1; side <= 1; side += 2)
                {
                    ProceduralBiomeTerrain.EvaluatePoint(biome, cx + side * 18.2f, z, out Vector3 gp, out _);
                    InstantiateScaledProp(barPf, parent, gp, Quaternion.Euler(0f, 90f, 0f), 3.6f, isHeightBased: false);
                }
            }
        }

        private static GameObject InstantiateScaledPropReturn(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, float targetSize, bool isHeightBased)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.SetPositionAndRotation(pos, rot);
            if (TryComputePropBounds(inst, out Bounds b))
            {
                float currentDim = isHeightBased ? b.size.y : Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (currentDim > 0.01f) inst.transform.localScale *= (targetSize / currentDim);
                if (TryComputePropBounds(inst, out Bounds scaledB))
                    inst.transform.position += new Vector3(0f, pos.y - scaledB.min.y, 0f);
            }
            return inst;
        }

        private static void PlaceSingleBiomeProp(Transform parent, Vector3 pos, Vector3 normal, BiomePalette biome, Material contactShadowMat, int seed)
        {
            string glbPrefabs = "Assets/_Game/Models/GLB/Prefabs";
            float scaleVar = 0.85f + ((seed * 37) % 41) / 100f; // 0.85 .. 1.25
            Quaternion randYaw = Quaternion.Euler(0f, (seed * 53) % 360, 0f);
            Vector3 embedPos = pos + new Vector3(0f, -0.18f, 0f);

            if (biome.mapId == MapId.PineValley)
            {
                GameObject greenTree = AssetDatabase.LoadAssetAtPath<GameObject>($"{glbPrefabs}/pine_tree_green.prefab");
                GameObject cc0Boulder = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabBoulderAlpine)
                                     ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{glbPrefabs}/rock_alpine.prefab");
                GameObject cc0Stump = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabTreeStump);
                GameObject cc0Trunk = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabDeadTrunk);
                GameObject cc0Fern = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabFern);

                GameObject cc0RockMoss = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabRockMoss);
                GameObject cc0Rock07 = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabRock07);
                GameObject cc0Branches = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabDryBranches);
                GameObject cc0Grass = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabGrassCluster);

                int mod = seed % 11;
                GameObject chosen = (mod == 0 && cc0Boulder != null) ? cc0Boulder
                                  : (mod == 2 && cc0Stump != null) ? cc0Stump
                                  : (mod == 4 && cc0Trunk != null) ? cc0Trunk
                                  : (mod == 6 && cc0Fern != null) ? cc0Fern
                                  : (mod == 7 && cc0RockMoss != null) ? cc0RockMoss
                                  : (mod == 8 && cc0Rock07 != null) ? cc0Rock07
                                  : (mod == 9 && cc0Branches != null) ? cc0Branches
                                  : (mod == 10 && cc0Grass != null) ? cc0Grass
                                  : greenTree;
                if (chosen != null)
                {
                    float targetSize = (chosen == cc0Boulder || chosen == cc0RockMoss || chosen == cc0Rock07) ? 4.8f * scaleVar
                                     : chosen == cc0Stump ? 1.8f * scaleVar
                                     : (chosen == cc0Trunk || chosen == cc0Branches) ? 4.2f * scaleVar
                                     : (chosen == cc0Fern || chosen == cc0Grass) ? 1.7f * scaleVar
                                     : 10.5f * scaleVar;
                    InstantiateScaledProp(chosen, parent, embedPos, randYaw, targetSize, isHeightBased: chosen == greenTree);
                    float shadowSize = (chosen == cc0Fern || chosen == cc0Grass) ? 1.6f * scaleVar : targetSize * 0.85f;
                    PlaceContactShadowQuad(parent, pos, normal, new Vector2(shadowSize, shadowSize), contactShadowMat);
                    return;
                }
                CreateBox("Trunk", parent, pos + new Vector3(0f, 3.2f, 0f), new Vector3(0.95f, 6.4f, 0.95f), Quaternion.identity, biome.propTrunkMat, null, false);
                CreateBox("FoliageBase", parent, pos + new Vector3(0f, 5.8f, 0f), new Vector3(5.6f, 3.6f, 5.6f), Quaternion.Euler(0f, 45f, 0f), biome.propAccentMat, null, false);
                CreateBox("FoliageMid", parent, pos + new Vector3(0f, 8.6f, 0f), new Vector3(4.1f, 3.4f, 4.1f), Quaternion.Euler(0f, 22f, 0f), biome.propAccentMat, null, false);
                CreateBox("FoliageTop", parent, pos + new Vector3(0f, 11.2f, 0f), new Vector3(2.4f, 3.0f, 2.4f), Quaternion.Euler(0f, 60f, 0f), biome.propAccentMat, null, false);
                PlaceContactShadowQuad(parent, pos, normal, new Vector2(6.5f, 6.5f), contactShadowMat);
            }
            else if (biome.mapId == MapId.RedCanyon)
            {
                GameObject cc0CanyonRock = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabBoulderCanyon)
                                        ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{glbPrefabs}/rock_canyon.prefab");
                GameObject cc0Boulder03 = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabBoulderCanyon03);
                GameObject cc0Quiver = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabQuiverTree);
                GameObject cc0Trunk = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabDeadTrunk);
                int cmod = seed % 7;
                GameObject canyonRock = (cmod == 1 && cc0Quiver != null) ? cc0Quiver
                                      : (cmod == 3 && cc0Boulder03 != null) ? cc0Boulder03
                                      : (cmod == 5 && cc0Trunk != null) ? cc0Trunk
                                      : cc0CanyonRock;
                if (canyonRock != null)
                {
                    float targetSize = canyonRock == cc0Quiver ? 7.2f * scaleVar
                                     : (canyonRock == cc0Trunk ? 4.2f : (seed % 2 == 0 ? 7.8f : 5.2f)) * scaleVar;
                    InstantiateScaledProp(canyonRock, parent, embedPos, randYaw, targetSize, isHeightBased: canyonRock == cc0Quiver);
                    float shadowSize = targetSize * 0.95f;
                    PlaceContactShadowQuad(parent, pos, normal, new Vector2(shadowSize, shadowSize), contactShadowMat);
                    return;
                }
                CreateBox("MesaBase", parent, pos + new Vector3(0f, 4.0f, 0f), new Vector3(6.2f, 8.0f, 5.8f), Quaternion.Euler(0f, 15f, 4f), biome.cliffMat, null, false);
                CreateBox("MesaSpire", parent, pos + new Vector3(0f, 9.5f, 0f), new Vector3(4.0f, 11.0f, 4.0f), Quaternion.Euler(0f, 32f, -5f), biome.propAccentMat, null, false);
                CreateBox("CanyonFlag", parent, pos + new Vector3(0f, 15.8f, 0f), new Vector3(0.6f, 3.5f, 2.2f), Quaternion.identity, biome.propTrunkMat, null, false);
                PlaceContactShadowQuad(parent, pos, normal, new Vector2(7.5f, 7.5f), contactShadowMat);
            }
            else
            {
                GameObject snowyTree = AssetDatabase.LoadAssetAtPath<GameObject>($"{glbPrefabs}/pine_tree_snowy.prefab");
                GameObject cc0AlpineRock = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabBoulderAlpine)
                                        ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{glbPrefabs}/rock_alpine.prefab");
                GameObject cc0Rock09 = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabRock09);
                GameObject cc0Stump = AssetDatabase.LoadAssetAtPath<GameObject>(RidersMobile.EditorTools.CC0OpenAssetsIntegrator.PrefabTreeStump);
                GameObject chosen = (seed % 5 == 0 && cc0Rock09 != null) ? cc0Rock09
                                  : (seed % 3 == 0 && cc0AlpineRock != null) ? cc0AlpineRock
                                  : (seed % 7 == 1 && cc0Stump != null) ? cc0Stump
                                  : snowyTree;
                if (chosen != null)
                {
                    float targetSize = chosen == cc0AlpineRock ? 5.8f * scaleVar
                                     : chosen == cc0Stump ? 1.8f * scaleVar
                                     : 10.0f * scaleVar;
                    InstantiateScaledProp(chosen, parent, embedPos, randYaw, targetSize, isHeightBased: chosen == snowyTree);
                    float shadowSize = chosen == cc0Stump ? 2.2f * scaleVar : (chosen == cc0AlpineRock ? 6.0f * scaleVar : 6.0f * scaleVar);
                    PlaceContactShadowQuad(parent, pos, normal, new Vector2(shadowSize, shadowSize), contactShadowMat);
                    return;
                }
                CreateBox("IceBase", parent, pos + new Vector3(0f, 2.8f, 0f), new Vector3(4.4f, 5.6f, 4.0f), Quaternion.Euler(4f, 18f, 6f), biome.cliffMat, null, false);
                CreateBox("IceSpire", parent, pos + new Vector3(0f, 5.6f, 0f), new Vector3(2.4f, 9.8f, 2.4f), Quaternion.Euler(8f, 32f, -6f), biome.propAccentMat, null, false);
                CreateBox("GatePost", parent, pos + new Vector3(0f, 2.4f, 0f), new Vector3(0.6f, 4.8f, 0.6f), Quaternion.identity, biome.propTrunkMat, null, false);
                PlaceContactShadowQuad(parent, pos, normal, new Vector2(5.8f, 5.8f), contactShadowMat);
            }
        }

        private static void InstantiateScaledProp(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, float targetSize, bool isHeightBased)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.SetPositionAndRotation(pos, rot);
            if (TryComputePropBounds(inst, out Bounds b))
            {
                float currentDim = isHeightBased
                    ? b.size.y
                    : Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (currentDim > 0.01f)
                {
                    float s = targetSize / currentDim;
                    inst.transform.localScale *= s;
                }
                if (TryComputePropBounds(inst, out Bounds scaledB))
                {
                    inst.transform.position += new Vector3(0f, pos.y - scaledB.min.y, 0f);
                }
            }
        }

        private static void CreateBiomeLandmarkArch(Transform parent, Vector3 basePos, BiomePalette biome)
        {
            GameObject arch = new GameObject($"{biome.prefix}_LandmarkArch");
            arch.transform.SetParent(parent);
            float span = biome.slopeWidth * 0.95f;
            float height = 24f;
            CreateBox("ArchPillar_L", arch.transform, basePos + new Vector3(-span * 0.5f, height * 0.5f, 0f),
                new Vector3(5.5f, height, 7f), Quaternion.identity, biome.cliffMat, null, false);
            CreateBox("ArchPillar_R", arch.transform, basePos + new Vector3(span * 0.5f, height * 0.5f, 0f),
                new Vector3(5.5f, height, 7f), Quaternion.identity, biome.cliffMat, null, false);
            CreateBox("ArchSpan", arch.transform, basePos + new Vector3(0f, height + 2f, 0f),
                new Vector3(span + 8f, 5.5f, 8f), Quaternion.identity, biome.cliffMat, null, false);
        }

        private static void CreateCheckpointGate(
            string name,
            Transform parent,
            Vector3 bottomCenter,
            Quaternion rotation,
            float width,
            int index,
            bool isStart,
            bool isFinish,
            Material accentMat)
        {
            GameObject gateGo = new GameObject(name);
            gateGo.transform.SetParent(parent);
            gateGo.transform.SetPositionAndRotation(bottomCenter, rotation);

            float height = isFinish ? 14f : 11f;
            GameObject leftPost = CreatePrimitiveNoCollider("Post_L", PrimitiveType.Cube, gateGo.transform,
                new Vector3(-width * 0.5f, height * 0.5f, 0f), Quaternion.identity, new Vector3(1.2f, height, 1.2f), accentMat);
            GameObject rightPost = CreatePrimitiveNoCollider("Post_R", PrimitiveType.Cube, gateGo.transform,
                new Vector3(width * 0.5f, height * 0.5f, 0f), Quaternion.identity, new Vector3(1.2f, height, 1.2f), accentMat);
            GameObject topBar = CreatePrimitiveNoCollider("BannerBar", PrimitiveType.Cube, gateGo.transform,
                new Vector3(0f, height, 0f), Quaternion.identity, new Vector3(width + 1.4f, isFinish ? 2.4f : 1.5f, 1.4f), accentMat);

            BoxCollider trigger = gateGo.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, height * 0.5f, 0f);
            trigger.size = new Vector3(width + 4f, height + 4f, 6f);

            CheckpointGate cp = gateGo.AddComponent<CheckpointGate>();
            cp.Configure(index, isStart, isFinish, new[]
            {
                leftPost.GetComponent<Renderer>(),
                rightPost.GetComponent<Renderer>(),
                topBar.GetComponent<Renderer>()
            });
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
            Vector3 boxCenter = startTopCenter + fwd * (length * 0.5f) - up * (thickness * 0.5f);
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
            Vector3 centerTop = startTopCenter + (slopeRot * Vector3.forward) * (length * 0.5f);
            Vector3 up = slopeRot * Vector3.up;
            float offsetX = width * 0.5f + 1.05f;

            CreateBox($"{name}_L", group.transform, centerTop + new Vector3(-offsetX, 0f, 0f) + up * 1.1f,
                new Vector3(3f, 3.2f, length), slopeRot * Quaternion.Euler(0f, 0f, -22f), mat, physMat);
            CreateBox($"{name}_R", group.transform, centerTop + new Vector3(offsetX, 0f, 0f) + up * 1.1f,
                new Vector3(3f, 3.2f, length), slopeRot * Quaternion.Euler(0f, 0f, 22f), mat, physMat);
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
            if (rend != null && mat != null) rend.sharedMaterial = mat;

            Collider col = go.GetComponent<Collider>();
            if (!withCollider && col != null) Object.DestroyImmediate(col);
            else if (col != null && physMat != null) col.sharedMaterial = physMat;
            return go;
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
            if (col != null) Object.DestroyImmediate(col);

            Renderer rend = go.GetComponent<Renderer>();
            if (rend != null && mat != null) rend.sharedMaterial = mat;
            return go;
        }

        private static Material CreateOrUpdateLitMaterial(
            string name,
            Color baseColor,
            float smoothness,
            Color? emissionColor = null)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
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

        private static MobileActionButton CreateActionButton(
            string name, string label, Font font, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color bgColor)
        {
            GameObject btnGo = CreateUiPanel(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), anchoredPos, size, bgColor);
            Text labelText = CreateUiText("Label", btnGo.transform, font, label, 26, TextAnchor.MiddleCenter, Color.white,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            labelText.raycastTarget = false;
            MobileActionButton btn = btnGo.AddComponent<MobileActionButton>();
            btn.Configure(btnGo.GetComponent<RectTransform>(), btnGo.GetComponent<Image>());
            return btn;
        }

        private static Button CreateStandardButton(
            string name, string label, Font font, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color bgColor, int fontSize)
        {
            GameObject btnGo = CreateUiPanel(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), anchoredPos, size, bgColor);
            if (s_BevelButtonSprite != null)
            {
                Image img = btnGo.GetComponent<Image>();
                img.sprite = s_BevelButtonSprite;
                img.type = Image.Type.Sliced;
            }
            Button btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = btnGo.GetComponent<Image>();
            btnGo.AddComponent<TactileButtonAnimator>();
            Text txt = CreateUiText("Label", btnGo.transform, font, label, fontSize, TextAnchor.MiddleCenter, Color.white,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            txt.raycastTarget = false;
            return btn;
        }

        private static GameObject CreateUiPanel(
            string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 size, Color color)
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
            string name, Transform parent, Font font, string content, int fontSize,
            TextAnchor alignment, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size)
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
            return font != null ? font : Font.CreateDynamicFontFromOSFont("Arial", 24);
        }
    }
}
