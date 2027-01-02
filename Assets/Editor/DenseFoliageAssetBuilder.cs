using System.IO;
using UnityEditor;
using UnityEngine;

namespace RidersMobile.EditorTools
{
    /// <summary>
    /// Generates compact GPU-instanced 3D foliage meshes (5-tier pines, faceted boulders,
    /// and curved 3D grass tufts) + instanced materials so DenseWorldFoliageRenderer can
    /// render thousands of living trees & swaying grass tufts in just 4 draw calls.
    /// </summary>
    public static class DenseFoliageAssetBuilder
    {
        private const string MeshDir = "Assets/_Game/Models/ProceduralTerrain";
        private const string MatDir = "Assets/_Game/Materials";

        public struct FoliageAssets
        {
            public Mesh pineGreenMesh;
            public Mesh pineSnowyMesh;
            public Mesh boulderMesh;
            public Mesh grassTuftMesh;
            public Material pineGreenMat;
            public Material pineSnowyMat;
            public Material boulderMat;
            public Material grassAlpineMat;
            public Material grassCanyonMat;
            public Material grassPineMat;
        }

        public static FoliageAssets EnsureAll()
        {
            if (!Directory.Exists(MeshDir)) Directory.CreateDirectory(MeshDir);
            if (!Directory.Exists(MatDir)) Directory.CreateDirectory(MatDir);

            FoliageAssets fa = new FoliageAssets
            {
                pineGreenMesh = SaveOrUpdateMesh(BuildMultiTierPineMesh("Mesh_InstancedPineGreen", isSnowy: false), $"{MeshDir}/Mesh_InstancedPineGreen.asset"),
                pineSnowyMesh = SaveOrUpdateMesh(BuildMultiTierPineMesh("Mesh_InstancedPineSnowy", isSnowy: true), $"{MeshDir}/Mesh_InstancedPineSnowy.asset"),
                boulderMesh = SaveOrUpdateMesh(BuildBoulderMesh("Mesh_InstancedBoulder"), $"{MeshDir}/Mesh_InstancedBoulder.asset"),
                grassTuftMesh = SaveOrUpdateMesh(BuildGrassTuftMesh("Mesh_InstancedGrassTuft"), $"{MeshDir}/Mesh_InstancedGrassTuft.asset")
            };

            Shader sssShader = Shader.Find("RidersMobile/URP_FoliageSSS") ?? Shader.Find("Universal Render Pipeline/Lit");
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            Shader grassShader = Shader.Find("RidersMobile/URP_InstancedGrassWind") ?? litShader;

            fa.pineGreenMat = EnsureMat("Mat_InstancedPineGreen", sssShader, new Color(0.28f, 0.46f, 0.26f), true);
            SetColor(fa.pineGreenMat, "_SSSColor", new Color(0.45f, 0.85f, 0.28f));

            fa.pineSnowyMat = EnsureMat("Mat_InstancedPineSnowy", sssShader, new Color(0.68f, 0.80f, 0.82f), true);
            SetColor(fa.pineSnowyMat, "_SSSColor", new Color(0.75f, 0.90f, 1.00f));

            // Bind real Poly Haven scanned conifer needle textures if downloaded into Textures/CC0/Foliage/
            TryBindPolyHavenConiferTexture(fa.pineGreenMat, fa.pineSnowyMat);

            fa.boulderMat = EnsureMat("Mat_InstancedBoulder", litShader, new Color(0.56f, 0.54f, 0.52f), true);
            SetFloat(fa.boulderMat, "_Smoothness", 0.22f);
            Texture2D rockTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Models/CC0/boulder_01/textures/boulder_01_diff_1k.jpg");
            if (rockTex != null && fa.boulderMat.HasProperty("_BaseMap")) fa.boulderMat.SetTexture("_BaseMap", rockTex);
            Texture2D rockNor = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Models/CC0/boulder_01/textures/boulder_01_nor_gl_1k.jpg");
            if (rockNor != null && fa.boulderMat.HasProperty("_BumpMap")) { fa.boulderMat.SetTexture("_BumpMap", rockNor); fa.boulderMat.EnableKeyword("_NORMALMAP"); }

            fa.grassAlpineMat = EnsureGrassMat("Mat_InstancedGrassAlpine", grassShader, new Color(0.40f, 0.48f, 0.44f), new Color(0.78f, 0.88f, 0.86f), new Color(0.82f, 0.94f, 1.0f));
            fa.grassCanyonMat = EnsureGrassMat("Mat_InstancedGrassCanyon", grassShader, new Color(0.42f, 0.28f, 0.14f), new Color(0.74f, 0.56f, 0.26f), new Color(0.95f, 0.72f, 0.38f));
            fa.grassPineMat = EnsureGrassMat("Mat_InstancedGrassPine", grassShader, new Color(0.12f, 0.28f, 0.10f), new Color(0.44f, 0.72f, 0.22f), new Color(0.76f, 0.95f, 0.36f));

            return fa;
        }

