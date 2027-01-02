using System.IO;
using RidersMobile.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RidersMobile.EditorTools
{
    /// <summary>
    /// Generates a majestic zero-collider, single-draw-call 360° colossal mountain
    /// horizon ring (radius 680m..2600m, soaring +550m..+1480m!) with Matterhorn-style
    /// fluted ridges, glacial snow caps (R), cliff granite (G), and cirque AO (A).
    /// </summary>
    public static class SuperHighMountainRangeBuilder
    {
        public const string MeshAssetPath = "Assets/_Game/Models/ProceduralTerrain/SuperHighPeaks_Mesh.asset";

        public static GameObject BuildInActiveScene(
            Transform playerTransform, WorldStreamer streamer,
            Material alpineMat, Material canyonMat, Material pineMat)
        {
            string dir = Path.GetDirectoryName(MeshAssetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            Mesh peakMesh = EnsureSuperPeakMesh();

            GameObject go = new GameObject("SuperHighMountainRange");
            go.transform.position = new Vector3(0f, 120f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = peakMesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = alpineMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            SuperHighMountainBinder binder = go.AddComponent<SuperHighMountainBinder>();
            binder.Configure(playerTransform, streamer, mr, alpineMat, canyonMat, pineMat);
            return go;
        }

        public static Mesh EnsureSuperPeakMesh()
        {
            const int angSegs = 128;
            const int radSegs = 24;
            int ringStride = angSegs + 1;
            Vector3[] verts = new Vector3[ringStride * (radSegs + 1)];
            Color[] colors = new Color[verts.Length];
            Vector2[] uvs = new Vector2[verts.Length];
            int[] tris = new int[angSegs * radSegs * 6];

            int idx = 0;
            for (int r = 0; r <= radSegs; r++)
            {
                float tr = r / (float)radSegs;
                float radius = Mathf.Lerp(680f, 2600f, tr);
                // Smooth rise envelope from inner skirt (0m) up to towering summit spine (+550m..+1480m!)
                float ridgeEnv = Mathf.Sin(tr * Mathf.PI);
                float backWall = Mathf.Pow(tr, 0.85f);

                for (int a = 0; a <= angSegs; a++)
                {
                    float ta = a / (float)angSegs;
                    float theta = ta * Mathf.PI * 2f;
                    float ca = Mathf.Cos(theta);
                    float sa = Mathf.Sin(theta);
                    float x = ca * radius;
                    float z = sa * radius;

                    // Tile angularly with 2D periodic trig noise so seam at 0 == 2pi is 100% seamless!
                    float nx = ca * 2.4f + 5.1f;
                    float nz = sa * 2.4f + 8.3f;
                    float fbm = Fbm(nx + tr * 1.4f, nz - tr * 1.1f, 4);
                    float sharp = Ridged(nx * 1.6f + 12f, nz * 1.6f + 4f, 4);
                    float heroMatterhorn = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(theta * 5f + 0.8f) * 0.5f + 0.5f), 2.2f);
                    float twinSpire = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(theta * 9f - 0.5f) * 0.5f + 0.5f), 2.6f);

                    float height = (-85f * (1f - tr))
                                 + ridgeEnv * (340f + fbm * 420f + sharp * 560f)
                                 + backWall * (220f + heroMatterhorn * 380f + twinSpire * 240f);
                    if (r == 0) height = -120f; // Skirt drops cleanly below playable terrain

                    verts[idx] = new Vector3(x, height, z);
                    uvs[idx] = new Vector2(ta * 16f, tr * 4f);

                    // Vertex biome splat weights: R=Snow cap (high elevation), G=Fluted cliff rock, A=Cirque AO
                    float snow = Mathf.Clamp01((height - 260f) / 480f);
                    float rock = 1f - snow;
                    float ao = Mathf.Clamp(0.45f + tr * 0.35f + sharp * 0.25f, 0.38f, 1.0f);
                    colors[idx] = new Color(snow, rock, 0f, ao);
                    idx++;
                }
            }

            int t = 0;
            for (int r = 0; r < radSegs; r++)
            {
                for (int a = 0; a < angSegs; a++)
                {
                    int v00 = r * ringStride + a;
                    int v10 = v00 + 1;
                    int v01 = v00 + ringStride;
                    int v11 = v01 + 1;
                    tris[t++] = v00; tris[t++] = v01; tris[t++] = v10;
                    tris[t++] = v10; tris[t++] = v01; tris[t++] = v11;
                }
            }

            Mesh mesh = new Mesh { name = "SuperHighPeaks_Mesh", indexFormat = IndexFormat.UInt16 };
            mesh.vertices = verts;
            mesh.colors = colors;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshAssetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, MeshAssetPath);
            return mesh;
        }

        private static float Fbm(float x, float z, int octaves)
        {
            float val = 0f, amp = 0.5f, freq = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                val += Mathf.PerlinNoise(x * freq, z * freq) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.04f;
            }
            return norm > 0f ? val / norm : 0f;
        }

        private static float Ridged(float x, float z, int octaves)
        {
            float val = 0f, amp = 0.55f, freq = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float r = 1f - Mathf.Abs(Mathf.PerlinNoise(x * freq, z * freq) * 2f - 1f);
                val += (r * r) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.1f;
            }
            return norm > 0f ? val / norm : 0f;
        }
    }
}
