using System;
using System.Collections.Generic;
using System.IO;
using RidersMobile.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace RidersMobile.EditorTools
{
    /// <summary>
    /// Integrates open MIT Mixamo-rigged humanoid GLBs (Michelle, Soldier, Xbot):
    ///   - Extracts embedded PNG/JPG textures -> URP_HeroClothWind materials
    ///   - Extracts embedded AnimationClips -> MixamoSpectator.controller
    ///   - Builds normalized, collider-free, +Z-facing 1.75m prefabs under Assets/_Game/Prefabs/Mixamo/
    /// </summary>
    public static class MixamoCharacterIntegrator
    {
        public const string MixamoDir = "Assets/_Game/Models/Mixamo";
        public const string TexturesOutDir = "Assets/_Game/Textures/Mixamo";
        public const string MaterialsOutDir = "Assets/_Game/Materials/Mixamo";
        public const string ClipsOutDir = "Assets/_Game/Models/Mixamo/Clips";
        public const string PrefabsOutDir = "Assets/_Game/Prefabs/Mixamo";
        public const string SpectatorControllerPath = "Assets/_Game/Models/Mixamo/MixamoSpectator.controller";

        public const string PrefabMichelle = "Assets/_Game/Prefabs/Mixamo/Mixamo_Michelle.prefab";
        public const string PrefabSoldier = "Assets/_Game/Prefabs/Mixamo/Mixamo_Soldier.prefab";
        public const string PrefabXbot = "Assets/_Game/Prefabs/Mixamo/Mixamo_Xbot.prefab";

        [Serializable]
        private class GlbRoot { public GlbImage[] images; public GlbBufferView[] bufferViews; }
        [Serializable]
        private class GlbImage { public string name; public string mimeType; public int bufferView; }
        [Serializable]
        private class GlbBufferView { public int byteOffset; public int byteLength; }

        [MenuItem("Tools/Integrate Mixamo Characters")]
        public static void IntegrateAll()
        {
            EnsureDir(TexturesOutDir);
            EnsureDir(MaterialsOutDir);
            EnsureDir(ClipsOutDir);
            EnsureDir(PrefabsOutDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            BuildSpectatorController();

            BuildCharacterPrefab("Mixamo_Michelle", PrefabMichelle, new Color(0.95f, 0.96f, 0.98f), metallic: 0.05f, smoothness: 0.42f);
            BuildCharacterPrefab("Mixamo_Soldier", PrefabSoldier, new Color(0.92f, 0.94f, 0.96f), metallic: 0.25f, smoothness: 0.48f);
            BuildCharacterPrefab("Mixamo_Xbot", PrefabXbot, new Color(0.24f, 0.78f, 1.00f), metallic: 0.72f, smoothness: 0.76f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MixamoCharacterIntegrator] Integrated Michelle, Soldier & Xbot Mixamo-rigged prefabs + SpectatorController.");
        }

        private static void BuildSpectatorController()
        {
            if (File.Exists(SpectatorControllerPath)) AssetDatabase.DeleteAsset(SpectatorControllerPath);
            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(SpectatorControllerPath);
            var sm = ctrl.layers[0].stateMachine;

            string[] glbSources =
            {
                $"{MixamoDir}/Mixamo_Michelle.glb",
                $"{MixamoDir}/Mixamo_Soldier.glb",
                $"{MixamoDir}/Mixamo_Xbot.glb"
            };
            string[] preferredClips = { "SambaDance", "Idle", "idle", "agree" };

            bool addedAny = false;
            foreach (string src in glbSources)
            {
                if (!File.Exists(src)) continue;
                UnityEngine.Object[] subs = AssetDatabase.LoadAllAssetsAtPath(src);
                foreach (UnityEngine.Object s in subs)
                {
                    if (!(s is AnimationClip clip)) continue;
                    bool wanted = false;
                    foreach (string p in preferredClips) if (clip.name == p) { wanted = true; break; }
                    if (!wanted) continue;

                    string outClip = $"{ClipsOutDir}/{Path.GetFileNameWithoutExtension(src)}_{clip.name}.anim";
                    if (File.Exists(outClip)) AssetDatabase.DeleteAsset(outClip);
                    AnimationClip copy = UnityEngine.Object.Instantiate(clip);
                    copy.name = clip.name;
                    var settings = AnimationUtility.GetAnimationClipSettings(copy);
                    settings.loopTime = true;
                    AnimationUtility.SetAnimationClipSettings(copy, settings);
                    AssetDatabase.CreateAsset(copy, outClip);

                    AnimatorState st = sm.AddState($"{Path.GetFileNameWithoutExtension(src)}_{clip.name}");
                    st.motion = copy;
                    if (!addedAny) { sm.defaultState = st; addedAny = true; }
                    break;
                }
            }
            AssetDatabase.SaveAssets();
        }

        private static void BuildCharacterPrefab(string baseName, string outPrefabPath, Color fallbackTint, float metallic, float smoothness)
        {
            string glbPath = $"{MixamoDir}/{baseName}.glb";
            if (!File.Exists(glbPath))
            {
                Debug.LogWarning($"[MixamoCharacterIntegrator] Missing {glbPath}");
                return;
            }

            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (src == null)
            {
                Debug.LogWarning($"[MixamoCharacterIntegrator] Failed to load imported GLB {glbPath}");
                return;
            }

            Material mat = ExtractOrCreateMaterial(glbPath, baseName, fallbackTint, metallic, smoothness);

            GameObject wrapper = new GameObject(baseName);
            GameObject child = (GameObject)PrefabUtility.InstantiatePrefab(src, wrapper.transform);
            child.name = $"{baseName}_mesh";
            child.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            child.transform.localScale = Vector3.one;

            foreach (Collider c in wrapper.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (SkinnedMeshRenderer smr in wrapper.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                if (mat != null)
                {
                    Material[] mats = new Material[smr.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    smr.sharedMaterials = mats;
                }
            }
            foreach (MeshRenderer mr in wrapper.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mat != null)
                {
                    Material[] mats = new Material[mr.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    mr.sharedMaterials = mats;
                }
            }

            // Normalize height to 1.75m and ground feet cleanly at y=0
            if (TryComputeBounds(wrapper, out Bounds b) && b.size.y > 0.05f)
            {
                float s = 1.75f / b.size.y;
                child.transform.localScale *= s;
                if (TryComputeBounds(wrapper, out Bounds sb))
                {
                    child.transform.position += new Vector3(-sb.center.x, -sb.min.y, -sb.center.z);
                }
            }

            Animator anim = wrapper.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            PrefabUtility.SaveAsPrefabAsset(wrapper, outPrefabPath);
            UnityEngine.Object.DestroyImmediate(wrapper);
            Debug.Log($"[MixamoCharacterIntegrator] Built normalized Mixamo prefab -> {outPrefabPath}");
        }

        private static Material ExtractOrCreateMaterial(string glbPath, string prefix, Color baseTint, float metallic, float smoothness)
        {
            string matPath = $"{MaterialsOutDir}/Mat_{prefix}.mat";
            Shader sh = Shader.Find("RidersMobile/URP_HeroClothWind") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(sh) { name = $"Mat_{prefix}" }; AssetDatabase.CreateAsset(mat, matPath); }
            else if (mat.shader != sh) mat.shader = sh;

            try
            {
                byte[] bytes = File.ReadAllBytes(glbPath);
                if (bytes.Length >= 28)
                {
                    int jsonLen = BitConverter.ToInt32(bytes, 12);
                    string jsonStr = System.Text.Encoding.UTF8.GetString(bytes, 20, jsonLen);
                    int binHeader = 20 + jsonLen;
                    while (binHeader % 4 != 0) binHeader++;
                    int binStart = binHeader + 8;

                    GlbRoot doc = JsonUtility.FromJson<GlbRoot>(jsonStr);
                    string albedoOut = null;
                    string normalOut = null;

                    if (doc != null && doc.images != null && doc.bufferViews != null)
                    {
                        foreach (GlbImage img in doc.images)
                        {
                            if (img == null || img.bufferView < 0 || img.bufferView >= doc.bufferViews.Length) continue;
                            GlbBufferView bv = doc.bufferViews[img.bufferView];
                            if (binStart + bv.byteOffset + bv.byteLength > bytes.Length) continue;

                            byte[] imgData = new byte[bv.byteLength];
                            Buffer.BlockCopy(bytes, binStart + bv.byteOffset, imgData, 0, bv.byteLength);
                            string nl = (img.name ?? string.Empty).ToLowerInvariant();
                            string ext = img.mimeType == "image/jpeg" ? ".jpg" : ".png";

                            if (nl.Contains("normal"))
                            {
                                normalOut = $"{TexturesOutDir}/{prefix}_Normal{ext}";
                                File.WriteAllBytes(normalOut, imgData);
                            }
                            else if (nl.Contains("diffuse") || nl.Contains("albedo") || nl.Contains("base") || (albedoOut == null && !nl.Contains("gloss") && !nl.Contains("rough") && !nl.Contains("spec")))
                            {
                                albedoOut = $"{TexturesOutDir}/{prefix}_Albedo{ext}";
                                File.WriteAllBytes(albedoOut, imgData);
                            }
                        }
                    }

                    AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

                    if (!string.IsNullOrEmpty(albedoOut) && File.Exists(albedoOut))
                    {
                        ConfigureTex(albedoOut, isNormal: false);
                        Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoOut);
                        if (t != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", t);
                    }
                    if (!string.IsNullOrEmpty(normalOut) && File.Exists(normalOut))
                    {
                        ConfigureTex(normalOut, isNormal: true);
                        Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(normalOut);
                        if (t != null && mat.HasProperty("_BumpMap"))
                        {
                            mat.SetTexture("_BumpMap", t);
                            mat.SetFloat("_BumpScale", 1.15f);
                            mat.EnableKeyword("_NORMALMAP");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MixamoCharacterIntegrator] Texture extract fallback for {prefix}: {ex.Message}");
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseTint);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ConfigureTex(string path, bool isNormal)
        {
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            imp.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (!isNormal) imp.sRGBTexture = true;
            imp.mipmapEnabled = true;
            imp.maxTextureSize = 1024;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 1024;
            android.format = isNormal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
        }

        private static bool TryComputeBounds(GameObject root, out Bounds b)
        {
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends == null || rends.Length == 0) { b = new Bounds(Vector3.zero, Vector3.one); return false; }
            b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return true;
        }

        private static void EnsureDir(string dir) { if (!Directory.Exists(dir)) Directory.CreateDirectory(dir); }
    }
}
