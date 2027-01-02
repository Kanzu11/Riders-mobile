using RidersMobile.Player;
using RidersMobile.World;
using UnityEditor;
using UnityEngine;

namespace RidersMobile.EditorTools
{
    /// <summary>
    /// Builds authentic off-trail extreme-sports mountain landmarks (zero riding-line
    /// snags!): Summit Start Lodge with warm glowing windows & observation deck,
    /// Alpine Gondola Ski-Lift towers with sagging catenary steel cables & suspended
    /// colored cabins, Pine Valley Fire-Lookout Watchtower, and Red Canyon Beacon Camp.
    /// </summary>
    public static class AlpineLandmarkBuilder
    {
        private const string MatDir = "Assets/_Game/Materials/Landmarks";

        private struct LandmarkMats
        {
            public Material timber, stone, metal, roofSlate, windowGlow, gondolaRed, gondolaBlue, flagOrange;
        }

        public static void BuildSummitLodge(Transform parent, MapId biome)
        {
            LandmarkMats m = EnsureMaterials();
            ProceduralBiomeTerrain.EvaluatePoint(biome, -22f, 2f, out Vector3 groundPos, out _);

            GameObject lodge = new GameObject("SummitStartLodge");
            lodge.transform.SetParent(parent, false);
            lodge.transform.SetPositionAndRotation(groundPos + new Vector3(0f, -0.6f, 0f), Quaternion.Euler(0f, 34f, 0f));

            // Stone foundation & wraparound timber observation deck
            Box("Foundation", lodge.transform, new Vector3(0f, 0.8f, 0f), new Vector3(9.4f, 1.8f, 7.2f), Quaternion.identity, m.stone);
            Box("TimberDeck", lodge.transform, new Vector3(0f, 1.75f, 2.2f), new Vector3(11.4f, 0.35f, 9.6f), Quaternion.identity, m.timber);
            Box("DeckRailF", lodge.transform, new Vector3(0f, 2.65f, 6.85f), new Vector3(11.2f, 0.14f, 0.14f), Quaternion.identity, m.timber);

            // A-Frame Cabin Body & Warm Emissive Windows
            Box("CabinBody", lodge.transform, new Vector3(0f, 3.8f, -0.6f), new Vector3(8.2f, 3.8f, 6.0f), Quaternion.identity, m.timber);
            Box("WindowMain", lodge.transform, new Vector3(0f, 3.9f, 2.45f), new Vector3(4.6f, 1.8f, 0.15f), Quaternion.identity, m.windowGlow);
            Box("WindowSideL", lodge.transform, new Vector3(-4.15f, 3.9f, -0.6f), new Vector3(0.15f, 1.4f, 2.6f), Quaternion.identity, m.windowGlow);
            Box("WindowSideR", lodge.transform, new Vector3(4.15f, 3.9f, -0.6f), new Vector3(0.15f, 1.4f, 2.6f), Quaternion.identity, m.windowGlow);

            // Steep Pitched Chalet Roof & Stone Chimney
            Box("RoofL", lodge.transform, new Vector3(-2.6f, 6.6f, -0.6f), new Vector3(6.6f, 0.38f, 7.8f), Quaternion.Euler(0f, 0f, 36f), m.roofSlate);
            Box("RoofR", lodge.transform, new Vector3(2.6f, 6.6f, -0.6f), new Vector3(6.6f, 0.38f, 7.8f), Quaternion.Euler(0f, 0f, -36f), m.roofSlate);
            Box("Chimney", lodge.transform, new Vector3(-2.8f, 7.6f, -2.1f), new Vector3(1.1f, 3.4f, 1.1f), Quaternion.identity, m.stone);

            // Expedition Flagpoles flanking the deck
            for (int i = 0; i < 2; i++)
            {
                float fx = i == 0 ? -5.0f : 5.0f;
                Cyl($"FlagPole_{i}", lodge.transform, new Vector3(fx, 4.8f, 6.4f), new Vector3(0.12f, 3.2f, 0.12f), Quaternion.identity, m.metal);
                Box($"FlagBanner_{i}", lodge.transform, new Vector3(fx + 0.9f, 7.0f, 6.4f), new Vector3(1.7f, 0.9f, 0.08f), Quaternion.identity, m.flagOrange);
            }
        }

