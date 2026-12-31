using RidersMobile.Player;
using UnityEngine;

namespace RidersMobile.World
{
    public class OutOfBoundsZone : MonoBehaviour
    {
        [SerializeField] private string wipeoutReason = "OUT OF BOUNDS";

        private void OnTriggerEnter(Collider other)
        {
            TrickSystem trickSystem = other.GetComponentInParent<TrickSystem>();
            if (trickSystem != null)
            {
                trickSystem.TriggerWipeout(wipeoutReason);
            }
        }
    }
}
