using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RidersMobile.EditorTools
{
    /// <summary>
    /// Integrates downloaded CC0 1.0 Public Domain assets from Poly Haven:
    ///   - Real 32-bit photographed 360° HDRI skies (pizzo_pernice, goegap, ahornsteig)
    ///   - Real 1K photogrammetry PBR terrain sets packed to URP Albedo(RGB)+Smoothness(A) & NormalMap
    ///   - Real 1K photogrammetry 3D nature models (boulder_01, namaqualand_boulder_02,
    ///     tree_stump_01, dead_tree_trunk_02, fern_02) into ground-pivoted URP prefabs.
    /// </summary>
    public static class CC0OpenAssetsIntegrator
    {
        public const string HdriDir = "Assets/_Game/Textures/CC0/HDRI";
        public const string TerrainTexDir = "Assets/_Game/Textures/CC0/Terrain";
        public const string ModelsDir = "Assets/_Game/Models/CC0";
        public const string MaterialsOutDir = "Assets/_Game/Materials/CC0";
        public const string PrefabsOutDir = "Assets/_Game/Prefabs/CC0";

        public const string PrefabBoulderAlpine = "Assets/_Game/Prefabs/CC0/CC0_BoulderAlpine.prefab";
        public const string PrefabBoulderCanyon = "Assets/_Game/Prefabs/CC0/CC0_BoulderCanyon.prefab";
        public const string PrefabTreeStump = "Assets/_Game/Prefabs/CC0/CC0_TreeStump.prefab";
        public const string PrefabDeadTrunk = "Assets/_Game/Prefabs/CC0/CC0_DeadTrunk.prefab";
        public const string PrefabFern = "Assets/_Game/Prefabs/CC0/CC0_Fern.prefab";
        public const string PrefabRockFace = "Assets/_Game/Prefabs/CC0/CC0_RockFace.prefab";
        public const string PrefabCanyonCliff = "Assets/_Game/Prefabs/CC0/CC0_CanyonCliff.prefab";
        public const string PrefabRockMoss = "Assets/_Game/Prefabs/CC0/CC0_RockMoss.prefab";
        public const string PrefabRock07 = "Assets/_Game/Prefabs/CC0/CC0_Rock07.prefab";
        public const string PrefabRock09 = "Assets/_Game/Prefabs/CC0/CC0_Rock09.prefab";
        public const string PrefabBoulderCanyon03 = "Assets/_Game/Prefabs/CC0/CC0_BoulderCanyon03.prefab";
        public const string PrefabQuiverTree = "Assets/_Game/Prefabs/CC0/CC0_QuiverTree.prefab";
        public const string PrefabGrassCluster = "Assets/_Game/Prefabs/CC0/CC0_GrassCluster.prefab";
        public const string PrefabDryBranches = "Assets/_Game/Prefabs/CC0/CC0_DryBranches.prefab";
        public const string PrefabStoneFirePit = "Assets/_Game/Prefabs/CC0/CC0_StoneFirePit.prefab";
        public const string PrefabBarrel = "Assets/_Game/Prefabs/CC0/CC0_Barrel.prefab";
        public const string PrefabRoadBarrier = "Assets/_Game/Prefabs/CC0/CC0_RoadBarrier.prefab";

        [MenuItem("Tools/Integrate CC0 Open Assets")]
        public static void IntegrateAll()
        {
            EnsureDir(MaterialsOutDir);
            EnsureDir(PrefabsOutDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            ApplyCC0HDRISkies();
            ApplyCC0TerrainPBR();
            BuildCC0PropPrefabs();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CC0OpenAssetsIntegrator] Applied CC0 1.0 HDRIs, 1K PBR terrain textures, and 3D nature prefabs.");
        }

        private static void ApplyCC0HDRISkies()
        {
            BindHdriToSkybox($"{HdriDir}/pizzo_pernice_1k.exr", "Assets/_Game/Materials/Mat_Sky_AlpinePeaks.mat", 1.08f, 18f);
            BindHdriToSkybox($"{HdriDir}/goegap_2k.exr", "Assets/_Game/Materials/Mat_Sky_RedCanyon.mat", 1.08f, 45f);
            BindHdriToSkybox($"{HdriDir}/ahornsteig_2k.exr", "Assets/_Game/Materials/Mat_Sky_PineValley.mat", 1.12f, 210f);
        }

        private static void BindHdriToSkybox(string exrPath, string skyMatPath, float exposure, float rotation)
        {
            if (!File.Exists(exrPath)) return;
            TextureImporter imp = AssetImporter.GetAtPath(exrPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = false;
                imp.mipmapEnabled = true;
                imp.wrapModeU = TextureWrapMode.Repeat;
                imp.wrapModeV = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Bilinear;
                imp.maxTextureSize = 2048;
                imp.npotScale = TextureImporterNPOTScale.None;

                TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
                android.overridden = true;
                android.maxTextureSize = 2048;
                android.format = TextureImporterFormat.RGB9E5;
                imp.SetPlatformTextureSettings(android);
                imp.SaveAndReimport();
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(exrPath);
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyMatPath);
            if (tex == null || skyMat == null) return;

            if (skyMat.HasProperty("_MainTex")) skyMat.SetTexture("_MainTex", tex);
            if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", exposure);
            if (skyMat.HasProperty("_Rotation")) skyMat.SetFloat("_Rotation", rotation);
            if (skyMat.HasProperty("_Mapping")) skyMat.SetFloat("_Mapping", 1f);
            if (skyMat.HasProperty("_ImageType")) skyMat.SetFloat("_ImageType", 0f);
            EditorUtility.SetDirty(skyMat);
            Debug.Log($"[CC0OpenAssetsIntegrator] Bound real CC0 HDRI {Path.GetFileName(exrPath)} -> {skyMatPath}");
        }

        private static void ApplyCC0TerrainPBR()
        {
            PackAlbedoSmoothAndImportNormal("snow_02", 1.12f, out Texture2D snowAS, out Texture2D snowN);
            PackAlbedoSmoothAndImportNormal("cliff_side", 0.92f, out Texture2D cliffAS, out Texture2D cliffN);
            PackAlbedoSmoothAndImportNormal("aerial_rocks_02", 0.90f, out Texture2D alpineTrailAS, out Texture2D alpineTrailN);
            PackAlbedoSmoothAndImportNormal("forrest_ground_01", 0.85f, out Texture2D forestAS, out Texture2D forestN);
            PackAlbedoSmoothAndImportNormal("brown_mud_rocks_01", 0.95f, out Texture2D mudAS, out Texture2D mudN);
            PackAlbedoSmoothAndImportNormal("red_sandstone_wall", 0.88f, out Texture2D redCliffAS, out Texture2D redCliffN);
            PackAlbedoSmoothAndImportNormal("aerial_sand", 0.82f, out Texture2D sandAS, out Texture2D sandN);

            ApplyTerrainMat("Assets/_Game/Materials/Mat_Terrain_AlpinePeaks.mat",
                snowAS, snowN, Color.white,
                cliffAS, cliffN, new Color(0.86f, 0.90f, 0.96f),
                alpineTrailAS, alpineTrailN, new Color(0.92f, 0.95f, 1.0f),
                uvScale: 0.085f, cliffScale: 0.055f, normStrength: 1.25f);

            ApplyTerrainMat("Assets/_Game/Materials/Mat_Terrain_RedCanyon.mat",
                sandAS, sandN, new Color(0.96f, 0.58f, 0.38f),
                redCliffAS, redCliffN, new Color(0.94f, 0.68f, 0.52f),
                sandAS, sandN, new Color(0.82f, 0.44f, 0.28f),
                uvScale: 0.080f, cliffScale: 0.050f, normStrength: 1.30f);

            ApplyTerrainMat("Assets/_Game/Materials/Mat_Terrain_PineValley.mat",
                forestAS, forestN, Color.white,
                cliffAS, cliffN, new Color(0.84f, 0.86f, 0.82f),
                mudAS, mudN, new Color(0.96f, 0.90f, 0.82f),
                uvScale: 0.095f, cliffScale: 0.055f, normStrength: 1.28f);
        }

        private static void PackAlbedoSmoothAndImportNormal(string id, float smoothScale, out Texture2D albedoSmooth, out Texture2D normalMap)
        {
            albedoSmooth = null;
            normalMap = null;

            string diffPath = $"{TerrainTexDir}/{id}_diff_1k.jpg";
            string roughPath = $"{TerrainTexDir}/{id}_rough_1k.jpg";
            string norPath = $"{TerrainTexDir}/{id}_nor_gl_1k.jpg";
            string packedPath = $"{TerrainTexDir}/{id}_AlbedoSmooth.png";

            if (File.Exists(diffPath) && File.Exists(roughPath))
            {
                if (!File.Exists(packedPath))
                {
                    Texture2D diff = LoadRawTexture(diffPath, linear: false);
                    Texture2D rough = LoadRawTexture(roughPath, linear: true);
                    if (diff != null && rough != null)
                    {
                        int w = diff.width, h = diff.height;
                        Color32[] dp = diff.GetPixels32();
                        Color32[] rp = rough.GetPixels32();
                        bool sameSize = rp.Length == dp.Length;
                        Color32[] outPx = new Color32[dp.Length];
                        for (int i = 0; i < dp.Length; i++)
                        {
                            float rVal = sameSize ? (rp[i].r / 255f) : (rough.GetPixelBilinear((i % w) / (float)w, (i / w) / (float)h).r);
                            float smooth = Mathf.Clamp01((1.0f - rVal) * smoothScale);
                            outPx[i] = new Color32(dp[i].r, dp[i].g, dp[i].b, (byte)Mathf.RoundToInt(smooth * 255f));
                        }
                        Texture2D packed = new Texture2D(w, h, TextureFormat.RGBA32, false, linear: false);
                        packed.SetPixels32(outPx);
                        packed.Apply();
                        File.WriteAllBytes(packedPath, packed.EncodeToPNG());
                        UnityEngine.Object.DestroyImmediate(packed);
                    }
                    if (diff != null) UnityEngine.Object.DestroyImmediate(diff);
                    if (rough != null) UnityEngine.Object.DestroyImmediate(rough);
                }

                AssetDatabase.ImportAsset(packedPath, ImportAssetOptions.ForceUpdate);
                TextureImporter pi = AssetImporter.GetAtPath(packedPath) as TextureImporter;
                if (pi != null)
                {
                    pi.textureType = TextureImporterType.Default;
                    pi.sRGBTexture = true;
                    pi.alphaIsTransparency = false;
                    pi.alphaSource = TextureImporterAlphaSource.FromInput;
                    pi.mipmapEnabled = true;
                    pi.maxTextureSize = 1024;
                    pi.filterMode = FilterMode.Trilinear;
                    pi.anisoLevel = 8;
                    pi.wrapMode = TextureWrapMode.Repeat;
                    ApplyAndroidAstc(pi, 1024, isNormal: false);
                    pi.SaveAndReimport();
                }
                albedoSmooth = AssetDatabase.LoadAssetAtPath<Texture2D>(packedPath);
            }

            if (File.Exists(norPath))
            {
                TextureImporter ni = AssetImporter.GetAtPath(norPath) as TextureImporter;
                if (ni != null && (ni.textureType != TextureImporterType.NormalMap || ni.anisoLevel < 8))
                {
                    ni.textureType = TextureImporterType.NormalMap;
                    ni.mipmapEnabled = true;
                    ni.maxTextureSize = 1024;
                    ni.filterMode = FilterMode.Trilinear;
                    ni.anisoLevel = 8;
                    ni.wrapMode = TextureWrapMode.Repeat;
                    ApplyAndroidAstc(ni, 1024, isNormal: true);
                    ni.SaveAndReimport();
                }
                normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(norPath);
            }
        }

        private static void ApplyTerrainMat(
            string matPath,
            Texture2D pAS, Texture2D pN, Color pTint,
            Texture2D cAS, Texture2D cN, Color cTint,
            Texture2D tAS, Texture2D tN, Color tTint,
            float uvScale, float cliffScale, float normStrength)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) return;

            if (pAS != null && mat.HasProperty("_PrimaryMap")) mat.SetTexture("_PrimaryMap", pAS);
            if (pN != null && mat.HasProperty("_PrimaryNormal")) mat.SetTexture("_PrimaryNormal", pN);
            if (mat.HasProperty("_PrimaryTint")) mat.SetColor("_PrimaryTint", pTint);

            if (cAS != null && mat.HasProperty("_CliffMap")) mat.SetTexture("_CliffMap", cAS);
            if (cN != null && mat.HasProperty("_CliffNormal")) mat.SetTexture("_CliffNormal", cN);
            if (mat.HasProperty("_CliffTint")) mat.SetColor("_CliffTint", cTint);

            if (tAS != null && mat.HasProperty("_TrailMap")) mat.SetTexture("_TrailMap", tAS);
            if (tN != null && mat.HasProperty("_TrailNormal")) mat.SetTexture("_TrailNormal", tN);
            if (mat.HasProperty("_TrailTint")) mat.SetColor("_TrailTint", tTint);

            if (mat.HasProperty("_UvScale")) mat.SetFloat("_UvScale", uvScale);
            if (mat.HasProperty("_CliffScale")) mat.SetFloat("_CliffScale", cliffScale);
            if (mat.HasProperty("_NormalStrength")) mat.SetFloat("_NormalStrength", normStrength);

            EditorUtility.SetDirty(mat);
            Debug.Log($"[CC0OpenAssetsIntegrator] Bound real CC0 1K PBR photogrammetry textures -> {matPath}");
        }

        private static void BuildCC0PropPrefabs()
        {
            BuildSingleCC0Prefab("boulder_01", PrefabBoulderAlpine, isAlphaCutout: false);
            BuildSingleCC0Prefab("namaqualand_boulder_02", PrefabBoulderCanyon, isAlphaCutout: false);
            BuildSingleCC0Prefab("tree_stump_01", PrefabTreeStump, isAlphaCutout: false);
            BuildSingleCC0Prefab("dead_tree_trunk_02", PrefabDeadTrunk, isAlphaCutout: false);
            BuildSingleCC0Prefab("fern_02", PrefabFern, isAlphaCutout: true);

            // v1.1.0 Expanded Poly Haven 1K Photogrammetry World Pack
            BuildSingleCC0Prefab("rock_face_01", PrefabRockFace, isAlphaCutout: false);
            BuildSingleCC0Prefab("namaqualand_cliff_01", PrefabCanyonCliff, isAlphaCutout: false);
            BuildSingleCC0Prefab("rock_moss_set_01", PrefabRockMoss, isAlphaCutout: false);
            BuildSingleCC0Prefab("rock_07", PrefabRock07, isAlphaCutout: false);
            BuildSingleCC0Prefab("rock_09", PrefabRock09, isAlphaCutout: false);
            BuildSingleCC0Prefab("namaqualand_boulder_03", PrefabBoulderCanyon03, isAlphaCutout: false);
            BuildSingleCC0Prefab("quiver_tree_01", PrefabQuiverTree, isAlphaCutout: false);
            BuildSingleCC0Prefab("grass_medium_01", PrefabGrassCluster, isAlphaCutout: true);
            BuildSingleCC0Prefab("dry_branches_medium_01", PrefabDryBranches, isAlphaCutout: false);
            BuildSingleCC0Prefab("stone_fire_pit", PrefabStoneFirePit, isAlphaCutout: false);
            BuildSingleCC0Prefab("Barrel_01", PrefabBarrel, isAlphaCutout: false);
            BuildSingleCC0Prefab("concrete_road_barrier", PrefabRoadBarrier, isAlphaCutout: false);
        }

        private static void BuildSingleCC0Prefab(string id, string outPrefabPath, bool isAlphaCutout)
        {
            string fbxPath = $"{ModelsDir}/{id}/{id}_1k.fbx";
            if (!File.Exists(fbxPath)) return;

            ModelImporter mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi != null)
            {
                bool dirty = false;
                if (mi.meshCompression != ModelImporterMeshCompression.Medium) { mi.meshCompression = ModelImporterMeshCompression.Medium; dirty = true; }
                if (mi.isReadable) { mi.isReadable = false; dirty = true; }
                if (mi.addCollider) { mi.addCollider = false; dirty = true; }
                if (dirty) mi.SaveAndReimport();
            }

            Material mat = BuildCC0PropMaterial(id, isAlphaCutout);
            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (src == null) return;

            GameObject wrapper = new GameObject(Path.GetFileNameWithoutExtension(outPrefabPath));
            GameObject child = (GameObject)PrefabUtility.InstantiatePrefab(src, wrapper.transform);
            child.name = id + "_mesh";
            child.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            child.transform.localScale = Vector3.one;

            foreach (Collider c in wrapper.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (Renderer r in wrapper.GetComponentsInChildren<Renderer>(true))
            {
                if (mat != null)
                {
                    Material[] mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                }
            }

            if (TryComputeBounds(wrapper, out Bounds b))
            {
                child.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);
            }

            // Auto LODGroup distance culling on small/medium static Poly Haven props (~40% fewer distant verts!)
            Renderer[] lodRends = wrapper.GetComponentsInChildren<Renderer>(true);
            if (lodRends.Length > 0 && id != "rock_face_01" && id != "namaqualand_cliff_01")
            {
                LODGroup lg = wrapper.AddComponent<LODGroup>();
                lg.fadeMode = LODFadeMode.None;
                lg.SetLODs(new[] { new LOD(0.014f, lodRends) });
                lg.RecalculateBounds();
            }

            PrefabUtility.SaveAsPrefabAsset(wrapper, outPrefabPath);
            UnityEngine.Object.DestroyImmediate(wrapper);
            Debug.Log($"[CC0OpenAssetsIntegrator] Built CC0 3D prefab -> {outPrefabPath}");
        }

        private static Material BuildCC0PropMaterial(string id, bool isAlphaCutout)
        {
            string texDir = $"{ModelsDir}/{id}/textures";
            string diffPath = FindBestTex(texDir, $"{id}_diff_1k.jpg", "diff");
            string norPath = FindBestTex(texDir, $"{id}_nor_gl_1k.jpg", "nor_gl");
            string armPath = FindBestTex(texDir, $"{id}_arm_1k.jpg", "arm");
            string alphaPath = FindBestTex(texDir, $"{id}_alpha_1k.png", "alpha");
            string matPath = $"{MaterialsOutDir}/Mat_CC0_{id}.mat";

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(urpLit) { name = $"Mat_CC0_{id}" }; AssetDatabase.CreateAsset(mat, matPath); }
            else if (mat.shader != urpLit) mat.shader = urpLit;

            mat.enableInstancing = true;

            string baseTexPath = diffPath;
            if (isAlphaCutout && File.Exists(diffPath) && File.Exists(alphaPath))
            {
                string rgbaOut = $"{texDir}/{id}_diff_alpha_1k.png";
                if (!File.Exists(rgbaOut))
                {
                    Texture2D d = LoadRawTexture(diffPath, linear: false);
                    Texture2D a = LoadRawTexture(alphaPath, linear: true);
                    if (d != null && a != null)
                    {
                        Color32[] dp = d.GetPixels32();
                        Color32[] ap = a.GetPixels32();
                        int w = d.width, h = d.height;
                        bool same = ap.Length == dp.Length;
                        Color32[] outPx = new Color32[dp.Length];
                        for (int i = 0; i < dp.Length; i++)
                        {
                            byte al = same ? ap[i].r : (byte)Mathf.RoundToInt(a.GetPixelBilinear((i % w) / (float)w, (i / w) / (float)h).r * 255f);
                            outPx[i] = new Color32(dp[i].r, dp[i].g, dp[i].b, al);
                        }
                        Texture2D packed = new Texture2D(w, h, TextureFormat.RGBA32, false, linear: false);
                        packed.SetPixels32(outPx);
                        packed.Apply();
                        File.WriteAllBytes(rgbaOut, packed.EncodeToPNG());
                        UnityEngine.Object.DestroyImmediate(packed);
                    }
                    if (d != null) UnityEngine.Object.DestroyImmediate(d);
                    if (a != null) UnityEngine.Object.DestroyImmediate(a);
                    AssetDatabase.ImportAsset(rgbaOut, ImportAssetOptions.ForceUpdate);
                }
                TextureImporter bi = AssetImporter.GetAtPath(rgbaOut) as TextureImporter;
                if (bi != null)
                {
                    bi.alphaIsTransparency = true;
                    bi.alphaSource = TextureImporterAlphaSource.FromInput;
                    bi.maxTextureSize = 1024;
                    ApplyAndroidAstc(bi, 1024, isNormal: false);
                    bi.SaveAndReimport();
                }
                baseTexPath = rgbaOut;
            }

            if (File.Exists(baseTexPath))
            {
                Texture2D bt = AssetDatabase.LoadAssetAtPath<Texture2D>(baseTexPath);
                if (bt != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", bt);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);

            if (File.Exists(norPath))
            {
                TextureImporter ni = AssetImporter.GetAtPath(norPath) as TextureImporter;
                if (ni != null && ni.textureType != TextureImporterType.NormalMap)
                {
                    ni.textureType = TextureImporterType.NormalMap;
                    ni.maxTextureSize = 1024;
                    ApplyAndroidAstc(ni, 1024, isNormal: true);
                    ni.SaveAndReimport();
                }
                Texture2D nt = AssetDatabase.LoadAssetAtPath<Texture2D>(norPath);
                if (nt != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", nt);
                    mat.SetFloat("_BumpScale", 1.15f);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }

            if (File.Exists(armPath))
            {
                string msOut = $"{texDir}/{id}_MetallicSmooth.png";
                if (!File.Exists(msOut))
                {
                    Texture2D arm = LoadRawTexture(armPath, linear: true);
                    if (arm != null)
                    {
                        Color32[] px = arm.GetPixels32();
                        Color32[] outPx = new Color32[px.Length];
                        for (int i = 0; i < px.Length; i++)
                        {
                            // Poly Haven ARM: R = AO, G = Roughness, B = Metallic
                            byte met = px[i].b;
                            byte sm = (byte)Mathf.RoundToInt(Mathf.Clamp01(1.0f - (px[i].g / 255f)) * 255f);
                            outPx[i] = new Color32(met, met, met, sm);
                        }
                        Texture2D ms = new Texture2D(arm.width, arm.height, TextureFormat.RGBA32, false, linear: true);
                        ms.SetPixels32(outPx);
                        ms.Apply();
                        File.WriteAllBytes(msOut, ms.EncodeToPNG());
                        UnityEngine.Object.DestroyImmediate(ms);
                        UnityEngine.Object.DestroyImmediate(arm);
                        AssetDatabase.ImportAsset(msOut, ImportAssetOptions.ForceUpdate);
                    }
                }
                TextureImporter mi = AssetImporter.GetAtPath(msOut) as TextureImporter;
                if (mi != null && mi.sRGBTexture)
                {
                    mi.sRGBTexture = false;
                    mi.maxTextureSize = 1024;
                    ApplyAndroidAstc(mi, 1024, isNormal: false);
                    mi.SaveAndReimport();
                }
                Texture2D msTex = AssetDatabase.LoadAssetAtPath<Texture2D>(msOut);
                if (msTex != null && mat.HasProperty("_MetallicGlossMap"))
                {
                    mat.SetTexture("_MetallicGlossMap", msTex);
                    mat.SetFloat("_Metallic", 1f);
                    mat.SetFloat("_Smoothness", 1f);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
            }

            if (isAlphaCutout)
            {
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
                if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.38f);
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                mat.SetOverrideTag("RenderType", "TransparentCutout");
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ApplyAndroidAstc(TextureImporter imp, int maxSize, bool isNormal)
        {
            if (imp == null) return;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = maxSize;
            android.format = isNormal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
        }

        private static string FindBestTex(string dir, string preferred, string fallbackToken)
        {
            if (File.Exists(preferred)) return preferred;
            if (!Directory.Exists(dir)) return preferred;
            foreach (string f in Directory.GetFiles(dir))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext != ".jpg" && ext != ".png") continue;
                string bn = Path.GetFileName(f).ToLowerInvariant();
                if (bn.Contains("metallicsmooth") || bn.Contains("diff_alpha")) continue;
                if (bn.Contains(fallbackToken)) return f.Replace('\\', '/');
            }
            return preferred;
        }

        private static Texture2D LoadRawTexture(string path, bool linear)
        {
            byte[] data = File.ReadAllBytes(path);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, linear);
            if (!tex.LoadImage(data)) { UnityEngine.Object.DestroyImmediate(tex); return null; }
            return tex;
        }

        private static bool TryComputeBounds(GameObject root, out Bounds b)
        {
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends == null || rends.Length == 0) { b = new Bounds(Vector3.zero, Vector3.one); return false; }
            b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return true;
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }
    }
}