        public static void BuildGondolaLiftLine(Transform parent, MapId biome, float zStart, float zEnd)
        {
            LandmarkMats m = EnsureMaterials();
            GameObject group = new GameObject("GondolaLiftLine");
            group.transform.SetParent(parent, false);

            const float sideOffset = 52f;
            float[] zs = { zStart + 20f, Mathf.Lerp(zStart, zEnd, 0.5f), zEnd - 20f };
            Vector3[] cableTopL = new Vector3[zs.Length];
            Vector3[] cableTopR = new Vector3[zs.Length];

            for (int i = 0; i < zs.Length; i++)
            {
                float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(biome, zs[i]);
                ProceduralBiomeTerrain.EvaluatePoint(biome, cx + sideOffset, zs[i], out Vector3 gPos, out _);
                float h = 15.5f;
                Vector3 top = gPos + Vector3.up * h;

                GameObject tower = new GameObject($"LiftTower_{i}");
                tower.transform.SetParent(group.transform, false);
                Cyl("Mast", tower.transform, gPos + Vector3.up * (h * 0.5f), new Vector3(0.85f, h * 0.5f, 0.85f), Quaternion.identity, m.metal);
                Box("CrossArm", tower.transform, top, new Vector3(7.2f, 0.55f, 0.75f), Quaternion.identity, m.metal);
                Box("SheaveL", tower.transform, top + new Vector3(-3.3f, 0.1f, 0f), new Vector3(0.45f, 0.65f, 1.8f), Quaternion.identity, m.roofSlate);
                Box("SheaveR", tower.transform, top + new Vector3(3.3f, 0.1f, 0f), new Vector3(0.45f, 0.65f, 1.8f), Quaternion.identity, m.roofSlate);
                cableTopL[i] = top + new Vector3(-3.3f, 0.3f, 0f);
                cableTopR[i] = top + new Vector3(3.3f, 0.3f, 0f);
            }

            // Connect towers with continuous sagging steel catenary cables + suspended colored Gondola Cabins!
            for (int i = 0; i < zs.Length - 1; i++)
            {
                BuildCableSpan(group.transform, cableTopL[i], cableTopL[i + 1], m.metal, m.gondolaRed, m.windowGlow, withCabinAt: 0.45f);
                BuildCableSpan(group.transform, cableTopR[i], cableTopR[i + 1], m.metal, m.gondolaBlue, m.windowGlow, withCabinAt: 0.68f);
            }
        }

        public static void BuildBiomeTowerLandmark(Transform parent, MapId biome)
        {
            LandmarkMats m = EnsureMaterials();
            float z = 268f;
            float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(biome, z);
            ProceduralBiomeTerrain.EvaluatePoint(biome, cx - 44f, z, out Vector3 gPos, out _);

            GameObject tower = new GameObject(biome == MapId.RedCanyon ? "CanyonBeaconTower" : "PineFireLookoutTower");
            tower.transform.SetParent(parent, false);
            tower.transform.position = gPos + new Vector3(0f, -0.5f, 0f);

            Material legMat = biome == MapId.RedCanyon ? m.metal : m.timber;
            float h = 13f;
            float spread = 2.4f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Cyl($"Leg_{sx}_{sz}", tower.transform, new Vector3(sx * spread * 0.8f, h * 0.5f, sz * spread * 0.8f),
                        new Vector3(0.32f, h * 0.5f, 0.32f), Quaternion.Euler(sz * -4f, 0f, sx * 4f), legMat);

            Box("Platform", tower.transform, new Vector3(0f, h, 0f), new Vector3(5.6f, 0.42f, 5.6f), Quaternion.identity, legMat);
            Box("CabWalls", tower.transform, new Vector3(0f, h + 1.6f, 0f), new Vector3(3.8f, 2.8f, 3.8f), Quaternion.identity, biome == MapId.RedCanyon ? m.metal : m.timber);
            Box("CabWindows", tower.transform, new Vector3(0f, h + 1.9f, 0f), new Vector3(3.96f, 1.15f, 3.96f), Quaternion.identity, m.windowGlow);
            Box("CabRoof", tower.transform, new Vector3(0f, h + 3.2f, 0f), new Vector3(5.2f, 0.45f, 5.2f), Quaternion.identity, m.roofSlate);
            Cyl("BeaconPole", tower.transform, new Vector3(0f, h + 4.8f, 0f), new Vector3(0.14f, 1.5f, 0.14f), Quaternion.identity, m.metal);
            Box("BeaconTip", tower.transform, new Vector3(0f, h + 6.3f, 0f), new Vector3(0.42f, 0.42f, 0.42f), Quaternion.identity, m.flagOrange);
        }

