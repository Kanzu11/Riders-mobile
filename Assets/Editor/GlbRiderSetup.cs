using System;
using System.IO;
using RidersMobile.Player;
using RidersMobile.Vehicles;
using RidersMobile.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace RidersMobile.EditorTools
{
    /// <summary>
    /// One-click wiring for the GLB asset pack in Assets/_Game/Models/GLB.
    /// Decodes .glb.b64.partNN chunks synchronously when needed, builds
    /// standalone writable .anim clips with proper loop settings, orients
    /// hoverboard.glb to +Z forward, preserves VFX_* anchors inside
    /// PlayerRig.prefab, wires RiderAnimationDriver + BikeController,
    /// builds environment prefabs, and updates DefaultAssetSwapPalette.asset.
    /// </summary>
    [InitializeOnLoad]
    public static class GlbRiderSetup
    {
        private const string GlbFolder = "Assets/_Game/Models/GLB";
        private const string ClipsFolder = "Assets/_Game/Models/GLB/Clips";
        private const string PrefabsFolder = "Assets/_Game/Models/GLB/Prefabs";
        private const string PlayerRigPath = "Assets/_Game/Prefabs/PlayerRig.prefab";
        private const string PaletteAssetPath = "Assets/_Game/Prefabs/DefaultAssetSwapPalette.asset";
        private const string ControllerPath = "Assets/_Game/Models/GLB/RiderAnimator.controller";
        private const string HoverOrientedPrefabPath = "Assets/_Game/Models/GLB/Prefabs/hoverboard_oriented.prefab";

        private static readonly string[] RiderClips =
        {
            "Idle", "RidePose", "Pedal",
            "HoverboardPose", "HoverboardBalance", "SwitchToHoverboard"
        };

        static GlbRiderSetup()
        {
            EditorApplication.delayCall += DecodeMissingModelsSync;
        }

        public static void DecodeMissingModelsSync()
        {
            string folder = Path.Combine(Application.dataPath, "_Game/Models/GLB");
            if (!Directory.Exists(folder))
            {
                return;
            }

            bool decodedAny = false;
            foreach (string firstPart in Directory.GetFiles(folder, "*.glb.b64.part00"))
            {
                string glbPath = firstPart.Substring(0, firstPart.Length - ".b64.part00".Length);
                if (File.Exists(glbPath) && new FileInfo(glbPath).Length > 0)
                {
                    continue;
                }

                try
                {
                    var sb = new System.Text.StringBuilder();
                    for (int i = 0; ; i++)
                    {
                        string partPath = glbPath + ".b64.part" + i.ToString("00");
                        if (!File.Exists(partPath))
                        {
                            break;
                        }
                        sb.Append(File.ReadAllText(partPath));
                    }

                    string cleanBase64 = sb.ToString().Replace("\r", string.Empty).Replace("\n", string.Empty).Replace(" ", string.Empty);
                    File.WriteAllBytes(glbPath, Convert.FromBase64String(cleanBase64));
                    decodedAny = true;
                    Debug.Log("[GlbRiderSetup] Decoded " + Path.GetFileName(glbPath));
                }
                catch (Exception ex)
                {
                    Debug.LogError("[GlbRiderSetup] Decode failed for " + glbPath + ": " + ex.Message);
                }
            }

            if (decodedAny)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            }
        }

        [MenuItem("RidersMobile/Setup GLB Rider, Bike And Hoverboard")]
        public static void Setup()
        {
            DecodeMissingModelsSync();
            EnsureFolder(PrefabsFolder);

            GameObject bikePrefab = LoadGlbPrefab("mountain_bike");
            GameObject hoverPrefab = LoadGlbPrefab("hoverboard");
            GameObject riderPrefab = LoadGlbPrefab("rider_character");
            if (bikePrefab == null || hoverPrefab == null || riderPrefab == null)
            {
                Debug.LogError(
                    "[GlbRiderSetup] Missing GLB import. Check that com.unity.cloud.gltfast is installed " +
                    "and the .glb files exist in " + GlbFolder);
                return;
            }

            LogModelDiagnostics("mountain_bike", bikePrefab);
            LogModelDiagnostics("hoverboard", hoverPrefab);
            LogModelDiagnostics("rider_character", riderPrefab);

            GameObject hoverOrientedPrefab = BuildOrientedHoverboardPrefab(hoverPrefab);
            AnimatorController controller = BuildRiderController();

            GameObject rigRoot = PrefabUtility.LoadPrefabContents(PlayerRigPath);
            try
            {
                Transform bikeVisual = FindDeep(rigRoot.transform, "BikeVisual");
                Transform hoverVisual = FindDeep(rigRoot.transform, "HoverboardVisual");

                if (bikeVisual != null)
                {
                    ClearNonVfxChildren(bikeVisual);
                    GameObject bikeInst = InstantiateChild(bikePrefab, bikeVisual, "mountain_bike");
                    StripColliders(bikeInst);
                    EnsureGroundedY(bikeInst, 0f);
                }

                if (hoverVisual != null)
                {
                    ClearNonVfxChildren(hoverVisual);
                    GameObject hoverInst = InstantiateChild(
                        hoverOrientedPrefab != null ? hoverOrientedPrefab : hoverPrefab,
                        hoverVisual,
                        "hoverboard");
                    StripColliders(hoverInst);
                }

                Transform oldRider = FindDeep(rigRoot.transform, "rider_character");
                if (oldRider != null)
                {
                    UnityEngine.Object.DestroyImmediate(oldRider.gameObject);
                }

                GameObject rider = InstantiateChild(riderPrefab, rigRoot.transform, "rider_character");
                StripColliders(rider);
                EnsureGroundedY(rider, 0f);

                Animator animator = rider.GetComponentInChildren<Animator>(true);
                if (animator == null)
                {
                    animator = rider.AddComponent<Animator>();
                }
                if (controller != null)
                {
                    animator.runtimeAnimatorController = controller;
                }
                animator.applyRootMotion = false;

                // Let RiderAnimationDriver own bone-driven wheel spin, crank & steering
                BikeController bikeCtrl = rigRoot.GetComponent<BikeController>();
                if (bikeCtrl != null)
                {
                    bikeCtrl.SetVisualReferences(bikeVisual, null, null, null);
                }

                if (rigRoot.GetComponent<RiderAnimationDriver>() == null)
                {
                    rigRoot.AddComponent<RiderAnimationDriver>();
                }

                PrefabUtility.SaveAsPrefabAsset(rigRoot, PlayerRigPath);
                Debug.Log("[GlbRiderSetup] PlayerRig wired: GLB mountain_bike, +Z hoverboard, rider_character, " +
                          "RiderAnimator.controller (cloned looping .anim clips), and RiderAnimationDriver.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(rigRoot);
            }

            UpdatePaletteAsset(bikePrefab, hoverOrientedPrefab ?? hoverPrefab, riderPrefab, null, null);
        }

        [MenuItem("RidersMobile/Build Environment Prefabs From GLB")]
        public static void BuildEnvironmentPrefabs()
        {
            DecodeMissingModelsSync();
            EnsureFolder(PrefabsFolder);

            string[] names =
            {
                "pine_tree_green", "pine_tree_snowy",
                "rock_alpine", "rock_canyon", "jump_ramp_wood"
            };

            GameObject treeGreen = null;
            GameObject treeSnowy = null;
            GameObject rockAlpine = null;
            GameObject rockCanyon = null;

            foreach (string name in names)
            {
                GameObject source = LoadGlbPrefab(name);
                if (source == null)
                {
                    Debug.LogWarning("[GlbRiderSetup] Environment GLB not loaded: " + name);
                    continue;
                }

                LogModelDiagnostics(name, source);

                GameObject wrapper = new GameObject(name);
                GameObject child = (GameObject)PrefabUtility.InstantiatePrefab(source, wrapper.transform);
                child.name = name + "_mesh";
                child.transform.localPosition = Vector3.zero;
                child.transform.localRotation = Quaternion.identity;
                child.transform.localScale = Vector3.one;

                // Strip colliders on visual decor prefabs so physics runs cleanly on course slopes/ramps
                StripColliders(wrapper);

                // Ground pivot cleanly to Y=0 and center X/Z
                if (TryComputeBounds(wrapper, out Bounds b))
                {
                    child.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);
                }

                string outPath = PrefabsFolder + "/" + name + ".prefab";
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(wrapper, outPath);
                UnityEngine.Object.DestroyImmediate(wrapper);

                if (name == "pine_tree_green") treeGreen = saved;
                else if (name == "pine_tree_snowy") treeSnowy = saved;
                else if (name == "rock_alpine") rockAlpine = saved;
                else if (name == "rock_canyon") rockCanyon = saved;
            }

            GameObject[] trees = CompactArray(treeGreen, treeSnowy);
            GameObject[] rocks = CompactArray(rockAlpine, rockCanyon);
            UpdatePaletteAsset(null, null, null, trees, rocks);

            AssetDatabase.SaveAssets();
            Debug.Log("[GlbRiderSetup] Environment prefabs built in " + PrefabsFolder + " and wired to DefaultAssetSwapPalette.asset.");
        }

        private static GameObject BuildOrientedHoverboardPrefab(GameObject hoverSource)
        {
            if (hoverSource == null)
            {
                return null;
            }

            GameObject wrapper = new GameObject("hoverboard_oriented");
            GameObject child = (GameObject)PrefabUtility.InstantiatePrefab(hoverSource, wrapper.transform);
            child.name = "hoverboard_mesh";
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;

            StripColliders(wrapper);

            if (TryComputeBounds(wrapper, out Bounds b))
            {
                // hoverboard.glb ships with long axis along X -> rotate 90° around Y to align +Z forward
                if (b.size.x > b.size.z * 1.1f)
                {
                    child.transform.Rotate(0f, 90f, 0f, Space.World);
                    TryComputeBounds(wrapper, out b);
                    Debug.Log($"[GlbRiderSetup] Rotated hoverboard 90° around Y to face +Z (size={b.size:F2}).");
                }

                // Hover clearance slightly above Y=0
                child.transform.position += new Vector3(-b.center.x, -b.min.y + 0.22f, -b.center.z);
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(wrapper, HoverOrientedPrefabPath);
            if (TryComputeBounds(wrapper, out Bounds finalB))
            {
                Debug.Log($"[GlbRiderSetup] Saved {HoverOrientedPrefabPath} (size={finalB.size:F2}, minY={finalB.min.y:F2}).");
            }
            UnityEngine.Object.DestroyImmediate(wrapper);
            return saved;
        }

        private static AnimatorController BuildRiderController()
        {
            EnsureFolder(ClipsFolder);

            string glbPath = GlbFolder + "/rider_character.glb";
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(glbPath);

            if (File.Exists(ControllerPath))
            {
                AssetDatabase.DeleteAsset(ControllerPath);
            }
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;

            foreach (string clipName in RiderClips)
            {
                AnimationClip sourceClip = null;
                foreach (UnityEngine.Object sub in subAssets)
                {
                    if (sub is AnimationClip candidate && candidate.name == clipName)
                    {
                        sourceClip = candidate;
                        break;
                    }
                }
                if (sourceClip == null)
                {
                    Debug.LogWarning("[GlbRiderSetup] Clip not found in GLB: " + clipName);
                    continue;
                }

                // Clone read-only GLB sub-asset clip to standalone writable .anim so loopTime persists on Android!
                string clipAssetPath = ClipsFolder + "/" + clipName + ".anim";
                if (File.Exists(clipAssetPath))
                {
                    AssetDatabase.DeleteAsset(clipAssetPath);
                }

                AnimationClip writableClip = UnityEngine.Object.Instantiate(sourceClip);
                writableClip.name = clipName;
                bool loop = clipName != "SwitchToHoverboard";
                AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(writableClip);
                settings.loopTime = loop;
                AnimationUtility.SetAnimationClipSettings(writableClip, settings);
                AssetDatabase.CreateAsset(writableClip, clipAssetPath);

                AnimatorState state = stateMachine.AddState(clipName);
                state.motion = writableClip;
                if (clipName == "RidePose")
                {
                    stateMachine.defaultState = state;
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[GlbRiderSetup] Built RiderAnimator.controller with cloned writable .anim clips in " + ClipsFolder);
            return controller;
        }

        private static void UpdatePaletteAsset(
            GameObject bikePrefab,
            GameObject hoverPrefab,
            GameObject riderPrefab,
            GameObject[] pineTrees,
            GameObject[] rocks)
        {
            AssetSwapPalette palette = AssetDatabase.LoadAssetAtPath<AssetSwapPalette>(PaletteAssetPath);
            if (palette == null)
            {
                palette = ScriptableObject.CreateInstance<AssetSwapPalette>();
                AssetDatabase.CreateAsset(palette, PaletteAssetPath);
            }

            if (bikePrefab != null) palette.CustomBikePrefab = bikePrefab;
            if (hoverPrefab != null) palette.CustomHoverboardPrefab = hoverPrefab;
            if (riderPrefab != null) palette.CustomRiderPrefab = riderPrefab;
            if (pineTrees != null && pineTrees.Length > 0) palette.PineTreePrefabs = pineTrees;
            if (rocks != null && rocks.Length > 0) palette.RockPrefabs = rocks;

            EditorUtility.SetDirty(palette);
            AssetDatabase.SaveAssets();
        }

        private static void LogModelDiagnostics(string label, GameObject prefab)
        {
            GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                bool hasBounds = TryComputeBounds(temp, out Bounds b);
                Renderer[] renderers = temp.GetComponentsInChildren<Renderer>(true);
                string shaders = string.Empty;
                int matCount = 0;
                foreach (Renderer r in renderers)
                {
                    foreach (Material m in r.sharedMaterials)
                    {
                        matCount++;
                        string sName = (m != null && m.shader != null) ? m.shader.name : "NULL";
                        if (!shaders.Contains(sName))
                        {
                            shaders += (shaders.Length > 0 ? ", " : string.Empty) + sName;
                        }
                    }
                }
                Debug.Log($"[GlbRiderSetup] GLB '{label}': renderers={renderers.Length}, mats={matCount}, " +
                          $"size={(hasBounds ? b.size.ToString("F2") : "NONE")}, minY={(hasBounds ? b.min.y.ToString("F2") : "N/A")}, shaders=[{shaders}]");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }
        }

        private static GameObject LoadGlbPrefab(string fileName)
        {
            string path = GlbFolder + "/" + fileName + ".glb";
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static GameObject InstantiateChild(GameObject prefab, Transform parent, string name)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            return instance;
        }

        private static void ClearNonVfxChildren(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform child = root.GetChild(i);
                if (child.name.StartsWith("VFX_"))
                {
                    continue;
                }
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        private static void StripColliders(GameObject root)
        {
            Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                UnityEngine.Object.DestroyImmediate(colliders[i]);
            }
        }

        private static void EnsureGroundedY(GameObject root, float targetMinY)
        {
            if (TryComputeBounds(root, out Bounds b))
            {
                root.transform.position += new Vector3(0f, targetMinY - b.min.y, 0f);
            }
        }

        private static bool TryComputeBounds(GameObject root, out Bounds result)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0)
            {
                result = new Bounds(Vector3.zero, Vector3.one);
                return false;
            }

            result = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                result.Encapsulate(renderers[i].bounds);
            }
            return true;
        }

        private static GameObject[] CompactArray(params GameObject[] items)
        {
            var list = new System.Collections.Generic.List<GameObject>();
            foreach (GameObject g in items)
            {
                if (g != null) list.Add(g);
            }
            return list.ToArray();
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (!Directory.Exists(assetFolderPath))
            {
                Directory.CreateDirectory(assetFolderPath);
                AssetDatabase.Refresh();
            }
        }

        private static Transform FindDeep(Transform root, string targetName)
        {
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
