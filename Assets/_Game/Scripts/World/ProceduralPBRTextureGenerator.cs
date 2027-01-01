using System.IO;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace RidersMobile.World
{
    public static class ProceduralPBRTextureGenerator
    {
        public const string TexturesDir = "Assets/_Game/Textures/Procedural";
        public const string MaterialsDir = "Assets/_Game/Materials";
        public const int TextureSize = 512;

        public struct PBRTextureSet
        {
            public Texture2D albedoSmooth;
            public Texture2D normalMap;
        }

        public struct GeneratedPBRAssets
        {
            public PBRTextureSet snow;
            public PBRTextureSet sandstone;
            public PBRTextureSet forestDirt;
            public PBRTextureSet alpineGranite;
            public PBRTextureSet iceTrail;
            public Texture2D contactShadowTex;

            public Material alpineTerrainMat;
            public Material canyonTerrainMat;
            public Material pineTerrainMat;
            public Material contactShadowMat;
        }

#if UNITY_EDITOR
        public static GeneratedPBRAssets GenerateAll()
        {
            EnsureDir(TexturesDir);
            EnsureDir(MaterialsDir);

            GeneratedPBRAssets assets = new GeneratedPBRAssets
            {
                snow = GenerateSnowSet(),
                sandstone = GenerateSandstoneSet(),
                forestDirt = GenerateForestDirtSet(),
                alpineGranite = GenerateAlpineGraniteSet(),
                iceTrail = GenerateIceTrailSet(),
                contactShadowTex = GenerateContactShadowTexture()
            };

            assets.alpineTerrainMat = CreateOrUpdateBiomeTerrainMaterial(
                "Mat_Terrain_AlpinePeaks",
                assets.snow, new Color(0.95f, 0.98f, 1.00f),
                assets.alpineGranite, new Color(0.62f, 0.68f, 0.78f),
                assets.iceTrail, new Color(0.84f, 0.94f, 1.00f),
                uvScale: 0.085f, cliffScale: 0.048f, normalStrength: 1.05f,
                cliffSlopeThreshold: 0.24f, cliffSlopeSharpness: 5.5f,
                vertexAOStrength: 0.85f, reflectionStrength: 1.15f,
                sssColor: new Color(0.72f, 0.91f, 1.00f), sssPower: 3.2f, sssScale: 0.75f);

            assets.canyonTerrainMat = CreateOrUpdateBiomeTerrainMaterial(
                "Mat_Terrain_RedCanyon",
                assets.sandstone, new Color(1.00f, 0.86f, 0.74f),
                assets.sandstone, new Color(0.64f, 0.34f, 0.24f),
                assets.sandstone, new Color(0.96f, 0.76f, 0.56f),
                uvScale: 0.075f, cliffScale: 0.042f, normalStrength: 1.25f,
                cliffSlopeThreshold: 0.22f, cliffSlopeSharpness: 5.0f,
                vertexAOStrength: 0.90f, reflectionStrength: 0.55f,
                sssColor: new Color(1.00f, 0.48f, 0.27f), sssPower: 3.8f, sssScale: 0.55f);

            assets.pineTerrainMat = CreateOrUpdateBiomeTerrainMaterial(
                "Mat_Terrain_PineValley",
                assets.forestDirt, new Color(0.58f, 0.82f, 0.54f),
                assets.alpineGranite, new Color(0.56f, 0.62f, 0.58f),
                assets.forestDirt, new Color(0.92f, 0.78f, 0.62f),
                uvScale: 0.082f, cliffScale: 0.046f, normalStrength: 1.15f,
                cliffSlopeThreshold: 0.26f, cliffSlopeSharpness: 5.2f,
                vertexAOStrength: 0.88f, reflectionStrength: 0.60f,
                sssColor: new Color(0.48f, 0.84f, 0.27f), sssPower: 3.6f, sssScale: 0.42f);

            assets.contactShadowMat = CreateOrUpdateContactShadowMaterial(assets.contactShadowTex);

            // Upgrade URP/Lit fallback/prop materials to use albedo-alpha smoothness & Sobel normal maps
            UpgradeUrpLitMaterial($"{MaterialsDir}/Mat_SnowSlope.mat", assets.snow, new Color(0.96f, 0.98f, 1.00f), 0.55f);
            UpgradeUrpLitMaterial($"{MaterialsDir}/Mat_RockCliff.mat", assets.alpineGranite, new Color(0.62f, 0.68f, 0.76f), 1.05f);
            UpgradeUrpLitMaterial($"{MaterialsDir}/Mat_CanyonSlope.mat", assets.sandstone, new Color(1.00f, 0.84f, 0.72f), 0.85f);
            UpgradeUrpLitMaterial($"{MaterialsDir}/Mat_CanyonCliff.mat", assets.sandstone, new Color(0.62f, 0.30f, 0.20f), 1.15f);
            UpgradeUrpLitMaterial($"{MaterialsDir}/Mat_PineSlope.mat", assets.forestDirt, new Color(0.58f, 0.84f, 0.52f), 0.75f);
            UpgradeUrpLitMaterial($"{MaterialsDir}/Mat_PineCliff.mat", assets.alpineGranite, new Color(0.54f, 0.60f, 0.56f), 1.00f);

            AssetDatabase.SaveAssets();
            return assets;
        }

        private static PBRTextureSet GenerateSnowSet()
        {
            string albedoPath = $"{TexturesDir}/Snow_AlbedoSmooth.png";
            string normalPath = $"{TexturesDir}/Snow_Normal.png";

            int n = TextureSize;
            Color[] albedo = new Color[n * n];
            float[,] height = new float[n, n];

            for (int y = 0; y < n; y++)
            {
                float v = y / (float)n;
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n;
                    float macro = TileFbm(u, v, 4, 4, 11);
                    float drift = TileFbm(u * 2f, v * 0.5f, 8, 2, 23);
                    float grain = TileValueNoise(u, v, 64, 64, 37);
                    float sparkle = Hash2D(x, y, 101);
                    float sparkleMask = sparkle > 0.986f ? 1f : 0f;

                    float h = macro * 0.52f + drift * 0.32f + grain * 0.16f;
                    height[x, y] = h;

                    Color c = Color.Lerp(new Color(0.79f, 0.87f, 0.95f), new Color(0.96f, 0.98f, 1.00f), Mathf.Clamp01(h));
                    c = Color.Lerp(c, new Color(1.00f, 1.00f, 1.00f), sparkleMask * 0.65f);

                    // Physical roughness 0.15..0.35 (ice crystals drop down to 0.12) -> Smoothness = 1 - roughness
                    float roughness = Mathf.Lerp(0.35f, 0.15f, h * 0.7f + grain * 0.3f);
                    if (sparkleMask > 0.5f) roughness = 0.10f;
                    c.a = Mathf.Clamp01(1f - roughness);

                    albedo[y * n + x] = c;
                }
            }

            WriteTexturePng(albedo, n, n, albedoPath);
            WriteSobelNormalPng(height, n, 2.2f, normalPath);

            return new PBRTextureSet
            {
                albedoSmooth = ImportAlbedoSmooth(albedoPath),
                normalMap = ImportNormalMap(normalPath)
            };
        }

        private static PBRTextureSet GenerateSandstoneSet()
        {
            string albedoPath = $"{TexturesDir}/Sandstone_AlbedoSmooth.png";
            string normalPath = $"{TexturesDir}/Sandstone_Normal.png";

            int n = TextureSize;
            Color[] albedo = new Color[n * n];
            float[,] height = new float[n, n];

            for (int y = 0; y < n; y++)
            {
                float v = y / (float)n;
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n;
                    float warp = (TileFbm(u, v, 3, 3, 41) - 0.5f) * 0.14f;
                    float bandV = Mathf.Repeat(v + warp, 1f);
                    float strata = 0.5f + 0.5f * Mathf.Sin(bandV * Mathf.PI * 2f * 6f);
                    float fineBand = 0.5f + 0.5f * Mathf.Sin(bandV * Mathf.PI * 2f * 19f + 1.3f);
                    float detail = TileFbm(u, v, 10, 4, 59);
                    float grit = TileValueNoise(u, v, 72, 72, 73);

                    float h = strata * 0.45f + fineBand * 0.22f + detail * 0.23f + grit * 0.10f;
                    height[x, y] = h;

                    Color deep = new Color(0.50f, 0.19f, 0.12f);
                    Color mid = new Color(0.79f, 0.36f, 0.21f);
                    Color warm = new Color(0.90f, 0.56f, 0.32f);
                    Color c = h < 0.5f ? Color.Lerp(deep, mid, h * 2f) : Color.Lerp(mid, warm, (h - 0.5f) * 2f);
                    c *= Mathf.Lerp(0.90f, 1.08f, grit);

                    // Sandstone high roughness 0.75..0.92 -> Smoothness = 0.08..0.25
                    float roughness = Mathf.Lerp(0.92f, 0.75f, strata * 0.4f + fineBand * 0.3f + grit * 0.3f);
                    c.a = Mathf.Clamp01(1f - roughness);

                    albedo[y * n + x] = c;
                }
            }

            WriteTexturePng(albedo, n, n, albedoPath);
            WriteSobelNormalPng(height, n, 4.2f, normalPath);

            return new PBRTextureSet
            {
                albedoSmooth = ImportAlbedoSmooth(albedoPath),
                normalMap = ImportNormalMap(normalPath)
            };
        }

        private static PBRTextureSet GenerateForestDirtSet()
        {
            string albedoPath = $"{TexturesDir}/ForestDirt_AlbedoSmooth.png";
            string normalPath = $"{TexturesDir}/ForestDirt_Normal.png";

            int n = TextureSize;
            Color[] albedo = new Color[n * n];
            float[,] height = new float[n, n];

            for (int y = 0; y < n; y++)
            {
                float v = y / (float)n;
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n;
                    float soil = TileFbm(u, v, 5, 4, 89);
                    float mossPatch = Mathf.Clamp01((TileFbm(u, v, 6, 3, 107) - 0.46f) * 3.1f);
                    float needle = TileValueNoise(u, v, 64, 16, 131);
                    float pebbles = TileValueNoise(u, v, 48, 48, 151);

                    float h = soil * 0.52f + pebbles * 0.28f + needle * 0.20f;
                    height[x, y] = h;

                    Color dirtDark = new Color(0.22f, 0.16f, 0.11f);
                    Color dirtWarm = new Color(0.42f, 0.30f, 0.18f);
                    Color moss = new Color(0.18f, 0.34f, 0.16f);
                    Color needleTint = new Color(0.48f, 0.31f, 0.16f);

                    Color c = Color.Lerp(dirtDark, dirtWarm, soil);
                    c = Color.Lerp(c, moss, mossPatch * 0.72f);
                    if (needle > 0.78f) c = Color.Lerp(c, needleTint, 0.55f);

                    // Forest dirt/loam roughness 0.75..0.92 -> Smoothness = 0.08..0.25
                    float roughness = Mathf.Lerp(0.92f, 0.75f, pebbles * 0.5f + soil * 0.5f);
                    c.a = Mathf.Clamp01(1f - roughness);

                    albedo[y * n + x] = c;
                }
            }

            WriteTexturePng(albedo, n, n, albedoPath);
            WriteSobelNormalPng(height, n, 3.8f, normalPath);

            return new PBRTextureSet
            {
                albedoSmooth = ImportAlbedoSmooth(albedoPath),
                normalMap = ImportNormalMap(normalPath)
            };
        }

        private static PBRTextureSet GenerateAlpineGraniteSet()
        {
            string albedoPath = $"{TexturesDir}/AlpineGranite_AlbedoSmooth.png";
            string normalPath = $"{TexturesDir}/AlpineGranite_Normal.png";

            int n = TextureSize;
            Color[] albedo = new Color[n * n];
            float[,] height = new float[n, n];

            for (int y = 0; y < n; y++)
            {
                float v = y / (float)n;
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n;
                    float ridged = TileRidged(u, v, 4, 4, 173);
                    float rockMacro = TileFbm(u, v, 6, 4, 191);
                    float grain = TileValueNoise(u, v, 80, 80, 211);
                    float fracture = Mathf.Clamp01(1f - Mathf.Abs(ridged - 0.5f) * 6f);

                    float h = ridged * 0.50f + rockMacro * 0.34f + grain * 0.16f - fracture * 0.18f;
                    height[x, y] = Mathf.Clamp01(h);

                    Color slateDark = new Color(0.16f, 0.19f, 0.24f);
                    Color graniteMid = new Color(0.36f, 0.40f, 0.46f);
                    Color quartz = new Color(0.56f, 0.60f, 0.65f);

                    Color c = Color.Lerp(slateDark, graniteMid, Mathf.Clamp01(rockMacro * 0.7f + ridged * 0.3f));
                    c = Color.Lerp(c, quartz, Mathf.Clamp01((grain - 0.68f) * 3.0f) * 0.45f);
                    c *= Mathf.Lerp(1.0f, 0.68f, fracture);

                    // Exposed granite roughness 0.55..0.80 -> Smoothness = 0.20..0.45
                    float roughness = Mathf.Lerp(0.80f, 0.55f, ridged * 0.5f + grain * 0.5f);
                    roughness = Mathf.Clamp01(roughness + fracture * 0.10f);
                    c.a = Mathf.Clamp01(1f - roughness);

                    albedo[y * n + x] = c;
                }
            }

            WriteTexturePng(albedo, n, n, albedoPath);
            WriteSobelNormalPng(height, n, 5.2f, normalPath);

            return new PBRTextureSet
            {
                albedoSmooth = ImportAlbedoSmooth(albedoPath),
                normalMap = ImportNormalMap(normalPath)
            };
        }

        private static PBRTextureSet GenerateIceTrailSet()
        {
            string albedoPath = $"{TexturesDir}/IceTrail_AlbedoSmooth.png";
            string normalPath = $"{TexturesDir}/IceTrail_Normal.png";

            int n = TextureSize;
            Color[] albedo = new Color[n * n];
            float[,] height = new float[n, n];

            for (int y = 0; y < n; y++)
            {
                float v = y / (float)n;
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n;
                    // Longitudinal ski/bike tracks running down Z (v axis)
                    float grooves = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 2f * 8f + (TileFbm(u, v, 3, 2, 233) - 0.5f) * 1.4f);
                    float fineGroove = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 2f * 24f);
                    float baseIce = TileFbm(u, v, 6, 3, 251);
                    float h = baseIce * 0.48f + grooves * 0.34f + fineGroove * 0.18f;
                    height[x, y] = h;

                    Color iceBlue = new Color(0.66f, 0.82f, 0.94f);
                    Color packedSnow = new Color(0.92f, 0.96f, 1.00f);
                    Color c = Color.Lerp(iceBlue, packedSnow, grooves * 0.55f + baseIce * 0.45f);

                    // Glazed packed snow/ice roughness 0.12..0.28 -> Smoothness = 0.72..0.88
                    float roughness = Mathf.Lerp(0.28f, 0.12f, (1f - grooves) * 0.65f + baseIce * 0.35f);
                    c.a = Mathf.Clamp01(1f - roughness);

                    albedo[y * n + x] = c;
                }
            }

            WriteTexturePng(albedo, n, n, albedoPath);
            WriteSobelNormalPng(height, n, 2.8f, normalPath);

            return new PBRTextureSet
            {
                albedoSmooth = ImportAlbedoSmooth(albedoPath),
                normalMap = ImportNormalMap(normalPath)
            };
        }

        private static Texture2D GenerateContactShadowTexture()
        {
            string path = $"{TexturesDir}/ContactShadow_AO.png";
            const int n = 128;
            Color[] px = new Color[n * n];

            for (int y = 0; y < n; y++)
            {
                float ny = (y / (float)(n - 1)) * 2f - 1f;
                for (int x = 0; x < n; x++)
                {
                    float nx = (x / (float)(n - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.1f) * 0.72f;
                    px[y * n + x] = new Color(0.02f, 0.03f, 0.05f, a);
                }
            }

            WriteTexturePng(px, n, n, path);

            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.maxTextureSize = 128;
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material CreateOrUpdateBiomeTerrainMaterial(
            string matName,
            PBRTextureSet primary, Color primaryTint,
            PBRTextureSet cliff, Color cliffTint,
            PBRTextureSet trail, Color trailTint,
            float uvScale, float cliffScale, float normalStrength,
            float cliffSlopeThreshold, float cliffSlopeSharpness,
            float vertexAOStrength, float reflectionStrength,
            Color sssColor, float sssPower, float sssScale)
        {
            string path = $"{MaterialsDir}/{matName}.mat";
            Shader shader = Shader.Find("RidersMobile/URP_BiomeTerrainPBR")
                         ?? Shader.Find("RidersMobile/BiomeTriplanarLit");
            if (shader == null)
            {
                Debug.LogWarning($"[ProceduralPBRTextureGenerator] Shader 'RidersMobile/URP_BiomeTerrainPBR' not found, falling back to URP/Lit for {matName}.");
                shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = matName };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_PrimaryMap")) mat.SetTexture("_PrimaryMap", primary.albedoSmooth);
            if (mat.HasProperty("_PrimaryNormal")) mat.SetTexture("_PrimaryNormal", primary.normalMap);
            if (mat.HasProperty("_PrimaryTint")) mat.SetColor("_PrimaryTint", primaryTint);

            if (mat.HasProperty("_CliffMap")) mat.SetTexture("_CliffMap", cliff.albedoSmooth);
            if (mat.HasProperty("_CliffNormal")) mat.SetTexture("_CliffNormal", cliff.normalMap);
            if (mat.HasProperty("_CliffTint")) mat.SetColor("_CliffTint", cliffTint);

            if (mat.HasProperty("_TrailMap")) mat.SetTexture("_TrailMap", trail.albedoSmooth);
            if (mat.HasProperty("_TrailNormal")) mat.SetTexture("_TrailNormal", trail.normalMap);
            if (mat.HasProperty("_TrailTint")) mat.SetColor("_TrailTint", trailTint);

            if (mat.HasProperty("_UvScale")) mat.SetFloat("_UvScale", uvScale);
            if (mat.HasProperty("_CliffScale")) mat.SetFloat("_CliffScale", cliffScale);
            if (mat.HasProperty("_NormalStrength")) mat.SetFloat("_NormalStrength", normalStrength);
            if (mat.HasProperty("_CliffSlopeThreshold")) mat.SetFloat("_CliffSlopeThreshold", cliffSlopeThreshold);
            if (mat.HasProperty("_CliffSlopeSharpness")) mat.SetFloat("_CliffSlopeSharpness", cliffSlopeSharpness);
            if (mat.HasProperty("_VertexAOStrength")) mat.SetFloat("_VertexAOStrength", vertexAOStrength);
            if (mat.HasProperty("_ReflectionStrength")) mat.SetFloat("_ReflectionStrength", reflectionStrength);

            // Fast Mobile Subsurface Scattering properties
            if (mat.HasProperty("_SSSColor")) mat.SetColor("_SSSColor", sssColor);
            if (mat.HasProperty("_SSSDistortion")) mat.SetFloat("_SSSDistortion", 0.42f);
            if (mat.HasProperty("_SSSPower")) mat.SetFloat("_SSSPower", sssPower);
            if (mat.HasProperty("_SSSScale")) mat.SetFloat("_SSSScale", sssScale);

            // Fallback URP/Lit props in case shader ever falls back
            if (mat.HasProperty("_BaseMap") && !mat.HasProperty("_PrimaryMap")) mat.SetTexture("_BaseMap", primary.albedoSmooth);
            if (mat.HasProperty("_BaseColor") && !mat.HasProperty("_PrimaryTint")) mat.SetColor("_BaseColor", primaryTint);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void UpgradeUrpLitMaterial(string path, PBRTextureSet pbr, Color tint, float bumpScale)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) return;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null && mat.shader != lit) mat.shader = lit;

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", pbr.albedoSmooth);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", pbr.normalMap);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }

            // Use Albedo Alpha channel for physically-based URP Smoothness (1.0 - roughness)
            if (mat.HasProperty("_SmoothnessTextureChannel")) mat.SetFloat("_SmoothnessTextureChannel", 1f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1.0f);
            mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");

            EditorUtility.SetDirty(mat);
        }

        private static Material CreateOrUpdateContactShadowMaterial(Texture2D shadowTex)
        {
            string path = $"{MaterialsDir}/Mat_ContactShadowAO.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = "Mat_ContactShadowAO" };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (shadowTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", shadowTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Double-sided safety
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void WriteTexturePng(Color[] pixels, int width, int height, string path)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false);
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        private static void WriteSobelNormalPng(float[,] h, int size, float strength, string path)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            Color[] px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                int ym = (y - 1 + size) % size;
                int yp = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xm = (x - 1 + size) % size;
                    int xp = (x + 1) % size;

                    // 3x3 Sobel filter
                    float tl = h[xm, yp]; float tc = h[x, yp]; float tr = h[xp, yp];
                    float ml = h[xm, y];                      float mr = h[xp, y];
                    float bl = h[xm, ym]; float bc = h[x, ym]; float br = h[xp, ym];

                    float dX = ((tr + 2f * mr + br) - (tl + 2f * ml + bl)) * strength;
                    float dY = ((tl + 2f * tc + tr) - (bl + 2f * bc + br)) * strength;

                    Vector3 normal = new Vector3(-dX, -dY, 1f).normalized;
                    px[y * size + x] = new Color(
                        normal.x * 0.5f + 0.5f,
                        normal.y * 0.5f + 0.5f,
                        normal.z * 0.5f + 0.5f,
                        1f);
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        private static Texture2D ImportAlbedoSmooth(string path)
        {
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = false; // Preserve RGB colors regardless of low alpha smoothness
                imp.mipmapEnabled = true;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 4;
                imp.maxTextureSize = TextureSize;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D ImportNormalMap(string path)
        {
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.mipmapEnabled = true;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 4;
                imp.maxTextureSize = TextureSize;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }
#endif

        // --- Seamlessly tileable deterministic periodic noise functions ---
        private static float TileFbm(float u, float v, int baseFreq, int octaves, int seed)
        {
            float sum = 0f;
            float amp = 0.5f;
            float norm = 0f;
            int freq = baseFreq;

            for (int i = 0; i < octaves; i++)
            {
                sum += TileValueNoise(u, v, freq, freq, seed + i * 31) * amp;
                norm += amp;
                freq *= 2;
                amp *= 0.5f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        private static float TileRidged(float u, float v, int baseFreq, int octaves, int seed)
        {
            float sum = 0f;
            float amp = 0.5f;
            float norm = 0f;
            int freq = baseFreq;

            for (int i = 0; i < octaves; i++)
            {
                float n = TileValueNoise(u, v, freq, freq, seed + i * 47);
                float r = 1f - Mathf.Abs(n * 2f - 1f);
                sum += (r * r) * amp;
                norm += amp;
                freq *= 2;
                amp *= 0.5f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        private static float TileValueNoise(float u, float v, int freqX, int freqY, int seed)
        {
            float x = Mathf.Repeat(u, 1f) * freqX;
            float y = Mathf.Repeat(v, 1f) * freqY;

            int x0 = Mathf.FloorToInt(x) % freqX;
            int y0 = Mathf.FloorToInt(y) % freqY;
            int x1 = (x0 + 1) % freqX;
            int y1 = (y0 + 1) % freqY;

            float fx = x - Mathf.Floor(x);
            float fy = y - Mathf.Floor(y);
            float sx = fx * fx * (3f - 2f * fx);
            float sy = fy * fy * (3f - 2f * fy);

            float n00 = Hash2D(x0, y0, seed);
            float n10 = Hash2D(x1, y0, seed);
            float n01 = Hash2D(x0, y1, seed);
            float n11 = Hash2D(x1, y1, seed);

            float nx0 = Mathf.Lerp(n00, n10, sx);
            float nx1 = Mathf.Lerp(n01, n11, sx);
            return Mathf.Lerp(nx0, nx1, sy);
        }

        private static float Hash2D(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0x7FFFFFFF) / 2147483647f;
            }
        }
    }
}
