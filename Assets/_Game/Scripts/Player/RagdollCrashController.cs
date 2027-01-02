using System.Collections;
using RidersMobile.Vehicles;
using UnityEngine;

namespace RidersMobile.Player
{
    /// <summary>
    /// Spawns a dramatic physics-driven slow-mo ragdoll & tumbling detached vehicle
    /// clone when the player wipes out from a big fall, letting both tumble down the
    /// mountainside with real momentum before smoothly respawning.
    /// </summary>
    public class RagdollCrashController : MonoBehaviour
    {
        [SerializeField] private Rigidbody playerRb;
        [SerializeField] private GearSwitcher gearSwitcher;
        [SerializeField] private Transform riderRoot;
        [SerializeField] private ActionCamera actionCamera;
        [SerializeField] private float crashDurationRealtime = 1.35f;

        private bool isCrashing;
        private GameObject activeCrashGroup;
        private Rigidbody activeRagdollHips;

        public bool IsCrashing => isCrashing;

        public void Configure(Rigidbody rb, GearSwitcher switcher, Transform rider, ActionCamera cam)
        {
            playerRb = rb;
            gearSwitcher = switcher;
            riderRoot = rider;
            actionCamera = cam;
        }

        private void Awake()
        {
            if (playerRb == null) playerRb = GetComponent<Rigidbody>();
            if (gearSwitcher == null) gearSwitcher = GetComponent<GearSwitcher>();
            if (riderRoot == null) riderRoot = transform.Find("rider_character");
            if (actionCamera == null) actionCamera = FindFirstObjectByType<ActionCamera>();
        }

        public void TriggerCrashSequence(Vector3 impactVel, Vector3 impactAngVel, System.Action onComplete)
        {
            if (isCrashing) return;
            StartCoroutine(CrashRoutine(impactVel, impactAngVel, onComplete));
        }