        private static void BuildCableSpan(Transform parent, Vector3 a, Vector3 b, Material cableMat, Material cabinMat, Material glassMat, float withCabinAt)
        {
            const int segs = 6;
            Vector3 prev = a;
            for (int i = 1; i <= segs; i++)
            {
                float t = i / (float)segs;
                Vector3 pt = Vector3.Lerp(a, b, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * 2.1f);
                Vector3 mid = (prev + pt) * 0.5f;
                Vector3 dir = pt - prev;
                Cyl("CableSeg", parent, mid, new Vector3(0.09f, dir.magnitude * 0.5f, 0.09f),
                    Quaternion.FromToRotation(Vector3.up, dir.normalized), cableMat);
                prev = pt;
            }

            Vector3 hookPos = Vector3.Lerp(a, b, withCabinAt) + Vector3.down * (Mathf.Sin(withCabinAt * Mathf.PI) * 2.1f);
            GameObject cabin = new GameObject("GondolaCabin");
            cabin.transform.SetParent(parent, false);
            cabin.transform.position = hookPos;
            Cyl("HangerArm", cabin.transform, new Vector3(0f, -1.25f, 0f), new Vector3(0.14f, 1.25f, 0.14f), Quaternion.identity, cableMat);
            Box("CabinBody", cabin.transform, new Vector3(0f, -3.1f, 0f), new Vector3(2.2f, 2.2f, 2.5f), Quaternion.identity, cabinMat);
            Box("CabinGlass", cabin.transform, new Vector3(0f, -2.7f, 0f), new Vector3(2.28f, 0.95f, 2.58f), Quaternion.identity, glassMat);
        }

        public static void BuildRidgeFlareGate(Transform parent, MapId biome, float offsetX, float worldZ, Material smokeMat)
        {
            LandmarkMats m = EnsureMaterials();
            float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(biome, worldZ);
            ProceduralBiomeTerrain.EvaluatePoint(biome, cx + offsetX, worldZ, out Vector3 gPos, out _);

            GameObject gateRoot = new GameObject($"RidgeFlareGate_{Mathf.RoundToInt(worldZ)}");
            gateRoot.transform.SetParent(parent, false);
            gateRoot.transform.SetPositionAndRotation(gPos, Quaternion.identity);

            // Trigger box generously sized so riding or flying through always counts cleanly
            BoxCollider trig = gateRoot.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 2.8f, 0f);
            trig.size = new Vector3(10.5f, 7.5f, 5.5f);

            Material flareMat = GetMat("Mat_LM_FlareRedOrange", new Color(1.0f, 0.25f, 0.08f), 0.7f, 0.1f, new Color(1.0f, 0.23f, 0.08f) * 3.4f);
            ParticleSystem[] smokes = new ParticleSystem[2];

