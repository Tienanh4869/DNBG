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
        [SerializeField] private float falseAccusationDamage = 25f;
        [SerializeField] private float fireCooldown = 0.35f;
        [SerializeField] private float maxRange = 65f;
        [SerializeField] private LayerMask hitMask = ~0;

        [Header("References")]
        [SerializeField] private Transform muzzleOrigin;
        [SerializeField] private Transform viewmodelTransform;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip gunshotClip;

        private PlayerNetworkState _state;
        private float _clientNextFireTime;
        private float _serverNextFireTime;
        private Vector3 _viewmodelBasePos;
        private float _recoilOffset;

        private void Awake()
        {
            _state = GetComponent<PlayerNetworkState>();
            if (viewmodelTransform != null) _viewmodelBasePos = viewmodelTransform.localPosition;
        }

        private void Update()
        {
            if (viewmodelTransform != null && _recoilOffset > 0.0001f)
            {
                _recoilOffset = Mathf.Lerp(_recoilOffset, 0f, Time.deltaTime * 16f);
                viewmodelTransform.localPosition = _viewmodelBasePos + new Vector3(0f, _recoilOffset * 0.25f, -_recoilOffset);
            }

            if (!IsOwner || !IsSpawned || _state.IsBot.Value) return;
            if (!_state.IsAlive.Value || _state.LocalRole != PlayerRole.Human) return;
            if (MatchManager.Instance == null || MatchManager.Instance.CurrentPhase.Value != MatchPhase.Playing) return;

            if (MobileTouchInput.Instance != null && MobileTouchInput.Instance.FirePressed && Time.time >= _clientNextFireTime)
            {
                _clientNextFireTime = Time.time + fireCooldown;
                Transform aim = Camera.main != null ? Camera.main.transform : (muzzleOrigin != null ? muzzleOrigin : transform);
                FireServerRpc(aim.position, aim.forward);
            }
        }

        [ServerRpc]
        private void FireServerRpc(Vector3 origin, Vector3 direction)
        {
            // Reject spoofed origins far from the shooter's eye point
            if (_state.EyePoint != null && (origin - _state.EyePoint.position).sqrMagnitude > 6.25f)
            {
                origin = _state.EyePoint.position;
            }
            TryFireServer(origin, direction);
        }

        public bool TryFireServer(Vector3 origin, Vector3 direction)
        {
            if (!IsServer || !_state.IsAlive.Value) return false;
            if (_state.ServerRole != PlayerRole.Human) return false;
            if (MatchManager.Instance == null || MatchManager.Instance.CurrentPhase.Value != MatchPhase.Playing) return false;

            if (Time.time < _serverNextFireTime - 0.05f) return false;
            _serverNextFireTime = Time.time + fireCooldown;

            Vector3 dir = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;
            if (Physics.Raycast(origin, dir, out RaycastHit hit, maxRange, hitMask, QueryTriggerInteraction.Ignore))
            {
                PlayerNetworkState target = hit.collider.GetComponentInParent<PlayerNetworkState>();
                if (target != null && target != _state)
                {
                    target.TakeDamageServer(damage, OwnerClientId);
                    // False Accusation Penalty: shooting an innocent Human damages the shooter
                    if (target.ServerRole == PlayerRole.Human && falseAccusationDamage > 0f && !_state.IsBot.Value)
                    {
                        _state.TakeDamageServer(falseAccusationDamage, OwnerClientId);
                    }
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
            if (IsOwner && !_state.IsBot.Value)
            {
                _recoilOffset = 0.07f;
            }
        }
    }
}
