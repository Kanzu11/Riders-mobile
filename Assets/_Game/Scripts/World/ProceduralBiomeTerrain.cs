using System.IO;
using RidersMobile.Player;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace RidersMobile.World
{
    public static class ProceduralBiomeTerrain
    {
        public const string TerrainMeshesDir = "Assets/_Game/Models/ProceduralTerrain";
        // Wide 600m all-directions open-world mountain expanse (rideable North/South/East/West)
        public const float HalfWidth = 300f;
        public const int XSegments = 108;
        public const int ZSegments = 96;

        public static readonly float[] ChunkZBoundaries = { -18f, 178f, 374f, 570f, 780f };

        public const float Cliff1LipZ = 194f;
        public const float Cliff1LandZ = 220f;
        public const float Cliff2LipZ = 392f;
        public const float Cliff2LandZ = 420f;
        public const float FinishBowlStartZ = 675f;

        private struct SpineProfile
        {
            public float summitY;
            public float summitSlopeTan;
            public float upperSlopeTan;
            public float midSlopeTan;
            public float flowSlopeTan;
            public float runoutSlopeTan;
            public float finishSlopeTan;
            public float cliff1Drop;
            public float cliff2Drop;
            public float fbmAmp;
            public float ridgedAmp;
            public float noiseFreq;
            public float seedX;
            public float seedZ;
            public bool terracedCanyon;
        }

        private static SpineProfile GetProfile(MapId biome)
        {
            switch (biome)
            {
                case MapId.RedCanyon:
                    return new SpineProfile
                    {
                        summitY = 340f,
                        summitSlopeTan = Mathf.Tan(8f * Mathf.Deg2Rad),
                        upperSlopeTan = Mathf.Tan(20.5f * Mathf.Deg2Rad),
                        midSlopeTan = Mathf.Tan(21.5f * Mathf.Deg2Rad),
                        flowSlopeTan = Mathf.Tan(18.0f * Mathf.Deg2Rad),
                        runoutSlopeTan = Mathf.Tan(12.5f * Mathf.Deg2Rad),
                        finishSlopeTan = Mathf.Tan(3.0f * Mathf.Deg2Rad),
                        cliff1Drop = 17f,
                        cliff2Drop = 20f,
                        fbmAmp = 14f,
                        ridgedAmp = 16f,
                        noiseFreq = 0.0052f,
                        seedX = 113.7f,
                        seedZ = 281.3f,
                        terracedCanyon = true
                    };
                case MapId.PineValley:
                    return new SpineProfile
                    {
                        summitY = 340f,
                        summitSlopeTan = Mathf.Tan(7.5f * Mathf.Deg2Rad),
                        upperSlopeTan = Mathf.Tan(18.5f * Mathf.Deg2Rad),
                        midSlopeTan = Mathf.Tan(19.5f * Mathf.Deg2Rad),
                        flowSlopeTan = Mathf.Tan(16.5f * Mathf.Deg2Rad),
                        runoutSlopeTan = Mathf.Tan(11.5f * Mathf.Deg2Rad),
                        finishSlopeTan = Mathf.Tan(2.8f * Mathf.Deg2Rad),
                        cliff1Drop = 14f,
                        cliff2Drop = 16f,
                        fbmAmp = 16f,
                        ridgedAmp = 11f,
                        noiseFreq = 0.0048f,
                        seedX = 347.9f,
                        seedZ = 97.4f,
                        terracedCanyon = false
                    };
                default: // AlpinePeaks
                    return new SpineProfile
                    {
                        summitY = 340f,
                        summitSlopeTan = Mathf.Tan(8f * Mathf.Deg2Rad),
                        upperSlopeTan = Mathf.Tan(19.5f * Mathf.Deg2Rad),
                        midSlopeTan = Mathf.Tan(21.0f * Mathf.Deg2Rad),
                        flowSlopeTan = Mathf.Tan(17.5f * Mathf.Deg2Rad),
                        runoutSlopeTan = Mathf.Tan(12.0f * Mathf.Deg2Rad),
                        finishSlopeTan = Mathf.Tan(3.0f * Mathf.Deg2Rad),
                        cliff1Drop = 16f,
                        cliff2Drop = 18f,
                        fbmAmp = 15f,
                        ridgedAmp = 14f,
                        noiseFreq = 0.0055f,
                        seedX = 19.3f,
                        seedZ = 47.8f,
                        terracedCanyon = false
                    };
            }
        }

        public static void GetChunkZRange(int chunkIndex, out float zStart, out float zEnd)
        {
            chunkIndex = Mathf.Clamp(chunkIndex, 0, ChunkZBoundaries.Length - 2);
            zStart = ChunkZBoundaries[chunkIndex];
            zEnd = ChunkZBoundaries[chunkIndex + 1];
        }

        public static float EvaluateCorridorCenterX(MapId biome, float worldZ)
        {
            float phase = biome == MapId.RedCanyon ? 1.15f : (biome == MapId.PineValley ? -0.9f : 0f);
            float env1 = SmoothWindow(worldZ, 26f, 48f, 148f, 174f);
            float env2 = SmoothWindow(worldZ, 232f, 255f, 344f, 370f);
            float env3 = SmoothWindow(worldZ, 430f, 452f, 540f, 565f);
            float env4 = SmoothWindow(worldZ, 582f, 600f, 650f, 672f);

            float wave = Mathf.Sin(worldZ * 0.024f + phase) * 10f * env1
                       + Mathf.Sin(worldZ * 0.022f + phase + 1.8f) * 11f * env2
                       + Mathf.Sin(worldZ * 0.023f + phase + 3.2f) * 10f * env3
                       + Mathf.Sin(worldZ * 0.030f + phase + 0.7f) * 7f * env4;

            if (worldZ > 780f)
            {
                float endlessBlend = SmoothStep(780f, 825f, worldZ);
                wave += Mathf.Sin((worldZ - 780f) * 0.020f + phase) * 14f * endlessBlend;
            }
            return wave;
        }

        public static float EvaluateSpineElevation(MapId biome, float worldZ)
        {
            SpineProfile p = GetProfile(biome);

            float z0 = -18f;
            float z1 = 14f;
            float z2 = 178f;
            float z3 = Cliff1LipZ;
            float z4 = Cliff1LandZ;
            float z5 = 374f;
            float z6 = Cliff2LipZ;
            float z7 = Cliff2LandZ;
            float z8 = 570f;
            float z9 = FinishBowlStartZ;

            float y = p.summitY;

            float dz = Mathf.Clamp(worldZ, z0, z1) - z0;
            y -= dz * p.summitSlopeTan;
            if (worldZ <= z1) return y;

            dz = Mathf.Clamp(worldZ, z1, z2) - z1;
            float uUpper = Mathf.Clamp01(dz / (z2 - z1));
            y -= dz * p.upperSlopeTan - Mathf.Sin(uUpper * Mathf.PI) * 1.4f;
            if (worldZ <= z2) return y;

            // Smooth carved ski-jump takeoff lip #1
            float uLip1 = Mathf.Clamp01((worldZ - z2) / (z3 - z2));
            y += SmoothStep01(uLip1) * 2.2f - uLip1 * 0.45f;
            if (worldZ <= z3) return y;

            float uDrop1 = Mathf.Clamp01((worldZ - z3) / (z4 - z3));
            y -= SmoothStep01(uDrop1) * p.cliff1Drop;
            if (worldZ <= z4) return y;

            dz = Mathf.Clamp(worldZ, z4, z5) - z4;
            float uMid = Mathf.Clamp01(dz / (z5 - z4));
            y -= dz * p.midSlopeTan - Mathf.Sin(uMid * Mathf.PI) * 1.5f;
            if (worldZ <= z5) return y;

            // Smooth carved ski-jump takeoff lip #2
            float uLip2 = Mathf.Clamp01((worldZ - z5) / (z6 - z5));
            y += SmoothStep01(uLip2) * 2.8f - uLip2 * 0.55f;
            if (worldZ <= z6) return y;

            float uDrop2 = Mathf.Clamp01((worldZ - z6) / (z7 - z6));
            y -= SmoothStep01(uDrop2) * p.cliff2Drop;
            if (worldZ <= z7) return y;

            dz = Mathf.Clamp(worldZ, z7, z8) - z7;
            float uFlow = Mathf.Clamp01(dz / (z8 - z7));
            y -= dz * p.flowSlopeTan - Mathf.Sin(uFlow * Mathf.PI) * 1.2f;
            if (worldZ <= z8) return y;

            dz = Mathf.Clamp(worldZ, z8, z9) - z8;
            y -= dz * p.runoutSlopeTan;
            if (worldZ <= z9) return y;

            float bowlDz = Mathf.Clamp(worldZ, z9, 780f) - z9;
            y -= bowlDz * p.finishSlopeTan;
            if (worldZ <= 780f) return y;

            // Seamless infinite rolling mountain descent beyond z = 780m
            float eZ = worldZ - 780f;
            float baseEndlessTan = Mathf.Lerp(p.finishSlopeTan, p.flowSlopeTan, SmoothStep(0f, 65f, eZ));
            const float cycleLen = 392f;
            int fullCycles = Mathf.FloorToInt(eZ / cycleLen);
            float localZ = eZ - fullCycles * cycleLen;
            float avgCycleDrop = 170f * p.upperSlopeTan + p.cliff1Drop * 0.85f + 196f * p.flowSlopeTan;
            y -= fullCycles * avgCycleDrop;

            if (localZ < 170f)
            {
                float u = localZ / 170f;
                y -= localZ * Mathf.Lerp(baseEndlessTan, p.upperSlopeTan, u) - Mathf.Sin(u * Mathf.PI) * 1.4f;
            }
            else if (localZ < 196f)
            {
                y -= 170f * (baseEndlessTan * 0.35f + p.upperSlopeTan * 0.65f);
                y -= SmoothStep01((localZ - 170f) / 26f) * (p.cliff1Drop * 0.85f);
            }
            else
            {
                y -= 170f * (baseEndlessTan * 0.35f + p.upperSlopeTan * 0.65f) + p.cliff1Drop * 0.85f;
                float remZ = localZ - 196f;
                y -= remZ * p.flowSlopeTan - Mathf.Sin((remZ / 196f) * Mathf.PI) * 1.4f;
            }
            return y;
        }

        public static float EvaluateHeight(MapId biome, float worldX, float worldZ)
        {
            SpineProfile p = GetProfile(biome);
            float baseY = EvaluateSpineElevation(biome, worldZ);

            // 3 branching trail lines across the wide open mountain (Center, West Bowl, East Ridge)
            float cxCenter = EvaluateCorridorCenterX(biome, worldZ);
            float cxWest = -85f + Mathf.Sin(worldZ * 0.011f + 0.7f) * 24f;
            float cxEast = 90f + Mathf.Sin(worldZ * 0.012f - 0.5f) * 24f;

            float dCenter = Mathf.Abs(worldX - cxCenter);
            float dWest = Mathf.Abs(worldX - cxWest);
            float dEast = Mathf.Abs(worldX - cxEast);
            float dNearestTrail = Mathf.Min(dCenter, Mathf.Min(dWest, dEast));

            float trailClearMask = SmoothStep(16f, 44f, dNearestTrail);

            // Keep the Hero Run region (|x| <= 230, z in [-18, 720]) exact for all 8 Time-Trial checkpoints & jumps,
            // then blend smoothly outward in ALL 4 directions into an infinite 360° mountain range!
            float outerBlendX = SmoothStep(220f, 295f, Mathf.Abs(worldX));
            float outerBlendZ = Mathf.Max(
                1f - SmoothStep(-18f, 22f, worldZ),
                SmoothStep(710f, 780f, worldZ));
            float outerBlend = Mathf.Max(outerBlendX, outerBlendZ);

            // Smooth, sweeping multi-octave rolling terrain (ZERO jagged spikes!)
            float fbm = FbmPerlin(worldX * p.noiseFreq + p.seedX, worldZ * p.noiseFreq + p.seedZ, 4);
            float roundedRidge = SmoothRidged(worldX * p.noiseFreq * 0.9f + p.seedX + 51.2f, worldZ * p.noiseFreq * 0.9f + p.seedZ + 17.6f, 3);

            float macroHills = (fbm - 0.5f) * 2.0f * p.fbmAmp + roundedRidge * p.ridgedAmp;
            if (p.terracedCanyon)
            {
                // Soft rounded sandstone benches instead of harsh vertical walls
                float step = 9.0f;
                float terraced = Mathf.Floor(macroHills / step) * step + SmoothStep01(Mathf.Repeat(macroHills, step) / step) * step;
                macroHills = Mathf.Lerp(macroHills, terraced, 0.35f);
            }

            // Keep summit spawn & cliff lips smooth across a wide 38m takeoff zone
            float smoothZone = Mathf.Max(
                SmoothWindow(worldZ, -20f, -18f, 12f, 34f),
                Mathf.Max(
                    SmoothWindow(worldZ, Cliff1LipZ - 26f, Cliff1LipZ - 10f, Cliff1LandZ, Cliff1LandZ + 16f),
                    SmoothWindow(worldZ, Cliff2LipZ - 26f, Cliff2LipZ - 10f, Cliff2LandZ, Cliff2LandZ + 16f)));
            float heroHeight = macroHills * Mathf.Lerp(0.18f, 1.0f, trailClearMask) * (1f - 0.72f * smoothZone * (1f - SmoothStep(18f, 45f, dCenter)));

            // Mold smooth curved visual ski-jump takeoff mounds directly into the terrain mesh at Cliff 1 & Cliff 2!
            float lipBump1 = Mathf.Exp(-Mathf.Pow((worldZ - (Cliff1LipZ - 1.5f)) / 10f, 2f)) * (1f - SmoothStep(14f, 30f, Mathf.Abs(worldX))) * 1.45f;
            float lipBump2 = Mathf.Exp(-Mathf.Pow((worldZ - (Cliff2LipZ - 1.5f)) / 11f, 2f)) * (1f - SmoothStep(16f, 34f, Mathf.Abs(worldX))) * 1.75f;

            // Flanking towering valley walls strictly outside the 3 playable trail corridors
            float flankRise = SmoothStep(185f, 300f, Mathf.Abs(worldX)) * (biome == MapId.PineValley ? 105f : 145f);
            float heroY = baseY + heroHeight + lipBump1 + lipBump2 + flankRise;
            if (outerBlend <= 0.0001f)
            {
                return heroY;
            }

            // True 360° Omnidirectional Super-High Mountain Range beyond hero zone!
            float omniMacro = (FbmPerlin(worldX * 0.0018f + p.seedX * 0.5f, worldZ * 0.0018f + p.seedZ * 0.5f, 3) - 0.36f) * 195f;
            float omniRidge = SmoothRidged(worldX * 0.0029f + p.seedZ, worldZ * 0.0029f + p.seedX, 3) * 110f;
            float omniValleys = Mathf.Sin(worldX * 0.0052f + p.seedX) * Mathf.Cos(worldZ * 0.0046f + p.seedZ) * 26f;
            float omniHeight = baseY + omniMacro + omniRidge + omniValleys + macroHills * 0.85f + flankRise;
            return Mathf.Lerp(heroY, omniHeight, outerBlend);
        }

        public static void EvaluatePoint(MapId biome, float worldX, float worldZ, out Vector3 position, out Vector3 normal)
        {
            float h = EvaluateHeight(biome, worldX, worldZ);
            position = new Vector3(worldX, h, worldZ);
            normal = EvaluateNormal(biome, worldX, worldZ);
        }

        public static Vector3 EvaluateNormal(MapId biome, float worldX, float worldZ)
        {
            const float eps = 1.25f;
            float hL = EvaluateHeight(biome, worldX - eps, worldZ);
            float hR = EvaluateHeight(biome, worldX + eps, worldZ);
            float hD = EvaluateHeight(biome, worldX, worldZ - eps);
            float hU = EvaluateHeight(biome, worldX, worldZ + eps);
            return new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
        }

        private static float EvaluateCreviceAO(MapId biome, float worldX, float worldZ, float centerH, float slope)
        {
            float sum = 0f;
            const int samples = 8;
            for (int i = 0; i < samples; i++)
            {
                float ang = i * (Mathf.PI * 2f / samples);
                float r = (i % 2 == 0) ? 5.0f : 11.0f;
                sum += EvaluateHeight(biome, worldX + Mathf.Cos(ang) * r, worldZ + Mathf.Sin(ang) * r);
            }
            float avg = sum / samples;
            float concavity = Mathf.Max(0f, avg - centerH);
            return Mathf.Clamp(1f - concavity * 0.14f - slope * 0.12f, 0.36f, 1.0f);
        }

        public static Mesh BuildChunkMesh(MapId biome, int chunkIndex)
        {
            GetChunkZRange(chunkIndex, out float zStart, out float zEnd);

            int vertsX = XSegments + 1;
            int vertsZ = ZSegments + 1;
            int vertCount = vertsX * vertsZ;

            Vector3[] vertices = new Vector3[vertCount];
            Vector3[] normals = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            Color[] colors = new Color[vertCount];

            for (int iz = 0; iz < vertsZ; iz++)
            {
                float tz = iz / (float)ZSegments;
                float worldZ = Mathf.Lerp(zStart, zEnd, tz);
                float cxCenter = EvaluateCorridorCenterX(biome, worldZ);
                float cxWest = -85f + Mathf.Sin(worldZ * 0.011f + 0.7f) * 24f;
                float cxEast = 90f + Mathf.Sin(worldZ * 0.012f - 0.5f) * 24f;

                for (int ix = 0; ix < vertsX; ix++)
                {
                    float tx = ix / (float)XSegments;
                    float worldX = Mathf.Lerp(-HalfWidth, HalfWidth, tx);

                    float h = EvaluateHeight(biome, worldX, worldZ);
                    Vector3 n = EvaluateNormal(biome, worldX, worldZ);
                    float slope = 1f - Mathf.Clamp01(n.y);
                    float ao = EvaluateCreviceAO(biome, worldX, worldZ, h, slope);

                    float dNearest = Mathf.Min(Mathf.Abs(worldX - cxCenter), Mathf.Min(Mathf.Abs(worldX - cxWest), Mathf.Abs(worldX - cxEast)));
                    float cliffG = SmoothStep(0.24f, 0.52f, slope);
                    float trailB = (1f - SmoothStep(7f, 16f, dNearest)) * (1f - cliffG);
                    float primaryR = Mathf.Max(0f, 1f - cliffG - trailB);
                    float sum = Mathf.Max(0.0001f, primaryR + cliffG + trailB);

                    int idx = iz * vertsX + ix;
                    vertices[idx] = new Vector3(worldX, h, worldZ);
                    normals[idx] = n;
                    uvs[idx] = new Vector2(worldX * 0.06f, worldZ * 0.06f);
                    colors[idx] = new Color(primaryR / sum, cliffG / sum, trailB / sum, ao);
                }
            }

            int[] triangles = new int[XSegments * ZSegments * 6];
            int t = 0;
            for (int iz = 0; iz < ZSegments; iz++)
            {
                for (int ix = 0; ix < XSegments; ix++)
                {
                    int v00 = iz * vertsX + ix;
                    int v10 = v00 + 1;
                    int v01 = v00 + vertsX;
                    int v11 = v01 + 1;
                    triangles[t++] = v00;
                    triangles[t++] = v01;
                    triangles[t++] = v10;
                    triangles[t++] = v10;
                    triangles[t++] = v01;
                    triangles[t++] = v11;
                }
            }

            Mesh mesh = new Mesh
            {
                name = $"{biome}_Chunk{chunkIndex}_Mesh",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt16
            };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

#if UNITY_EDITOR
        public static GameObject CreateChunkTerrainObject(
            Transform parent,
            MapId biome,
            string biomePrefix,
            int chunkIndex,
            Material terrainMaterial,
            PhysicsMaterial physicsMaterial)
        {
            if (!Directory.Exists(TerrainMeshesDir)) Directory.CreateDirectory(TerrainMeshesDir);

            string meshPath = $"{TerrainMeshesDir}/{biomePrefix}_Chunk{chunkIndex}_Mesh.asset";
            Mesh mesh = BuildChunkMesh(biome, chunkIndex);

            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                mesh = existing;
                EditorUtility.SetDirty(mesh);
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, meshPath);
            }

            GameObject go = new GameObject($"{biomePrefix}_Terrain_Chunk{chunkIndex}");
            go.transform.SetParent(parent, false);

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = terrainMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;

            MeshCollider mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.sharedMaterial = physicsMaterial;
            mc.convex = false;

            return go;
        }
#endif

        private static float FbmPerlin(float x, float z, int octaves)
        {
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Mathf.PerlinNoise(x * freq, z * freq) * amp;
                norm += amp;
                freq *= 1.95f;
                amp *= 0.48f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        private static float SmoothRidged(float x, float z, int octaves)
        {
            // Smooth rounded ridge transfer (sqrt instead of sharp abs cusp) eliminates spiky unrideable peaks
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float n = Mathf.PerlinNoise(x * freq + i * 19.1f, z * freq + i * 37.3f) * 2f - 1f;
                float smoothPeak = 1f - Mathf.Sqrt(n * n + 0.08f);
                sum += Mathf.Clamp01(smoothPeak) * amp;
                norm += amp;
                freq *= 1.92f;
                amp *= 0.45f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            if (Mathf.Approximately(edge0, edge1)) return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float SmoothStep01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static float SmoothWindow(float x, float inStart, float inEnd, float outStart, float outEnd)
        {
            return SmoothStep(inStart, inEnd, x) * (1f - SmoothStep(outStart, outEnd, x));
        }
    }
}
