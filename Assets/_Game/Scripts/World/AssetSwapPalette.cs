using UnityEngine;

namespace RidersMobile.World
{
    [CreateAssetMenu(fileName = "DefaultAssetSwapPalette", menuName = "RidersMobile/Asset Swap Palette")]
    public class AssetSwapPalette : ScriptableObject
    {
        [Header("Player & Gear Prefabs (Leave Empty for Procedural Fallbacks)")]
        public GameObject CustomBikePrefab;
        public GameObject CustomHoverboardPrefab;
        public GameObject CustomRiderPrefab;

        [Header("World Nature Prefabs (Leave Empty for Procedural Fallbacks)")]
        public GameObject[] PineTreePrefabs;
        public GameObject[] RockPrefabs;

        public bool HasPineTreePrefabs => HasValidEntry(PineTreePrefabs);
        public bool HasRockPrefabs => HasValidEntry(RockPrefabs);

        public GameObject GetPineTreePrefab(int seed)
        {
            return PickPrefab(PineTreePrefabs, seed);
        }

        public GameObject GetRockPrefab(int seed)
        {
            return PickPrefab(RockPrefabs, seed);
        }

        private static bool HasValidEntry(GameObject[] prefabs)
        {
            if (prefabs == null)
            {
                return false;
            }

            for (int i = 0; i < prefabs.Length; i++)
            {
                if (prefabs[i] != null)
                {
                    return true;
                }
            }
            return false;
        }

        private static GameObject PickPrefab(GameObject[] prefabs, int seed)
        {
            if (prefabs == null || prefabs.Length == 0)
            {
                return null;
            }

            int start = Mathf.Abs(seed) % prefabs.Length;
            for (int offset = 0; offset < prefabs.Length; offset++)
            {
                GameObject candidate = prefabs[(start + offset) % prefabs.Length];
                if (candidate != null)
                {
                    return candidate;
                }
            }
            return null;
        }
    }
}
