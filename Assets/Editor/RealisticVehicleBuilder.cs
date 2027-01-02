using System.Collections.Generic;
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
    /// (smooth spline-lofted 450cc Enduro Dirt Moto & 4x4 Off-Road Quad ATV,
    /// disc-rotor upgraded Carbon DH Bike, and 12MB high-poly Hoverboard_Wrapper)
    /// with circular spoked knobby tires, 3D coiled helical shock springs, curved
    /// titanium exhaust headers, toothed drive sprockets, clear-coat PBR, and
    /// MudSnowBuildupController.
    /// </summary>
    public static class RealisticVehicleBuilder
    {
        private const string VehiclesMeshDir = "Assets/_Game/Models/Vehicles";
        private const string VehiclesMatDir = "Assets/_Game/Materials/Vehicles";
        private const string PlayerRigPath = "Assets/_Game/Prefabs/PlayerRig.prefab";
        private const string HoverWrapperPath = "Assets/_Game/Prefabs/Imported/Hoverboard_Wrapper.prefab";

        public const string MotoPrefabPath = "Assets/_Game/Prefabs/Vehicle_DirtMoto.prefab";
        public const string AtvPrefabPath = "Assets/_Game/Prefabs/Vehicle_TrailATV.prefab";
        public const string BikePrefabPath = "Assets/_Game/Prefabs/Vehicle_DownhillMTB.prefab";

        private struct VehicleMats
        {
            public Material tireRubber;
            public Material alloyRim;
            public Material brakeSteel;
            public Material frameCarbon;
            public Material motoRed;
            public Material atvOrange;
            public Material goldFork;
            public Material titanium;
            public Material seatLeather;
            public Material ledWhite;
            public Material tailRed;
            public Material engineMetal;
            public Material spokeBlur;
        }

        private struct VehicleMeshes
        {
            public Mesh motoTire, atvTire, rim, atvRim, disc, spokes;
            public Mesh mtbTire, mtbRim, mtbDisc, mtbSpokes, mtbCassette, mtbChainring;
            public Mesh mtbDowntube, mtbToptube, mtbSaddle;
            public Mesh motoTank, motoSaddle, motoFrontFender, motoRearFender, motoCowl, motoHeaderPipe;
            public Mesh atvHood, atvRearFenders, atvSaddle, atvBullbar;
            public Mesh helicalSpring, rearSprocket, driveChain;
        }

        public static void BuildAndWireAllVehiclesIntoPlayerRig()
        {
            EnsureDir(VehiclesMeshDir);
            EnsureDir(VehiclesMatDir);

            VehicleMats m = EnsureMaterials();
            VehicleMeshes ms = EnsureAllMeshes();

            // Build & save standalone reusable prefabs (used by PlayerRig, AI Rivals AND Main Menu Showroom!)
            GameObject motoTemp = BuildDirtMotoHierarchy("DirtMoto_Model", m, ms);
            GameObject motoPrefab = PrefabUtility.SaveAsPrefabAsset(motoTemp, MotoPrefabPath);
            Object.DestroyImmediate(motoTemp);

            GameObject atvTemp = BuildTrailAtvHierarchy("TrailATV_Model", m, ms);
            GameObject atvPrefab = PrefabUtility.SaveAsPrefabAsset(atvTemp, AtvPrefabPath);
            Object.DestroyImmediate(atvTemp);

            GameObject bikeTemp = BuildDownhillMtbHierarchy("DownhillMTB_Model", m, ms);
            GameObject bikePrefab = PrefabUtility.SaveAsPrefabAsset(bikeTemp, BikePrefabPath);
            Object.DestroyImmediate(bikeTemp);

            // Wire all 4 realistic vehicles into PlayerRig.prefab
            GameObject rigRoot = PrefabUtility.LoadPrefabContents(PlayerRigPath);
            try
            {
                rigRoot.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                rigRoot.transform.localScale = Vector3.one;

                Transform bikeVisual = FindDeep(rigRoot.transform, "BikeVisual");
                Transform hoverVisual = FindDeep(rigRoot.transform, "HoverboardVisual");

                // 1. Replace old blob bike with sculpted Pro Carbon Downhill MTB!
                if (bikeVisual != null && bikePrefab != null)
                {
                    for (int i = bikeVisual.childCount - 1; i >= 0; i--)
                    {
                        Transform ch = bikeVisual.GetChild(i);
                        if (!ch.name.StartsWith("VFX_")) Object.DestroyImmediate(ch.gameObject);
                    }
                    GameObject bikeInst = (GameObject)PrefabUtility.InstantiatePrefab(bikePrefab, bikeVisual);
                    bikeInst.name = "DownhillMTB_Model";
                    bikeInst.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    StripColliders(bikeInst);

                    BikeController bc = rigRoot.GetComponent<BikeController>();
                    if (bc != null)
                    {
                        // Pass null for wheels/bars so RiderAnimationDriver drives Steering/Wheels/Crank/Suspension cleanly without Z-rotation conflict
                        bc.SetVisualReferences(bikeVisual, null, null, null);
                    }
                }

                // 2. Upgrade HoverboardVisual with 12.1MB high-poly Hoverboard_Wrapper.prefab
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

                // 3. Add sculpted MotoVisual
                Transform oldMoto = rigRoot.transform.Find("MotoVisual");
                if (oldMoto != null) Object.DestroyImmediate(oldMoto.gameObject);
                GameObject motoVisual = new GameObject("MotoVisual");
                motoVisual.transform.SetParent(rigRoot.transform, false);
                GameObject motoInst = (GameObject)PrefabUtility.InstantiatePrefab(motoPrefab, motoVisual.transform);
                motoInst.name = "DirtMoto_Model";
                motoInst.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                StripColliders(motoInst);

                // 4. Add sculpted AtvVisual
                Transform oldAtv = rigRoot.transform.Find("AtvVisual");
                if (oldAtv != null) Object.DestroyImmediate(oldAtv.gameObject);
                GameObject atvVisual = new GameObject("AtvVisual");
                atvVisual.transform.SetParent(rigRoot.transform, false);
                GameObject atvInst = (GameObject)PrefabUtility.InstantiatePrefab(atvPrefab, atvVisual.transform);
                atvInst.name = "TrailATV_Model";
                atvInst.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                StripColliders(atvInst);

                // 5. Wire MotoController & AtvController
                MotoController motoCtrl = rigRoot.GetComponent<MotoController>() ?? rigRoot.AddComponent<MotoController>();
                motoCtrl.SetVisualReferences(
                    motoInst.transform,
                    FindDeep(motoInst.transform, "Steering"),
                    FindDeep(motoInst.transform, "FrontWheel"),
                    FindDeep(motoInst.transform, "RearWheel"));

                AtvController atvCtrl = rigRoot.GetComponent<AtvController>() ?? rigRoot.AddComponent<AtvController>();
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
                        motoCtrl, atvCtrl,
                        bikeVisual != null ? bikeVisual.gameObject : null,
                        hoverVisual != null ? hoverVisual.gameObject : null,
                        motoVisual, atvVisual, null);
                }
                if (bikeVisual != null) bikeVisual.gameObject.SetActive(false);
                if (hoverVisual != null) hoverVisual.gameObject.SetActive(false);
                if (atvVisual != null) atvVisual.SetActive(false);
                motoVisual.SetActive(true);

                // 7. Attach WindClothDriver, MudSnowBuildupController, RagdollCrashController & AnimationDriver refs
                Transform riderTf = rigRoot.transform.Find("rider_character");
                WindClothDriver windCloth = rigRoot.GetComponent<WindClothDriver>() ?? rigRoot.AddComponent<WindClothDriver>();
                windCloth.Configure(rigRoot.GetComponent<Rigidbody>(), riderTf, demoBreeze: false);

                MudSnowBuildupController mudCtrl = rigRoot.GetComponent<MudSnowBuildupController>() ?? rigRoot.AddComponent<MudSnowBuildupController>();
                mudCtrl.Configure(rigRoot.GetComponent<Rigidbody>(), gs, rigRoot.GetComponent<TrickSystem>(), riderTf);

                RagdollCrashController ragdoll = rigRoot.GetComponent<RagdollCrashController>() ?? rigRoot.AddComponent<RagdollCrashController>();
                ragdoll.Configure(rigRoot.GetComponent<Rigidbody>(), gs, riderTf, null);

                RiderAnimationDriver animDriver = rigRoot.GetComponent<RiderAnimationDriver>();
                if (animDriver != null) animDriver.SetExtraVehicleRoots(motoVisual.transform, atvVisual.transform);

                PrefabUtility.SaveAsPrefabAsset(rigRoot, PlayerRigPath);
                Debug.Log("[RealisticVehicleBuilder] Built Pro Carbon Downhill MTB, spline-lofted DirtMoto & TrailATV (helical springs, curved pipes, sprockets, clear-coat PBR) + MudSnowBuildupController!");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(rigRoot);
            }
        }

        private static GameObject BuildDownhillMtbHierarchy(string rootName, VehicleMats m, VehicleMeshes ms)
        {
            GameObject root = new GameObject(rootName);

            // Hydroformed Carbon V-Frame (named BodyFrame_* so all 5 Pro Liveries tint it cleanly!)
            AddMeshChild("BodyFrame_Downtube", root.transform, ms.mtbDowntube, m.motoRed, Vector3.zero, Quaternion.identity, Vector3.one);
            AddMeshChild("BodyFrame_Toptube", root.transform, ms.mtbToptube, m.motoRed, Vector3.zero, Quaternion.identity, Vector3.one);
            AddCylinder("BodyFrame_Headtube", root.transform, new Vector3(0f, 0.79f, 0.43f), new Vector3(0.056f, 0.088f, 0.056f), Quaternion.Euler(-24f, 0f, 0f), m.motoRed);
            AddCylinder("SeatTube", root.transform, new Vector3(0f, 0.54f, -0.13f), new Vector3(0.040f, 0.21f, 0.040f), Quaternion.Euler(-17f, 0f, 0f), m.frameCarbon);
            AddCylinder("DropperPost", root.transform, new Vector3(0f, 0.74f, -0.19f), new Vector3(0.031f, 0.085f, 0.031f), Quaternion.Euler(-17f, 0f, 0f), m.goldFork);
            AddMeshChild("SculptedMtbSaddle", root.transform, ms.mtbSaddle, m.seatLeather, Vector3.zero, Quaternion.identity, Vector3.one);

            // Piggyback Coil Rear Shock (Gold Kashima body + 3D helical spring)
            AddCylinder("PiggybackShockBody", root.transform, new Vector3(0f, 0.58f, -0.02f), new Vector3(0.028f, 0.13f, 0.028f), Quaternion.Euler(58f, 0f, 0f), m.frameCarbon);
            AddMeshChild("MtbHelicalSpring", root.transform, ms.helicalSpring, m.goldFork, new Vector3(0f, 0.58f, -0.02f), Quaternion.Euler(58f, 0f, 0f), new Vector3(0.68f, 0.72f, 0.68f));

            // Articulated Rear Suspension Triangle
            Transform susp = CreateEmpty("Suspension", root.transform, new Vector3(0f, 0.34f, -0.08f)).transform;
            AddCylinder("ChainstayL", susp, new Vector3(0.072f, 0.015f, -0.26f), new Vector3(0.026f, 0.27f, 0.026f), Quaternion.Euler(86f, -3f, 0f), m.frameCarbon);
            AddCylinder("ChainstayR", susp, new Vector3(-0.072f, 0.015f, -0.26f), new Vector3(0.026f, 0.27f, 0.026f), Quaternion.Euler(86f, 3f, 0f), m.frameCarbon);
            AddCylinder("BodyFrame_SeatstayL", susp, new Vector3(0.070f, 0.18f, -0.28f), new Vector3(0.022f, 0.29f, 0.022f), Quaternion.Euler(46f, -4f, 0f), m.motoRed);
            AddCylinder("BodyFrame_SeatstayR", susp, new Vector3(-0.070f, 0.18f, -0.28f), new Vector3(0.022f, 0.29f, 0.022f), Quaternion.Euler(46f, 4f, 0f), m.motoRed);

            // Drive-side upper & lower chain lines + rear derailleur
            AddBox("MtbChainUpper", root.transform, new Vector3(0.048f, 0.42f, -0.33f), new Vector3(0.010f, 0.014f, 0.55f), Quaternion.Euler(2f, 0f, 0f), m.brakeSteel);
            AddBox("MtbChainLower", root.transform, new Vector3(0.048f, 0.29f, -0.33f), new Vector3(0.010f, 0.014f, 0.55f), Quaternion.Euler(-4f, 0f, 0f), m.brakeSteel);
            AddBox("RearDerailleur", root.transform, new Vector3(0.056f, 0.29f, -0.60f), new Vector3(0.024f, 0.095f, 0.038f), Quaternion.Euler(14f, 0f, 0f), m.frameCarbon);

            // 29" Rear Wheel Pivot (exact X-axis spin in RiderAnimationDriver!)
            Transform rw = CreateEmpty("RearWheel", root.transform, new Vector3(0f, 0.37f, -0.60f)).transform;
            AddWheelAssembly(rw, ms.mtbTire, ms.mtbRim, ms.mtbSpokes, ms.mtbDisc, m, discSide: -0.042f, tireScale: Vector3.one);
            AddMeshChild("RearCassette", rw, ms.mtbCassette, m.alloyRim, new Vector3(0.042f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), Vector3.one);

            // Exact 1:1 Crank Pivot matching RiderAnimationDriver (crankArmRadius=0.165, pedalHalfWidth=0.145)
            Transform crank = CreateEmpty("Crank", root.transform, new Vector3(0f, 0.33f, -0.06f)).transform;
            AddCylinder("BBSpindle", crank, Vector3.zero, new Vector3(0.042f, 0.065f, 0.042f), Quaternion.Euler(0f, 0f, 90f), m.alloyRim);
            AddMeshChild("Chainring", crank, ms.mtbChainring, m.frameCarbon, new Vector3(0.050f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), Vector3.one);
            AddBox("CrankArmL", crank, new Vector3(0.088f, 0f, 0.082f), new Vector3(0.018f, 0.030f, 0.175f), Quaternion.identity, m.frameCarbon);
            AddBox("CrankArmR", crank, new Vector3(-0.088f, 0f, -0.082f), new Vector3(0.018f, 0.030f, 0.175f), Quaternion.identity, m.frameCarbon);
            AddBox("PedalPlatformL", crank, new Vector3(0.142f, 0f, 0.165f), new Vector3(0.098f, 0.020f, 0.105f), Quaternion.identity, m.goldFork);
            AddBox("PedalPlatformR", crank, new Vector3(-0.142f, 0f, -0.165f), new Vector3(0.098f, 0.020f, 0.105f), Quaternion.identity, m.goldFork);

            // Steering Pivot with Gold Kashima Dual-Crown DH Fork, 800mm Bar & 29" Front Wheel
            Transform steer = CreateEmpty("Steering", root.transform, new Vector3(0f, 0.80f, 0.43f)).transform;
            AddBox("ForkCrownUpper", steer, new Vector3(0f, 0.075f, 0.01f), new Vector3(0.19f, 0.024f, 0.075f), Quaternion.Euler(-24f, 0f, 0f), m.frameCarbon);
            AddBox("ForkCrownLower", steer, new Vector3(0f, -0.085f, 0.075f), new Vector3(0.19f, 0.026f, 0.075f), Quaternion.Euler(-24f, 0f, 0f), m.frameCarbon);
            AddCylinder("ForkStanchionL", steer, new Vector3(0.076f, -0.12f, 0.085f), new Vector3(0.038f, 0.23f, 0.038f), Quaternion.Euler(-24f, 0f, 0f), m.goldFork);
            AddCylinder("ForkStanchionR", steer, new Vector3(-0.076f, -0.12f, 0.085f), new Vector3(0.038f, 0.23f, 0.038f), Quaternion.Euler(-24f, 0f, 0f), m.goldFork);
            AddCylinder("ForkLowerL", steer, new Vector3(0.076f, -0.34f, 0.18f), new Vector3(0.044f, 0.16f, 0.044f), Quaternion.Euler(-24f, 0f, 0f), m.frameCarbon);
            AddCylinder("ForkLowerR", steer, new Vector3(-0.076f, -0.34f, 0.18f), new Vector3(0.044f, 0.16f, 0.044f), Quaternion.Euler(-24f, 0f, 0f), m.frameCarbon);
            AddBox("ForkArch", steer, new Vector3(0f, -0.22f, 0.17f), new Vector3(0.17f, 0.026f, 0.032f), Quaternion.Euler(-24f, 0f, 0f), m.frameCarbon);
            AddBox("DirectStem", steer, new Vector3(0f, 0.105f, -0.015f), new Vector3(0.056f, 0.034f, 0.085f), Quaternion.identity, m.alloyRim);
            AddCylinder("Handlebar", steer, new Vector3(0f, 0.12f, -0.045f), new Vector3(0.026f, 0.39f, 0.026f), Quaternion.Euler(0f, 0f, 90f), m.frameCarbon);
            AddCylinder("GripMeshL", steer, new Vector3(0.35f, 0.12f, -0.055f), new Vector3(0.035f, 0.068f, 0.035f), Quaternion.Euler(0f, 0f, 90f), m.tireRubber);
            AddCylinder("GripMeshR", steer, new Vector3(-0.35f, 0.12f, -0.055f), new Vector3(0.035f, 0.068f, 0.035f), Quaternion.Euler(0f, 0f, 90f), m.tireRubber);
            AddBox("BrakeLeverL", steer, new Vector3(0.24f, 0.105f, 0.015f), new Vector3(0.075f, 0.014f, 0.018f), Quaternion.Euler(0f, -18f, 0f), m.alloyRim);
            AddBox("BrakeLeverR", steer, new Vector3(-0.24f, 0.105f, 0.015f), new Vector3(0.075f, 0.014f, 0.018f), Quaternion.Euler(0f, 18f, 0f), m.alloyRim);
            CreateEmpty("GripL", steer, new Vector3(0.32f, 0.12f, -0.055f));
            CreateEmpty("GripR", steer, new Vector3(-0.32f, 0.12f, -0.055f));

            Transform fw = CreateEmpty("FrontWheel", steer, new Vector3(0f, -0.43f, 0.21f)).transform;
            AddWheelAssembly(fw, ms.mtbTire, ms.mtbRim, ms.mtbSpokes, ms.mtbDisc, m, discSide: -0.042f, tireScale: Vector3.one);

            AttachSpokeBlurController(root);
            return root;
        }

        private static GameObject BuildDirtMotoHierarchy(string rootName, VehicleMats m, VehicleMeshes ms)
        {
            GameObject root = new GameObject(rootName);

            // Tubular Twin-Spar Frame & Subframe
            AddCylinder("FrameMain", root.transform, new Vector3(0f, 0.56f, 0.05f), new Vector3(0.065f, 0.44f, 0.065f), Quaternion.Euler(74f, 0f, 0f), m.frameCarbon);
            AddCylinder("FrameSparL", root.transform, new Vector3(-0.11f, 0.66f, 0.16f), new Vector3(0.045f, 0.36f, 0.045f), Quaternion.Euler(68f, 0f, 0f), m.alloyRim);
            AddCylinder("FrameSparR", root.transform, new Vector3(0.11f, 0.66f, 0.16f), new Vector3(0.045f, 0.36f, 0.045f), Quaternion.Euler(68f, 0f, 0f), m.alloyRim);
            AddCylinder("SubframeL", root.transform, new Vector3(-0.08f, 0.78f, -0.44f), new Vector3(0.032f, 0.32f, 0.032f), Quaternion.Euler(78f, 0f, 0f), m.frameCarbon);
            AddCylinder("SubframeR", root.transform, new Vector3(0.08f, 0.78f, -0.44f), new Vector3(0.032f, 0.32f, 0.032f), Quaternion.Euler(78f, 0f, 0f), m.frameCarbon);

            // 450cc Engine Block, Cooling Fins & Curved Titanium Header Pipe + Twin Mufflers
            AddCylinder("EngineCrankcase", root.transform, new Vector3(0f, 0.42f, 0.02f), new Vector3(0.24f, 0.14f, 0.24f), Quaternion.Euler(0f, 0f, 90f), m.engineMetal);
            AddBox("EngineBlock", root.transform, new Vector3(0f, 0.48f, 0.06f), new Vector3(0.20f, 0.22f, 0.30f), Quaternion.identity, m.engineMetal);
            AddBox("CylinderHead", root.transform, new Vector3(0f, 0.63f, 0.13f), new Vector3(0.17f, 0.16f, 0.18f), Quaternion.Euler(14f, 0f, 0f), m.alloyRim);
            for (int i = 0; i < 4; i++)
                AddBox($"Fin_{i}", root.transform, new Vector3(0f, 0.56f + i * 0.035f, 0.13f), new Vector3(0.20f, 0.011f, 0.21f), Quaternion.Euler(14f, 0f, 0f), m.brakeSteel);

            AddMeshChild("CurvedHeaderPipe", root.transform, ms.motoHeaderPipe, m.titanium, Vector3.zero, Quaternion.identity, Vector3.one);
            AddCylinder("MufflerL", root.transform, new Vector3(-0.165f, 0.72f, -0.52f), new Vector3(0.082f, 0.24f, 0.082f), Quaternion.Euler(76f, 0f, 0f), m.titanium);
            AddCylinder("MufflerR", root.transform, new Vector3(0.165f, 0.72f, -0.52f), new Vector3(0.082f, 0.24f, 0.082f), Quaternion.Euler(76f, 0f, 0f), m.titanium);

            // Smooth Spline-Lofted Clear-Coat Bodywork (Fuel Tank/Shrouds, Ergonomic Saddle, Rear Fender!)
            AddMeshChild("SculptedFuelTank", root.transform, ms.motoTank, m.motoRed, Vector3.zero, Quaternion.identity, Vector3.one);
            AddMeshChild("SculptedSaddle", root.transform, ms.motoSaddle, m.seatLeather, Vector3.zero, Quaternion.identity, Vector3.one);
            AddMeshChild("SculptedRearFender", root.transform, ms.motoRearFender, m.motoRed, Vector3.zero, Quaternion.identity, Vector3.one);
            AddBox("TailLight", root.transform, new Vector3(0f, 0.84f, -0.88f), new Vector3(0.13f, 0.030f, 0.04f), Quaternion.identity, m.tailRed);

            // Swingarm, True 3D Helical Rear Shock Spring & Steel Drive Chain
            AddBox("SwingarmL", root.transform, new Vector3(-0.125f, 0.37f, -0.44f), new Vector3(0.042f, 0.072f, 0.62f), Quaternion.Euler(4f, 0f, 0f), m.alloyRim);
            AddBox("SwingarmR", root.transform, new Vector3(0.125f, 0.37f, -0.44f), new Vector3(0.042f, 0.072f, 0.62f), Quaternion.Euler(4f, 0f, 0f), m.alloyRim);
            AddCylinder("RearShockDamper", root.transform, new Vector3(0f, 0.58f, -0.24f), new Vector3(0.036f, 0.16f, 0.036f), Quaternion.Euler(-28f, 0f, 0f), m.alloyRim);
            AddMeshChild("RearHelicalSpring", root.transform, ms.helicalSpring, m.goldFork, new Vector3(0f, 0.58f, -0.24f), Quaternion.Euler(-28f, 0f, 0f), Vector3.one);
            AddMeshChild("DriveChain", root.transform, ms.driveChain, m.brakeSteel, new Vector3(0.115f, 0.38f, -0.40f), Quaternion.identity, Vector3.one);

            // Foot Pegs (+X = Left, -X = Right in rider_character coordinates!)
            CreateEmpty("FootPegL", root.transform, new Vector3(0.22f, 0.33f, -0.06f));
            CreateEmpty("FootPegR", root.transform, new Vector3(-0.22f, 0.33f, -0.06f));
            AddBox("PegBarL", root.transform, new Vector3(0.21f, 0.33f, -0.06f), new Vector3(0.12f, 0.025f, 0.045f), Quaternion.identity, m.brakeSteel);
            AddBox("PegBarR", root.transform, new Vector3(-0.21f, 0.33f, -0.06f), new Vector3(0.12f, 0.025f, 0.045f), Quaternion.identity, m.brakeSteel);

            // Steering Pivot (Gold Inverted Forks, Curved Front Fender, Tapered Enduro Headlight Cowl, Circular Spoked Front Wheel)
            Transform steer = CreateEmpty("Steering", root.transform, new Vector3(0f, 0.90f, 0.44f)).transform;
            AddCylinder("ForkUpperL", steer, new Vector3(-0.115f, -0.14f, 0.08f), new Vector3(0.056f, 0.24f, 0.056f), Quaternion.Euler(-24f, 0f, 0f), m.goldFork);
            AddCylinder("ForkUpperR", steer, new Vector3(0.115f, -0.14f, 0.08f), new Vector3(0.056f, 0.24f, 0.056f), Quaternion.Euler(-24f, 0f, 0f), m.goldFork);
            AddCylinder("ForkLowerL", steer, new Vector3(-0.115f, -0.38f, 0.21f), new Vector3(0.042f, 0.24f, 0.042f), Quaternion.Euler(-24f, 0f, 0f), m.alloyRim);
            AddCylinder("ForkLowerR", steer, new Vector3(0.115f, -0.38f, 0.21f), new Vector3(0.042f, 0.24f, 0.042f), Quaternion.Euler(-24f, 0f, 0f), m.alloyRim);
            AddBox("TripleClampTop", steer, new Vector3(0f, 0.06f, 0f), new Vector3(0.28f, 0.036f, 0.11f), Quaternion.Euler(-24f, 0f, 0f), m.frameCarbon);
            AddMeshChild("SculptedFrontFender", steer, ms.motoFrontFender, m.motoRed, Vector3.zero, Quaternion.identity, Vector3.one);
            AddMeshChild("SculptedHeadlightCowl", steer, ms.motoCowl, m.frameCarbon, Vector3.zero, Quaternion.identity, Vector3.one);
            AddBox("LEDHeadlight", steer, new Vector3(0f, 0.08f, 0.21f), new Vector3(0.16f, 0.08f, 0.024f), Quaternion.Euler(-12f, 0f, 0f), m.ledWhite);

            // Handlebar & Hand Grips
            AddCylinder("Handlebar", steer, new Vector3(0f, 0.16f, -0.05f), new Vector3(0.03f, 0.39f, 0.03f), Quaternion.Euler(0f, 0f, 90f), m.frameCarbon);
            AddCylinder("GripMeshL", steer, new Vector3(0.36f, 0.16f, -0.07f), new Vector3(0.04f, 0.08f, 0.04f), Quaternion.Euler(0f, 0f, 90f), m.tireRubber);
            AddCylinder("GripMeshR", steer, new Vector3(-0.36f, 0.16f, -0.07f), new Vector3(0.04f, 0.08f, 0.04f), Quaternion.Euler(0f, 0f, 90f), m.tireRubber);
            CreateEmpty("GripL", steer, new Vector3(0.34f, 0.16f, -0.07f));
            CreateEmpty("GripR", steer, new Vector3(-0.34f, 0.16f, -0.07f));

            // Circular Spoked Knobby Front & Rear Wheels (+ Toothed Rear Drive Sprocket!)
            Transform fw = CreateEmpty("FrontWheel", steer, new Vector3(0f, -0.53f, 0.30f)).transform;
            AddWheelAssembly(fw, ms.motoTire, ms.rim, ms.spokes, ms.disc, m, discSide: -0.055f, tireScale: Vector3.one);

            Transform rw = CreateEmpty("RearWheel", root.transform, new Vector3(0f, 0.36f, -0.72f)).transform;
            AddWheelAssembly(rw, ms.motoTire, ms.rim, ms.spokes, ms.disc, m, discSide: -0.068f, tireScale: new Vector3(1.22f, 1.0f, 1.0f));
            AddMeshChild("RearSprocket", rw, ms.rearSprocket, m.alloyRim, new Vector3(0.10f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), Vector3.one);

            AttachSpokeBlurController(root);
            return root;
        }

        private static GameObject BuildTrailAtvHierarchy(string rootName, VehicleMats m, VehicleMeshes ms)
        {
            GameObject root = new GameObject(rootName);

            AddBox("Chassis", root.transform, new Vector3(0f, 0.44f, 0f), new Vector3(0.58f, 0.20f, 1.22f), Quaternion.identity, m.frameCarbon);
            AddBox("EngineCore", root.transform, new Vector3(0f, 0.50f, 0.08f), new Vector3(0.40f, 0.28f, 0.44f), Quaternion.identity, m.engineMetal);

            // Smooth Spline-Lofted Wide Flared Quad Bodywork & Contoured Saddle
            AddMeshChild("SculptedAtvHood", root.transform, ms.atvHood, m.atvOrange, Vector3.zero, Quaternion.identity, Vector3.one);
            AddMeshChild("SculptedAtvRearFenders", root.transform, ms.atvRearFenders, m.atvOrange, Vector3.zero, Quaternion.identity, Vector3.one);
            AddMeshChild("SculptedAtvSaddle", root.transform, ms.atvSaddle, m.seatLeather, Vector3.zero, Quaternion.identity, Vector3.one);
            AddMeshChild("CurvedBullbar", root.transform, ms.atvBullbar, m.frameCarbon, Vector3.zero, Quaternion.identity, Vector3.one);

            AddBox("FrontRack", root.transform, new Vector3(0f, 0.87f, 0.58f), new Vector3(0.74f, 0.030f, 0.42f), Quaternion.identity, m.frameCarbon);
            AddBox("RearRack", root.transform, new Vector3(0f, 0.88f, -0.66f), new Vector3(0.78f, 0.030f, 0.42f), Quaternion.identity, m.frameCarbon);
            AddBox("HeadlightL", root.transform, new Vector3(-0.26f, 0.72f, 0.80f), new Vector3(0.16f, 0.08f, 0.03f), Quaternion.identity, m.ledWhite);
            AddBox("HeadlightR", root.transform, new Vector3(0.26f, 0.72f, 0.80f), new Vector3(0.16f, 0.08f, 0.03f), Quaternion.identity, m.ledWhite);
            AddBox("TailLightBar", root.transform, new Vector3(0f, 0.75f, -0.82f), new Vector3(0.56f, 0.045f, 0.03f), Quaternion.identity, m.tailRed);
            AddCylinder("Exhaust", root.transform, new Vector3(0.24f, 0.56f, -0.66f), new Vector3(0.085f, 0.22f, 0.085f), Quaternion.Euler(85f, 0f, 0f), m.titanium);

            // 4 Independent A-Arms & True 3D Helical Coilover Shock Springs!
            float[] sideSigns = { -1f, 1f };
            foreach (float sx in sideSigns)
            {
                AddBox($"AArmF_{sx}", root.transform, new Vector3(sx * 0.34f, 0.34f, 0.70f), new Vector3(0.42f, 0.042f, 0.14f), Quaternion.identity, m.frameCarbon);
                AddMeshChild($"CoiloverF_{sx}", root.transform, ms.helicalSpring, m.goldFork, new Vector3(sx * 0.34f, 0.52f, 0.70f), Quaternion.Euler(0f, 0f, sx * 22f), Vector3.one * 0.92f);
                AddBox($"AArmR_{sx}", root.transform, new Vector3(sx * 0.34f, 0.34f, -0.68f), new Vector3(0.42f, 0.042f, 0.14f), Quaternion.identity, m.frameCarbon);
                AddMeshChild($"CoiloverR_{sx}", root.transform, ms.helicalSpring, m.goldFork, new Vector3(sx * 0.34f, 0.52f, -0.68f), Quaternion.Euler(0f, 0f, sx * 20f), Vector3.one * 0.92f);
                AddBox($"RunBoard_{sx}", root.transform, new Vector3(sx * 0.36f, 0.34f, -0.05f), new Vector3(0.28f, 0.036f, 0.58f), Quaternion.identity, m.frameCarbon);
            }

            CreateEmpty("FootPegL", root.transform, new Vector3(0.32f, 0.36f, -0.06f));
            CreateEmpty("FootPegR", root.transform, new Vector3(-0.32f, 0.36f, -0.06f));

            Transform steer = CreateEmpty("Steering", root.transform, new Vector3(0f, 0.90f, 0.28f)).transform;
            AddCylinder("SteerColumn", steer, new Vector3(0f, -0.10f, 0.05f), new Vector3(0.04f, 0.14f, 0.04f), Quaternion.Euler(-20f, 0f, 0f), m.frameCarbon);
            AddCylinder("Handlebar", steer, new Vector3(0f, 0.10f, -0.04f), new Vector3(0.032f, 0.42f, 0.032f), Quaternion.Euler(0f, 0f, 90f), m.frameCarbon);
            CreateEmpty("GripL", steer, new Vector3(0.36f, 0.10f, -0.06f));
            CreateEmpty("GripR", steer, new Vector3(-0.36f, 0.10f, -0.06f));

            Transform knL = CreateEmpty("SteerKnuckleL", root.transform, new Vector3(-0.54f, 0.34f, 0.70f)).transform;
            Transform flw = CreateEmpty("FrontLeftWheel", knL, Vector3.zero).transform;
            AddWheelAssembly(flw, ms.atvTire, ms.atvRim, ms.spokes, ms.disc, m, discSide: 0.10f, tireScale: Vector3.one, atvMode: true);

            Transform knR = CreateEmpty("SteerKnuckleR", root.transform, new Vector3(0.54f, 0.34f, 0.70f)).transform;
            Transform frw = CreateEmpty("FrontRightWheel", knR, Vector3.zero).transform;
            AddWheelAssembly(frw, ms.atvTire, ms.atvRim, ms.spokes, ms.disc, m, discSide: -0.10f, tireScale: Vector3.one, atvMode: true);

            Transform rlw = CreateEmpty("RearLeftWheel", root.transform, new Vector3(-0.56f, 0.34f, -0.68f)).transform;
            AddWheelAssembly(rlw, ms.atvTire, ms.atvRim, ms.spokes, ms.disc, m, discSide: 0.11f, tireScale: new Vector3(1.12f, 1f, 1f), atvMode: true);

            Transform rrw = CreateEmpty("RearRightWheel", root.transform, new Vector3(0.56f, 0.34f, -0.68f)).transform;
            AddWheelAssembly(rrw, ms.atvTire, ms.atvRim, ms.spokes, ms.disc, m, discSide: -0.11f, tireScale: new Vector3(1.12f, 1f, 1f), atvMode: true);

            return root;
        }

        private static VehicleMeshes EnsureAllMeshes()
        {
            return new VehicleMeshes
            {
                motoTire = EnsureTorusTireMesh("Mesh_MotoKnobbyTire", 0.275f, 0.082f, 24, 0.016f, 1.0f),
                atvTire = EnsureTorusTireMesh("Mesh_AtvKnobbyTire", 0.225f, 0.105f, 20, 0.020f, 1.85f),
                rim = EnsureCylinderMesh("Mesh_AlloyRim", 0.205f, 0.068f, 28),
                atvRim = EnsureCylinderMesh("Mesh_AtvRim", 0.145f, 0.185f, 24),
                disc = EnsureCylinderMesh("Mesh_DiscRotor", 0.135f, 0.012f, 24),
                spokes = EnsureSpokesMesh("Mesh_WireSpokes", 0.032f, 0.205f, 16),

                // Pro 29" Downhill MTB meshes
                mtbTire = EnsureTorusTireMesh("Mesh_MtbKnobbyTire", 0.315f, 0.044f, 32, 0.012f, 0.92f),
                mtbRim = EnsureCylinderMesh("Mesh_MtbRim", 0.278f, 0.036f, 28),
                mtbDisc = EnsureCylinderMesh("Mesh_MtbDisc203", 0.105f, 0.006f, 24),
                mtbSpokes = EnsureSpokesMesh("Mesh_MtbSpokes", 0.032f, 0.276f, 24),
                mtbCassette = EnsureCylinderMesh("Mesh_MtbCassette12", 0.075f, 0.024f, 20),
                mtbChainring = EnsureCylinderMesh("Mesh_MtbChainring", 0.082f, 0.008f, 22),
                mtbDowntube = BuildLoftedBodyMesh("Mesh_MtbCarbonDowntube", new[]
                {
                    new Vector4(0f, 0.33f, -0.06f, 0.038f),
                    new Vector4(0f, 0.45f,  0.10f, 0.042f),
                    new Vector4(0f, 0.61f,  0.27f, 0.040f),
                    new Vector4(0f, 0.77f,  0.42f, 0.034f)
                }, new[] { 0.040f, 0.048f, 0.044f, 0.036f }, roundPow: 0.72f),
                mtbToptube = BuildLoftedBodyMesh("Mesh_MtbCarbonToptube", new[]
                {
                    new Vector4(0f, 0.67f, -0.18f, 0.026f),
                    new Vector4(0f, 0.73f,  0.02f, 0.031f),
                    new Vector4(0f, 0.79f,  0.24f, 0.033f),
                    new Vector4(0f, 0.82f,  0.41f, 0.030f)
                }, new[] { 0.024f, 0.028f, 0.030f, 0.028f }, roundPow: 0.72f),
                mtbSaddle = BuildLoftedBodyMesh("Mesh_MtbErgonomicSaddle", new[]
                {
                    new Vector4(0f, 0.82f, -0.34f, 0.066f),
                    new Vector4(0f, 0.82f, -0.24f, 0.062f),
                    new Vector4(0f, 0.82f, -0.16f, 0.034f),
                    new Vector4(0f, 0.82f, -0.08f, 0.022f)
                }, new[] { 0.020f, 0.022f, 0.018f, 0.012f }, roundPow: 0.65f),

                // Smooth spline-lofted sculpted bodywork
                motoTank = BuildLoftedBodyMesh("Mesh_MotoFuelTank", new[]
                {
                    new Vector4(0f, 0.80f, -0.04f, 0.09f), // centerX, y, z, halfW
                    new Vector4(0f, 0.85f,  0.10f, 0.16f),
                    new Vector4(0f, 0.88f,  0.24f, 0.21f),
                    new Vector4(0f, 0.84f,  0.38f, 0.17f),
                    new Vector4(0f, 0.78f,  0.46f, 0.09f)
                }, new[] { 0.07f, 0.11f, 0.14f, 0.12f, 0.06f }, roundPow: 0.72f),

                motoSaddle = BuildLoftedBodyMesh("Mesh_MotoSaddle", new[]
                {
                    new Vector4(0f, 0.84f, -0.52f, 0.085f),
                    new Vector4(0f, 0.82f, -0.32f, 0.115f),
                    new Vector4(0f, 0.83f, -0.10f, 0.108f),
                    new Vector4(0f, 0.88f,  0.06f, 0.078f)
                }, new[] { 0.036f, 0.046f, 0.048f, 0.032f }, roundPow: 0.65f),

                motoFrontFender = BuildLoftedBodyMesh("Mesh_MotoFrontFender", new[]
                {
                    new Vector4(0f, -0.14f, 0.04f, 0.072f),
                    new Vector4(0f, -0.08f, 0.20f, 0.085f),
                    new Vector4(0f, -0.10f, 0.36f, 0.078f),
                    new Vector4(0f, -0.17f, 0.50f, 0.048f)
                }, new[] { 0.020f, 0.024f, 0.022f, 0.014f }, roundPow: 0.85f),

                motoRearFender = BuildLoftedBodyMesh("Mesh_MotoRearFender", new[]
                {
                    new Vector4(0f, 0.84f, -0.44f, 0.098f),
                    new Vector4(0f, 0.86f, -0.62f, 0.092f),
                    new Vector4(0f, 0.85f, -0.78f, 0.078f),
                    new Vector4(0f, 0.81f, -0.92f, 0.052f)
                }, new[] { 0.026f, 0.024f, 0.020f, 0.012f }, roundPow: 0.82f),

                motoCowl = BuildLoftedBodyMesh("Mesh_MotoHeadlightCowl", new[]
                {
                    new Vector4(0f, 0.06f, 0.06f, 0.13f),
                    new Vector4(0f, 0.08f, 0.15f, 0.12f),
                    new Vector4(0f, 0.06f, 0.22f, 0.08f)
                }, new[] { 0.11f, 0.10f, 0.065f }, roundPow: 0.72f),

                atvHood = BuildLoftedBodyMesh("Mesh_AtvHoodFenders", new[]
                {
                    new Vector4(0f, 0.72f, 0.10f, 0.30f),
                    new Vector4(0f, 0.76f, 0.34f, 0.52f),
                    new Vector4(0f, 0.74f, 0.58f, 0.60f),
                    new Vector4(0f, 0.69f, 0.78f, 0.44f),
                    new Vector4(0f, 0.65f, 0.88f, 0.22f)
                }, new[] { 0.09f, 0.12f, 0.10f, 0.08f, 0.045f }, roundPow: 0.58f),

                atvRearFenders = BuildLoftedBodyMesh("Mesh_AtvRearFenders", new[]
                {
                    new Vector4(0f, 0.73f, -0.84f, 0.38f),
                    new Vector4(0f, 0.77f, -0.64f, 0.62f),
                    new Vector4(0f, 0.76f, -0.40f, 0.58f),
                    new Vector4(0f, 0.72f, -0.18f, 0.32f)
                }, new[] { 0.055f, 0.095f, 0.095f, 0.065f }, roundPow: 0.58f),

                atvSaddle = BuildLoftedBodyMesh("Mesh_AtvSaddle", new[]
                {
                    new Vector4(0f, 0.79f, -0.52f, 0.16f),
                    new Vector4(0f, 0.80f, -0.26f, 0.19f),
                    new Vector4(0f, 0.81f,  0.02f, 0.15f),
                    new Vector4(0f, 0.83f,  0.18f, 0.11f)
                }, new[] { 0.062f, 0.072f, 0.068f, 0.045f }, roundPow: 0.62f),

                // True 3D Helical Shock Spring, Bent Exhaust Header, Curved Bullbar & Drive Train
                helicalSpring = BuildHelicalSpringMesh("Mesh_HelicalSpring", 0.036f, 0.0075f, 0.26f, 6.5f),
                motoHeaderPipe = BuildBentTubeMesh("Mesh_MotoHeaderPipe", new[]
                {
                    new Vector3(0.05f, 0.62f, 0.20f),
                    new Vector3(0.14f, 0.56f, 0.27f),
                    new Vector3(0.18f, 0.44f, 0.16f),
                    new Vector3(0.17f, 0.52f, -0.14f),
                    new Vector3(0.165f, 0.66f, -0.36f)
                }, 0.022f, 10),
                atvBullbar = BuildBentTubeMesh("Mesh_AtvBullbar", new[]
                {
                    new Vector3(-0.34f, 0.44f, 0.84f),
                    new Vector3(-0.30f, 0.64f, 0.94f),
                    new Vector3(0.00f,  0.66f, 0.96f),
                    new Vector3(0.30f,  0.64f, 0.94f),
                    new Vector3(0.34f,  0.44f, 0.84f)
                }, 0.024f, 8),
                rearSprocket = EnsureCylinderMesh("Mesh_RearSprocket", 0.155f, 0.010f, 20),
                driveChain = EnsureBoxLoft("Mesh_DriveChain", 0.016f, 0.032f, 0.64f)
            };
        }

        private static Mesh BuildLoftedBodyMesh(string name, Vector4[] stations, float[] halfHeights, float roundPow)
        {
            string path = $"{VehiclesMeshDir}/{name}.asset";
            const int ringSegs = 18;
            int rows = stations.Length;
            Vector3[] verts = new Vector3[rows * ringSegs];
            Vector2[] uvs = new Vector2[rows * ringSegs];
            var tris = new List<int>();

            for (int r = 0; r < rows; r++)
            {
                Vector4 st = stations[r];
                float hh = halfHeights[r];
                for (int s = 0; s < ringSegs; s++)
                {
                    float ang = (s / (float)ringSegs) * Mathf.PI * 2f;
                    float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                    float rx = Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), roundPow) * st.w;
                    float ry = Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), roundPow) * hh;
                    verts[r * ringSegs + s] = new Vector3(st.x + rx, st.y + ry, st.z);
                    uvs[r * ringSegs + s] = new Vector2(s / (float)ringSegs, r / (float)(rows - 1));
                }
            }
            for (int r = 0; r < rows - 1; r++)
            {
                for (int s = 0; s < ringSegs; s++)
                {
                    int sn = (s + 1) % ringSegs;
                    int a = r * ringSegs + s;
                    int b = r * ringSegs + sn;
                    int c = (r + 1) * ringSegs + s;
                    int d = (r + 1) * ringSegs + sn;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }
            // Cap ends cleanly
            AddCap(tris, 0, ringSegs, flip: true);
            AddCap(tris, (rows - 1) * ringSegs, ringSegs, flip: false);

            Mesh m = new Mesh { name = name };
            m.vertices = verts; m.uv = uvs; m.triangles = tris.ToArray();
            m.RecalculateNormals(); m.RecalculateBounds();
            return SaveOrUpdateMesh(m, path);
        }

        private static void AddCap(List<int> tris, int start, int segs, bool flip)
        {
            for (int s = 1; s < segs - 1; s++)
            {
                if (flip) { tris.Add(start); tris.Add(start + s); tris.Add(start + s + 1); }
                else { tris.Add(start); tris.Add(start + s + 1); tris.Add(start + s); }
            }
        }

        private static Mesh BuildHelicalSpringMesh(string name, float coilR, float wireR, float height, float turns)
        {
            int steps = 56;
            Vector3[] pts = new Vector3[steps];
            for (int i = 0; i < steps; i++)
            {
                float t = i / (float)(steps - 1);
                float ang = t * turns * Mathf.PI * 2f;
                pts[i] = new Vector3(Mathf.Cos(ang) * coilR, (t - 0.5f) * height, Mathf.Sin(ang) * coilR);
            }
            return BuildBentTubeMesh(name, pts, wireR, 7);
        }

        private static Mesh BuildBentTubeMesh(string name, Vector3[] pts, float radius, int ringSegs)
        {
            string path = $"{VehiclesMeshDir}/{name}.asset";
            Vector3[] verts = new Vector3[pts.Length * ringSegs];
            var tris = new List<int>();
            for (int i = 0; i < pts.Length; i++)
            {
                Vector3 fwd = (i < pts.Length - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
                Vector3 upRef = Mathf.Abs(Vector3.Dot(fwd, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
                Vector3 right = Vector3.Cross(upRef, fwd).normalized;
                Vector3 up = Vector3.Cross(fwd, right).normalized;
                for (int s = 0; s < ringSegs; s++)
                {
                    float a = (s / (float)ringSegs) * Mathf.PI * 2f;
                    verts[i * ringSegs + s] = pts[i] + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius;
                }
            }
            for (int i = 0; i < pts.Length - 1; i++)
            {
                for (int s = 0; s < ringSegs; s++)
                {
                    int sn = (s + 1) % ringSegs;
                    int a = i * ringSegs + s, b = i * ringSegs + sn;
                    int c = (i + 1) * ringSegs + s, d = (i + 1) * ringSegs + sn;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }
            Mesh m = new Mesh { name = name };
            m.vertices = verts; m.triangles = tris.ToArray();
            m.RecalculateNormals(); m.RecalculateBounds();
            return SaveOrUpdateMesh(m, path);
        }

        private static Mesh EnsureBoxLoft(string name, float w, float h, float l)
        {
            string path = $"{VehiclesMeshDir}/{name}.asset";
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh m = Object.Instantiate(tmp.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(tmp);
            Vector3[] vs = m.vertices;
            for (int i = 0; i < vs.Length; i++) vs[i] = new Vector3(vs[i].x * w, vs[i].y * h, vs[i].z * l);
            m.vertices = vs; m.name = name;
            m.RecalculateNormals(); m.RecalculateBounds();
            return SaveOrUpdateMesh(m, path);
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
                if (m.spokeBlur != null)
                {
                    AddMeshChild("SpokeBlurDisc", wheelPivot, discMesh, m.spokeBlur, Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(1.65f, 0.32f, 1.65f));
                }
            }
            AddMeshChild("BrakeDisc", wheelPivot, discMesh, m.brakeSteel, new Vector3(discSide, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), atvMode ? Vector3.one * 0.85f : Vector3.one);
        }

        private static void AttachSpokeBlurController(GameObject root)
        {
            var discs = new List<Renderer>();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name == "SpokeBlurDisc") discs.Add(r);
            }
            if (discs.Count > 0)
            {
                WheelSpokeBlurController ctrl = root.AddComponent<WheelSpokeBlurController>();
                ctrl.Configure(null, discs.ToArray());
            }
        }

        private static VehicleMats EnsureMaterials()
        {
            VehicleMats mats = new VehicleMats
            {
                tireRubber = CreatePbrMat("Mat_Veh_TireRubber", new Color(0.08f, 0.085f, 0.095f), 0.18f, 0.0f),
                alloyRim = CreatePbrMat("Mat_Veh_AlloyRim", new Color(0.76f, 0.79f, 0.83f), 0.85f, 0.92f),
                brakeSteel = CreatePbrMat("Mat_Veh_BrakeSteel", new Color(0.62f, 0.64f, 0.67f), 0.78f, 0.94f),
                frameCarbon = CreatePbrMat("Mat_Veh_FrameCarbon", new Color(0.11f, 0.12f, 0.14f), 0.58f, 0.45f),
                motoRed = CreatePbrMat("Mat_Veh_MotoRed", new Color(0.88f, 0.13f, 0.08f), 0.90f, 0.35f),
                atvOrange = CreatePbrMat("Mat_Veh_AtvOrange", new Color(0.94f, 0.42f, 0.08f), 0.84f, 0.25f),
                goldFork = CreatePbrMat("Mat_Veh_GoldFork", new Color(0.90f, 0.68f, 0.22f), 0.90f, 0.95f),
                titanium = CreatePbrMat("Mat_Veh_Titanium", new Color(0.54f, 0.52f, 0.58f), 0.74f, 0.88f),
                seatLeather = CreatePbrMat("Mat_Veh_SeatLeather", new Color(0.13f, 0.13f, 0.14f), 0.26f, 0.0f),
                ledWhite = CreatePbrMat("Mat_Veh_LEDWhite", Color.white, 0.90f, 0.1f, new Color(1.0f, 0.98f, 0.92f) * 4.5f),
                tailRed = CreatePbrMat("Mat_Veh_TailRed", new Color(1f, 0.08f, 0.05f), 0.8f, 0f, new Color(1f, 0.06f, 0.04f) * 3.5f),
                engineMetal = CreatePbrMat("Mat_Veh_EngineMetal", new Color(0.32f, 0.34f, 0.37f), 0.64f, 0.88f),
                spokeBlur = CreateSpokeBlurMat()
            };
            SetClearCoat(mats.motoRed, 0.70f, 0.92f);
            SetClearCoat(mats.atvOrange, 0.55f, 0.86f);
            return mats;
        }

        private static void SetClearCoat(Material m, float mask, float smooth)
        {
            if (m != null && m.HasProperty("_ClearCoatMask"))
            {
                m.SetFloat("_ClearCoatMask", mask);
                m.SetFloat("_ClearCoatSmoothness", smooth);
                EditorUtility.SetDirty(m);
            }
        }

        private static Material CreateSpokeBlurMat()
        {
            string path = $"{VehiclesMatDir}/Mat_Veh_SpokeBlur.mat";
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(urpLit) { name = "Mat_Veh_SpokeBlur" }; AssetDatabase.CreateAsset(mat, path); }
            else if (mat.shader != urpLit) mat.shader = urpLit;

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.82f, 0.86f, 0.92f, 0.0f));
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.92f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.88f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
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
            const int uSegs = 36, vSegs = 14;
            Vector3[] verts = new Vector3[(uSegs + 1) * (vSegs + 1)];
            Vector3[] norms = new Vector3[verts.Length];
            Vector2[] uvs = new Vector2[verts.Length];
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
                    float r = majorRadius + (tubeRadius + (cp > 0.25f ? lugWave * lugHeight : 0f)) * cp;
                    verts[idx] = new Vector3(sp * tubeRadius * widthScale, ct * r, st * r);
                    norms[idx] = new Vector3(sp, ct * cp, st * cp).normalized;
                    uvs[idx] = new Vector2(u / (float)uSegs, v / (float)vSegs);
                    idx++;
                }
            }
            int[] tris = new int[uSegs * vSegs * 6];
            int t = 0;
            for (int u = 0; u < uSegs; u++)
                for (int v = 0; v < vSegs; v++)
                {
                    int a = u * (vSegs + 1) + v, b = a + vSegs + 1;
                    tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                    tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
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
            for (int i = 0; i < vs.Length; i++) vs[i] = new Vector3(vs[i].x * radius * 2f, vs[i].y * width * 0.5f, vs[i].z * radius * 2f);
            copy.vertices = vs; copy.name = name; copy.RecalculateNormals(); copy.RecalculateBounds();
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
                Quaternion rot = Quaternion.Euler(ang, 0f, 0f) * Quaternion.Euler(i % 2 == 0 ? 14f : -14f, 0f, 0f);
                parts[i] = new CombineInstance
                {
                    mesh = cube,
                    transform = Matrix4x4.TRS(rot * new Vector3(crossX, (innerR + outerR) * 0.5f, 0f), rot, new Vector3(0.0045f, outerR - innerR, 0.0045f))
                };
            }
            Object.DestroyImmediate(tmp);
            Mesh combined = new Mesh { name = name };
            combined.CombineMeshes(parts, true, true); combined.RecalculateBounds();
            return SaveOrUpdateMesh(combined, path);
        }

        private static Mesh SaveOrUpdateMesh(Mesh mesh, string path)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); EditorUtility.SetDirty(existing); return existing; }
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
            go.transform.localPosition = lp; go.transform.localRotation = lr; go.transform.localScale = ls;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.On;
        }

        private static void AddBox(string name, Transform parent, Vector3 lp, Vector3 ls, Quaternion lr, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = lp; go.transform.localRotation = lr; go.transform.localScale = ls;
            Collider c = go.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void AddCylinder(string name, Transform parent, Vector3 lp, Vector3 ls, Quaternion lr, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = lp; go.transform.localRotation = lr; go.transform.localScale = ls;
            Collider c = go.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void StripColliders(GameObject root)
        {
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        }

        private static void EnsureDir(string dir) { if (!Directory.Exists(dir)) Directory.CreateDirectory(dir); }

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
