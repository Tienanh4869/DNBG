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
        private static readonly System.Collections.Generic.Dictionary<ulong, int> CoverCounts = new();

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
                CoverCounts.TryGetValue(state.NetworkObjectId, out int count);
                CoverCounts[state.NetworkObjectId] = count + 1;
                state.IsHiddenInCover.Value = true;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;
            PlayerNetworkState state = other.GetComponentInParent<PlayerNetworkState>();
            if (state != null)
            {
                CoverCounts.TryGetValue(state.NetworkObjectId, out int count);
                count = Mathf.Max(0, count - 1);
                CoverCounts[state.NetworkObjectId] = count;
                state.IsHiddenInCover.Value = count > 0;
            }
        }
    }
}
