using System;
using System.Collections.Generic;
using System.IO;
using RidersMobile.Player;
using RidersMobile.Vehicles;
using RidersMobile.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace RidersMobile.EditorTools
{
    [InitializeOnLoad]
    public static class GlbRiderSetup
    {
        private const string GlbFolder = "Assets/_Game/Models/GLB";
        private const string ClipsFolder = "Assets/_Game/Models/GLB/Clips";
        private const string PrefabsFolder = "Assets/_Game/Models/GLB/Prefabs";
        private const string MaterialsFolder = "Assets/_Game/Materials";
        private const string HeroTexturesFolder = "Assets/_Game/Textures/Hero";
        private const string PlayerRigPath = "Assets/_Game/Prefabs/PlayerRig.prefab";
        private const string PaletteAssetPath = "Assets/_Game/Prefabs/DefaultAssetSwapPalette.asset";
        private const string ControllerPath = "Assets/_Game/Models/GLB/RiderAnimator.controller";
        private const string HoverOrientedPrefabPath = "Assets/_Game/Models/GLB/Prefabs/hoverboard_oriented.prefab";
        public const string HeroBikeMatPath = "Assets/_Game/Materials/Mat_Hero_Bike_URP.mat";
        public const string HeroRiderMatPath = "Assets/_Game/Materials/Mat_Hero_Rider_URP.mat";

        private static readonly string[] RiderClips =
        {
            "Idle", "RidePose", "Pedal",
            "HoverboardPose", "HoverboardBalance", "SwitchToHoverboard"
        };

        [Serializable]
        private class GlbRoot { public GlbImage[] images; public GlbBufferView[] bufferViews; }
        [Serializable]
        private class GlbImage { public string name; public string mimeType; public int bufferView; }
        [Serializable]
        private class GlbBufferView { public int byteOffset; public int byteLength; }

        static GlbRiderSetup()
        {
            EditorApplication.delayCall += DecodeMissingModelsSync;
        }

        public static void DecodeMissingModelsSync()
        {
            string folder = Path.Combine(Application.dataPath, "_Game/Models/GLB");
            if (!Directory.Exists(folder)) return;

            bool decodedAny = false;
            foreach (string firstPart in Directory.GetFiles(folder, "*.glb.b64.part00"))
            {
                string glbPath = firstPart.Substring(0, firstPart.Length - ".b64.part00".Length);
                if (File.Exists(glbPath) && new FileInfo(glbPath).Length > 0) continue;

                try
                {
                    var sb = new System.Text.StringBuilder();
                    for (int i = 0; ; i++)
                    {
                        string partPath = glbPath + ".b64.part" + i.ToString("00");
                        if (!File.Exists(partPath)) break;
                        sb.Append(File.ReadAllText(partPath));
                    }
                    string cleanBase64 = sb.ToString().Replace("\r", string.Empty).Replace("\n", string.Empty).Replace(" ", string.Empty);
                    File.WriteAllBytes(glbPath, Convert.FromBase64String(cleanBase64));
                    decodedAny = true;
                }
                catch (Exception ex)
                {
                    Debug.LogError("[GlbRiderSetup] Decode failed for " + glbPath + ": " + ex.Message);
                }
            }

            if (decodedAny) AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
        }

        public static void ExtractAndBuildHeroUrpMaterials(out Material bikeMat, out Material riderMat)
        {
            EnsureFolder(HeroTexturesFolder);
            EnsureFolder(MaterialsFolder);

            bikeMat = BuildHeroMaterialFromGlb($"{GlbFolder}/mountain_bike.glb", "HeroBike", HeroBikeMatPath);
            riderMat = BuildHeroMaterialFromGlb($"{GlbFolder}/rider_character.glb", "HeroRider", HeroRiderMatPath);
        }

        private static Material BuildHeroMaterialFromGlb(string glbPath, string prefix, string matOutPath)
        {
            bool isRider = prefix.ToLowerInvariant().Contains("rider");
            Shader targetShader = isRider
                ? (Shader.Find("RidersMobile/URP_HeroClothWind") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
                : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matOutPath);
            if (mat == null)
            {
                mat = new Material(targetShader) { name = Path.GetFileNameWithoutExtension(matOutPath) };
                AssetDatabase.CreateAsset(mat, matOutPath);
            }
            else if (mat.shader != targetShader)
            {
                mat.shader = targetShader;
            }

            if (!File.Exists(glbPath)) return mat;

            try
            {
                byte[] bytes = File.ReadAllBytes(glbPath);
                if (bytes.Length < 28) return mat;

                int jsonLen = BitConverter.ToInt32(bytes, 12);
                string jsonStr = System.Text.Encoding.UTF8.GetString(bytes, 20, jsonLen);
                int binChunkHeader = 20 + jsonLen;
                // Align to 4 bytes just in case
                while (binChunkHeader % 4 != 0) binChunkHeader++;
                int binDataStart = binChunkHeader + 8;

                GlbRoot doc = JsonUtility.FromJson<GlbRoot>(jsonStr);
                if (doc == null || doc.images == null || doc.bufferViews == null) return mat;

                string albedoPath = null;
                string normalPath = null;
                byte[] mrRawBytes = null;

                foreach (GlbImage img in doc.images)
                {
                    if (img == null || img.bufferView < 0 || img.bufferView >= doc.bufferViews.Length) continue;
                    GlbBufferView bv = doc.bufferViews[img.bufferView];
                    if (binDataStart + bv.byteOffset + bv.byteLength > bytes.Length) continue;

                    byte[] imgBytes = new byte[bv.byteLength];
                    Buffer.BlockCopy(bytes, binDataStart + bv.byteOffset, imgBytes, 0, bv.byteLength);

                    string nameLower = (img.name ?? string.Empty).ToLowerInvariant();
                    string ext = (img.mimeType == "image/jpeg") ? ".jpg" : ".png";

                    if (nameLower.Contains("normal"))
                    {
                        normalPath = $"{HeroTexturesFolder}/{prefix}_Normal{ext}";
                        File.WriteAllBytes(normalPath, imgBytes);
                    }
                    else if (nameLower.Contains("metallic") || nameLower.Contains("roughness"))
                    {
                        mrRawBytes = imgBytes;
                    }
                    else if (nameLower.Contains("diffuse") || nameLower.Contains("albedo") || nameLower.Contains("base"))
                    {
                        albedoPath = $"{HeroTexturesFolder}/{prefix}_Albedo{ext}";
                        File.WriteAllBytes(albedoPath, imgBytes);
                    }
                }

                string metallicSmoothPath = null;
                if (mrRawBytes != null)
                {
                    metallicSmoothPath = $"{HeroTexturesFolder}/{prefix}_MetallicSmooth.png";
                    ConvertGltfMetallicRoughnessToUrp(mrRawBytes, metallicSmoothPath);
                }

                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

                if (!string.IsNullOrEmpty(albedoPath))
                {
                    ConfigureTexture(albedoPath, isNormal: false, sRGB: true, alphaTransparency: false, maxSize: 2048);
                    Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
                    if (tex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                }

                if (!string.IsNullOrEmpty(normalPath))
                {
                    ConfigureTexture(normalPath, isNormal: true, sRGB: false, alphaTransparency: false, maxSize: 2048);
                    Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                    if (tex != null && mat.HasProperty("_BumpMap"))
                    {
                        mat.SetTexture("_BumpMap", tex);
                        mat.SetFloat("_BumpScale", 1.25f);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                }

                if (!string.IsNullOrEmpty(metallicSmoothPath))
                {
                    ConfigureTexture(metallicSmoothPath, isNormal: false, sRGB: false, alphaTransparency: false, maxSize: 2048);
                    Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(metallicSmoothPath);
                    if (tex != null && mat.HasProperty("_MetallicGlossMap"))
                    {
                        mat.SetTexture("_MetallicGlossMap", tex);
                        mat.SetFloat("_Metallic", 1.0f);
                        mat.SetFloat("_Smoothness", isRider ? 0.92f : 1.08f);
                        mat.SetFloat("_SmoothnessTextureChannel", 0f);
                        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    }
                }

                if (!isRider && mat.HasProperty("_ClearCoatMask"))
                {
                    mat.SetFloat("_ClearCoatMask", 0.35f);
                    mat.SetFloat("_ClearCoatSmoothness", 0.85f);
                }

                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Double-sided safety for sculpted folds/spokes
                if (mat.HasProperty("_EnvironmentReflections")) mat.SetFloat("_EnvironmentReflections", 1f);
                EditorUtility.SetDirty(mat);
                Debug.Log($"[GlbRiderSetup] Extracted & built Hero URP PBR material: {matOutPath}");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GlbRiderSetup] Hero PBR extraction fallback for {prefix}: {ex.Message}");
            }

            return mat;
        }

        private static void ConvertGltfMetallicRoughnessToUrp(byte[] rawBytes, string outPath)
        {
            Texture2D src = new Texture2D(2, 2, TextureFormat.RGBA32, false, linear: true);
            if (!src.LoadImage(rawBytes))
            {
                UnityEngine.Object.DestroyImmediate(src);
                return;
            }

            Color32[] pixels = src.GetPixels32();
            Color32[] converted = new Color32[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                // glTF: B = Metallic, G = Roughness -> Unity URP _MetallicGlossMap: RGB = Metallic, A = Smoothness
                byte metallic = pixels[i].b;
                float roughness = pixels[i].g / 255f;
                float smoothness = Mathf.Clamp01((1.0f - roughness) * 1.08f);
                byte smoothByte = (byte)Mathf.RoundToInt(smoothness * 255f);
                converted[i] = new Color32(metallic, metallic, metallic, smoothByte);
            }

            Texture2D dst = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, linear: true);
            dst.SetPixels32(converted);
            dst.Apply();
            File.WriteAllBytes(outPath, dst.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(src);
            UnityEngine.Object.DestroyImmediate(dst);
        }

        private static void ConfigureTexture(string path, bool isNormal, bool sRGB, bool alphaTransparency, int maxSize)
        {
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            imp.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (!isNormal)
            {
                imp.sRGBTexture = sRGB;
                imp.alphaIsTransparency = alphaTransparency;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
            }
            imp.mipmapEnabled = true;
            imp.maxTextureSize = maxSize;
            imp.filterMode = FilterMode.Trilinear;
            imp.SaveAndReimport();
        }

        public static void ApplyHeroMaterial(GameObject root, Material mat)
        {
            if (root == null || mat == null) return;
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Material[] mats = new Material[rends[i].sharedMaterials.Length];
                for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                rends[i].sharedMaterials = mats;
            }
        }

        [MenuItem("RidersMobile/Setup GLB Rider, Bike And Hoverboard")]
        public static void Setup()
        {
            DecodeMissingModelsSync();
            EnsureFolder(PrefabsFolder);
            EnsureGlTFShaderIncluded();
            ExtractAndBuildHeroUrpMaterials(out Material heroBikeMat, out Material heroRiderMat);

            GameObject bikePrefab = LoadGlbPrefab("mountain_bike");
            GameObject hoverPrefab = LoadGlbPrefab("hoverboard");
            GameObject riderPrefab = LoadGlbPrefab("rider_character");
            if (bikePrefab == null || hoverPrefab == null || riderPrefab == null)
            {
                Debug.LogError("[GlbRiderSetup] Missing GLB import in " + GlbFolder);
                return;
            }

            GameObject hoverOrientedPrefab = BuildOrientedHoverboardPrefab(hoverPrefab);
            AnimatorController controller = BuildRiderController();

            GameObject rigRoot = PrefabUtility.LoadPrefabContents(PlayerRigPath);
            try
            {
                rigRoot.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                rigRoot.transform.localScale = Vector3.one;

                Transform bikeVisual = FindDeep(rigRoot.transform, "BikeVisual");
                Transform hoverVisual = FindDeep(rigRoot.transform, "HoverboardVisual");

                if (bikeVisual != null)
                {
                    bikeVisual.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    bikeVisual.localScale = Vector3.one;
                    ClearNonVfxChildren(bikeVisual);
                    GameObject bikeInst = InstantiateChild(bikePrefab, bikeVisual, "mountain_bike");
                    StripColliders(bikeInst);
                    ForceAlwaysUpdateRenderers(bikeInst);
                    ApplyHeroMaterial(bikeInst, heroBikeMat);
                    EnsureGroundedLocalY(bikeInst, rigRoot.transform, 0f);
                    bikeVisual.gameObject.SetActive(true);
                }

                if (hoverVisual != null)
                {
                    hoverVisual.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    hoverVisual.localScale = Vector3.one;
                    ClearNonVfxChildren(hoverVisual);
                    GameObject hoverInst = InstantiateChild(
                        hoverOrientedPrefab != null ? hoverOrientedPrefab : hoverPrefab,
                        hoverVisual,
                        "hoverboard");
                    StripColliders(hoverInst);
                    ForceAlwaysUpdateRenderers(hoverInst);
                    hoverVisual.gameObject.SetActive(false);
                }

                Transform oldRider = FindDeep(rigRoot.transform, "rider_character");
                if (oldRider != null) UnityEngine.Object.DestroyImmediate(oldRider.gameObject);

                GameObject rider = InstantiateChild(riderPrefab, rigRoot.transform, "rider_character");
                StripColliders(rider);
                ForceAlwaysUpdateRenderers(rider);
                ApplyHeroMaterial(rider, heroRiderMat);
                EnsureGroundedLocalY(rider, rigRoot.transform, 0f);

                Animator animator = rider.GetComponentInChildren<Animator>(true);
                if (animator == null) animator = rider.AddComponent<Animator>();
                if (controller != null) animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                BikeController bikeCtrl = rigRoot.GetComponent<BikeController>();
                if (bikeCtrl != null) bikeCtrl.SetVisualReferences(bikeVisual, null, null, null);

                RiderAnimationDriver driver = rigRoot.GetComponent<RiderAnimationDriver>();
                if (driver == null) driver = rigRoot.AddComponent<RiderAnimationDriver>();
                driver.Configure(animator, rider.transform, bikeVisual, hoverVisual, demoMode: false);

                PrefabUtility.SaveAsPrefabAsset(rigRoot, PlayerRigPath);
                Debug.Log("[GlbRiderSetup] PlayerRig wired with extracted Hero PBR materials & Zero-Twist IK RiderAnimationDriver.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(rigRoot);
            }

            UpdatePaletteAsset(bikePrefab, hoverOrientedPrefab ?? hoverPrefab, riderPrefab, null, null);
        }

        [MenuItem("RidersMobile/Build Environment Prefabs From GLB")]
        public static void BuildEnvironmentPrefabs()
        {
            DecodeMissingModelsSync();
            EnsureFolder(PrefabsFolder);
            EnsureFolder(MaterialsFolder);
            EnsureGlTFShaderIncluded();

            string[] names =
            {
                "pine_tree_green", "pine_tree_snowy",
                "rock_alpine", "rock_canyon", "jump_ramp_wood"
            };

            Shader foliageShader = Shader.Find("RidersMobile/URP_FoliageSSS");
            Material pineNeedlesMat = null;
            Material pineNeedlesDarkMat = null;

            GameObject treeGreen = null;
            GameObject treeSnowy = null;
            GameObject rockAlpine = null;
            GameObject rockCanyon = null;

            foreach (string name in names)
            {
                GameObject source = LoadGlbPrefab(name);
                if (source == null) continue;

                GameObject wrapper = new GameObject(name);
                GameObject child = (GameObject)PrefabUtility.InstantiatePrefab(source, wrapper.transform);
                child.name = name + "_mesh";
                child.transform.localPosition = Vector3.zero;
                child.transform.localRotation = name == "jump_ramp_wood" ? Quaternion.Euler(0f, -90f, 0f) : Quaternion.identity;
                child.transform.localScale = Vector3.one;

                StripColliders(wrapper);

                if ((name == "pine_tree_green" || name == "pine_tree_snowy") && foliageShader != null)
                {
                    ApplyFoliageSssToTree(wrapper, foliageShader, ref pineNeedlesMat, ref pineNeedlesDarkMat);
                }

                if (TryComputeBounds(wrapper, out Bounds b))
                {
                    child.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);
                }

                string outPath = PrefabsFolder + "/" + name + ".prefab";
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(wrapper, outPath);
                UnityEngine.Object.DestroyImmediate(wrapper);

                if (name == "pine_tree_green") treeGreen = saved;
                else if (name == "pine_tree_snowy") treeSnowy = saved;
                else if (name == "rock_alpine") rockAlpine = saved;
                else if (name == "rock_canyon") rockCanyon = saved;
            }

            UpdatePaletteAsset(null, null, null, CompactArray(treeGreen, treeSnowy), CompactArray(rockAlpine, rockCanyon));
            AssetDatabase.SaveAssets();
        }

        public static void EnsureGlTFShaderIncluded()
        {
            string[] shaderNames =
            {
                "Shader Graphs/glTF-pbrMetallicRoughness",
                "RidersMobile/URP_BiomeTerrainPBR",
                "RidersMobile/URP_FoliageSSS",
                "RidersMobile/URP_RadialSpeedBlur",
                "RidersMobile/URP_PlanarReflectiveSurface",
                "RidersMobile/URP_VolumetricLightBeam",
                "RidersMobile/URP_HeroClothWind",
                "RidersMobile/URP_InstancedGrassWind"
            };

            UnityEngine.Object[] gfxAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gfxAssets == null || gfxAssets.Length == 0) return;

            SerializedObject gfxSO = new SerializedObject(gfxAssets[0]);
            SerializedProperty listProp = gfxSO.FindProperty("m_AlwaysIncludedShaders");
            if (listProp == null) return;

            bool changed = false;
            foreach (string sName in shaderNames)
            {
                Shader shader = Shader.Find(sName);
                if (shader == null) continue;
                bool exists = false;
                for (int i = 0; i < listProp.arraySize; i++)
                {
                    if (listProp.GetArrayElementAtIndex(i).objectReferenceValue == shader) { exists = true; break; }
                }
                if (!exists)
                {
                    int idx = listProp.arraySize;
                    listProp.InsertArrayElementAtIndex(idx);
                    listProp.GetArrayElementAtIndex(idx).objectReferenceValue = shader;
                    changed = true;
                }
            }
            if (changed) { gfxSO.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets(); }
        }

        private static void ApplyFoliageSssToTree(
            GameObject root, Shader foliageShader, ref Material needlesMat, ref Material needlesDarkMat)
        {
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in rends)
            {
                Material[] mats = r.sharedMaterials;
                bool modified = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null) continue;
                    string mName = m.name.ToLowerInvariant();
                    if (!mName.Contains("needle") && !mName.Contains("foliage") && !mName.Contains("leaf")) continue;

                    if (mName.Contains("dark"))
                    {
                        if (needlesDarkMat == null)
                            needlesDarkMat = CreateOrUpdateFoliageMaterial($"{MaterialsFolder}/Mat_GLB_PineNeedlesDark.mat", m, foliageShader, new Color(0.32f, 0.68f, 0.24f), 0.78f);
                        mats[i] = needlesDarkMat;
                        modified = true;
                    }
                    else
                    {
                        if (needlesMat == null)
                            needlesMat = CreateOrUpdateFoliageMaterial($"{MaterialsFolder}/Mat_GLB_PineNeedles.mat", m, foliageShader, new Color(0.48f, 0.84f, 0.27f), 0.98f);
                        mats[i] = needlesMat;
                        modified = true;
                    }
                }
                if (modified) r.sharedMaterials = mats;
            }
        }

        private static Material CreateOrUpdateFoliageMaterial(string assetPath, Material glbSource, Shader foliageShader, Color sssColor, float sssScale)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null) { mat = new Material(foliageShader) { name = Path.GetFileNameWithoutExtension(assetPath) }; AssetDatabase.CreateAsset(mat, assetPath); }
            else if (mat.shader != foliageShader) mat.shader = foliageShader;

            Texture baseTex = glbSource.HasProperty("baseColorTexture") ? glbSource.GetTexture("baseColorTexture") : null;
            if (baseTex == null && glbSource.HasProperty("_BaseMap")) baseTex = glbSource.GetTexture("_BaseMap");
            if (baseTex == null && glbSource.HasProperty("_MainTex")) baseTex = glbSource.GetTexture("_MainTex");

            Color baseCol = glbSource.HasProperty("baseColorFactor") ? glbSource.GetColor("baseColorFactor")
                          : (glbSource.HasProperty("_BaseColor") ? glbSource.GetColor("_BaseColor") : Color.white);

            if (baseTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_SSSColor")) mat.SetColor("_SSSColor", sssColor);
            if (mat.HasProperty("_SSSScale")) mat.SetFloat("_SSSScale", sssScale);
            if (mat.HasProperty("_SSSPower")) mat.SetFloat("_SSSPower", 3.0f);
            if (mat.HasProperty("_SSSDistortion")) mat.SetFloat("_SSSDistortion", 0.45f);
            if (mat.HasProperty("_WindSway")) mat.SetFloat("_WindSway", 0.12f);
            if (mat.HasProperty("_WindSpeed")) mat.SetFloat("_WindSpeed", 1.8f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject BuildOrientedHoverboardPrefab(GameObject hoverSource)
        {
            if (hoverSource == null) return null;
            GameObject wrapper = new GameObject("hoverboard_oriented");
            GameObject child = (GameObject)PrefabUtility.InstantiatePrefab(hoverSource, wrapper.transform);
            child.name = "hoverboard_mesh";
            child.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            child.transform.localScale = Vector3.one;
            StripColliders(wrapper);

            if (TryComputeBounds(wrapper, out Bounds b))
            {
                if (b.size.x > b.size.z * 1.1f)
                {
                    child.transform.Rotate(0f, 90f, 0f, Space.World);
                    TryComputeBounds(wrapper, out b);
                }
                child.transform.position += new Vector3(-b.center.x, -b.min.y + 0.03f, -b.center.z);
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(wrapper, HoverOrientedPrefabPath);
            UnityEngine.Object.DestroyImmediate(wrapper);
            return saved;
        }

        private static AnimatorController BuildRiderController()
        {
            EnsureFolder(ClipsFolder);
            string glbPath = GlbFolder + "/rider_character.glb";
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(glbPath);

            if (File.Exists(ControllerPath)) AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;

            foreach (string clipName in RiderClips)
            {
                AnimationClip sourceClip = null;
                foreach (UnityEngine.Object sub in subAssets)
                {
                    if (sub is AnimationClip candidate && candidate.name == clipName) { sourceClip = candidate; break; }
                }
                if (sourceClip == null) continue;

                string clipAssetPath = ClipsFolder + "/" + clipName + ".anim";
                if (File.Exists(clipAssetPath)) AssetDatabase.DeleteAsset(clipAssetPath);

                AnimationClip writableClip = UnityEngine.Object.Instantiate(sourceClip);
                writableClip.name = clipName;
                AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(writableClip);
                settings.loopTime = clipName != "SwitchToHoverboard";
                AnimationUtility.SetAnimationClipSettings(writableClip, settings);
                AssetDatabase.CreateAsset(writableClip, clipAssetPath);

                AnimatorState state = stateMachine.AddState(clipName);
                state.motion = writableClip;
                if (clipName == "RidePose") stateMachine.defaultState = state;
            }

            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void UpdatePaletteAsset(GameObject bikePrefab, GameObject hoverPrefab, GameObject riderPrefab, GameObject[] pineTrees, GameObject[] rocks)
        {
            AssetSwapPalette palette = AssetDatabase.LoadAssetAtPath<AssetSwapPalette>(PaletteAssetPath);
            if (palette == null)
            {
                palette = ScriptableObject.CreateInstance<AssetSwapPalette>();
                AssetDatabase.CreateAsset(palette, PaletteAssetPath);
            }
            if (bikePrefab != null) palette.CustomBikePrefab = bikePrefab;
            if (hoverPrefab != null) palette.CustomHoverboardPrefab = hoverPrefab;
            if (riderPrefab != null) palette.CustomRiderPrefab = riderPrefab;
            if (pineTrees != null && pineTrees.Length > 0) palette.PineTreePrefabs = pineTrees;
            if (rocks != null && rocks.Length > 0) palette.RockPrefabs = rocks;
            EditorUtility.SetDirty(palette);
            AssetDatabase.SaveAssets();
        }

        private static GameObject LoadGlbPrefab(string fileName) => AssetDatabase.LoadAssetAtPath<GameObject>(GlbFolder + "/" + fileName + ".glb");

        private static GameObject InstantiateChild(GameObject prefab, Transform parent, string name)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            instance.transform.localScale = Vector3.one;
            return instance;
        }

        private static void ClearNonVfxChildren(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform child = root.GetChild(i);
                if (!child.name.StartsWith("VFX_")) UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        private static void StripColliders(GameObject root)
        {
            Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++) UnityEngine.Object.DestroyImmediate(colliders[i]);
        }

        private static void ForceAlwaysUpdateRenderers(GameObject root)
        {
            SkinnedMeshRenderer[] skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++) skinned[i].updateWhenOffscreen = true;
        }

        private static void EnsureGroundedLocalY(GameObject child, Transform referenceRoot, float targetLocalMinY)
        {
            if (TryComputeBounds(child, out Bounds b))
            {
                float currentLocalMinY = b.min.y - referenceRoot.position.y;
                float deltaY = targetLocalMinY - currentLocalMinY;
                if (Mathf.Abs(deltaY) > 0.002f && Mathf.Abs(deltaY) < 5f)
                {
                    Vector3 lp = child.transform.localPosition;
                    lp.y += deltaY;
                    child.transform.localPosition = lp;
                }
            }
        }

        private static bool TryComputeBounds(GameObject root, out Bounds result)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) { result = new Bounds(Vector3.zero, Vector3.one); return false; }
            result = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) result.Encapsulate(renderers[i].bounds);
            return true;
        }

        private static GameObject[] CompactArray(params GameObject[] items)
        {
            var list = new List<GameObject>();
            foreach (GameObject g in items) if (g != null) list.Add(g);
            return list.ToArray();
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (!Directory.Exists(assetFolderPath)) { Directory.CreateDirectory(assetFolderPath); AssetDatabase.Refresh(); }
        }

        private static Transform FindDeep(Transform root, string targetName)
        {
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
