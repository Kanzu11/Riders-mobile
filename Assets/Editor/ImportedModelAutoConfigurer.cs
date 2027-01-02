using System;
using System.Collections.Generic;
using System.IO;
using RidersMobile.World;
using UnityEditor;
using UnityEngine;

namespace RidersMobile.Editor
{
    public static class ImportedModelAutoConfigurer
    {
        private const string ModelsDir = "Assets/_Game/Models";
        private const string ImportedMaterialsDir = "Assets/_Game/Materials/Imported";
        private const string ImportedPrefabsDir = "Assets/_Game/Prefabs/Imported";
        private const string PaletteAssetPath = "Assets/_Game/Prefabs/DefaultAssetSwapPalette.asset";

        [MenuItem("Tools/Auto-Wire Imported 3D Models & Rebuild")]
        public static void AutoWireAndRebuild()
        {
            int count = ConfigureAndWireImportedModels();

            PlayerSettings.bundleVersion = "1.1.0";
            int nextCode = Mathf.Max(12, PlayerSettings.Android.bundleVersionCode + 1);
            PlayerSettings.Android.bundleVersionCode = nextCode;

            Debug.Log($"[ImportedModelAutoConfigurer] Configured {count} imported model(s). Bumped version to 1.1.0 (versionCode {nextCode}). Rebuilding all open-world scenes...");

            OpenWorldSceneBuilder.BuildMultiMapOpenWorld();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ImportedModelAutoConfigurer] Auto-wire and full multi-map rebuild completed successfully.");
        }

