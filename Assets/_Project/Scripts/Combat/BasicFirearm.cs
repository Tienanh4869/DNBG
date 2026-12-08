using DeathNoteBR.Core;
using DeathNoteBR.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeathNoteBR.Combat
{
    /// <summary>
    /// Phase 1 MVP server-authoritative hitscan firearm for Team Human.
    /// </summary>
    [RequireComponent(typeof(PlayerNetworkState))]
    public class BasicFirearm : NetworkBehaviour
    {
        [Header("Weapon Stats")]
        [SerializeField] private float damage = 34f;
        [SerializeField] private float fireCooldown = 0.35f;
        [SerializeField] private float maxRange = 65f;
        [SerializeField] private LayerMask hitMask = ~0;

        [Header("References")]
        [SerializeField] private Transform muzzleOrigin;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip gunshotClip;

        private PlayerNetworkState _state;
        private float _nextFireTime;

        private void Awake()
        {
            _state = GetComponent<PlayerNetworkState>();
        }

        private void Update()
        {
            if (!IsOwner || !IsSpawned || _state.IsBot.Value) return;
            if (!_state.IsAlive.Value || _state.LocalRole != PlayerRole.Human) return;
            if (MatchManager.Instance == null || MatchManager.Instance.CurrentPhase.Value != MatchPhase.Playing) return;

            if (MobileTouchInput.Instance != null && MobileTouchInput.Instance.FirePressed && Time.time >= _nextFireTime)
            {
                _nextFireTime = Time.time + fireCooldown;
                Transform aim = Camera.main != null ? Camera.main.transform : (muzzleOrigin != null ? muzzleOrigin : transform);
                FireServerRpc(aim.position, aim.forward);
            }
        }

        [ServerRpc]
        private void FireServerRpc(Vector3 origin, Vector3 direction)
        {
            TryFireServer(origin, direction);
        }

        public bool TryFireServer(Vector3 origin, Vector3 direction)
        {
            if (!IsServer || !_state.IsAlive.Value) return false;
            if (_state.ServerRole != PlayerRole.Human) return false;
            if (MatchManager.Instance == null || MatchManager.Instance.CurrentPhase.Value != MatchPhase.Playing) return false;

            if (Time.time < _nextFireTime - 0.05f) return false;
            _nextFireTime = Time.time + fireCooldown;

            Vector3 dir = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;
            if (Physics.Raycast(origin, dir, out RaycastHit hit, maxRange, hitMask, QueryTriggerInteraction.Ignore))
            {
                PlayerNetworkState target = hit.collider.GetComponentInParent<PlayerNetworkState>();
                if (target != null && target != _state)
                {
                    target.TakeDamageServer(damage, OwnerClientId);
                }
            }

            PlayFireEffectsClientRpc();
            return true;
        }

        [ClientRpc]
        private void PlayFireEffectsClientRpc()
        {
            if (audioSource != null && gunshotClip != null)
            {
                audioSource.PlayOneShot(gunshotClip);
            }
        }
    }
}
