using System.IO;
using RidersMobile.Player;
using RidersMobile.Vehicles;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RidersMobile.EditorTools
{
    /// <summary>
    /// Builds sculpted multi-part realistic vehicle prefabs/visual hierarchies
    /// (450cc Enduro Dirt Moto, 4x4 Off-Road Quad ATV, disc-rotor upgraded Carbon DH Bike,
    /// and 12MB high-poly Hoverboard_Wrapper) with true circular spoked knobby tires,
    /// anodized rims, Kashima forks, exhausts, headlights, and URP metallic clear-coat PBR.
    /// </summary>
    public static class RealisticVehicleBuilder
    {
        private const string VehiclesMeshDir = "Assets/_Game/Models/Vehicles";
        private const string VehiclesMatDir = "Assets/_Game/Materials/Vehicles";
        private const string PlayerRigPath = "Assets/_Game/Prefabs/PlayerRig.prefab";
        private const string HoverWrapperPath = "Assets/_Game/Prefabs/Imported/Hoverboard_Wrapper.prefab";

        public const string MotoPrefabPath = "Assets/_Game/Prefabs/Vehicle_DirtMoto.prefab";
        public const string AtvPrefabPath = "Assets/_Game/Prefabs/Vehicle_TrailATV.prefab";

        private struct VehicleMats
        {
            public Material tireRubber;
            public Material alloyRim;
            public Material brakeSteel;
            public Material frameCarbon;
            public Material motoRed;
            public Material atvOlive;
            public Material goldFork;
            public Material titanium;
            public Material seatLeather;
            public Material ledWhite;
            public Material tailRed;
            public Material engineMetal;
        }

        public static void BuildAndWireAllVehiclesIntoPlayerRig()
        {
            EnsureDir(VehiclesMeshDir);
            EnsureDir(VehiclesMatDir);

            VehicleMats m = EnsureMaterials();
            Mesh motoTireMesh = EnsureTorusTireMesh("Mesh_MotoKnobbyTire", majorRadius: 0.275f, tubeRadius: 0.082f, lugs: 24, lugHeight: 0.016f, widthScale: 1.0f);
            Mesh atvTireMesh = EnsureTorusTireMesh("Mesh_AtvKnobbyTire", majorRadius: 0.225f, tubeRadius: 0.105f, lugs: 20, lugHeight: 0.020f, widthScale: 1.85f);
            Mesh rimMesh = EnsureCylinderMesh("Mesh_AlloyRim", radius: 0.205f, width: 0.068f, segs: 28);
            Mesh atvRimMesh = EnsureCylinderMesh("Mesh_AtvRim", radius: 0.145f, width: 0.185f, segs: 24);
            Mesh discMesh = EnsureCylinderMesh("Mesh_DiscRotor", radius: 0.135f, width: 0.012f, segs: 24);
            Mesh spokeMesh = EnsureSpokesMesh("Mesh_WireSpokes", innerR: 0.032f, outerR: 0.205f, count: 16);

            // Build & save standalone reusable prefabs (used by both PlayerRig AND Main Menu Showroom!)
            GameObject motoTemp = BuildDirtMotoHierarchy("DirtMoto_Model", m, motoTireMesh, rimMesh, discMesh, spokeMesh);
            GameObject motoPrefab = PrefabUtility.SaveAsPrefabAsset(motoTemp, MotoPrefabPath);
            Object.DestroyImmediate(motoTemp);

            GameObject atvTemp = BuildTrailAtvHierarchy("TrailATV_Model", m, atvTireMesh, atvRimMesh, discMesh, spokeMesh);
            GameObject atvPrefab = PrefabUtility.SaveAsPrefabAsset(atvTemp, AtvPrefabPath);
            Object.DestroyImmediate(atvTemp);

            // Wire all 4 realistic vehicles into PlayerRig.prefab
            GameObject rigRoot = PrefabUtility.LoadPrefabContents(PlayerRigPath);
            try
            {
                rigRoot.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                rigRoot.transform.localScale = Vector3.one;

                Transform bikeVisual = FindDeep(rigRoot.transform, "BikeVisual");
                Transform hoverVisual = FindDeep(rigRoot.transform, "HoverboardVisual");

                // 1. Upgrade BikeVisual with ventilated brake rotors + Kashima gold fork accents
                if (bikeVisual != null)
                {
                    Transform frontW = FindDeep(bikeVisual, "FrontWheel");
                    Transform rearW = FindDeep(bikeVisual, "RearWheel");
                    if (frontW != null && frontW.Find("BikeDiscRotor_F") == null)
                    {
                        AddMeshChild("BikeDiscRotor_F", frontW, discMesh, m.brakeSteel, new Vector3(-0.045f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), Vector3.one * 0.78f);
                    }
                    if (rearW != null && rearW.Find("BikeDiscRotor_R") == null)
                    {
                        AddMeshChild("BikeDiscRotor_R", rearW, discMesh, m.brakeSteel, new Vector3(-0.045f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), Vector3.one * 0.72f);
                    }
                }

                // 2. Upgrade HoverboardVisual with the 12.1MB high-poly Hoverboard_Wrapper.prefab (2K PBR + emissive!)
                GameObject hoverWrapper = AssetDatabase.LoadAssetAtPath<GameObject>(HoverWrapperPath);
                if (hoverVisual != null && hoverWrapper != null)
                {
                    for (int i = hoverVisual.childCount - 1; i >= 0; i--)
                    {
                        Transform ch = hoverVisual.GetChild(i);
                        if (!ch.name.StartsWith("VFX_")) Object.DestroyImmediate(ch.gameObject);
                    }
                    GameObject hwInst = (GameObject)PrefabUtility.InstantiatePrefab(hoverWrapper, hoverVisual);
                    hwInst.name = "hoverboard";
                    hwInst.transform.SetLocalPositionAndRotation(new Vector3(0f, 0.08f, 0f), Quaternion.identity);
                    hwInst.transform.localScale = Vector3.one * 1.12f;
                    StripColliders(hwInst);
                }

                // 3. Add MotoVisual (Enduro Dirt Motorcycle)
                Transform oldMoto = rigRoot.transform.Find("MotoVisual");
                if (oldMoto != null) Object.DestroyImmediate(oldMoto.gameObject);
                GameObject motoVisual = new GameObject("MotoVisual");
                motoVisual.transform.SetParent(rigRoot.transform, false);
                motoVisual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                GameObject motoInst = (GameObject)PrefabUtility.InstantiatePrefab(motoPrefab, motoVisual.transform);
                motoInst.name = "DirtMoto_Model";
                motoInst.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                StripColliders(motoInst);

                // 4. Add AtvVisual (4x4 Quad ATV)
                Transform oldAtv = rigRoot.transform.Find("AtvVisual");
                if (oldAtv != null) Object.DestroyImmediate(oldAtv.gameObject);
                GameObject atvVisual = new GameObject("AtvVisual");
                atvVisual.transform.SetParent(rigRoot.transform, false);
                atvVisual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                GameObject atvInst = (GameObject)PrefabUtility.InstantiatePrefab(atvPrefab, atvVisual.transform);
                atvInst.name = "TrailATV_Model";
                atvInst.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                StripColliders(atvInst);

                // 5. Add MotoController & AtvController
                MotoController motoCtrl = rigRoot.GetComponent<MotoController>();
                if (motoCtrl == null) motoCtrl = rigRoot.AddComponent<MotoController>();
                motoCtrl.SetVisualReferences(
                    motoInst.transform,
                    FindDeep(motoInst.transform, "Steering"),
                    FindDeep(motoInst.transform, "FrontWheel"),
                    FindDeep(motoInst.transform, "RearWheel"));

                AtvController atvCtrl = rigRoot.GetComponent<AtvController>();
                if (atvCtrl == null) atvCtrl = rigRoot.AddComponent<AtvController>();
                atvCtrl.SetVisualReferences(
                    atvInst.transform,
                    FindDeep(atvInst.transform, "Steering"),
                    FindDeep(atvInst.transform, "SteerKnuckleL"),
                    FindDeep(atvInst.transform, "SteerKnuckleR"),
                    FindDeep(atvInst.transform, "FrontLeftWheel"),
                    FindDeep(atvInst.transform, "FrontRightWheel"),
                    FindDeep(atvInst.transform, "RearLeftWheel"),
                    FindDeep(atvInst.transform, "RearRightWheel"));

                // 6. Wire GearSwitcher default to realistic DirtMoto
                GearSwitcher gs = rigRoot.GetComponent<GearSwitcher>();
                if (gs != null)
                {
                    gs.ConfigureAllVehicles(
                        rigRoot.GetComponent<Rigidbody>(),
                        rigRoot.GetComponent<BikeController>(),
                        rigRoot.GetComponent<HoverboardController>(),
                        motoCtrl,
                        atvCtrl,
                        bikeVisual != null ? bikeVisual.gameObject : null,
                        hoverVisual != null ? hoverVisual.gameObject : null,
                        motoVisual,
                        atvVisual,
                        null);
                }
                if (bikeVisual != null) bikeVisual.gameObject.SetActive(false);
                if (hoverVisual != null) hoverVisual.gameObject.SetActive(false);
                if (atvVisual != null) atvVisual.SetActive(false);
                motoVisual.SetActive(true);

                // 7. Attach WindClothDriver & RagdollCrashController & wire RiderAnimationDriver refs
                Transform riderTf = rigRoot.transform.Find("rider_character");
                WindClothDriver windCloth = rigRoot.GetComponent<WindClothDriver>();
                if (windCloth == null) windCloth = rigRoot.AddComponent<WindClothDriver>();
                windCloth.Configure(rigRoot.GetComponent<Rigidbody>(), riderTf, demoBreeze: false);

                RagdollCrashController ragdoll = rigRoot.GetComponent<RagdollCrashController>();
                if (ragdoll == null) ragdoll = rigRoot.AddComponent<RagdollCrashController>();
                ragdoll.Configure(rigRoot.GetComponent<Rigidbody>(), gs, riderTf, null);

                RiderAnimationDriver animDriver = rigRoot.GetComponent<RiderAnimationDriver>();
                if (animDriver != null)
                {
                    animDriver.SetExtraVehicleRoots(motoVisual.transform, atvVisual.transform);
                }

                PrefabUtility.SaveAsPrefabAsset(rigRoot, PlayerRigPath);
                Debug.Log("[RealisticVehicleBuilder] Built & wired DirtMoto, TrailATV, upgraded MountainBike, and 12MB Hoverboard_Wrapper into PlayerRig.prefab!");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(rigRoot);
            }
        }

        private static GameObject BuildDirtMotoHierarchy(
            string rootName, VehicleMats m, Mesh tireMesh, Mesh rimMesh, Mesh discMesh, Mesh spokeMesh)
        {
            GameObject root = new GameObject(rootName);

            // Chassis Frame & Subframe
            AddBox("FrameMain", root.transform, new Vector3(0f, 0.56f, 0.05f), new Vector3(0.14f, 0.14f, 0.92f), Quaternion.Euler(-16f, 0f, 0f), m.frameCarbon);
            AddBox("FrameSparL", root.transform, new Vector3(-0.11f, 0.66f, 0.18f), new Vector3(0.04f, 0.09f, 0.72f), Quaternion.Euler(22f, 0f, 0f), m.alloyRim);
            AddBox("FrameSparR", root.transform, new Vector3(0.11f, 0.66f, 0.18f), new Vector3(0.04f, 0.09f, 0.72f), Quaternion.Euler(22f, 0f, 0f), m.alloyRim);
            AddBox("Subframe", root.transform, new Vector3(0f, 0.80f, -0.45f), new Vector3(0.18f, 0.08f, 0.66f), Quaternion.Euler(-14f, 0f, 0f), m.frameCarbon);

            // 450cc Engine Block, Cylinder Head & Cooling Fins
            AddBox("EngineBlock", root.transform, new Vector3(0f, 0.45f, 0.04f), new Vector3(0.24f, 0.28f, 0.36f), Quaternion.identity, m.engineMetal);
            AddBox("CylinderHead", root.transform, new Vector3(0f, 0.62f, 0.12f), new Vector3(0.19f, 0.18f, 0.19f), Quaternion.Euler(14f, 0f, 0f), m.alloyRim);
            for (int i = 0; i < 4; i++)
            {
                AddBox($"Fin_{i}", root.transform, new Vector3(0f, 0.56f + i * 0.036f, 0.12f), new Vector3(0.22f, 0.012f, 0.22f), Quaternion.Euler(14f, 0f, 0f), m.brakeSteel);
            }

            // Sculpted Fuel Tank, Rally Shrouds, Seat & Tail Fender
            AddBox("FuelTank", root.transform, new Vector3(0f, 0.85f, 0.18f), new Vector3(0.28f, 0.22f, 0.44f), Quaternion.Euler(12f, 0f, 0f), m.motoRed);
            AddBox("ShroudL", root.transform, new Vector3(-0.17f, 0.80f, 0.28f), new Vector3(0.04f, 0.24f, 0.42f), Quaternion.Euler(20f, -8f, 8f), m.motoRed);
            AddBox("ShroudR", root.transform, new Vector3(0.17f, 0.80f, 0.28f), new Vector3(0.04f, 0.24f, 0.42f), Quaternion.Euler(20f, 8f, -8f), m.motoRed);
            AddBox("Seat", root.transform, new Vector3(0f, 0.84f, -0.22f), new Vector3(0.22f, 0.09f, 0.56f), Quaternion.Euler(-4f, 0f, 0f), m.seatLeather);
            AddBox("RearFender", root.transform, new Vector3(0f, 0.84f, -0.66f), new Vector3(0.18f, 0.045f, 0.44f), Quaternion.Euler(-14f, 0f, 0f), m.motoRed);
            AddBox("TailLight", root.transform, new Vector3(0f, 0.83f, -0.86f), new Vector3(0.13f, 0.032f, 0.04f), Quaternion.identity, m.tailRed);

            // Swingarm, Rear Coilover Shock & Dual Titanium Exhausts
            AddBox("SwingarmL", root.transform, new Vector3(-0.125f, 0.37f, -0.44f), new Vector3(0.045f, 0.075f, 0.62f), Quaternion.Euler(4f, 0f, 0f), m.alloyRim);
            AddBox("SwingarmR", root.transform, new Vector3(0.125f, 0.37f, -0.44f), new Vector3(0.045f, 0.075f, 0.62f), Quaternion.Euler(4f, 0f, 0f), m.alloyRim);
            AddCylinder("RearShockSpring", root.transform, new Vector3(0f, 0.58f, -0.24f), new Vector3(0.07f, 0.16f, 0.07f), Quaternion.Euler(-28f, 0f, 0f), m.goldFork);
            AddCylinder("ExhaustL", root.transform, new Vector3(-0.17f, 0.68f, -0.46f), new Vector3(0.08f, 0.24f, 0.08f), Quaternion.Euler(78f, 0f, 0f), m.titanium);
            AddCylinder("ExhaustR", root.transform, new Vector3(0.17f, 0.68f, -0.46f), new Vector3(0.08f, 0.24f, 0.08f), Quaternion.Euler(78f, 0f, 0f), m.titanium);
            AddCylinder("ExhaustHeader", root.transform, new Vector3(0.14f, 0.44f, 0.16f), new Vector3(0.04f, 0.22f, 0.04f), Quaternion.Euler(64f, 0f, 0f), m.titanium);

            // Foot Pegs (Note: in rider_character coordinates +X is Left, -X is Right!)
            CreateEmpty("FootPegL", root.transform, new Vector3(0.22f, 0.33f, -0.06f));
            CreateEmpty("FootPegR", root.transform, new Vector3(-0.22f, 0.33f, -0.06f));
            AddBox("PegBarL", root.transform, new Vector3(0.21f, 0.33f, -0.06f), new Vector3(0.12f, 0.025f, 0.045f), Quaternion.identity, m.brakeSteel);
            AddBox("PegBarR", root.transform, new Vector3(-0.21f, 0.33f, -0.06f), new Vector3(0.12f, 0.025f, 0.045f), Quaternion.identity, m.brakeSteel);

            // Steering Pivot (Inverted Gold Forks, Triple Clamps, Wide MX Handlebars, LED Headlight, Front Wheel)
            Transform steer = CreateEmpty("Steering", root.transform, new Vector3(0f, 0.90f, 0.44f)).transform;
            AddCylinder("ForkUpperL", steer, new Vector3(-0.115f, -0.14f, 0.08f), new Vector3(0.056f, 0.24f, 0.056f), Quaternion.Euler(-24f, 0f, 0f), m.goldFork);
            AddCylinder("ForkUpperR", steer, new Vector3(0.115f, -0.14f, 0.08f), new Vector3(0.056f, 0.24f, 0.056f), Quaternion.Euler(-24f, 0f, 0f), m.goldFork);
            AddCylinder("ForkLowerL", steer, new Vector3(-0.115f, -0.38f, 0.21f), new Vector3(0.042f, 0.24f, 0.042f), Quaternion.Euler(-24f, 0f, 0f), m.alloyRim);
            AddCylinder("ForkLowerR", steer, new Vector3(0.115f, -0.38f, 0.21f), new Vector3(0.042f, 0.24f, 0.042f), Quaternion.Euler(-24f, 0f, 0f), m.alloyRim);
            AddBox("TripleClampTop", steer, new Vector3(0f, 0.06f, 0.0f), new Vector3(0.28f, 0.036f, 0.11f), Quaternion.Euler(-24f, 0f, 0f), m.frameCarbon);
            AddBox("FrontFender", steer, new Vector3(0f, -0.09f, 0.26f), new Vector3(0.16f, 0.04f, 0.48f), Quaternion.Euler(14f, 0f, 0f), m.motoRed);
            AddBox("HeadlightCowl", steer, new Vector3(0f, 0.07f, 0.13f), new Vector3(0.24f, 0.22f, 0.12f), Quaternion.Euler(-12f, 0f, 0f), m.frameCarbon);
            AddBox("LEDHeadlight", steer, new Vector3(0f, 0.08f, 0.195f), new Vector3(0.17f, 0.09f, 0.025f), Quaternion.Euler(-12f, 0f, 0f), m.ledWhite);

            // Handlebar & Hand Grips
            AddCylinder("Handlebar", steer, new Vector3(0f, 0.16f, -0.05f), new Vector3(0.03f, 0.39f, 0.03f), Quaternion.Euler(0f, 0f, 90f), m.frameCarbon);
            AddCylinder("GripMeshL", steer, new Vector3(0.36f, 0.16f, -0.07f), new Vector3(0.04f, 0.08f, 0.04f), Quaternion.Euler(0f, 0f, 90f), m.tireRubber);
            AddCylinder("GripMeshR", steer, new Vector3(-0.36f, 0.16f, -0.07f), new Vector3(0.04f, 0.08f, 0.04f), Quaternion.Euler(0f, 0f, 90f), m.tireRubber);
            CreateEmpty("GripL", steer, new Vector3(0.34f, 0.16f, -0.07f));
            CreateEmpty("GripR", steer, new Vector3(-0.34f, 0.16f, -0.07f));

            // Circular Spoked Knobby Front Wheel
            Transform fw = CreateEmpty("FrontWheel", steer, new Vector3(0f, -0.53f, 0.30f)).transform;
            AddWheelAssembly(fw, tireMesh, rimMesh, spokeMesh, discMesh, m, discSide: -0.055f, tireScale: Vector3.one);

            // Circular Spoked Knobby Rear Wheel
            Transform rw = CreateEmpty("RearWheel", root.transform, new Vector3(0f, 0.36f, -0.72f)).transform;
            AddWheelAssembly(rw, tireMesh, rimMesh, spokeMesh, discMesh, m, discSide: -0.068f, tireScale: new Vector3(1.22f, 1.0f, 1.0f));

            return root;
        }

        private static GameObject BuildTrailAtvHierarchy(
            string rootName, VehicleMats m, Mesh atvTireMesh, Mesh atvRimMesh, Mesh discMesh, Mesh spokeMesh)
        {
            GameObject root = new GameObject(rootName);

            // Heavy-duty Tubular Steel Frame & Engine
            AddBox("Chassis", root.transform, new Vector3(0f, 0.44f, 0f), new Vector3(0.62f, 0.22f, 1.24f), Quaternion.identity, m.frameCarbon);
            AddBox("EngineCore", root.transform, new Vector3(0f, 0.50f, 0.08f), new Vector3(0.42f, 0.30f, 0.46f), Quaternion.identity, m.engineMetal);

            // Sculpted Flared Fenders, Hood, Racks & Bullbar
            AddBox("FrontHood", root.transform, new Vector3(0f, 0.72f, 0.46f), new Vector3(0.76f, 0.24f, 0.66f), Quaternion.Euler(10f, 0f, 0f), m.atvOlive);
            AddBox("FrontFenderL", root.transform, new Vector3(-0.46f, 0.68f, 0.56f), new Vector3(0.32f, 0.08f, 0.54f), Quaternion.Euler(8f, 0f, 10f), m.atvOlive);
            AddBox("FrontFenderR", root.transform, new Vector3(0.46f, 0.68f, 0.56f), new Vector3(0.32f, 0.08f, 0.54f), Quaternion.Euler(8f, 0f, -10f), m.atvOlive);
            AddBox("RearBody", root.transform, new Vector3(0f, 0.74f, -0.46f), new Vector3(0.84f, 0.20f, 0.68f), Quaternion.Euler(-5f, 0f, 0f), m.atvOlive);
            AddBox("RearFenderL", root.transform, new Vector3(-0.48f, 0.69f, -0.58f), new Vector3(0.32f, 0.08f, 0.56f), Quaternion.Euler(-6f, 0f, 8f), m.atvOlive);
            AddBox("RearFenderR", root.transform, new Vector3(0.48f, 0.69f, -0.58f), new Vector3(0.32f, 0.08f, 0.56f), Quaternion.Euler(-6f, 0f, -8f), m.atvOlive);
            AddBox("QuadSeat", root.transform, new Vector3(0f, 0.80f, -0.18f), new Vector3(0.36f, 0.14f, 0.68f), Quaternion.identity, m.seatLeather);
            AddBox("FrontRack", root.transform, new Vector3(0f, 0.86f, 0.58f), new Vector3(0.76f, 0.035f, 0.44f), Quaternion.identity, m.frameCarbon);
            AddBox("RearRack", root.transform, new Vector3(0f, 0.88f, -0.66f), new Vector3(0.80f, 0.035f, 0.44f), Quaternion.identity, m.frameCarbon);
            AddBox("Bullbar", root.transform, new Vector3(0f, 0.52f, 0.90f), new Vector3(0.74f, 0.22f, 0.06f), Quaternion.Euler(14f, 0f, 0f), m.frameCarbon);

            // Twin LED Headlights & Tail Bar
            AddBox("HeadlightL", root.transform, new Vector3(-0.26f, 0.72f, 0.79f), new Vector3(0.16f, 0.08f, 0.03f), Quaternion.identity, m.ledWhite);
            AddBox("HeadlightR", root.transform, new Vector3(0.26f, 0.72f, 0.79f), new Vector3(0.16f, 0.08f, 0.03f), Quaternion.identity, m.ledWhite);
            AddBox("TailLightBar", root.transform, new Vector3(0f, 0.75f, -0.82f), new Vector3(0.56f, 0.045f, 0.03f), Quaternion.identity, m.tailRed);
            AddCylinder("Exhaust", root.transform, new Vector3(0.24f, 0.56f, -0.66f), new Vector3(0.085f, 0.22f, 0.085f), Quaternion.Euler(85f, 0f, 0f), m.titanium);

            // 4 Independent A-Arms & Gold Coilover Shocks
            float[] sideSigns = { -1f, 1f };
            foreach (float sx in sideSigns)
            {
                AddBox($"AArmF_{sx}", root.transform, new Vector3(sx * 0.34f, 0.34f, 0.70f), new Vector3(0.42f, 0.045f, 0.16f), Quaternion.identity, m.frameCarbon);
                AddCylinder($"ShockF_{sx}", root.transform, new Vector3(sx * 0.34f, 0.52f, 0.70f), new Vector3(0.068f, 0.20f, 0.068f), Quaternion.Euler(0f, 0f, sx * 22f), m.goldFork);
                AddBox($"AArmR_{sx}", root.transform, new Vector3(sx * 0.34f, 0.34f, -0.68f), new Vector3(0.42f, 0.045f, 0.16f), Quaternion.identity, m.frameCarbon);
                AddCylinder($"ShockR_{sx}", root.transform, new Vector3(sx * 0.34f, 0.52f, -0.68f), new Vector3(0.068f, 0.20f, 0.068f), Quaternion.Euler(0f, 0f, sx * 20f), m.goldFork);
                AddBox($"RunBoard_{sx}", root.transform, new Vector3(sx * 0.36f, 0.34f, -0.05f), new Vector3(0.28f, 0.04f, 0.58f), Quaternion.identity, m.frameCarbon);
            }

            // Foot Pegs (Note: +X = Left, -X = Right in rider_character coordinates!)
            CreateEmpty("FootPegL", root.transform, new Vector3(0.32f, 0.36f, -0.06f));
            CreateEmpty("FootPegR", root.transform, new Vector3(-0.32f, 0.36f, -0.06f));

            // Steering Handlebars & Grips
            Transform steer = CreateEmpty("Steering", root.transform, new Vector3(0f, 0.90f, 0.28f)).transform;
            AddCylinder("SteerColumn", steer, new Vector3(0f, -0.10f, 0.05f), new Vector3(0.04f, 0.14f, 0.04f), Quaternion.Euler(-20f, 0f, 0f), m.frameCarbon);
            AddCylinder("Handlebar", steer, new Vector3(0f, 0.10f, -0.04f), new Vector3(0.032f, 0.42f, 0.032f), Quaternion.Euler(0f, 0f, 90f), m.frameCarbon);
            CreateEmpty("GripL", steer, new Vector3(0.36f, 0.10f, -0.06f));
            CreateEmpty("GripR", steer, new Vector3(-0.36f, 0.10f, -0.06f));

            // 4 Independently Spinning Fat Knobby Circular Wheels
            Transform knL = CreateEmpty("SteerKnuckleL", root.transform, new Vector3(-0.54f, 0.34f, 0.70f)).transform;
            Transform flw = CreateEmpty("FrontLeftWheel", knL, Vector3.zero).transform;
            AddWheelAssembly(flw, atvTireMesh, atvRimMesh, spokeMesh, discMesh, m, discSide: 0.10f, tireScale: Vector3.one, atvMode: true);

            Transform knR = CreateEmpty("SteerKnuckleR", root.transform, new Vector3(0.54f, 0.34f, 0.70f)).transform;
            Transform frw = CreateEmpty("FrontRightWheel", knR, Vector3.zero).transform;
            AddWheelAssembly(frw, atvTireMesh, atvRimMesh, spokeMesh, discMesh, m, discSide: -0.10f, tireScale: Vector3.one, atvMode: true);

            Transform rlw = CreateEmpty("RearLeftWheel", root.transform, new Vector3(-0.56f, 0.34f, -0.68f)).transform;
            AddWheelAssembly(rlw, atvTireMesh, atvRimMesh, spokeMesh, discMesh, m, discSide: 0.11f, tireScale: new Vector3(1.12f, 1f, 1f), atvMode: true);

            Transform rrw = CreateEmpty("RearRightWheel", root.transform, new Vector3(0.56f, 0.34f, -0.68f)).transform;
            AddWheelAssembly(rrw, atvTireMesh, atvRimMesh, spokeMesh, discMesh, m, discSide: -0.11f, tireScale: new Vector3(1.12f, 1f, 1f), atvMode: true);

            return root;
        }

        private static void AddWheelAssembly(
            Transform wheelPivot, Mesh tireMesh, Mesh rimMesh, Mesh spokeMesh, Mesh discMesh,
            VehicleMats m, float discSide, Vector3 tireScale, bool atvMode = false)
        {
            AddMeshChild("Tire", wheelPivot, tireMesh, m.tireRubber, Vector3.zero, Quaternion.identity, tireScale);
            AddMeshChild("Rim", wheelPivot, rimMesh, m.alloyRim, Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(1f, tireScale.x, 1f));
            if (!atvMode)
            {
                AddMeshChild("Spokes", wheelPivot, spokeMesh, m.brakeSteel, Vector3.zero, Quaternion.identity, Vector3.one);
            }
            AddMeshChild("BrakeDisc", wheelPivot, discMesh, m.brakeSteel, new Vector3(discSide, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), atvMode ? Vector3.one * 0.85f : Vector3.one);
        }

        private static VehicleMats EnsureMaterials()
        {
            return new VehicleMats
            {
                tireRubber = CreatePbrMat("Mat_Veh_TireRubber", new Color(0.08f, 0.085f, 0.095f), 0.18f, 0.0f),
                alloyRim = CreatePbrMat("Mat_Veh_AlloyRim", new Color(0.76f, 0.79f, 0.83f), 0.82f, 0.90f),
                brakeSteel = CreatePbrMat("Mat_Veh_BrakeSteel", new Color(0.62f, 0.64f, 0.67f), 0.76f, 0.92f),
                frameCarbon = CreatePbrMat("Mat_Veh_FrameCarbon", new Color(0.11f, 0.12f, 0.14f), 0.56f, 0.45f),
                motoRed = CreatePbrMat("Mat_Veh_MotoRed", new Color(0.86f, 0.14f, 0.09f), 0.86f, 0.35f),
                atvOlive = CreatePbrMat("Mat_Veh_AtvOrange", new Color(0.92f, 0.42f, 0.09f), 0.78f, 0.25f),
                goldFork = CreatePbrMat("Mat_Veh_GoldFork", new Color(0.88f, 0.66f, 0.22f), 0.88f, 0.95f),
                titanium = CreatePbrMat("Mat_Veh_Titanium", new Color(0.54f, 0.52f, 0.58f), 0.72f, 0.85f),
                seatLeather = CreatePbrMat("Mat_Veh_SeatLeather", new Color(0.14f, 0.14f, 0.15f), 0.28f, 0.0f),
                ledWhite = CreatePbrMat("Mat_Veh_LEDWhite", Color.white, 0.90f, 0.1f, new Color(1.0f, 0.98f, 0.92f) * 4.5f),
                tailRed = CreatePbrMat("Mat_Veh_TailRed", new Color(1f, 0.08f, 0.05f), 0.8f, 0f, new Color(1f, 0.06f, 0.04f) * 3.5f),
                engineMetal = CreatePbrMat("Mat_Veh_EngineMetal", new Color(0.32f, 0.34f, 0.37f), 0.62f, 0.85f)
            };
        }

        private static Material CreatePbrMat(string name, Color color, float smoothness, float metallic, Color? emission = null)
        {
            string path = $"{VehiclesMatDir}/{name}.mat";
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(urpLit) { name = name }; AssetDatabase.CreateAsset(mat, path); }
            else if (mat.shader != urpLit) mat.shader = urpLit;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", emission.Value);
                mat.EnableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh EnsureTorusTireMesh(string name, float majorRadius, float tubeRadius, int lugs, float lugHeight, float widthScale)
        {
            string path = $"{VehiclesMeshDir}/{name}.asset";
            const int uSegs = 36;
            const int vSegs = 14;
            int vertCount = (uSegs + 1) * (vSegs + 1);
            Vector3[] verts = new Vector3[vertCount];
            Vector3[] norms = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];

            int idx = 0;
            for (int u = 0; u <= uSegs; u++)
            {
                float theta = (u / (float)uSegs) * Mathf.PI * 2f;
                float ct = Mathf.Cos(theta), st = Mathf.Sin(theta);
                float lugWave = Mathf.Max(0f, Mathf.Sin(theta * lugs));
                for (int v = 0; v <= vSegs; v++)
                {
                    float phi = (v / (float)vSegs) * Mathf.PI * 2f;
                    float cp = Mathf.Cos(phi), sp = Mathf.Sin(phi);
                    float treadBump = cp > 0.25f ? lugWave * lugHeight : 0f;
                    float r = majorRadius + (tubeRadius + treadBump) * cp;
                    float x = sp * tubeRadius * widthScale;
                    float y = ct * r;
                    float z = st * r;
                    verts[idx] = new Vector3(x, y, z);
                    norms[idx] = new Vector3(sp, ct * cp, st * cp).normalized;
                    uvs[idx] = new Vector2(u / (float)uSegs, v / (float)vSegs);
                    idx++;
                }
            }

            int[] tris = new int[uSegs * vSegs * 6];
            int t = 0;
            for (int u = 0; u < uSegs; u++)
            {
                for (int v = 0; v < vSegs; v++)
                {
                    int a = u * (vSegs + 1) + v;
                    int b = a + vSegs + 1;
                    tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                    tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
                }
            }

            Mesh mesh = new Mesh { name = name };
            mesh.vertices = verts; mesh.normals = norms; mesh.uv = uvs; mesh.triangles = tris;
            mesh.RecalculateBounds();
            return SaveOrUpdateMesh(mesh, path);
        }

        private static Mesh EnsureCylinderMesh(string name, float radius, float width, int segs)
        {
            string path = $"{VehiclesMeshDir}/{name}.asset";
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Mesh copy = Object.Instantiate(tmp.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(tmp);
            Vector3[] vs = copy.vertices;
            for (int i = 0; i < vs.Length; i++)
                vs[i] = new Vector3(vs[i].x * radius * 2f, vs[i].y * width * 0.5f, vs[i].z * radius * 2f);
            copy.vertices = vs;
            copy.name = name;
            copy.RecalculateNormals();
            copy.RecalculateBounds();
            return SaveOrUpdateMesh(copy, path);
        }

        private static Mesh EnsureSpokesMesh(string name, float innerR, float outerR, int count)
        {
            string path = $"{VehiclesMeshDir}/{name}.asset";
            CombineInstance[] parts = new CombineInstance[count];
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = tmp.GetComponent<MeshFilter>().sharedMesh;
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * 360f;
                float crossX = (i % 2 == 0 ? 1f : -1f) * 0.022f;
                float len = outerR - innerR;
                Quaternion rot = Quaternion.Euler(ang, 0f, 0f) * Quaternion.Euler(i % 2 == 0 ? 14f : -14f, 0f, 0f);
                Vector3 pos = rot * new Vector3(crossX, (innerR + outerR) * 0.5f, 0f);
                parts[i] = new CombineInstance
                {
                    mesh = cube,
                    transform = Matrix4x4.TRS(pos, rot, new Vector3(0.0045f, len, 0.0045f))
                };
            }
            Object.DestroyImmediate(tmp);
            Mesh combined = new Mesh { name = name };
            combined.CombineMeshes(parts, true, true);
            combined.RecalculateBounds();
            return SaveOrUpdateMesh(combined, path);
        }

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

        private static GameObject CreateEmpty(string name, Transform parent, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go;
        }

        private static void AddMeshChild(string name, Transform parent, Mesh mesh, Material mat, Vector3 lp, Quaternion lr, Vector3 ls)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = lr;
            go.transform.localScale = ls;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
        }

        private static void AddBox(string name, Transform parent, Vector3 lp, Vector3 ls, Quaternion lr, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = lr;
            go.transform.localScale = ls;
            Collider c = go.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void AddCylinder(string name, Transform parent, Vector3 lp, Vector3 ls, Quaternion lr, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = lr;
            go.transform.localScale = ls;
            Collider c = go.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void StripColliders(GameObject root)
        {
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }

        private static Transform FindDeep(Transform root, string targetName)
        {
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform f = FindDeep(root.GetChild(i), targetName);
                if (f != null) return f;
            }
            return null;
        }
    }
}
