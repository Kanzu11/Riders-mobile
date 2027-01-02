using UnityEngine;

namespace RidersMobile.Player
{
    /// <summary>
    /// Swaps the active rider character mesh on PlayerRig or MainMenu Showroom rigs
    /// at runtime to match GameSessionConfig.SelectedRiderIndex:
    ///   0 = Pro Freerider (default GLB), 1 = Michelle (Mixamo),
    ///   2 = Vanguard Soldier (Mixamo),   3 = Cyber X-Bot (Mixamo).
    /// </summary>
    public class RiderCharacterSwitcher : MonoBehaviour
    {
        [SerializeField] private GameObject defaultRiderObj;
        [SerializeField] private GameObject[] mixamoCharacterPrefabs; // [0]=Michelle, [1]=Soldier, [2]=Xbot
        [SerializeField] private RiderAnimationDriver animDriver;

        private GameObject spawnedMixamo;
        private int activeIndex = -1;

        public void Configure(GameObject defaultRider, GameObject[] mixamoPrefabs, RiderAnimationDriver driver)
        {
            defaultRiderObj = defaultRider;
            mixamoCharacterPrefabs = mixamoPrefabs;
            animDriver = driver;
        }

        private void Awake()
        {
            if (animDriver == null) animDriver = GetComponent<RiderAnimationDriver>();
            if (defaultRiderObj == null)
            {
                Transform t = transform.Find("rider_character");
                if (t != null) defaultRiderObj = t.gameObject;
            }
        }

        private void Start()
        {
            ApplyRiderIndex(GameSessionConfig.SelectedRiderIndex);
        }

        public void ApplyRiderIndex(int index)
        {
            int clamped = Mathf.Clamp(index, 0, 3);
            if (clamped == activeIndex) return;
            activeIndex = clamped;

            if (spawnedMixamo != null)
            {
                Destroy(spawnedMixamo);
                spawnedMixamo = null;
            }

            if (clamped == 0 || mixamoCharacterPrefabs == null || clamped - 1 >= mixamoCharacterPrefabs.Length || mixamoCharacterPrefabs[clamped - 1] == null)
            {
                if (defaultRiderObj != null)
                {
                    defaultRiderObj.SetActive(true);
                    Animator a = defaultRiderObj.GetComponentInChildren<Animator>(true);
                    animDriver?.RebindRiderCharacter(defaultRiderObj.transform, a);
                }
                return;
            }

            if (defaultRiderObj != null) defaultRiderObj.SetActive(false);

            GameObject pf = mixamoCharacterPrefabs[clamped - 1];
            spawnedMixamo = Instantiate(pf, transform);
            spawnedMixamo.name = "ActiveMixamoRider";
            spawnedMixamo.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (Collider c in spawnedMixamo.GetComponentsInChildren<Collider>(true)) Destroy(c);

            Animator mAnim = spawnedMixamo.GetComponentInChildren<Animator>(true);
            if (mAnim != null)
            {
                mAnim.enabled = false; // Zero-twist analytical IK drives riding stance cleanly on mixamorig: bones!
            }
            animDriver?.RebindRiderCharacter(spawnedMixamo.transform, null);
        }
    }
}
