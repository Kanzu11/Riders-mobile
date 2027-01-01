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
        public const float HalfWidth = 88f;
        public const int XSegments = 80;
        public const int ZSegments = 96;

        // Shared exact world-Z boundaries guarantee 100% seamless stitching between additive chunks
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
                        summitY = 180f,
                        summitSlopeTan = Mathf.Tan(10f * Mathf.Deg2Rad),
                        upperSlopeTan = Mathf.Tan(27.5f * Mathf.Deg2Rad),
                        midSlopeTan = Mathf.Tan(28.5f * Mathf.Deg2Rad),
                        flowSlopeTan = Mathf.Tan(24.0f * Mathf.Deg2Rad),
                        runoutSlopeTan = Mathf.Tan(15.0f * Mathf.Deg2Rad),
                        finishSlopeTan = Mathf.Tan(2.2f * Mathf.Deg2Rad),
                        cliff1Drop = 25f,
                        cliff2Drop = 28f,
                        fbmAmp = 10.5f,
                        ridgedAmp = 54f,
                        noiseFreq = 0.022f,
                        seedX = 113.7f,
                        seedZ = 281.3f,
                        terracedCanyon = true
                    };
                case MapId.PineValley:
                    return new SpineProfile
                    {
                        summitY = 180f,
                        summitSlopeTan = Mathf.Tan(9.5f * Mathf.Deg2Rad),
                        upperSlopeTan = Mathf.Tan(23.5f * Mathf.Deg2Rad),
                        midSlopeTan = Mathf.Tan(25.0f * Mathf.Deg2Rad),
                        flowSlopeTan = Mathf.Tan(21.0f * Mathf.Deg2Rad),
                        runoutSlopeTan = Mathf.Tan(13.5f * Mathf.Deg2Rad),
                        finishSlopeTan = Mathf.Tan(2.0f * Mathf.Deg2Rad),
                        cliff1Drop = 21f,
                        cliff2Drop = 23f,
                        fbmAmp = 13.5f,
                        ridgedAmp = 38f,
                        noiseFreq = 0.020f,
                        seedX = 347.9f,
                        seedZ = 97.4f,
                        terracedCanyon = false
                    };
                default: // AlpinePeaks
                    return new SpineProfile
                    {
                        summitY = 180f,
                        summitSlopeTan = Mathf.Tan(10f * Mathf.Deg2Rad),
                        upperSlopeTan = Mathf.Tan(25.5f * Mathf.Deg2Rad),
                        midSlopeTan = Mathf.Tan(27.0f * Mathf.Deg2Rad),
                        flowSlopeTan = Mathf.Tan(22.5f * Mathf.Deg2Rad),
                        runoutSlopeTan = Mathf.Tan(14.0f * Mathf.Deg2Rad),
                        finishSlopeTan = Mathf.Tan(2.0f * Mathf.Deg2Rad),
                        cliff1Drop = 23f,
                        cliff2Drop = 26f,
                        fbmAmp = 11.5f,
                        ridgedAmp = 48f,
                        noiseFreq = 0.024f,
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

            // Keep summit, both cliff jump approaches/landings, and finish bowl cleanly centered at X=0
            float env1 = SmoothWindow(worldZ, 26f, 48f, 148f, 174f);
            float env2 = SmoothWindow(worldZ, 232f, 255f, 344f, 370f);
            float env3 = SmoothWindow(worldZ, 430f, 452f, 540f, 565f);
            float env4 = SmoothWindow(worldZ, 582f, 600f, 650f, 672f);

            float wave = Mathf.Sin(worldZ * 0.032f + phase) * 8.5f * env1
                       + Mathf.Sin(worldZ * 0.028f + phase + 1.8f) * 9.0f * env2
                       + Mathf.Sin(worldZ * 0.030f + phase + 3.2f) * 8.5f * env3
                       + Mathf.Sin(worldZ * 0.038f + phase + 0.7f) * 6.0f * env4;

            // Continuous S-curves in infinite descent beyond z = 780m
            if (worldZ > 780f)
            {
                float endlessBlend = SmoothStep(780f, 825f, worldZ);
                wave += Mathf.Sin((worldZ - 780f) * 0.026f + phase) * 10.5f * endlessBlend;
            }
            return wave;
        }

        public static float EvaluateSpineElevation(MapId biome, float worldZ)
        {
            SpineProfile p = GetProfile(biome);

            float z0 = -18f;
            float z1 = 14f;     // End of summit pad
            float z2 = 178f;    // End of upper carving slope / approach to Cliff 1
            float z3 = Cliff1LipZ;  // Kicker 1 lip
            float z4 = Cliff1LandZ; // Mid landing start
            float z5 = 374f;    // End of mid slope / approach to Cliff 2
            float z6 = Cliff2LipZ;  // Kicker 2 lip
            float z7 = Cliff2LandZ; // Flow landing start
            float z8 = 570f;    // End of flow slope
            float z9 = FinishBowlStartZ; // Finish valley bowl start

            float y = p.summitY;

            // 1. Summit pad
            float dz = Mathf.Clamp(worldZ, z0, z1) - z0;
            y -= dz * p.summitSlopeTan;
            if (worldZ <= z1) return y;

            // 2. Upper downhill slope with gentle smooth entry transition
            dz = Mathf.Clamp(worldZ, z1, z2) - z1;
            float segUpperLen = z2 - z1;
            float uUpper = Mathf.Clamp01(dz / segUpperLen);
            y -= dz * p.upperSlopeTan - Mathf.Sin(uUpper * Mathf.PI) * 1.6f;
            if (worldZ <= z2) return y;

            // 3. Kicker #1 subtle takeoff ramp (flattens & lifts smoothly before lip)
            float uLip1 = Mathf.Clamp01((worldZ - z2) / (z3 - z2));
            y += SmoothStep01(uLip1) * 3.1f - uLip1 * 0.6f;
            if (worldZ <= z3) return y;

            // 4. Sheer cliff drop #1
            float uDrop1 = Mathf.Clamp01((worldZ - z3) / (z4 - z3));
            y -= SmoothStep01(Mathf.Pow(uDrop1, 0.85f)) * p.cliff1Drop;
            if (worldZ <= z4) return y;

            // 5. Mid-mountain carving slope
            dz = Mathf.Clamp(worldZ, z4, z5) - z4;
            float uMid = Mathf.Clamp01(dz / (z5 - z4));
            y -= dz * p.midSlopeTan - Mathf.Sin(uMid * Mathf.PI) * 1.8f;
            if (worldZ <= z5) return y;

            // 6. Mega Kicker #2 takeoff ramp
            float uLip2 = Mathf.Clamp01((worldZ - z5) / (z6 - z5));
            y += SmoothStep01(uLip2) * 3.8f - uLip2 * 0.7f;
            if (worldZ <= z6) return y;

            // 7. Sheer cliff drop #2
            float uDrop2 = Mathf.Clamp01((worldZ - z6) / (z7 - z6));
            y -= SmoothStep01(Mathf.Pow(uDrop2, 0.85f)) * p.cliff2Drop;
            if (worldZ <= z7) return y;

            // 8. Flow slope
            dz = Mathf.Clamp(worldZ, z7, z8) - z7;
            float uFlow = Mathf.Clamp01(dz / (z8 - z7));
            y -= dz * p.flowSlopeTan - Mathf.Sin(uFlow * Mathf.PI) * 1.4f;
            if (worldZ <= z8) return y;

            // 9. Sweeping runout
            dz = Mathf.Clamp(worldZ, z8, z9) - z8;
            y -= dz * p.runoutSlopeTan;
            if (worldZ <= z9) return y;

            // 10. Finish valley bowl (780m marks end of Time-Trial course, then endless stages begin seamlessly)
            float bowlDz = Mathf.Clamp(worldZ, z9, 780f) - z9;
            y -= bowlDz * p.finishSlopeTan;
            if (worldZ <= 780f) return y;

            // 11. Continuous endless downhill mountain stages beyond z = 780m
            float eZ = worldZ - 780f;
            float baseEndlessTan = Mathf.Lerp(p.finishSlopeTan, p.flowSlopeTan, SmoothStep(0f, 65f, eZ));
            const float cycleLen = 392f;
            int fullCycles = Mathf.FloorToInt(eZ / cycleLen);
            float localZ = eZ - fullCycles * cycleLen;

            // Average drop per full 392m cycle keeps elevation C0 continuous across stage boundaries
            float avgCycleSlopeDrop = 165f * p.upperSlopeTan + p.cliff1Drop * 0.85f + 165f * p.flowSlopeTan;
            y -= fullCycles * avgCycleSlopeDrop;

            // Stage profile inside [0..392): slope -> kicker drop -> flow runout
            if (localZ < 170f)
            {
                float u = localZ / 170f;
                y -= localZ * Mathf.Lerp(baseEndlessTan, p.upperSlopeTan, u) - Mathf.Sin(u * Mathf.PI) * 1.4f;
            }
            else if (localZ < 196f)
            {
                y -= 170f * (baseEndlessTan * 0.35f + p.upperSlopeTan * 0.65f);
                float u = (localZ - 170f) / 26f;
                y -= SmoothStep01(u) * (p.cliff1Drop * 0.85f);
            }
            else
            {
                y -= 170f * (baseEndlessTan * 0.35f + p.upperSlopeTan * 0.65f) + p.cliff1Drop * 0.85f;
                float remZ = localZ - 196f;
                float remU = remZ / 196f;
                y -= remZ * p.flowSlopeTan - Mathf.Sin(remU * Mathf.PI) * 1.5f;
            }
            return y;
        }

        public static float EvaluateHeight(MapId biome, float worldX, float worldZ)
        {
            SpineProfile p = GetProfile(biome);
            float baseY = EvaluateSpineElevation(biome, worldZ);

            float cx = EvaluateCorridorCenterX(biome, worldZ);
            float d = Mathf.Abs(worldX - cx);

            // Widen corridor cleanly inside the finish valley bowl
            float bowlExpand = SmoothStep(FinishBowlStartZ - 35f, FinishBowlStartZ + 55f, worldZ) * 28f;
            float flatHalfWidth = 10.5f + bowlExpand;
            float bankOuter = 26f + bowlExpand;

            float corridorMask = SmoothStep(flatHalfWidth, bankOuter, d);

            // Subtle banked berm wall on corridor flanks for high-speed flow
            float bermBell = Mathf.Exp(-Mathf.Pow((d - (flatHalfWidth + 6.5f)) / 5.5f, 2f));
            float cliffSuppression = 1f - Mathf.Max(
                SmoothWindow(worldZ, Cliff1LipZ - 6f, Cliff1LipZ, Cliff1LandZ, Cliff1LandZ + 8f),
                SmoothWindow(worldZ, Cliff2LipZ - 6f, Cliff2LipZ, Cliff2LandZ, Cliff2LandZ + 8f));
            float bankY = bermBell * 2.1f * cliffSuppression * (1f - bowlExpand / 40f);

            // Subtle rollers inside the riding trail (suppressed at cliff lips & spawn)
            float rollerMask = (1f - corridorMask) * cliffSuppression
                             * SmoothWindow(worldZ, 18f, 38f, FinishBowlStartZ - 20f, FinishBowlStartZ);
            float roller = Mathf.Sin(worldZ * 0.11f + p.seedZ) * 0.35f * rollerMask;

            // 5-octave fBm Perlin noise
            float fbm = FbmPerlin(worldX * p.noiseFreq + p.seedX, worldZ * p.noiseFreq + p.seedZ, 5);
            // 4-octave Ridged Multifractal noise for sharp peaks & canyon walls
            float ridged = RidgedMultifractal(worldX * p.noiseFreq * 0.85f + p.seedX + 51.2f, worldZ * p.noiseFreq * 0.85f + p.seedZ + 17.6f, 4);

            // Extra canyon mesa stepping for Red Canyon
            float cliffHeight = fbm * p.fbmAmp + ridged * p.ridgedAmp;
            if (p.terracedCanyon)
            {
                float step = 8.5f;
                float terraced = Mathf.Floor(cliffHeight / step) * step
                               + SmoothStep01(Mathf.Repeat(cliffHeight, step) / step) * step;
                cliffHeight = Mathf.Lerp(cliffHeight, terraced, 0.58f);
            }

            // Mountain flank ramps dramatically taller toward the outer edges
            float flankBoost = Mathf.Pow(SmoothStep(flatHalfWidth + 4f, HalfWidth, d), 1.35f);
            float mountainY = cliffHeight * (0.28f * corridorMask + 0.82f * flankBoost);

            // Tiny cross-slope concave dish along the trail for self-centering feel
            float dish = Mathf.Clamp01(d / flatHalfWidth);
            float dishY = dish * dish * 0.45f * cliffSuppression;

            return baseY + bankY + dishY + roller + mountainY;
        }

        public static void EvaluatePoint(MapId biome, float worldX, float worldZ, out Vector3 position, out Vector3 normal)
        {
            float h = EvaluateHeight(biome, worldX, worldZ);
            position = new Vector3(worldX, h, worldZ);
            normal = EvaluateNormal(biome, worldX, worldZ);
        }

        public static Vector3 EvaluateNormal(MapId biome, float worldX, float worldZ)
        {
            const float eps = 0.65f;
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
            const float rInner = 2.8f;
            const float rOuter = 6.5f;

            for (int i = 0; i < samples; i++)
            {
                float ang = i * (Mathf.PI * 2f / samples);
                float dx = Mathf.Cos(ang);
                float dz = Mathf.Sin(ang);
                float r = (i % 2 == 0) ? rInner : rOuter;
                sum += EvaluateHeight(biome, worldX + dx * r, worldZ + dz * r);
            }

            float avg = sum / samples;
            float concavity = Mathf.Max(0f, avg - centerH);
            float ao = 1f - concavity * 0.19f - slope * 0.16f;
            return Mathf.Clamp(ao, 0.28f, 1.0f);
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
                float cx = EvaluateCorridorCenterX(biome, worldZ);
                float bowlExpand = SmoothStep(FinishBowlStartZ - 35f, FinishBowlStartZ + 55f, worldZ) * 28f;

                for (int ix = 0; ix < vertsX; ix++)
                {
                    float tx = ix / (float)XSegments;
                    float worldX = Mathf.Lerp(-HalfWidth, HalfWidth, tx);

                    float h = EvaluateHeight(biome, worldX, worldZ);
                    Vector3 n = EvaluateNormal(biome, worldX, worldZ);
                    float slope = 1f - Mathf.Clamp01(n.y);
                    float ao = EvaluateCreviceAO(biome, worldX, worldZ, h, slope);

                    float d = Mathf.Abs(worldX - cx);
                    float cliffG = SmoothStep(0.18f, 0.44f, slope);
                    float trailB = (1f - SmoothStep(5.5f + bowlExpand * 0.35f, 12.5f + bowlExpand * 0.6f, d)) * (1f - cliffG);
                    float primaryR = Mathf.Max(0f, 1f - cliffG - trailB);
                    float sum = Mathf.Max(0.0001f, primaryR + cliffG + trailB);

                    int idx = iz * vertsX + ix;
                    vertices[idx] = new Vector3(worldX, h, worldZ);
                    normals[idx] = n;
                    uvs[idx] = new Vector2(worldX * 0.085f, worldZ * 0.085f);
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

                    // Front-facing upward normals (+Y) in Unity LH coordinate system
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
            if (!Directory.Exists(TerrainMeshesDir))
            {
                Directory.CreateDirectory(TerrainMeshesDir);
            }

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

        // --- Continuous World-Space Noise Helpers ---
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
                freq *= 2.02f;
                amp *= 0.5f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        private static float RidgedMultifractal(float x, float z, int octaves)
        {
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1f;
            float weight = 1f;
            float norm = 0f;

            for (int i = 0; i < octaves; i++)
            {
                float n = Mathf.PerlinNoise(x * freq + i * 19.1f, z * freq + i * 37.3f);
                float signal = 1f - Mathf.Abs(n * 2f - 1f);
                signal *= signal;
                signal *= weight;
                weight = Mathf.Clamp01(signal * 1.8f);
                sum += signal * amp;
                norm += amp;
                freq *= 2.07f;
                amp *= 0.5f;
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