        public static int ConfigureAndWireImportedModels()
        {
            EnsureDir(ModelsDir);
            EnsureDir(ImportedMaterialsDir);
            EnsureDir(ImportedPrefabsDir);

            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. Optimize all textures under Assets/_Game/Models/
            OptimizeTexturesUnder(ModelsDir);

            // 2. Scan all .fbx and .glb models
            string[] allFiles = Directory.GetFiles(ModelsDir, "*.*", SearchOption.AllDirectories);
            List<string> modelPaths = new List<string>();
            foreach (string file in allFiles)
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext == ".fbx" || ext == ".glb")
                {
                    modelPaths.Add(file.Replace('\\', '/'));
                }
            }

            modelPaths.Sort(StringComparer.OrdinalIgnoreCase);

            if (modelPaths.Count == 0)
            {
                Debug.Log("[ImportedModelAutoConfigurer] No .fbx or .glb models found under Assets/_Game/Models/.");
                return 0;
            }

            AssetSwapPalette palette = EnsurePaletteAsset();
            List<GameObject> treePrefabs = new List<GameObject>();
            List<GameObject> rockPrefabs = new List<GameObject>();
            int processed = 0;

            foreach (string modelPath in modelPaths)
            {
                string modelName = Path.GetFileNameWithoutExtension(modelPath);
                string parentFolderName = Path.GetFileName(Path.GetDirectoryName(modelPath)) ?? string.Empty;
                string category = ClassifyCategory(modelName, parentFolderName);

                // 3. Configure mobile-optimized import settings
                OptimizeModelImporter(modelPath);

                // 4. Build/upgrade URP Lit material (copy Standard props + bind sibling PBR textures)
                bool hasSiblingTextures;
                Material urpMat = BuildOrUpdateUrpMaterial(modelPath, modelName, out hasSiblingTextures);

                // 5. Create normalized wrapper prefab (+Z forward, scaled, centered, ground-pivoted)
                GameObject wrapperPrefab = CreateNormalizedWrapperPrefab(modelPath, modelName, category, urpMat, hasSiblingTextures);
                if (wrapperPrefab == null)
                {
                    continue;
                }

                // 6. Auto-assign to AssetSwapPalette
                switch (category)
                {
                    case "bike":
                        palette.CustomBikePrefab = wrapperPrefab;
                        break;
                    case "hover":
                        palette.CustomHoverboardPrefab = wrapperPrefab;
                        break;
                    case "rider":
                        palette.CustomRiderPrefab = wrapperPrefab;
                        break;
                    case "tree":
                        treePrefabs.Add(wrapperPrefab);
                        break;
                    case "rock":
                        rockPrefabs.Add(wrapperPrefab);
                        break;
                }

                processed++;
            }

            if (treePrefabs.Count > 0)
            {
                palette.PineTreePrefabs = treePrefabs.ToArray();
            }
            if (rockPrefabs.Count > 0)
            {
                palette.RockPrefabs = rockPrefabs.ToArray();
            }

            EditorUtility.SetDirty(palette);
            AssetDatabase.SaveAssets();
            return processed;
        }

        private static void OptimizeTexturesUnder(string rootDir)
        {
            string[] files = Directory.GetFiles(rootDir, "*.*", SearchOption.AllDirectories);
            foreach (string file in files)
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg")
                {
                    continue;
                }

                string assetPath = file.Replace('\\', '/');
                TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null)
                {
                    continue;
                }

                string lowerName = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
                bool changed = false;

                if (importer.isReadable) { importer.isReadable = false; changed = true; }
                if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
                if (importer.maxTextureSize > 1024) { importer.maxTextureSize = 1024; changed = true; }

                if (lowerName.Contains("normal"))
                {
                    if (importer.textureType != TextureImporterType.NormalMap)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                        changed = true;
                    }
                }
                else if (lowerName.Contains("metallic") || lowerName.Contains("roughness"))
                {
                    if (importer.sRGBTexture)
                    {
                        importer.sRGBTexture = false;
                        changed = true;
                    }
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                }
            }
        }

        private static void OptimizeModelImporter(string modelPath)
        {
            AssetImporter importer = AssetImporter.GetAtPath(modelPath);
            if (importer is ModelImporter mi)
            {
                bool changed = false;
                if (mi.meshCompression != ModelImporterMeshCompression.Medium)
                {
                    mi.meshCompression = ModelImporterMeshCompression.Medium;
                    changed = true;
                }
                if (mi.isReadable)
                {
                    mi.isReadable = false;
                    changed = true;
                }
                if (mi.addCollider)
                {
                    mi.addCollider = false;
                    changed = true;
                }
                if (mi.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
                {
                    mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                    changed = true;
                }

                if (changed)
                {
                    mi.SaveAndReimport();
                }
                return;
            }

            // Fallback for .glb ScriptedImporter if present
            if (importer != null)
            {
                SerializedObject so = new SerializedObject(importer);
                bool modified = false;
                string[] boolFlags = { "isReadable", "readWriteEnabled", "generateColliders", "addColliders" };
                foreach (string propName in boolFlags)
                {
                    SerializedProperty prop = so.FindProperty(propName);
                    if (prop != null && prop.propertyType == SerializedPropertyType.Boolean && prop.boolValue)
                    {
                        prop.boolValue = false;
                        modified = true;
                    }
                }

                if (modified)
                {
                    so.ApplyModifiedPropertiesWithoutUndo();
                    importer.SaveAndReimport();
                }
            }
        }

        private static Material BuildOrUpdateUrpMaterial(string modelPath, string modelName, out bool hasSiblingPbr)
        {
            string lowerName = modelName.ToLowerInvariant();
            bool isTreeMat = lowerName.Contains("tree") || lowerName.Contains("pine") || lowerName.Contains("foliage") || lowerName.Contains("leaf");
            Shader urpLit = isTreeMat
                ? (Shader.Find("RidersMobile/URP_FoliageSSS") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
                : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            string matPath = $"{ImportedMaterialsDir}/Mat_{modelName}_URP.mat";

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit) { name = $"Mat_{modelName}_URP" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            // Copy properties from any embedded Standard/Built-in material on the model first
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(modelPath);
            foreach (UnityEngine.Object obj in subAssets)
            {
                if (obj is Material srcMat && srcMat != null)
                {
                    CopyMaterialPropsToUrp(srcMat, mat);
                    break;
                }
            }

            // Auto-link sibling PBR textures inside the model's folder
            string dir = Path.GetDirectoryName(modelPath)?.Replace('\\', '/') ?? string.Empty;
            string diffusePath = FindTextureByKeywords(dir, "diffuse", "albedo", "basecolor", "color");
            string normalPath = FindTextureByKeywords(dir, "normal", "bump");
            string metallicPath = FindTextureByKeywords(dir, "metallic", "metalness");
            string roughnessPath = FindTextureByKeywords(dir, "roughness", "rough");
            string emissivePath = FindTextureByKeywords(dir, "emissive", "emission", "glow");

            hasSiblingPbr = !string.IsNullOrEmpty(diffusePath) ||
                            !string.IsNullOrEmpty(normalPath) ||
                            !string.IsNullOrEmpty(metallicPath) ||
                            !string.IsNullOrEmpty(roughnessPath) ||
                            !string.IsNullOrEmpty(emissivePath);

            if (!string.IsNullOrEmpty(diffusePath))
            {
                Texture2D diffuseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(diffusePath);
                if (diffuseTex != null)
                {
                    mat.SetTexture("_BaseMap", diffuseTex);
                    mat.SetColor("_BaseColor", Color.white);
                }
            }

            if (!string.IsNullOrEmpty(normalPath))
            {
                Texture2D normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (normalTex != null)
                {
                    mat.SetTexture("_BumpMap", normalTex);
                    mat.SetFloat("_BumpScale", 1.0f);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }

            if (!string.IsNullOrEmpty(metallicPath) || !string.IsNullOrEmpty(roughnessPath))
            {
                string packedPath = $"{ImportedMaterialsDir}/Tex_{modelName}_MetallicSmoothness.png";
                PackMetallicSmoothnessPng(metallicPath, roughnessPath, packedPath, 512);
                Texture2D packedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(packedPath);
                if (packedTex != null)
                {
                    mat.SetTexture("_MetallicGlossMap", packedTex);
                    mat.SetFloat("_Smoothness", 1.0f);
                    mat.SetFloat("_Metallic", 1.0f);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
            }
            else if (mat.HasProperty("_Smoothness") && mat.GetTexture("_MetallicGlossMap") == null)
            {
                mat.SetFloat("_Smoothness", 0.45f);
            }

            if (!string.IsNullOrEmpty(emissivePath))
            {
                Texture2D emissiveTex = AssetDatabase.LoadAssetAtPath<Texture2D>(emissivePath);
                if (emissiveTex != null)
                {
                    mat.SetTexture("_EmissionMap", emissiveTex);
                    mat.SetColor("_EmissionColor", Color.white * 2.2f);
                    mat.EnableKeyword("_EMISSION");
                }
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void CopyMaterialPropsToUrp(Material src, Material dst)
        {
            if (src.HasProperty("_BaseColor") && dst.HasProperty("_BaseColor"))
                dst.SetColor("_BaseColor", src.GetColor("_BaseColor"));
            else if (src.HasProperty("_Color") && dst.HasProperty("_BaseColor"))
                dst.SetColor("_BaseColor", src.GetColor("_Color"));

            if (src.HasProperty("_BaseMap") && src.GetTexture("_BaseMap") != null)
                dst.SetTexture("_BaseMap", src.GetTexture("_BaseMap"));
            else if (src.HasProperty("_MainTex") && src.GetTexture("_MainTex") != null)
                dst.SetTexture("_BaseMap", src.GetTexture("_MainTex"));

            if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap") != null)
            {
                dst.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                dst.EnableKeyword("_NORMALMAP");
            }

            if (src.HasProperty("_MetallicGlossMap") && src.GetTexture("_MetallicGlossMap") != null)
            {
                dst.SetTexture("_MetallicGlossMap", src.GetTexture("_MetallicGlossMap"));
                dst.EnableKeyword("_METALLICSPECGLOSSMAP");
            }

            if (src.HasProperty("_Smoothness"))
                dst.SetFloat("_Smoothness", src.GetFloat("_Smoothness"));
            else if (src.HasProperty("_Glossiness"))
                dst.SetFloat("_Smoothness", src.GetFloat("_Glossiness"));

            if (src.HasProperty("_EmissionMap") && src.GetTexture("_EmissionMap") != null)
            {
                dst.SetTexture("_EmissionMap", src.GetTexture("_EmissionMap"));
                dst.SetColor("_EmissionColor", src.HasProperty("_EmissionColor") ? src.GetColor("_EmissionColor") : Color.white);
                dst.EnableKeyword("_EMISSION");
            }
        }

        private static string FindTextureByKeywords(string dir, params string[] keywords)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                return null;
            }

            string[] files = Directory.GetFiles(dir, "*.*", SearchOption.TopDirectoryOnly);
            foreach (string file in files)
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg")
                {
                    continue;
                }

                string name = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                if (name.Contains("shaded"))
                {
                    continue;
                }

                foreach (string kw in keywords)
                {
                    if (name.Contains(kw))
                    {
                        return file.Replace('\\', '/');
                    }
                }
            }

            return null;
        }

        private static void PackMetallicSmoothnessPng(string metallicPath, string roughnessPath, string outputPath, int size)
        {
            Texture2D metalSrc = LoadTextureFromDisk(metallicPath);
            Texture2D roughSrc = LoadTextureFromDisk(roughnessPath);

            Texture2D packed = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false, linear: true);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float m = metalSrc != null ? metalSrc.GetPixelBilinear(u, v).r : 0f;
                    float r = roughSrc != null ? roughSrc.GetPixelBilinear(u, v).r : 0.55f;
                    float smoothness = Mathf.Clamp01(1f - r);
                    pixels[y * size + x] = new Color(m, m, m, smoothness);
                }
            }

            packed.SetPixels(pixels);
            packed.Apply();
            File.WriteAllBytes(outputPath, packed.EncodeToPNG());

            UnityEngine.Object.DestroyImmediate(packed);
            if (metalSrc != null) UnityEngine.Object.DestroyImmediate(metalSrc);
            if (roughSrc != null) UnityEngine.Object.DestroyImmediate(roughSrc);

            AssetDatabase.ImportAsset(outputPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(outputPath) as TextureImporter;
            if (importer != null)
            {
                importer.sRGBTexture = false;
                importer.isReadable = false;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }
        }

        private static Texture2D LoadTextureFromDisk(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath))
            {
                return null;
            }

            byte[] bytes = File.ReadAllBytes(assetPath);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, linear: true);
            tex.LoadImage(bytes);
            return tex;
        }

        private static GameObject CreateNormalizedWrapperPrefab(
            string modelPath,
            string modelName,
            string category,
            Material urpMat,
            bool forceAssignUrpMat)
        {
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (modelAsset == null)
            {
                Debug.LogWarning($"[ImportedModelAutoConfigurer] Could not load GameObject at {modelPath}");
                return null;
            }

            GameObject wrapper = new GameObject($"{modelName}_Wrapper");
            GameObject orientPivot = new GameObject("OrientPivot");
            orientPivot.transform.SetParent(wrapper.transform, false);

            GameObject meshChild = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            meshChild.name = "ModelMesh";
            meshChild.transform.SetParent(orientPivot.transform, false);
            meshChild.transform.localPosition = Vector3.zero;
            meshChild.transform.localRotation = Quaternion.identity;
            meshChild.transform.localScale = Vector3.one;

            // Remove any colliders inside visual wrapper
            Collider[] cols = wrapper.GetComponentsInChildren<Collider>(includeInactive: true);
            foreach (Collider c in cols)
            {
                UnityEngine.Object.DestroyImmediate(c);
            }

            // Assign URP Lit material to fix missing/Standard materials or link sibling PBR maps
            Renderer[] renderers = wrapper.GetComponentsInChildren<Renderer>(includeInactive: true);
            foreach (Renderer r in renderers)
            {
                Material[] mats = r.sharedMaterials;
                bool needsReplace = forceAssignUrpMat || mats == null || mats.Length == 0;
                if (!needsReplace)
                {
                    foreach (Material m in mats)
                    {
                        if (m == null || m.shader == null || !m.shader.name.StartsWith("Universal Render Pipeline"))
                        {
                            needsReplace = true;
                            break;
                        }
                    }
                }

                if (needsReplace && urpMat != null)
                {
                    int slotCount = mats != null && mats.Length > 0 ? mats.Length : 1;
                    Material[] replaced = new Material[slotCount];
                    for (int i = 0; i < slotCount; i++)
                    {
                        replaced[i] = urpMat;
                    }
                    r.sharedMaterials = replaced;
                }
            }

            // Auto-orient axes cleanly on orientPivot using world-space 90° permutations
            if (TryComputeBounds(wrapper, out Bounds bounds))
            {
                Debug.Log($"[ImportedModelAutoConfigurer] Raw bounds for {modelName} ({category}): {bounds.size:F4}");

                if (category == "hover")
                {
                    // Hoverboard must lie flat: Longest -> Z, Middle -> X (width), Shortest -> Y (thickness)
                    AlignAxesForHoverboard(wrapper, orientPivot.transform, ref bounds);
                }
                else if (category == "bike")
                {
                    // Mountain Bike must stand upright: Longest -> Z, Middle -> Y (height), Shortest -> X (width)
                    AlignAxesForBike(wrapper, orientPivot.transform, ref bounds);
                    EnsureBikeUpright(wrapper, orientPivot.transform, bounds);
                    TryComputeBounds(wrapper, out bounds);
                    EnsureBikeFacesPositiveZ(wrapper, orientPivot.transform, bounds);
                }
                else if (category == "rider" || category == "tree")
                {
                    // Upright characters/trees: ensure longest axis is vertical Y
                    if (bounds.size.z > bounds.size.y * 1.15f && bounds.size.z >= bounds.size.x)
                    {
                        orientPivot.transform.Rotate(90f, 0f, 0f, Space.World);
                    }
                    else if (bounds.size.x > bounds.size.y * 1.15f && bounds.size.x >= bounds.size.z)
                    {
                        orientPivot.transform.Rotate(0f, 0f, 90f, Space.World);
                    }
                }

                TryComputeBounds(wrapper, out bounds);

                // Auto-scale uniformly based on category
                float scaleFactor = 1f;
                float yOffset = 0f;
                switch (category)
                {
                    case "bike":
                        scaleFactor = bounds.size.z > 0.001f ? 1.80f / bounds.size.z : 1f;
                        yOffset = 0.0f;
                        break;
                    case "hover":
                        scaleFactor = bounds.size.z > 0.001f ? 1.10f / bounds.size.z : 1f;
                        yOffset = 0.22f;
                        break;
                    case "rider":
                        scaleFactor = bounds.size.y > 0.001f ? 1.75f / bounds.size.y : 1f;
                        yOffset = 0.0f;
                        break;
                    case "tree":
                        scaleFactor = bounds.size.y > 0.001f ? 9.5f / bounds.size.y : 1f;
                        yOffset = 0.0f;
                        break;
                    case "rock":
                        float maxDim = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                        scaleFactor = maxDim > 0.001f ? 6.0f / maxDim : 1f;
                        yOffset = 0.0f;
                        break;
                }

                orientPivot.transform.localScale = Vector3.one * scaleFactor;
                if (TryComputeBounds(wrapper, out Bounds scaledBounds))
                {
                    orientPivot.transform.position += new Vector3(
                        -scaledBounds.center.x,
                        -scaledBounds.min.y + yOffset,
                        -scaledBounds.center.z);
                }
            }

            string prefabPath = $"{ImportedPrefabsDir}/{modelName}_Wrapper.prefab";
            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(wrapper, prefabPath);

            if (TryComputeBounds(wrapper, out Bounds finalBounds))
            {
                Debug.Log($"[ImportedModelAutoConfigurer] Saved {prefabPath} (category={category}, size={finalBounds.size:F2}, minY={finalBounds.min.y:F2})");
            }

            UnityEngine.Object.DestroyImmediate(wrapper);
            return savedPrefab;
        }

        private static void AlignAxesForHoverboard(GameObject wrapper, Transform orientPivot, ref Bounds bounds)
        {
            // Goal: longest -> Z, middle -> X (width), shortest -> Y (thickness)
            // First put longest on Z
            if (bounds.size.y >= bounds.size.x && bounds.size.y >= bounds.size.z)
            {
                orientPivot.Rotate(90f, 0f, 0f, Space.World);
                TryComputeBounds(wrapper, out bounds);
            }
            else if (bounds.size.x >= bounds.size.y && bounds.size.x >= bounds.size.z)
            {
                orientPivot.Rotate(0f, 90f, 0f, Space.World);
                TryComputeBounds(wrapper, out bounds);
            }

            // Now Z is longest; ensure Y is thickness (smaller than X)
            if (bounds.size.y > bounds.size.x * 1.1f)
            {
                orientPivot.Rotate(0f, 0f, 90f, Space.World);
                TryComputeBounds(wrapper, out bounds);
            }
        }

        private static void AlignAxesForBike(GameObject wrapper, Transform orientPivot, ref Bounds bounds)
        {
            // Goal: longest -> Z (wheelbase), middle -> Y (height), shortest -> X (width)
            if (bounds.size.y >= bounds.size.x && bounds.size.y >= bounds.size.z)
            {
                orientPivot.Rotate(90f, 0f, 0f, Space.World);
                TryComputeBounds(wrapper, out bounds);
            }
            else if (bounds.size.x >= bounds.size.y && bounds.size.x >= bounds.size.z)
            {
                orientPivot.Rotate(0f, 90f, 0f, Space.World);
                TryComputeBounds(wrapper, out bounds);
            }

            // Now Z is longest; ensure X is width (smaller than Y height)
            if (bounds.size.x > bounds.size.y * 1.1f)
            {
                orientPivot.Rotate(0f, 0f, 90f, Space.World);
                TryComputeBounds(wrapper, out bounds);
            }
        }

        private static void EnsureBikeUpright(GameObject wrapper, Transform orientPivot, Bounds bounds)
        {
            try
            {
                MeshFilter[] filters = wrapper.GetComponentsInChildren<MeshFilter>(includeInactive: true);
                if (filters == null || filters.Length == 0 || bounds.size.y < 0.001f)
                {
                    return;
                }

                float topThreshold = bounds.max.y - bounds.size.y * 0.30f;
                float botThreshold = bounds.min.y + bounds.size.y * 0.30f;

                float topMinX = float.MaxValue, topMaxX = float.MinValue;
                float botMinX = float.MaxValue, botMaxX = float.MinValue;
                int topCount = 0, botCount = 0;

                foreach (MeshFilter mf in filters)
                {
                    Mesh mesh = mf.sharedMesh;
                    if (mesh == null) continue;
                    Vector3[] verts = mesh.vertices;
                    Transform t = mf.transform;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        Vector3 wp = t.TransformPoint(verts[i]);
                        if (wp.y >= topThreshold)
                        {
                            if (wp.x < topMinX) topMinX = wp.x;
                            if (wp.x > topMaxX) topMaxX = wp.x;
                            topCount++;
                        }
                        else if (wp.y <= botThreshold)
                        {
                            if (wp.x < botMinX) botMinX = wp.x;
                            if (wp.x > botMaxX) botMaxX = wp.x;
                            botCount++;
                        }
                    }
                }

                if (topCount > 0 && botCount > 0)
                {
                    float topSpan = topMaxX - topMinX;
                    float botSpan = botMaxX - botMinX;
                    Debug.Log($"[ImportedModelAutoConfigurer] Bike upright check: topSpanX={topSpan:F4}, botSpanX={botSpan:F4}");
                    if (botSpan > topSpan * 1.15f)
                    {
                        orientPivot.Rotate(0f, 0f, 180f, Space.World);
                        Debug.Log("[ImportedModelAutoConfigurer] Flipped bike 180° around Z so wheels sit at bottom.");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ImportedModelAutoConfigurer] Skipped bike upright check: {ex.Message}");
            }
        }

        private static void EnsureBikeFacesPositiveZ(GameObject wrapper, Transform orientPivot, Bounds bounds)
        {
            try
            {
                MeshFilter[] filters = wrapper.GetComponentsInChildren<MeshFilter>(includeInactive: true);
                if (filters == null || filters.Length == 0 || bounds.size.z < 0.001f)
                {
                    return;
                }

                float zRange = bounds.size.z;
                float posZThreshold = bounds.max.z - zRange * 0.35f;
                float negZThreshold = bounds.min.z + zRange * 0.35f;
                float upperY = bounds.center.y;

                float posMinX = float.MaxValue, posMaxX = float.MinValue;
                float negMinX = float.MaxValue, negMaxX = float.MinValue;
                int posCount = 0, negCount = 0;

                foreach (MeshFilter mf in filters)
                {
                    Mesh mesh = mf.sharedMesh;
                    if (mesh == null) continue;
                    Vector3[] verts = mesh.vertices;
                    Transform t = mf.transform;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        Vector3 wp = t.TransformPoint(verts[i]);
                        if (wp.y < upperY) continue;
                        if (wp.z >= posZThreshold)
                        {
                            if (wp.x < posMinX) posMinX = wp.x;
                            if (wp.x > posMaxX) posMaxX = wp.x;
                            posCount++;
                        }
                        else if (wp.z <= negZThreshold)
                        {
                            if (wp.x < negMinX) negMinX = wp.x;
                            if (wp.x > negMaxX) negMaxX = wp.x;
                            negCount++;
                        }
                    }
                }

                if (posCount > 0 && negCount > 0)
                {
                    float posSpan = posMaxX - posMinX;
                    float negSpan = negMaxX - negMinX;
                    Debug.Log($"[ImportedModelAutoConfigurer] Bike forward check: posSpanX={posSpan:F4}, negSpanX={negSpan:F4}");
                    if (negSpan > posSpan * 1.15f)
                    {
                        orientPivot.Rotate(0f, 180f, 0f, Space.World);
                        Debug.Log("[ImportedModelAutoConfigurer] Rotated bike 180° around Y so handlebars face +Z.");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ImportedModelAutoConfigurer] Skipped bike orientation check: {ex.Message}");
            }
        }

        private static bool TryComputeBounds(GameObject root, out Bounds result)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(includeInactive: true);
            if (renderers == null || renderers.Length == 0)
            {
                result = new Bounds(Vector3.zero, Vector3.one);
                return false;
            }

            result = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                result.Encapsulate(renderers[i].bounds);
            }
            return true;
        }

        private static string ClassifyCategory(string fileName, string parentFolderName)
        {
            string combined = $"{fileName} {parentFolderName}".ToLowerInvariant();
            if (combined.Contains("bike")) return "bike";
            if (combined.Contains("hover")) return "hover";
            if (combined.Contains("rider")) return "rider";
            if (combined.Contains("tree")) return "tree";
            if (combined.Contains("rock")) return "rock";
            return "prop";
        }

        private static AssetSwapPalette EnsurePaletteAsset()
        {
            AssetSwapPalette palette = AssetDatabase.LoadAssetAtPath<AssetSwapPalette>(PaletteAssetPath);
            if (palette == null)
            {
                palette = ScriptableObject.CreateInstance<AssetSwapPalette>();
                AssetDatabase.CreateAsset(palette, PaletteAssetPath);
            }
            return palette;
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }
    }
}
