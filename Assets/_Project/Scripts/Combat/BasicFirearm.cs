using System.Collections;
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
        private Quaternion _viewmodelBaseRot;
        private float _recoilOffset;
        private float _recoilPitch;
        private LineRenderer _tracerLine;

        private void Awake()
        {
            _state = GetComponent<PlayerNetworkState>();
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            if (viewmodelTransform == null)
            {
                viewmodelTransform = transform.Find("CameraPivot/PlayerCamera/PistolViewmodel");
            }
            if (viewmodelTransform != null)
            {
                _viewmodelBasePos = viewmodelTransform.localPosition;
                _viewmodelBaseRot = viewmodelTransform.localRotation;
            }
            if (gunshotClip == null)
            {
                gunshotClip = CreateRuntimeGunshotClip();
            }
        }

        private void Update()
        {
            if (viewmodelTransform != null && (_recoilOffset > 0.0001f || Mathf.Abs(_recoilPitch) > 0.05f))
            {
                _recoilOffset = Mathf.Lerp(_recoilOffset, 0f, Time.deltaTime * 14f);
                _recoilPitch = Mathf.Lerp(_recoilPitch, 0f, Time.deltaTime * 14f);
                viewmodelTransform.localPosition = _viewmodelBasePos + new Vector3(0f, _recoilOffset * 0.35f, -_recoilOffset);
                viewmodelTransform.localRotation = _viewmodelBaseRot * Quaternion.Euler(_recoilPitch, 0f, 0f);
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
            Vector3 hitPoint = origin + dir * maxRange;
            if (Physics.Raycast(origin, dir, out RaycastHit hit, maxRange, hitMask, QueryTriggerInteraction.Ignore))
            {
                hitPoint = hit.point;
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

            PlayFireEffectsClientRpc(hitPoint);
            return true;
        }

        [ClientRpc]
        private void PlayFireEffectsClientRpc(Vector3 hitPoint)
        {
            if (audioSource != null && gunshotClip != null)
            {
                bool isLocal = IsOwner && IsLocalPlayer && !_state.IsBot.Value;
                audioSource.spatialBlend = isLocal ? 0f : 1f;
                audioSource.PlayOneShot(gunshotClip, isLocal ? 0.9f : 0.7f);
            }
            if (IsOwner && IsLocalPlayer && !_state.IsBot.Value)
            {
                _recoilOffset = 0.12f;
                _recoilPitch = -14f;
            }
            StartCoroutine(ShowTracerRoutine(hitPoint));
        }

        private IEnumerator ShowTracerRoutine(Vector3 hitPoint)
        {
            if (_tracerLine == null)
            {
                var tracerGo = new GameObject("BulletTracer");
                tracerGo.transform.SetParent(transform, false);
                _tracerLine = tracerGo.AddComponent<LineRenderer>();
                _tracerLine.startWidth = 0.025f;
                _tracerLine.endWidth = 0.01f;
                _tracerLine.positionCount = 2;
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                _tracerLine.material = new Material(unlit) { color = new Color(1f, 0.9f, 0.4f, 0.9f) };
            }

            Vector3 start = muzzleOrigin != null ? muzzleOrigin.position : transform.position + Vector3.up * 0.6f;
            _tracerLine.SetPosition(0, start);
            _tracerLine.SetPosition(1, hitPoint);
            _tracerLine.enabled = true;
            yield return new WaitForSeconds(0.05f);
            if (_tracerLine != null) _tracerLine.enabled = false;
        }

        private static AudioClip CreateRuntimeGunshotClip()
        {
            const int sr = 22050;
            int len = (int)(sr * 0.18f);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 28f);
                float thump = Mathf.Sin(2f * Mathf.PI * 130f * t * Mathf.Exp(-t * 10f)) * Mathf.Exp(-t * 18f);
                float noise = (Random.value * 2f - 1f) * env;
                data[i] = Mathf.Clamp(noise * 0.7f + thump * 0.6f, -1f, 1f);
            }
            var clip = AudioClip.Create("RuntimeGunshot", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