            for (int side = -1; side <= 1; side += 2)
            {
                int idx = side < 0 ? 0 : 1;
                float px = side * 4.4f;
                // Angled timber gate post (no snag collider)
                Cyl($"TimberPost_{idx}", gateRoot.transform, new Vector3(px, 2.1f, 0f), new Vector3(0.24f, 2.2f, 0.24f),
                    Quaternion.Euler(0f, 0f, side * -8f), m.timber);
                // Signal flare stick
                Cyl($"FlareStick_{idx}", gateRoot.transform, new Vector3(px * 0.90f, 0.55f, 0.2f), new Vector3(0.14f, 0.45f, 0.14f),
                    Quaternion.Euler(14f, 0f, side * -12f), flareMat);

                if (smokeMat != null)
                {
                    GameObject psGo = new GameObject($"FlareSmoke_{idx}");
                    psGo.transform.SetParent(gateRoot.transform, false);
                    psGo.transform.localPosition = new Vector3(px * 0.88f, 0.95f, 0.2f);
                    ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
                    var main = ps.main;
                    main.loop = true;
                    main.playOnAwake = true;
                    main.startLifetime = 2.4f;
                    main.startSpeed = 3.2f;
                    main.startSize = 1.65f;
                    main.startColor = new Color(1.0f, 0.36f, 0.12f, 0.58f);
                    main.maxParticles = 28;
                    main.simulationSpace = ParticleSystemSimulationSpace.World;
                    var em = ps.emission;
                    em.rateOverTime = 11f;
                    var sh = ps.shape;
                    sh.shapeType = ParticleSystemShapeType.Cone;
                    sh.angle = 16f;
                    sh.radius = 0.22f;
                    var rend = ps.GetComponent<ParticleSystemRenderer>();
                    rend.sharedMaterial = smokeMat;
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                    smokes[idx] = ps;
                }
            }

            // 3D Spatial Flare Sizzle emitter
            gateRoot.AddComponent<AudioSource>();
            var emitter = gateRoot.AddComponent<RidersMobile.Audio.WorldSpatialAudioEmitter>();
            emitter.Configure(RidersMobile.Audio.SpatialEmitterKind.FlareSizzle, volume: 0.40f, maxDist: 42f, doppler: 0.4f);

            var gateComp = gateRoot.AddComponent<RidgeFlareGate>();
            gateComp.Configure(smokes);
        }

        private static LandmarkMats EnsureMaterials()
        {
            if (!System.IO.Directory.Exists(MatDir)) System.IO.Directory.CreateDirectory(MatDir);
            return new LandmarkMats
            {
                timber = GetMat("Mat_LM_Timber", new Color(0.36f, 0.22f, 0.12f), 0.18f, 0f),
                stone = GetMat("Mat_LM_Stone", new Color(0.42f, 0.43f, 0.45f), 0.22f, 0f),
                metal = GetMat("Mat_LM_Metal", new Color(0.58f, 0.62f, 0.66f), 0.62f, 0.85f),
                roofSlate = GetMat("Mat_LM_Roof", new Color(0.18f, 0.21f, 0.25f), 0.35f, 0.25f),
                windowGlow = GetMat("Mat_LM_WindowGlow", new Color(1.0f, 0.82f, 0.48f), 0.85f, 0.1f, new Color(1.0f, 0.72f, 0.32f) * 2.4f),
                gondolaRed = GetMat("Mat_LM_GondolaRed", new Color(0.88f, 0.16f, 0.14f), 0.82f, 0.45f),
                gondolaBlue = GetMat("Mat_LM_GondolaBlue", new Color(0.12f, 0.56f, 0.92f), 0.82f, 0.45f),
                flagOrange = GetMat("Mat_LM_FlagOrange", new Color(1.0f, 0.44f, 0.10f), 0.30f, 0f, new Color(1.0f, 0.36f, 0.08f) * 1.1f)
            };
        }

        private static Material GetMat(string name, Color col, float smooth, float metal, Color? emission = null)
        {
            string path = $"{MatDir}/{name}.mat";
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(sh) { name = name }; AssetDatabase.CreateAsset(mat, path); }
            else if (mat.shader != sh) mat.shader = sh;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metal);
            if (emission.HasValue && mat.HasProperty("_EmissionColor")) { mat.SetColor("_EmissionColor", emission.Value); mat.EnableKeyword("_EMISSION"); }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void Box(string name, Transform p, Vector3 lp, Vector3 ls, Quaternion lr, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(p, false);
            go.transform.localPosition = lp; go.transform.localRotation = lr; go.transform.localScale = ls;
            Collider c = go.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void Cyl(string name, Transform p, Vector3 lp, Vector3 ls, Quaternion lr, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name; go.transform.SetParent(p, false);
            go.transform.localPosition = lp; go.transform.localRotation = lr; go.transform.localScale = ls;
            Collider c = go.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }
}
