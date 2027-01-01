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

            // Explicitly enforce v0.7.0 / versionCode 8
            PlayerSettings.bundleVersion = "0.7.0";
            PlayerSettings.Android.bundleVersionCode = 8;

            // Wire rigged GLB bike, +Z hoverboard, animated rider_character & environment prefabs
            RidersMobile.EditorTools.GlbRiderSetup.Setup();
            RidersMobile.EditorTools.GlbRiderSetup.BuildEnvironmentPrefabs();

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

            Debug.Log($"[OpenWorldSceneBuilder] Built v0.7.0 MainMenu, OpenWorldCore, and {chunkScenePaths.Count} wide open-world chunk scenes ({buildScenes.Count} scenes total in Build Settings).");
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
                fogEndDistance = 640f,
                fogDensity = biome.fogDensity,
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

                PlaceBiomePropsOnTerrain("UpperProps", root.transform, zStart + 18f, zEnd - 12f, 22f, biome, vfxAssets.contactShadowMat, seedOffset: 10);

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

                PlaceBiomePropsOnTerrain("MidProps", root.transform, ProceduralBiomeTerrain.Cliff1LandZ + 12f, zEnd - 14f, 24f, biome, vfxAssets.contactShadowMat, seedOffset: 40);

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
                PlaceBiomePropsOnTerrain("FlowProps", root.transform, ProceduralBiomeTerrain.Cliff2LandZ + 12f, zEnd - 14f, 24f, biome, vfxAssets.contactShadowMat, seedOffset: 70);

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
            cam.farClipPlane = 1200f;
            cam.fieldOfView = 62f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
            ActionCamera actionCam = camGo.AddComponent<ActionCamera>();
            actionCam.Configure(playerRig.transform, playerRb, gearSwitcher, cam);

            gearSwitcher.Configure(
                playerRb,
                playerRig.GetComponent<BikeController>(),
                playerRig.GetComponent<HoverboardController>(),
                playerRig.transform.Find("BikeVisual")?.gameObject,
                playerRig.transform.Find("HoverboardVisual")?.gameObject,
                actionCam);
            trickSystem.Configure(playerRb, gearSwitcher, actionCam);

            // WorldStreamer & CheckpointSystem
            GameObject systemsGo = new GameObject("WorldSystems");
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

            // Low-consumption infinite world ring buffer beyond z = 780m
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
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/Prefabs/rock_alpine.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/Prefabs/rock_canyon.prefab"));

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

            // Right Ergonomic Circular Thumb Arc (clean mobile labels, zero PC bracket clutter!)
            MobileActionButton jumpBtn = CreateCircleActionButton("Btn_JumpTrick", "JUMP", uiFont,
                hudRoot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-145f, 160f),
                new Vector2(188f, 188f), new Color(1.00f, 0.48f, 0.12f, 0.88f), vfxAssets.circleButtonSprite, 30);
            MobileActionButton boostBtn = CreateCircleActionButton("Btn_Boost", "BOOST", uiFont,
                hudRoot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-335f, 232f),
                new Vector2(142f, 142f), new Color(0.10f, 0.80f, 1.00f, 0.86f), vfxAssets.circleButtonSprite, 23);
            MobileActionButton brakeBtn = CreateCircleActionButton("Btn_Brake", "BRAKE", uiFont,
                hudRoot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-340f, 95f),
                new Vector2(134f, 134f), new Color(0.90f, 0.28f, 0.24f, 0.84f), vfxAssets.circleButtonSprite, 21);
            MobileActionButton switchBtn = CreateActionButton("Btn_SwitchGear", "SWITCH GEAR", uiFont,
                hudRoot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-145f, 326f),
                new Vector2(190f, 74f), new Color(0.62f, 0.28f, 0.96f, 0.90f));
            if (s_BevelButtonSprite != null)
            {
                Image swImg = switchBtn.GetComponent<Image>();
                swImg.sprite = s_BevelButtonSprite;
                swImg.type = Image.Type.Sliced;
            }
            Text swLbl = switchBtn.GetComponentInChildren<Text>();
            if (swLbl != null) swLbl.fontSize = 21;

            inputManager.Configure(joystick, jumpBtn, boostBtn, switchBtn, null, brakeBtn);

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

            // Top-Center: Mode Timer + Live Trick Combo + Fill Bar + Banners
            Text modeTimerText = CreateUiText("ModeTimerText", hudRoot, uiFont, "FREE-ROAM  |  CP 0/8",
                24, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(680f, 36f));
            Text comboText = CreateUiText("ComboText", hudRoot, uiFont, string.Empty,
                32, TextAnchor.MiddleCenter, new Color(1f, 0.90f, 0.22f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(720f, 44f));

            GameObject fillBg = CreateUiPanel("ComboBarBG", hudRoot,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -126f), new Vector2(320f, 10f), new Color(0f, 0f, 0f, 0.35f));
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
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -166f), new Vector2(880f, 44f));
            Text trickText = CreateUiText("TrickAirText", hudRoot, uiFont, string.Empty,
                24, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.28f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -206f), new Vector2(720f, 36f));

            // Top-Right (strictly inset inside SafeAreaRoot so KM/H and SCORE NEVER clip!)
            Text speedText = CreateUiText("SpeedText", hudRoot, uiFont, "000 <size=22>KM/H</size>",
                46, TextAnchor.MiddleRight, Color.white,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-190f, -50f), new Vector2(320f, 60f));
            Text scoreText = CreateUiText("ScoreText", hudRoot, uiFont, "SCORE  0",
                26, TextAnchor.MiddleRight, new Color(0.28f, 1f, 0.56f, 1f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-195f, -96f), new Vector2(330f, 38f));
            Text bestRunText = CreateUiText("BestRunText", hudRoot, uiFont, "BEST: 0  |  MAX: 1x",
                19, TextAnchor.MiddleRight, new Color(0.92f, 0.94f, 0.98f, 0.86f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-210f, -128f), new Vector2(360f, 32f));

            gameplayHud.Configure(playerRb, gearSwitcher, trickSystem, speedText, gearText, trickText, statusBannerText);
            scoreHud.Configure(
                trickSystem, gearSwitcher, checkpointSystem, worldStreamer,
                scoreText, comboText, bestRunText, modeTimerText, mapChunkText, statusBannerText,
                fillImg, peakBtn, menuBtn);

            VisualJuiceSetup.BuildPauseSettingsOverlay(
                hudRoot, uiFont,
                new Vector2(0f, 1f), new Vector2(422f, -46f),
                pauseTimeWhenOpen: true, showMainMenuButton: true);

            // Screen-space Sun Halo & God-Ray Shafts Overlay
            if (vfxAssets.sunHaloSprite != null)
            {
                GameObject haloGo = new GameObject("SunShaftsHaloOverlay");
                haloGo.transform.SetParent(canvasGo.transform, false);
                haloGo.transform.SetAsFirstSibling();
                RectTransform haloRt = haloGo.AddComponent<RectTransform>();
                haloRt.pivot = new Vector2(0.5f, 0.5f);
                haloRt.sizeDelta = new Vector2(820f, 820f);
                Image haloImg = haloGo.AddComponent<Image>();
                haloImg.sprite = vfxAssets.sunHaloSprite;
                haloImg.raycastTarget = false;
                haloImg.color = new Color(1f, 0.96f, 0.85f, 0f);
                SunShaftsController shaftCtrl = canvasGo.AddComponent<SunShaftsController>();
                shaftCtrl.Configure(mainCam, sun, haloRt, haloImg);
            }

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

            // Load GLBs & Hero PBR materials DIRECTLY by path (never rely on palette surviving 14 scene unloads!)
            GameObject directBikeGlb = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/mountain_bike.glb");
            GameObject directHoverGlb = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/Prefabs/hoverboard_oriented.prefab")
                                     ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/hoverboard.glb");
            GameObject directRiderGlb = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/GLB/rider_character.glb");
            Material heroBikeMat = AssetDatabase.LoadAssetAtPath<Material>(RidersMobile.EditorTools.GlbRiderSetup.HeroBikeMatPath);
            Material heroRiderMat = AssetDatabase.LoadAssetAtPath<Material>(RidersMobile.EditorTools.GlbRiderSetup.HeroRiderMatPath);
            RuntimeAnimatorController rCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Game/Models/GLB/RiderAnimator.controller");

            // SOLO CENTER-STAGE Bike + Rider Showroom Rig (zero-twist IK active pedalling!)
            GameObject bikeShowcase = new GameObject("BikeShowcase");
            bikeShowcase.transform.SetParent(turntable.transform, false);
            bikeShowcase.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            bikeShowcase.transform.localRotation = Quaternion.Euler(0f, 142f, 0f);

            if (directBikeGlb != null)
            {
                GameObject customBike = (GameObject)PrefabUtility.InstantiatePrefab(directBikeGlb, bikeShowcase.transform);
                customBike.name = "mountain_bike";
                customBike.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                RidersMobile.EditorTools.GlbRiderSetup.ApplyHeroMaterial(customBike, heroBikeMat);

                Animator bikeRiderAnim = null;
                Transform bikeRiderTf = null;
                if (directRiderGlb != null)
                {
                    GameObject bRider = (GameObject)PrefabUtility.InstantiatePrefab(directRiderGlb, bikeShowcase.transform);
                    bRider.name = "rider_character";
                    bRider.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    RidersMobile.EditorTools.GlbRiderSetup.ApplyHeroMaterial(bRider, heroRiderMat);
                    bikeRiderTf = bRider.transform;
                    bikeRiderAnim = bRider.GetComponentInChildren<Animator>(true);
                    if (bikeRiderAnim != null && rCtrl != null)
                    {
                        bikeRiderAnim.runtimeAnimatorController = rCtrl;
                        bikeRiderAnim.applyRootMotion = false;
                        bikeRiderAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    }
                }

                RiderAnimationDriver bikeDemo = bikeShowcase.AddComponent<RiderAnimationDriver>();
                bikeDemo.Configure(bikeRiderAnim, bikeRiderTf, customBike.transform, null,
                    demoMode: true, showroomGear: GearType.MountainBike, showroomSpeed: 8.0f);
            }

            GameObject bikeFocus = new GameObject("BikeFocusPoint");
            bikeFocus.transform.SetParent(bikeShowcase.transform, false);
            bikeFocus.transform.localPosition = new Vector3(0f, 0.90f, 0f);

            // SOLO CENTER-STAGE Hoverboard + Rider Showroom Rig (starts hidden until toggled)
            GameObject hoverShowcase = new GameObject("HoverShowcase");
            hoverShowcase.transform.SetParent(turntable.transform, false);
            hoverShowcase.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            hoverShowcase.transform.localRotation = Quaternion.Euler(0f, 148f, 0f);

            if (directHoverGlb != null)
            {
                GameObject customHover = (GameObject)PrefabUtility.InstantiatePrefab(directHoverGlb, hoverShowcase.transform);
                customHover.name = "hoverboard";
                customHover.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

                GameObject hGlowGo = new GameObject("HoverGlow");
                hGlowGo.transform.SetParent(hoverShowcase.transform, false);
                hGlowGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                Light hGlow = hGlowGo.AddComponent<Light>();
                hGlow.type = LightType.Point;
                hGlow.color = new Color(0.10f, 0.90f, 1.00f);
                hGlow.intensity = 3.5f;
                hGlow.range = 5.5f;

                Animator hoverRiderAnim = null;
                Transform hoverRiderTf = null;
                if (directRiderGlb != null)
                {
                    GameObject hRider = (GameObject)PrefabUtility.InstantiatePrefab(directRiderGlb, hoverShowcase.transform);
                    hRider.name = "rider_character";
                    hRider.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    RidersMobile.EditorTools.GlbRiderSetup.ApplyHeroMaterial(hRider, heroRiderMat);
                    hoverRiderTf = hRider.transform;
                    hoverRiderAnim = hRider.GetComponentInChildren<Animator>(true);
                    if (hoverRiderAnim != null && rCtrl != null)
                    {
                        hoverRiderAnim.runtimeAnimatorController = rCtrl;
                        hoverRiderAnim.applyRootMotion = false;
                        hoverRiderAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    }
                }

                RiderAnimationDriver hoverDemo = hoverShowcase.AddComponent<RiderAnimationDriver>();
                hoverDemo.Configure(hoverRiderAnim, hoverRiderTf, null, customHover.transform,
                    demoMode: true, showroomGear: GearType.Hoverboard, showroomSpeed: 8.0f);
            }
            hoverShowcase.SetActive(false);

            GameObject hoverFocus = new GameObject("HoverFocusPoint");
            hoverFocus.transform.SetParent(hoverShowcase.transform, false);
            hoverFocus.transform.localPosition = new Vector3(0f, 0.90f, 0f);

            // NO giant ugly grey cubes blocking the panoramic HDRI mountain sky!

            // Close-Up Professional Main Menu Showcase Camera
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = skyAssets.alpineSkybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.50f, 0.72f, 0.94f, 1f);
            cam.fieldOfView = 37f;
            camGo.transform.position = stageRoot.transform.position + new Vector3(0.32f, 2.02f, -2.55f);
            camGo.transform.LookAt(bikeFocus.transform.position);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            GearShowcaseCamera showcaseCam = camGo.AddComponent<GearShowcaseCamera>();
            showcaseCam.Configure(
                cam, turntable.transform, bikeFocus.transform, hoverFocus.transform, keyLight, ring.GetComponent<Renderer>(),
                skyAssets.alpineSkybox, skyAssets.canyonSkybox, skyAssets.pineSkybox);
            showcaseCam.SetShowcaseRigs(bikeShowcase, hoverShowcase);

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
            CreateUiText("Subtitle", panel.transform, uiFont, "OPEN-WORLD DOWNHILL  •  BIKE & HOVERBOARD",
                18, TextAnchor.MiddleLeft, new Color(0.24f, 0.90f, 1f, 1f),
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
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(174f, -406f), new Vector2(276f, 54f),
                new Color(0.14f, 0.80f, 1.00f, 0.95f), 21);
            Button trialBtn = CreateStandardButton("Btn_TimeTrial", "TIME-TRIAL", uiFont, panel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(466f, -406f), new Vector2(276f, 54f),
                new Color(0.10f, 0.14f, 0.22f, 0.85f), 21);

            Text modeDescText = CreateUiText("ModeDesc", panel.transform, uiFont, "",
                17, TextAnchor.MiddleLeft, new Color(0.84f, 0.90f, 0.96f, 0.86f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -456f), new Vector2(-72f, 36f));
            modeDescText.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Starting Gear Showcase Selector
            CreateUiText("LblGear", panel.transform, uiFont, "SHOWCASE GEAR",
                18, TextAnchor.MiddleLeft, new Color(0.85f, 0.90f, 0.98f, 0.82f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -512f), new Vector2(-72f, 26f));

            Button bikeBtn = CreateStandardButton("Btn_BikeGear", "MOUNTAIN BIKE", uiFont, panel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(174f, -558f), new Vector2(276f, 54f),
                new Color(0.62f, 0.30f, 0.98f, 0.95f), 20);
            Button hoverBtn = CreateStandardButton("Btn_HoverboardGear", "HOVERBOARD", uiFont, panel.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(466f, -558f), new Vector2(276f, 54f),
                new Color(0.10f, 0.14f, 0.22f, 0.85f), 20);

            // Best Run Stats Box (cleanly anchored above Drop In, NEVER overlaps Gear buttons!)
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

            // Subtle drag hint on right showcase area
            CreateUiText("DragHint", menuSafe.transform, uiFont, "DRAG TO SPIN SHOWCASE  ↔",
                19, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.82f),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-380f, 44f), new Vector2(460f, 32f));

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

            // Scatter natural open-world glades across the wide 600m mountain expanse (all directions rideable!)
            for (float z = zStart; z < zEnd; z += stepZ)
            {
                float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(biome.mapId, z);
                float[] offsets = { -220f, -155f, -112f, -48f, -26f, 26f, 52f, 118f, 165f, 225f };
                for (int i = 0; i < offsets.Length; i++)
                {
                    if (((seed + i * 7) % 3) == 0) { seed++; continue; } // Natural open meadows & sightlines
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

        private static void PlaceSingleBiomeProp(Transform parent, Vector3 pos, Vector3 normal, BiomePalette biome, Material contactShadowMat, int seed)
        {
            string glbPrefabs = "Assets/_Game/Models/GLB/Prefabs";
            float scaleVar = 0.85f + ((seed * 37) % 41) / 100f; // 0.85 .. 1.25
            Quaternion randYaw = Quaternion.Euler(0f, (seed * 53) % 360, 0f);
            Vector3 embedPos = pos + new Vector3(0f, -0.18f, 0f);

            if (biome.mapId == MapId.PineValley)
            {
                GameObject greenTree = AssetDatabase.LoadAssetAtPath<GameObject>($"{glbPrefabs}/pine_tree_green.prefab");
                GameObject alpineRock = AssetDatabase.LoadAssetAtPath<GameObject>($"{glbPrefabs}/rock_alpine.prefab");
                GameObject chosen = (seed % 4 == 0 && alpineRock != null) ? alpineRock : greenTree;
                if (chosen != null)
                {
                    float targetSize = chosen == alpineRock ? 5.5f * scaleVar : 10.5f * scaleVar;
                    InstantiateScaledProp(chosen, parent, embedPos, randYaw, targetSize, isHeightBased: chosen != alpineRock);
                    float shadowSize = chosen == alpineRock ? 5.8f * scaleVar : 6.4f * scaleVar;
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
                GameObject canyonRock = AssetDatabase.LoadAssetAtPath<GameObject>($"{glbPrefabs}/rock_canyon.prefab");
                if (canyonRock != null)
                {
                    float targetSize = (seed % 2 == 0 ? 8.5f : 5.8f) * scaleVar;
                    InstantiateScaledProp(canyonRock, parent, embedPos, randYaw, targetSize, isHeightBased: false);
                    float shadowSize = targetSize * 1.1f;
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
                GameObject alpineRock = AssetDatabase.LoadAssetAtPath<GameObject>($"{glbPrefabs}/rock_alpine.prefab");
                GameObject chosen = (seed % 3 == 0 && alpineRock != null) ? alpineRock : snowyTree;
                if (chosen != null)
                {
                    float targetSize = chosen == alpineRock ? 6.2f * scaleVar : 10.0f * scaleVar;
                    InstantiateScaledProp(chosen, parent, embedPos, randYaw, targetSize, isHeightBased: chosen != alpineRock);
                    float shadowSize = chosen == alpineRock ? 6.4f * scaleVar : 6.0f * scaleVar;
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
