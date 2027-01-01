using System;
using System.IO;
using RidersMobile.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace RidersMobile.EditorTools
{
    /// <summary>
    /// One-click wiring for the GLB asset pack in Assets/_Game/Models/GLB.
    /// Run RidersMobile > Setup GLB Rider, Bike And Hoverboard after the
    /// glTFast package (com.unity.cloud.gltfast) has imported the .glb
    /// files. It replaces the procedural bike, hoverboard and rider parts
    /// in PlayerRig with the GLB models, builds an AnimatorController from
    /// the rider clips, and attaches RiderAnimationDriver so pedalling,
    /// steering, wheel spin, hoverboard balance, gear switch and airborne
    /// skills are driven from gameplay.
    /// </summary>
    [InitializeOnLoad]
    public static class GlbRiderSetup
    {
        static GlbRiderSetup()
        {
            // The .glb files ship as .glb.b64.partNN text chunks because *.glb is a Git
            // LFS type in this repo and web uploads cannot carry LFS.
            // Decode any missing model once, then let Unity import it.
            EditorApplication.delayCall += DecodeMissingModels;
        }

        private static void DecodeMissingModels()
        {
            string folder = Path.Combine(
                Application.dataPath, "_Game/Models/GLB");
            if (!Directory.Exists(folder)) return;
            bool decodedAny = false;
            foreach (string firstPart in Directory.GetFiles(
                         folder, "*.glb.b64.part00"))
            {
                string glbPath = firstPart.Substring(
                    0, firstPart.Length - ".b64.part00".Length);
                if (File.Exists(glbPath)) continue;
                try
                {
                    string base64 = string.Empty;
                    for (int i = 0; ; i++)
                    {
                        string partPath = glbPath + ".b64.part" +
                                          i.ToString("00");
                        if (!File.Exists(partPath)) break;
                        base64 += File.ReadAllText(partPath);
                    }
                    File.WriteAllBytes(
                        glbPath, Convert.FromBase64String(base64));
                    decodedAny = true;
                    Debug.Log("[GlbRiderSetup] Decoded " +
                              Path.GetFileName(glbPath));
                }
                catch (Exception ex)
                {
                    Debug.LogError("[GlbRiderSetup] Decode failed for " +
                                   glbPath + ": " + ex.Message);
                }
            }
            if (decodedAny)
            {
                AssetDatabase.Refresh();
            }
        }

        private const string GlbFolder = "Assets/_Game/Models/GLB";
        private const string PlayerRigPath = "Assets/_Game/Prefabs/PlayerRig.prefab";
        private const string ControllerPath =
            "Assets/_Game/Models/GLB/RiderAnimator.controller";
        private static readonly string[] RiderClips =
        {
            "Idle", "RidePose", "Pedal",
            "HoverboardPose", "HoverboardBalance", "SwitchToHoverboard"
        };

        [MenuItem("RidersMobile/Setup GLB Rider, Bike And Hoverboard")]
        public static void Setup()
        {
            GameObject bikePrefab = LoadGlbPrefab("mountain_bike");
            GameObject hoverPrefab = LoadGlbPrefab("hoverboard");
            GameObject riderPrefab = LoadGlbPrefab("rider_character");
            if (bikePrefab == null || hoverPrefab == null || riderPrefab == null)
            {
                Debug.LogError(
                    "[GlbRiderSetup] Missing GLB import. Check that " +
                    "com.unity.cloud.gltfast is installed and the .glb " +
                    "files exist in " + GlbFolder);
                return;
            }

            AnimatorController controller = BuildRiderController();

            GameObject rigRoot = PrefabUtility.LoadPrefabContents(PlayerRigPath);
            try
            {
                Transform bikeVisual = FindDeep(rigRoot.transform, "BikeVisual");
                Transform hoverVisual = FindDeep(rigRoot.transform, "HoverboardVisual");

                if (bikeVisual != null)
                {
                    ClearChildren(bikeVisual);
                    InstantiateChild(bikePrefab, bikeVisual, "mountain_bike");
                }
                if (hoverVisual != null)
                {
                    ClearChildren(hoverVisual);
                    InstantiateChild(hoverPrefab, hoverVisual, "hoverboard");
                }

                Transform oldRider = FindDeep(rigRoot.transform, "rider_character");
                if (oldRider != null)
                {
                    UnityEngine.Object.DestroyImmediate(oldRider.gameObject);
                }
                GameObject rider = InstantiateChild(
                    riderPrefab, rigRoot.transform, "rider_character");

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

                if (rigRoot.GetComponent<RiderAnimationDriver>() == null)
                {
                    rigRoot.AddComponent<RiderAnimationDriver>();
                }

                PrefabUtility.SaveAsPrefabAsset(rigRoot, PlayerRigPath);
                Debug.Log("[GlbRiderSetup] PlayerRig wired: GLB bike, " +
                          "hoverboard, rider, AnimatorController and " +
                          "RiderAnimationDriver.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(rigRoot);
            }
        }

        [MenuItem("RidersMobile/Build Environment Prefabs From GLB")]
        public static void BuildEnvironmentPrefabs()
        {
            string[] names =
            {
                "pine_tree_green", "pine_tree_snowy",
                "rock_alpine", "rock_canyon", "jump_ramp_wood"
            };
            string outFolder = GlbFolder + "/Prefabs";
            if (!AssetDatabase.IsValidFolder(outFolder))
            {
                AssetDatabase.CreateFolder(GlbFolder, "Prefabs");
            }

            foreach (string name in names)
            {
                GameObject source = LoadGlbPrefab(name);
                if (source == null) continue;
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
                instance.name = name;
                if (instance.GetComponentInChildren<Collider>() == null)
                {
                    BoxCollider box = instance.AddComponent<BoxCollider>();
                    Renderer renderer = instance.GetComponentInChildren<Renderer>();
                    if (renderer != null)
                    {
                        Bounds b = renderer.bounds;
                        box.center = instance.transform.InverseTransformPoint(b.center);
                        box.size = b.size;
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(
                    instance, outFolder + "/" + name + ".prefab");
                UnityEngine.Object.DestroyImmediate(instance);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[GlbRiderSetup] Environment prefabs built in " + outFolder);
        }

        private static GameObject LoadGlbPrefab(string fileName)
        {
            string path = GlbFolder + "/" + fileName + ".glb";
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static AnimatorController BuildRiderController()
        {
            string glbPath = GlbFolder + "/rider_character.glb";
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(glbPath);

            if (File.Exists(ControllerPath))
            {
                AssetDatabase.DeleteAsset(ControllerPath);
            }
            AnimatorController controller =
                AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine stateMachine =
                controller.layers[0].stateMachine;

            foreach (string clipName in RiderClips)
            {
                AnimationClip clip = null;
                foreach (UnityEngine.Object sub in subAssets)
                {
                    if (sub is AnimationClip candidate && candidate.name == clipName)
                    {
                        clip = candidate;
                        break;
                    }
                }
                if (clip == null)
                {
                    Debug.LogWarning("[GlbRiderSetup] Clip not found in GLB: " + clipName);
                    continue;
                }

                bool loop = clipName != "SwitchToHoverboard";
                if (clip.isLooping != loop)
                {
                    AnimationClipSettings settings =
                        AnimationUtility.GetAnimationClipSettings(clip);
                    settings.loopTime = loop;
                    AnimationUtility.SetAnimationClipSettings(clip, settings);
                }

                AnimatorState state = stateMachine.AddState(clipName);
                state.motion = clip;
                if (clipName == "RidePose")
                {
                    stateMachine.defaultState = state;
                }
            }

            AssetDatabase.SaveAssets();
            return controller;
        }

        private static GameObject InstantiateChild(
            GameObject prefab, Transform parent, string name)
        {
            GameObject instance =
                (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            return instance;
        }

        private static void ClearChildren(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(root.GetChild(i).gameObject);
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