        private IEnumerator CrashRoutine(Vector3 impactVel, Vector3 impactAngVel, System.Action onComplete)
        {
            isCrashing = true;

            GameObject liveVehicle = gearSwitcher != null ? gearSwitcher.ActiveVisualRoot : null;
            if (riderRoot == null) riderRoot = transform.Find("rider_character");

            activeCrashGroup = new GameObject("CrashRagdollTemp");
            Vector3 spawnCenter = transform.position;

            // Freeze & hide live rig during the tumble
            Vector3 frozenVel = impactVel;
            if (playerRb != null)
            {
                playerRb.linearVelocity = Vector3.zero;
                playerRb.angularVelocity = Vector3.zero;
                playerRb.isKinematic = true;
            }
            if (liveVehicle != null) liveVehicle.SetActive(false);
            if (riderRoot != null) riderRoot.gameObject.SetActive(false);

            // Spawn tumbling detached vehicle clone
            if (liveVehicle != null)
            {
                GameObject vehClone = Instantiate(liveVehicle, liveVehicle.transform.position, liveVehicle.transform.rotation, activeCrashGroup.transform);
                vehClone.SetActive(true);
                Rigidbody vRb = vehClone.AddComponent<Rigidbody>();
                vRb.mass = 95f;
                vRb.linearDamping = 0.25f;
                vRb.angularDamping = 0.35f;
                vRb.linearVelocity = frozenVel * 0.92f + Vector3.up * 2.2f + Random.insideUnitSphere * 1.5f;
                vRb.angularVelocity = impactAngVel + new Vector3(Random.Range(-5f, 5f), Random.Range(-4f, 4f), Random.Range(-6f, 6f));
                BoxCollider vCol = vehClone.AddComponent<BoxCollider>();
                vCol.center = new Vector3(0f, 0.55f, 0f);
                vCol.size = new Vector3(0.75f, 0.95f, 1.85f);
            }

            // Spawn articulated rider ragdoll proxy using bone poses & cloned mesh
            if (riderRoot != null)
            {
                GameObject riderClone = Instantiate(riderRoot.gameObject, riderRoot.position, riderRoot.rotation, activeCrashGroup.transform);
                riderClone.SetActive(true);
                Animator cloneAnim = riderClone.GetComponentInChildren<Animator>(true);
                if (cloneAnim != null) Destroy(cloneAnim);

                BuildArticulatedRagdollLimbs(riderClone.transform, frozenVel, impactAngVel);
            }

            // Dramatic slow-mo crash ramp (0.40x -> 0.88x)
            float elapsed = 0f;
            float baseFixed = 0.02f;
            if (actionCamera != null) actionCamera.TriggerCameraShake(0.45f, 0.40f);

            while (elapsed < crashDurationRealtime)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.2f, crashDurationRealtime));
                if (gearSwitcher == null || !gearSwitcher.IsRadialWheelSlowMoActive)
                {
                    Time.timeScale = Mathf.Lerp(0.40f, 0.92f, t);
                    Time.fixedDeltaTime = baseFixed * Time.timeScale;
                }
                yield return null;
            }

            // Clean up crash clones & restore live rig
            if (activeCrashGroup != null)
            {
                Destroy(activeCrashGroup);
                activeCrashGroup = null;
                activeRagdollHips = null;
            }

            if (gearSwitcher == null || !gearSwitcher.IsRadialWheelSlowMoActive)
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = baseFixed;
            }

            if (playerRb != null) playerRb.isKinematic = false;
            if (riderRoot != null) riderRoot.gameObject.SetActive(true);
            if (liveVehicle != null) liveVehicle.SetActive(true);

            isCrashing = false;
            onComplete?.Invoke();
        }

        private void BuildArticulatedRagdollLimbs(Transform root, Vector3 vel, Vector3 angVel)
        {
            Transform hips = FindDeep(root, "Hips");
            if (hips == null)
            {
                Rigidbody fallback = root.gameObject.AddComponent<Rigidbody>();
                fallback.mass = 75f;
                fallback.linearVelocity = vel + Vector3.up * 3.0f;
                fallback.angularVelocity = angVel + Random.insideUnitSphere * 6f;
                CapsuleCollider cc = root.gameObject.AddComponent<CapsuleCollider>();
                cc.center = new Vector3(0f, 0.9f, 0f);
                cc.height = 1.6f;
                cc.radius = 0.28f;
                activeRagdollHips = fallback;
                return;
            }

            activeRagdollHips = AddLimbBody(hips, 18f, 0.16f, 0.30f, vel + Vector3.up * 3.2f, angVel + Random.insideUnitSphere * 5f, null);
            Transform chest = FindDeep(root, "Chest") ?? FindDeep(root, "Spine");
            Rigidbody chestRb = chest != null ? AddLimbBody(chest, 16f, 0.17f, 0.36f, vel, angVel, activeRagdollHips) : activeRagdollHips;
            Transform head = FindDeep(root, "Head");
            if (head != null) AddLimbBody(head, 5f, 0.14f, 0.26f, vel, angVel, chestRb);

            string[] limbPairs = { "LeftUpperLeg", "RightUpperLeg", "LeftUpperArm", "RightUpperArm" };
            string[] childPairs = { "LeftLowerLeg", "RightLowerLeg", "LeftLowerArm", "RightLowerArm" };
            for (int i = 0; i < limbPairs.Length; i++)
            {
                Transform upper = FindDeep(root, limbPairs[i]);
                Rigidbody parentBody = i < 2 ? activeRagdollHips : chestRb;
                if (upper == null) continue;
                Rigidbody upperRb = AddLimbBody(upper, i < 2 ? 8f : 4f, 0.08f, 0.36f, vel + Random.insideUnitSphere * 1.4f, angVel, parentBody);
                Transform lower = FindDeep(root, childPairs[i]);
                if (lower != null) AddLimbBody(lower, i < 2 ? 5f : 2.5f, 0.065f, 0.34f, vel + Random.insideUnitSphere * 1.8f, angVel, upperRb);
            }
        }

        private static Rigidbody AddLimbBody(Transform bone, float mass, float radius, float height, Vector3 vel, Vector3 angVel, Rigidbody connectedParent)
        {
            Rigidbody rb = bone.gameObject.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.2f;
            rb.angularDamping = 0.5f;
            rb.linearVelocity = vel;
            rb.angularVelocity = angVel;

            CapsuleCollider col = bone.gameObject.AddComponent<CapsuleCollider>();
            col.radius = radius;
            col.height = height;

            if (connectedParent != null)
            {
                CharacterJoint joint = bone.gameObject.AddComponent<CharacterJoint>();
                joint.connectedBody = connectedParent;
                joint.enableProjection = true;
                var lowTwist = new SoftJointLimit { limit = -40f };
                var highTwist = new SoftJointLimit { limit = 40f };
                var swing = new SoftJointLimit { limit = 50f };
                joint.lowTwistLimit = lowTwist;
                joint.highTwistLimit = highTwist;
                joint.swing1Limit = swing;
                joint.swing2Limit = swing;
            }
            return rb;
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