        private static Mesh BuildMultiTierPineMesh(string name, bool isSnowy)
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();

            // Tapered trunk
            AddCone(verts, norms, uvs, tris, new Vector3(0f, 0f, 0f), 0.38f, 0.14f, 4.5f, 6);

            // 5 lush layered bough tiers
            float[] ys = { 2.0f, 3.6f, 5.2f, 6.7f, 8.1f };
            float[] rs = { 2.9f, 2.4f, 1.9f, 1.35f, 0.85f };
            float[] hs = { 2.4f, 2.3f, 2.1f, 1.9f, 1.7f };
            for (int i = 0; i < ys.Length; i++)
            {
                AddCone(verts, norms, uvs, tris, new Vector3(0f, ys[i], 0f), rs[i], 0.08f, hs[i], 7);
            }

            Mesh m = new Mesh { name = name };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildBoulderMesh(string name)
        {
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh m = Object.Instantiate(tmp.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(tmp);
            Vector3[] vs = m.vertices;
            for (int i = 0; i < vs.Length; i++)
            {
                Vector3 v = vs[i];
                float rockN = 0.78f + Mathf.PerlinNoise(v.x * 2.4f + 5.1f, v.z * 2.4f + v.y * 1.9f) * 0.48f;
                vs[i] = new Vector3(v.x * rockN * 1.15f, Mathf.Max(-0.35f, v.y * rockN * 0.82f) + 0.25f, v.z * rockN);
            }
            m.vertices = vs; m.name = name;
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildGrassTuftMesh(string name)
        {
            // 3 crossed curved grass blade strips with UV.y = 0 at root -> 1 at tip
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();

            for (int i = 0; i < 4; i++)
            {
                float yaw = i * 45f * Mathf.Deg2Rad;
                Vector3 r = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * 0.26f;
                Vector3 lean = new Vector3(-Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * (i % 2 == 0 ? 0.14f : -0.14f);
                int b = verts.Count;
                verts.Add(-r); uvs.Add(new Vector2(0f, 0f)); norms.Add(Vector3.up);
                verts.Add(r); uvs.Add(new Vector2(1f, 0f)); norms.Add(Vector3.up);
                verts.Add(-r * 0.55f + Vector3.up * 0.36f + lean * 0.35f); uvs.Add(new Vector2(0f, 0.55f)); norms.Add(Vector3.up);
                verts.Add(r * 0.55f + Vector3.up * 0.36f + lean * 0.35f); uvs.Add(new Vector2(1f, 0.55f)); norms.Add(Vector3.up);
                verts.Add(Vector3.up * 0.68f + lean); uvs.Add(new Vector2(0.5f, 1.0f)); norms.Add(Vector3.up);

                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
                tris.Add(b + 2); tris.Add(b + 4); tris.Add(b + 3);
            }

            Mesh m = new Mesh { name = name };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static void AddCone(
            System.Collections.Generic.List<Vector3> verts,
            System.Collections.Generic.List<Vector3> norms,
            System.Collections.Generic.List<Vector2> uvs,
            System.Collections.Generic.List<int> tris,
            Vector3 origin, float rBottom, float rTop, float height, int segs)
        {
            int start = verts.Count;
            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                Vector3 n = new Vector3(c, 0.45f, s).normalized;
                verts.Add(origin + new Vector3(c * rBottom, 0f, s * rBottom));
                norms.Add(n); uvs.Add(new Vector2(i / (float)segs, 0f));
                verts.Add(origin + new Vector3(c * rTop, height, s * rTop));
                norms.Add(n); uvs.Add(new Vector2(i / (float)segs, 1f));
            }
            for (int i = 0; i < segs; i++)
            {
                int a = start + i * 2;
                tris.Add(a); tris.Add(a + 1); tris.Add(a + 2);
                tris.Add(a + 2); tris.Add(a + 1); tris.Add(a + 3);
            }
        }

        private static Material EnsureMat(string name, Shader shader, Color color, bool instancing)
        {
            string path = $"{MatDir}/{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader) { name = name }; AssetDatabase.CreateAsset(m, path); }
            else if (shader != null && m.shader != shader) m.shader = shader;
            m.enableInstancing = instancing;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void TryBindPolyHavenConiferTexture(Material greenMat, Material snowyMat)
        {
            const string dir = "Assets/_Game/Textures/CC0/Foliage";
            if (!Directory.Exists(dir)) return;
            string twigDiff = null, twigAlpha = null;
            foreach (string f in Directory.GetFiles(dir))
            {
                string bn = Path.GetFileName(f).ToLowerInvariant();
                if (!bn.EndsWith(".jpg") && !bn.EndsWith(".png")) continue;
                if (bn.Contains("bark")) continue;
                if (bn.Contains("alpha") && twigAlpha == null) twigAlpha = f.Replace('\\', '/');
                else if (bn.Contains("twigs_diff")) twigDiff = f.Replace('\\', '/');
                else if (bn.Contains("diff") && twigDiff == null) twigDiff = f.Replace('\\', '/');
            }
            if (string.IsNullOrEmpty(twigDiff)) return;

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(twigDiff);
            if (!string.IsNullOrEmpty(twigAlpha))
            {
                string packedPath = $"{dir}/PH_Conifer_AlbedoAlpha.png";
                if (!File.Exists(packedPath))
                {
                    byte[] db = File.ReadAllBytes(twigDiff);
                    byte[] ab = File.ReadAllBytes(twigAlpha);
                    Texture2D d = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                    Texture2D a = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                    if (d.LoadImage(db) && a.LoadImage(ab))
                    {
                        Color32[] dp = d.GetPixels32();
                        int w = d.width, h = d.height;
                        Color32[] outPx = new Color32[dp.Length];
                        for (int i = 0; i < dp.Length; i++)
                        {
                            byte al = (byte)Mathf.RoundToInt(a.GetPixelBilinear((i % w) / (float)w, (i / w) / (float)h).r * 255f);
                            outPx[i] = new Color32(dp[i].r, dp[i].g, dp[i].b, al);
                        }
                        Texture2D p = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
                        p.SetPixels32(outPx); p.Apply();
                        File.WriteAllBytes(packedPath, p.EncodeToPNG());
                        Object.DestroyImmediate(p);
                    }
                    Object.DestroyImmediate(d); Object.DestroyImmediate(a);
                    AssetDatabase.ImportAsset(packedPath, ImportAssetOptions.ForceUpdate);
                }
                TextureImporter pi = AssetImporter.GetAtPath(packedPath) as TextureImporter;
                if (pi != null)
                {
                    pi.alphaIsTransparency = true;
                    pi.maxTextureSize = 512;
                    TextureImporterPlatformSettings android = pi.GetPlatformTextureSettings("Android");
                    android.overridden = true;
                    android.maxTextureSize = 512;
                    android.format = TextureImporterFormat.ASTC_6x6;
                    pi.SetPlatformTextureSettings(android);
                    pi.SaveAndReimport();
                }
                Texture2D packed = AssetDatabase.LoadAssetAtPath<Texture2D>(packedPath);
                if (packed != null) tex = packed;
            }
            if (tex == null) return;
            foreach (Material m in new[] { greenMat, snowyMat })
            {
                if (m == null) continue;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (!string.IsNullOrEmpty(twigAlpha))
                {
                    if (m.HasProperty("_UseAlphaClip")) m.SetFloat("_UseAlphaClip", 1f);
                    if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.30f);
                }
                EditorUtility.SetDirty(m);
            }
        }

        private static Material EnsureGrassMat(string name, Shader shader, Color bottom, Color tip, Color sss)
        {
            Material m = EnsureMat(name, shader, bottom, true);
            SetColor(m, "_TipColor", tip);
            SetColor(m, "_SSSColor", sss);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void SetColor(Material m, string prop, Color c) { if (m != null && m.HasProperty(prop)) m.SetColor(prop, c); }
        private static void SetFloat(Material m, string prop, float v) { if (m != null && m.HasProperty(prop)) m.SetFloat(prop, v); }

        private static Mesh SaveOrUpdateMesh(Mesh mesh, string path)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
