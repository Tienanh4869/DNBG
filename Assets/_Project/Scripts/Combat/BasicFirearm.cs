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
        private float _hitmarkerTimer;
        private LineRenderer _tracerLine;
        private Material _tracerMat;
        private Material _flashMat;
        private Material _hitPlayerMat;
        private Material _hitWallMat;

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
            if (_hitmarkerTimer > 0f) _hitmarkerTimer -= Time.deltaTime;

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
            bool didHitSurface = false;
            bool didHitPlayer = false;

            if (Physics.Raycast(origin, dir, out RaycastHit hit, maxRange, hitMask, QueryTriggerInteraction.Ignore))
            {
                hitPoint = hit.point;
                didHitSurface = true;
                PlayerNetworkState target = hit.collider.GetComponentInParent<PlayerNetworkState>();
                if (target != null && target != _state)
                {
                    didHitPlayer = true;
                    target.TakeDamageServer(damage, OwnerClientId);
                    // False Accusation Penalty: shooting an innocent Human damages the shooter
                    if (target.ServerRole == PlayerRole.Human && falseAccusationDamage > 0f && !_state.IsBot.Value)
                    {
                        _state.TakeDamageServer(falseAccusationDamage, OwnerClientId);
                    }
                }
            }

            PlayFireEffectsClientRpc(hitPoint, didHitSurface, didHitPlayer);
            return true;
        }

        [ClientRpc]
        private void PlayFireEffectsClientRpc(Vector3 hitPoint, bool didHitSurface, bool didHitPlayer)
        {
            bool isLocal = IsOwner && IsLocalPlayer && !_state.IsBot.Value;
            if (audioSource != null && gunshotClip != null)
            {
                audioSource.spatialBlend = isLocal ? 0f : 1f;
                audioSource.PlayOneShot(gunshotClip, isLocal ? 0.9f : 0.7f);
            }
            if (isLocal)
            {
                _recoilOffset = 0.12f;
                _recoilPitch = -14f;
                if (didHitPlayer) _hitmarkerTimer = 0.18f;
            }
            StartCoroutine(ShowFireVfxRoutine(hitPoint, isLocal, didHitSurface, didHitPlayer));
        }

        private Material CreateUnlitColorMat(Color c)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(unlit);
            mat.SetColor("_BaseColor", c);
            mat.color = c;
            return mat;
        }

        private IEnumerator ShowFireVfxRoutine(Vector3 hitPoint, bool isLocal, bool didHitSurface, bool didHitPlayer)
        {
            if (_tracerMat == null) _tracerMat = CreateUnlitColorMat(new Color(1f, 0.92f, 0.35f, 1f));
            if (_flashMat == null) _flashMat = CreateUnlitColorMat(new Color(1f, 0.75f, 0.2f, 1f));
            if (_hitPlayerMat == null) _hitPlayerMat = CreateUnlitColorMat(new Color(1f, 0.15f, 0.15f, 1f));
            if (_hitWallMat == null) _hitWallMat = CreateUnlitColorMat(new Color(1f, 0.65f, 0.15f, 1f));

            if (_tracerLine == null)
            {
                var tracerGo = new GameObject("BulletTracer");
                tracerGo.transform.SetParent(transform, false);
                _tracerLine = tracerGo.AddComponent<LineRenderer>();
                _tracerLine.useWorldSpace = true;
                _tracerLine.startWidth = 0.055f;
                _tracerLine.endWidth = 0.02f;
                _tracerLine.positionCount = 2;
                _tracerLine.sharedMaterial = _tracerMat;
            }

            Vector3 start = muzzleOrigin != null ? muzzleOrigin.position : transform.position + Vector3.up * 0.6f;
            if (isLocal && Camera.main != null)
            {
                start = Camera.main.transform.TransformPoint(new Vector3(0.27f, -0.18f, 0.68f));
            }

            _tracerLine.SetPosition(0, start);
            _tracerLine.SetPosition(1, hitPoint);
            _tracerLine.enabled = true;

            // Muzzle flash sphere
            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "MuzzleFlash";
            Destroy(flash.GetComponent<Collider>());
            flash.transform.position = start;
            flash.transform.localScale = Vector3.one * 0.14f;
            flash.GetComponent<Renderer>().sharedMaterial = _flashMat;

            // Hit impact burst
            GameObject impact = null;
            if (didHitSurface)
            {
                impact = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                impact.name = "BulletImpact";
                Destroy(impact.GetComponent<Collider>());
                impact.transform.position = hitPoint;
                impact.transform.localScale = Vector3.one * (didHitPlayer ? 0.36f : 0.22f);
                impact.GetComponent<Renderer>().sharedMaterial = didHitPlayer ? _hitPlayerMat : _hitWallMat;
            }

            yield return new WaitForSeconds(0.06f);
            if (flash != null) Destroy(flash);

            yield return new WaitForSeconds(0.05f);
            if (_tracerLine != null) _tracerLine.enabled = false;

            if (impact != null)
            {
                yield return new WaitForSeconds(0.08f);
                if (impact != null) Destroy(impact);
            }
        }

        private void OnGUI()
        {
            if (_hitmarkerTimer <= 0f || !IsOwner || !IsLocalPlayer || _state.IsBot.Value) return;
            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;
            Color prev = GUI.color;
            GUI.color = new Color(1f, 0.2f, 0.2f, Mathf.Clamp01(_hitmarkerTimer * 6f));
            GUI.Box(new Rect(cx - 14f, cy - 14f, 10f, 3f), GUIContent.none);
            GUI.Box(new Rect(cx + 4f, cy - 14f, 10f, 3f), GUIContent.none);
            GUI.Box(new Rect(cx - 14f, cy + 11f, 10f, 3f), GUIContent.none);
            GUI.Box(new Rect(cx + 4f, cy + 11f, 10f, 3f), GUIContent.none);
            GUI.color = prev;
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
