using RidersMobile.Player;
using UnityEngine;

namespace RidersMobile.World
{
    /// <summary>
    /// Keeps the colossal 360° super-peak horizon ring centered around the player XZ
    /// and matches its PBR biome material whenever WorldStreamer changes maps.
    /// </summary>
    public class SuperHighMountainBinder : MonoBehaviour
    {
        [SerializeField] private Transform playerTransform;
        [SerializeField] private WorldStreamer worldStreamer;
        [SerializeField] private MeshRenderer peakRenderer;
        [SerializeField] private Material alpineMat;
        [SerializeField] private Material canyonMat;
        [SerializeField] private Material pineMat;

        private bool subscribed;

        public void Configure(Transform player, WorldStreamer streamer, MeshRenderer rend, Material alp, Material can, Material pin)
        {
            playerTransform = player;
            worldStreamer = streamer;
            peakRenderer = rend;
            alpineMat = alp;
            canyonMat = can;
            pineMat = pin;
        }

        private void Awake()
        {
            if (worldStreamer == null) worldStreamer = FindFirstObjectByType<WorldStreamer>();
            if (peakRenderer == null) peakRenderer = GetComponent<MeshRenderer>();
        }

        private void OnEnable()
        {
            if (worldStreamer != null && !subscribed)
            {
                worldStreamer.OnMapInitialized += ApplyBiomeMaterial;
                subscribed = true;
            }
        }

        private void Start()
        {
            if (worldStreamer != null) ApplyBiomeMaterial(worldStreamer.ActiveMapId);
        }

        private void OnDisable()
        {
            if (worldStreamer != null && subscribed)
            {
                worldStreamer.OnMapInitialized -= ApplyBiomeMaterial;
                subscribed = false;
            }
        }

        private void ApplyBiomeMaterial(MapId mapId)
        {
            if (peakRenderer == null) return;
            Material m = mapId == MapId.RedCanyon ? canyonMat : (mapId == MapId.PineValley ? pineMat : alpineMat);
            if (m != null) peakRenderer.sharedMaterial = m;
        }

        private void LateUpdate()
        {
            if (playerTransform == null) return;
            Vector3 p = playerTransform.position;
            // Follow horizontally so the colossal peaks always encircle the horizon cleanly
            transform.position = new Vector3(p.x, p.y - 220f, p.z);
        }
    }
}
