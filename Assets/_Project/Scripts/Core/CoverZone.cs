using DeathNoteBR.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeathNoteBR.Core
{
    /// <summary>
    /// Trigger volume for foliage or smoke cover. When a Human crouches inside,
    /// their Nameplate is hidden from Note User LoS checks.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class CoverZone : MonoBehaviour
    {
        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;
            PlayerNetworkState state = other.GetComponentInParent<PlayerNetworkState>();
            if (state != null)
            {
                state.IsHiddenInCover.Value = true;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;
            PlayerNetworkState state = other.GetComponentInParent<PlayerNetworkState>();
            if (state != null)
            {
                state.IsHiddenInCover.Value = false;
            }
        }
    }
}
