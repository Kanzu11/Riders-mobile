using RidersMobile.World;
using UnityEngine;

namespace RidersMobile.Player
{
    public class PlayerAssetSwapper : MonoBehaviour
    {
        [SerializeField] private AssetSwapPalette palette;
        [SerializeField] private Transform bikeVisualRoot;
        [SerializeField] private Transform hoverboardVisualRoot;
        [SerializeField] private Transform bikeRiderAnchor;
        [SerializeField] private Transform hoverRiderAnchor;

        public void Configure(
            AssetSwapPalette swapPalette,
            Transform bikeRoot,
            Transform hoverRoot,
            Transform bikeRiderPoint = null,
            Transform hoverRiderPoint = null)
        {
            palette = swapPalette;
            bikeVisualRoot = bikeRoot;
            hoverboardVisualRoot = hoverRoot;
            bikeRiderAnchor = bikeRiderPoint;
            hoverRiderAnchor = hoverRiderPoint;
        }

        private void Awake()
        {
            ApplyCustomSwaps();
        }

        public void ApplyCustomSwaps()
        {
            if (palette == null)
            {
                return;
            }

            // Preserve rigged GLB bike, hoverboard and rider driven by RiderAnimationDriver
            bool hasRiggedGlb = GetComponent<RiderAnimationDriver>() != null;

            if (palette.CustomBikePrefab != null && bikeVisualRoot != null &&
                !(hasRiggedGlb && (bikeVisualRoot.Find("DownhillMTB_Model") != null || bikeVisualRoot.Find("mountain_bike") != null)))
            {
                ReplaceVisualChildren(bikeVisualRoot, palette.CustomBikePrefab);
            }

            if (palette.CustomHoverboardPrefab != null && hoverboardVisualRoot != null &&
                !(hasRiggedGlb && hoverboardVisualRoot.Find("hoverboard") != null))
            {
                ReplaceVisualChildren(hoverboardVisualRoot, palette.CustomHoverboardPrefab);
            }

            if (palette.CustomRiderPrefab != null &&
                !(hasRiggedGlb && transform.Find("rider_character") != null))
            {
                if (bikeRiderAnchor != null)
                {
                    ReplaceVisualChildren(bikeRiderAnchor, palette.CustomRiderPrefab);
                }
                if (hoverRiderAnchor != null)
                {
                    ReplaceVisualChildren(hoverRiderAnchor, palette.CustomRiderPrefab);
                }
            }
        }

        private static void ReplaceVisualChildren(Transform root, GameObject prefab)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform child = root.GetChild(i);
                // Keep VFX trail/light anchors intact if tagged by name
                if (child.name.StartsWith("VFX_"))
                {
                    continue;
                }
                child.gameObject.SetActive(false);
            }

            GameObject instance = Instantiate(prefab, root, false);
            instance.name = $"Custom_{prefab.name}";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            // Strip any accidental physics components on visual-only swapped assets
            Collider[] colliders = instance.GetComponentsInChildren<Collider>(includeInactive: true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Destroy(colliders[i]);
            }

            Rigidbody[] bodies = instance.GetComponentsInChildren<Rigidbody>(includeInactive: true);
            for (int i = 0; i < bodies.Length; i++)
            {
                Destroy(bodies[i]);
            }
        }
    }
}
