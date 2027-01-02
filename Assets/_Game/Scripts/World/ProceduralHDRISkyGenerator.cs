using System.IO;
using RidersMobile.Player;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace RidersMobile.World
{
    public static class ProceduralHDRISkyGenerator
    {
        public const string SkyTexturesDir = "Assets/_Game/Textures/Sky";
        public const string MaterialsDir = "Assets/_Game/Materials";
        public const int Width = 1024;
        public const int Height = 512;

        public struct BiomeSkyPreset
        {
            public MapId mapId;
            public string fileName;
            public Vector3 sunEulerAngles;
            public Color sunColor;
            public float sunIntensity;
            public Color zenithColor;
            public Color horizonColor;
            public Color groundBounceColor;
            public Color cloudColor;
            public Color fogColor;
            public float fogDensity;
            public float cloudCoverage;
            public float sunDiscRadiance;
            public float mieStrength;
        }

        public struct GeneratedSkyAssets
        {
            public Material alpineSkybox;
            public Material canyonSkybox;
            public Material pineSkybox;

            public Material GetSkybox(MapId mapId)
            {
                switch (mapId)
                {
                    case MapId.RedCanyon: return canyonSkybox;
                    case MapId.PineValley: return pineSkybox;
                    default: return alpineSkybox;
                }
            }
        }

        public static BiomeSkyPreset GetPreset(MapId mapId)
        {
            switch (mapId)
            {
                case MapId.RedCanyon:
                    return new BiomeSkyPreset
                    {
                        mapId = MapId.RedCanyon,
                        fileName = "RedCanyon",
                        sunEulerAngles = new Vector3(19f, -48f, 0f),
                        sunColor = new Color(1.00f, 0.76f, 0.46f),
                        sunIntensity = 1.75f,
                        zenithColor = new Color(0.09f, 0.22f, 0.48f),
                        horizonColor = new Color(0.98f, 0.50f, 0.26f),
                        groundBounceColor = new Color(0.46f, 0.20f, 0.12f),
                        cloudColor = new Color(1.00f, 0.80f, 0.62f),
                        fogColor = new Color(0.92f, 0.56f, 0.34f),
                        fogDensity = 0.0018f,
                        cloudCoverage = 0.46f,
                        sunDiscRadiance = 20.0f,
                        mieStrength = 1.15f
                    };
                case MapId.PineValley:
                    return new BiomeSkyPreset
                    {
                        mapId = MapId.PineValley,
                        fileName = "PineValley",
                        sunEulerAngles = new Vector3(28f, 36f, 0f),
                        sunColor = new Color(1.00f, 0.94f, 0.78f),
                        sunIntensity = 1.68f,
                        zenithColor = new Color(0.11f, 0.36f, 0.76f),
                        horizonColor = new Color(0.68f, 0.84f, 0.78f),
                        groundBounceColor = new Color(0.16f, 0.28f, 0.18f),
                        cloudColor = new Color(1.00f, 0.99f, 0.96f),
                        fogColor = new Color(0.64f, 0.80f, 0.75f),
                        fogDensity = 0.0015f,
                        cloudCoverage = 0.52f,
                        sunDiscRadiance = 17.0f,
                        mieStrength = 0.88f
                    };
                default: // AlpinePeaks
                    return new BiomeSkyPreset
                    {
                        mapId = MapId.AlpinePeaks,
                        fileName = "AlpinePeaks",
                        sunEulerAngles = new Vector3(26f, -34f, 0f),
                        sunColor = new Color(1.00f, 0.96f, 0.90f),
                        sunIntensity = 1.72f,
                        zenithColor = new Color(0.05f, 0.19f, 0.62f),
                        horizonColor = new Color(0.68f, 0.86f, 0.99f),
                        groundBounceColor = new Color(0.52f, 0.66f, 0.84f),
                        cloudColor = new Color(0.96f, 0.98f, 1.00f),
                        fogColor = new Color(0.72f, 0.86f, 0.98f),
                        fogDensity = 0.0016f,
                        cloudCoverage = 0.40f,
                        sunDiscRadiance = 18.0f,
                        mieStrength = 0.95f
                    };
            }
        }

        public static Vector3 GetSunDirection(BiomeSkyPreset preset)
        {
            // Directional light shines along transform.forward, so the sun sits in the opposite direction
            return -(Quaternion.Euler(preset.sunEulerAngles) * Vector3.forward).normalized;
        }

#if UNITY_EDITOR
        public static GeneratedSkyAssets GenerateAll()
        {
            EnsureDir(SkyTexturesDir);
            EnsureDir(MaterialsDir);

            return new GeneratedSkyAssets
            {
                alpineSkybox = GenerateBiomeSky(GetPreset(MapId.AlpinePeaks)),
                canyonSkybox = GenerateBiomeSky(GetPreset(MapId.RedCanyon)),
                pineSkybox = GenerateBiomeSky(GetPreset(MapId.PineValley))
            };
        }

        private static Material GenerateBiomeSky(BiomeSkyPreset preset)
        {
            string exrPath = $"{SkyTexturesDir}/Sky_{preset.fileName}_HDRI.exr";
            string matPath = $"{MaterialsDir}/Mat_Sky_{preset.fileName}.mat";

            Texture2D tex = BuildEquirectangularHDRI(preset);
            byte[] exrBytes = ImageConversion.EncodeToEXR(tex, Texture2D.EXRFlags.None);
            File.WriteAllBytes(exrPath, exrBytes);
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(exrPath, ImportAssetOptions.ForceUpdate);

            TextureImporter imp = AssetImporter.GetAtPath(exrPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = false;
                imp.mipmapEnabled = true;
                imp.wrapModeU = TextureWrapMode.Repeat;
                imp.wrapModeV = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Bilinear;
                imp.maxTextureSize = Width;
                imp.npotScale = TextureImporterNPOTScale.None;

                TextureImporterPlatformSettings androidSettings = imp.GetPlatformTextureSettings("Android");
                androidSettings.overridden = true;
                androidSettings.maxTextureSize = Width;
                androidSettings.format = TextureImporterFormat.RGB9E5; // True HDR hardware format on GLES3 & Vulkan
                imp.SetPlatformTextureSettings(androidSettings);
                imp.SaveAndReimport();
            }

            Texture2D importedSky = AssetDatabase.LoadAssetAtPath<Texture2D>(exrPath);
            Shader skyShader = Shader.Find("Skybox/Panoramic");
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (skyMat == null)
            {
                skyMat = new Material(skyShader) { name = $"Mat_Sky_{preset.fileName}" };
                AssetDatabase.CreateAsset(skyMat, matPath);
            }
            else if (skyShader != null && skyMat.shader != skyShader)
            {
                skyMat.shader = skyShader;
            }

            if (skyMat.HasProperty("_MainTex")) skyMat.SetTexture("_MainTex", importedSky);
            if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 1.0f);
            if (skyMat.HasProperty("_Rotation")) skyMat.SetFloat("_Rotation", 0f);
            if (skyMat.HasProperty("_Mapping")) skyMat.SetFloat("_Mapping", 1f); // Latitude Longitude Layout
            if (skyMat.HasProperty("_ImageType")) skyMat.SetFloat("_ImageType", 0f); // 360 Degrees

            EditorUtility.SetDirty(skyMat);
            return skyMat;
        }

        private static Texture2D BuildEquirectangularHDRI(BiomeSkyPreset preset)
        {
            Texture2D tex = new Texture2D(Width, Height, TextureFormat.RGBAHalf, mipChain: false, linear: true);
            Color[] pixels = new Color[Width * Height];
            Vector3 sunDir = GetSunDirection(preset);

            for (int y = 0; y < Height; y++)
            {
                float v = (y + 0.5f) / Height;
                float lat = (v - 0.5f) * Mathf.PI; // -pi/2 (nadir) to +pi/2 (zenith)
                float cosLat = Mathf.Cos(lat);
                float sinLat = Mathf.Sin(lat);

                for (int x = 0; x < Width; x++)
                {
                    float u = (x + 0.5f) / Width;
                    // Unity Skybox/Panoramic LatLong mapping: u=0.5 faces +Z, u increases counter-clockwise around +Y
                    float lon = (0.5f - u) * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Sin(lon) * cosLat, sinLat, Mathf.Cos(lon) * cosLat).normalized;

                    Color col = EvaluateSkyRadiance(dir, sunDir, preset);
                    pixels[y * Width + x] = new Color(col.r, col.g, col.b, 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }
#endif

        private static Color EvaluateSkyRadiance(Vector3 dir, Vector3 sunDir, BiomeSkyPreset p)
        {
            float up = dir.y;
            float cosTheta = Mathf.Clamp(Vector3.Dot(dir, sunDir), -1f, 1f);

            // Base Rayleigh atmospheric gradient
            float elev = Mathf.Clamp01(up);
            float rayleighT = Mathf.Pow(1f - elev, 2.35f);
            Color sky = Color.Lerp(p.zenithColor, p.horizonColor, rayleighT);

            // Warm horizon haze band near y = 0
            float haze = Mathf.Exp(-Mathf.Abs(up) * 10.5f);
            sky = Color.Lerp(sky, p.horizonColor * 1.18f, haze * 0.65f);

            // Henyey-Greenstein Mie forward scattering solar aureole
            const float g = 0.76f;
            float g2 = g * g;
            float denom = Mathf.Pow(Mathf.Max(0.02f, 1f + g2 - 2f * g * cosTheta), 1.5f);
            float mie = ((1f - g2) / (4f * Mathf.PI * denom)) * p.mieStrength;
            sky += p.sunColor * (Mathf.Clamp(mie, 0f, 3.2f) * (0.35f + 0.65f * rayleighT));

            // Seamless 3D spherical wispy/cumulus clouds (zero longitude seam!)
            if (up > 0.02f)
            {
                float cloudScale = p.mapId == MapId.PineValley ? 3.2f : 2.6f;
                Vector3 samplePos = new Vector3(dir.x, dir.y * 0.45f, dir.z) * (cloudScale / Mathf.Max(0.18f, up + 0.14f));
                float cloudNoise = CloudFbm3D(samplePos);
                float detail = CloudFbm3D(samplePos * 2.4f + new Vector3(13.1f, 7.4f, 5.9f));
                float density = Mathf.Clamp01((cloudNoise * 0.72f + detail * 0.28f - (1f - p.cloudCoverage)) * 2.8f);
                float horizonFade = SmoothStepRange(0.02f, 0.20f, up);
                density *= horizonFade;

                float silverLining = Mathf.Pow(Mathf.Clamp01(cosTheta), 6f) * 0.75f;
                Color litCloud = p.cloudColor * (0.95f + silverLining) + p.sunColor * (silverLining * 0.85f);
                sky = Color.Lerp(sky, litCloud, density * 0.78f);
            }

            // Crisp HDR sun disc (> 10.0 radiance for real HDR bloom & glossy environment reflections)
            float sunDisc = SmoothStepRange(0.99870f, 0.99945f, cosTheta);
            float sunHalo = Mathf.Pow(Mathf.Clamp01(cosTheta), 190f) * 2.8f;
            sky += p.sunColor * (sunDisc * p.sunDiscRadiance + sunHalo);

            // Distant 360° atmospheric mountain-range silhouettes along the horizon for massive scale depth
            float az = Mathf.Atan2(dir.z, dir.x);
            float farRidge = 0.038f + Mathf.Sin(az * 7f + 0.5f) * 0.022f + Mathf.Sin(az * 13f - 1.2f) * 0.014f + Mathf.Cos(az * 23f + 0.3f) * 0.008f;
            float midRidge = 0.018f + Mathf.Sin(az * 9f + 2.1f) * 0.016f + Mathf.Cos(az * 19f - 0.8f) * 0.009f;
            if (up < farRidge && up > -0.02f)
            {
                Color farCol = Color.Lerp(p.horizonColor * 0.76f, p.zenithColor * 0.55f + p.horizonColor * 0.35f, 0.48f);
                farCol += p.sunColor * (Mathf.Pow(Mathf.Clamp01(cosTheta), 10f) * 0.18f);
                sky = Color.Lerp(sky, farCol, SmoothStepRange(farRidge, farRidge - 0.012f, up) * 0.72f);
            }
            if (up < midRidge && up > -0.02f)
            {
                Color midCol = Color.Lerp(p.groundBounceColor * 0.85f, p.horizonColor * 0.65f, 0.55f);
                sky = Color.Lerp(sky, midCol, SmoothStepRange(midRidge, midRidge - 0.009f, up) * 0.78f);
            }

            // Ground hemisphere bounce below horizon for realistic reflections
            if (up < 0f)
            {
                float groundT = Mathf.Clamp01(-up * 4.5f);
                sky = Color.Lerp(p.horizonColor * 0.85f, p.groundBounceColor, groundT);
            }

            // Clamp against NaN/Inf and keep inside half-float safe range
            return new Color(
                Mathf.Clamp(sky.r, 0f, 32f),
                Mathf.Clamp(sky.g, 0f, 32f),
                Mathf.Clamp(sky.b, 0f, 32f),
                1f);
        }

        private static float SmoothStepRange(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float CloudFbm3D(Vector3 p)
        {
            float sum = 0f;
            float amp = 0.5f;
            float norm = 0f;
            for (int i = 0; i < 4; i++)
            {
                float n = Mathf.PerlinNoise(p.x + 17.3f, p.z + 31.7f + p.y * 1.4f) * 0.6f
                        + Mathf.PerlinNoise(p.z - 9.2f, p.x * 1.1f + p.y * 1.9f) * 0.4f;
                sum += n * amp;
                norm += amp;
                p *= 2.08f;
                amp *= 0.5f;
            }
            return norm > 0f ? sum / norm : 0f;
        }
    }
}
