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

        [Header("Scope / ADS")]
        [SerializeField] private float hipFov = 60f;
        [SerializeField] private float scopeFov = 18f;
        [SerializeField] private float aimSpeed = 14f;
        [SerializeField] private Vector3 adsViewmodelOffset = new(0f, -0.075f, 0.34f);

        private PlayerNetworkState _state;
        private float _clientNextFireTime;
        private float _serverNextFireTime;
        private Vector3 _viewmodelBasePos;
        private Quaternion _viewmodelBaseRot;
        private float _recoilOffset;
        private float _recoilPitch;
        private float _hitmarkerTimer;
        private float _aimBlend;
        private LineRenderer _tracerLine;
        private Material _tracerMat;
        private Material _flashMat;
        private Material _hitPlayerMat;
        private Material _hitWallMat;
        private Material _bulletHoleMat;
        private Texture2D _sniperMaskTex;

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

            bool isLocalHuman = IsOwner && IsLocalPlayer && IsSpawned && !_state.IsBot.Value;
            bool canAim = isLocalHuman && _state.IsAlive.Value && _state.LocalRole == PlayerRole.Human
                          && !_state.IsWritingInNotebook.Value
                          && MatchManager.Instance != null && MatchManager.Instance.CurrentPhase.Value == MatchPhase.Playing;
            bool isAiming = canAim && MobileTouchInput.Instance != null && MobileTouchInput.Instance.AimPressed;
            _aimBlend = Mathf.Lerp(_aimBlend, isAiming ? 1f : 0f, Time.deltaTime * aimSpeed);

            if (isLocalHuman && Camera.main != null)
            {
                Camera.main.fieldOfView = Mathf.Lerp(hipFov, scopeFov, _aimBlend);
            }

            if (_recoilOffset > 0.0001f || Mathf.Abs(_recoilPitch) > 0.05f)
            {
                _recoilOffset = Mathf.Lerp(_recoilOffset, 0f, Time.deltaTime * 14f);
                _recoilPitch = Mathf.Lerp(_recoilPitch, 0f, Time.deltaTime * 14f);
            }

            if (viewmodelTransform != null)
            {
                // Hide gun viewmodel when zoomed into sniper scope
                bool shouldShowGun = canAim && _aimBlend < 0.65f;
                if (viewmodelTransform.gameObject.activeSelf != shouldShowGun && isLocalHuman && _state.IsAlive.Value && _state.LocalRole == PlayerRole.Human && !_state.IsWritingInNotebook.Value)
                {
                    viewmodelTransform.gameObject.SetActive(shouldShowGun);
                }

                Vector3 basePos = Vector3.Lerp(_viewmodelBasePos, adsViewmodelOffset, _aimBlend);
                Quaternion baseRot = Quaternion.Slerp(_viewmodelBaseRot, Quaternion.identity, _aimBlend);
                viewmodelTransform.localPosition = basePos + new Vector3(0f, _recoilOffset * 0.35f, -_recoilOffset);
                viewmodelTransform.localRotation = baseRot * Quaternion.Euler(_recoilPitch, 0f, 0f);
            }

            if (!canAim) return;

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
            Vector3 hitNormal = -dir;
            bool didHitSurface = false;
            bool didHitPlayer = false;

            if (Physics.Raycast(origin, dir, out RaycastHit hit, maxRange, hitMask, QueryTriggerInteraction.Ignore))
            {
                hitPoint = hit.point;
                hitNormal = hit.normal;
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

            PlayFireEffectsClientRpc(hitPoint, hitNormal, didHitSurface, didHitPlayer);
            return true;
        }

        [ClientRpc]
        private void PlayFireEffectsClientRpc(Vector3 hitPoint, Vector3 hitNormal, bool didHitSurface, bool didHitPlayer)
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
            StartCoroutine(ShowFireVfxRoutine(hitPoint, hitNormal, isLocal, didHitSurface, didHitPlayer));
        }

        private Material CreateUnlitColorMat(Color c)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(unlit);
            mat.SetColor("_BaseColor", c);
            mat.color = c;
            return mat;
        }

        private IEnumerator ShowFireVfxRoutine(Vector3 hitPoint, Vector3 hitNormal, bool isLocal, bool didHitSurface, bool didHitPlayer)
        {
            if (_tracerMat == null) _tracerMat = CreateUnlitColorMat(new Color(1f, 0.92f, 0.35f, 1f));
            if (_flashMat == null) _flashMat = CreateUnlitColorMat(new Color(1f, 0.75f, 0.2f, 1f));
            if (_hitPlayerMat == null) _hitPlayerMat = CreateUnlitColorMat(new Color(1f, 0.15f, 0.15f, 1f));
            if (_hitWallMat == null) _hitWallMat = CreateUnlitColorMat(new Color(1f, 0.65f, 0.15f, 1f));
            if (_bulletHoleMat == null) _bulletHoleMat = CreateUnlitColorMat(new Color(0.08f, 0.08f, 0.09f, 1f));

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

            // Hit impact burst + sparks + wall bullet hole
            GameObject impact = null;
            if (didHitSurface)
            {
                impact = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                impact.name = "BulletImpact";
                Destroy(impact.GetComponent<Collider>());
                impact.transform.position = hitPoint;
                impact.transform.localScale = Vector3.one * (didHitPlayer ? 0.36f : 0.24f);
                impact.GetComponent<Renderer>().sharedMaterial = didHitPlayer ? _hitPlayerMat : _hitWallMat;

                StartCoroutine(SpawnImpactSparksRoutine(hitPoint, hitNormal, didHitPlayer));

                if (!didHitPlayer)
                {
                    StartCoroutine(SpawnBulletHoleRoutine(hitPoint, hitNormal));
                }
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

        private IEnumerator SpawnImpactSparksRoutine(Vector3 hitPoint, Vector3 hitNormal, bool didHitPlayer)
        {
            const int count = 7;
            var sparks = new GameObject[count];
            var velocities = new Vector3[count];
            Material mat = didHitPlayer ? _hitPlayerMat : _hitWallMat;

            for (int i = 0; i < count; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
                s.name = "ImpactSpark";
                Destroy(s.GetComponent<Collider>());
                s.transform.position = hitPoint + hitNormal * 0.04f;
                s.transform.localScale = Vector3.one * (didHitPlayer ? 0.065f : 0.055f);
                s.GetComponent<Renderer>().sharedMaterial = mat;
                sparks[i] = s;
                velocities[i] = (hitNormal * Random.Range(2.2f, 4.5f)) + Random.insideUnitSphere * 2.8f;
            }

            float elapsed = 0f;
            const float duration = 0.32f;
            while (elapsed < duration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float scale = Mathf.Lerp(didHitPlayer ? 0.065f : 0.055f, 0.005f, elapsed / duration);
                for (int i = 0; i < count; i++)
                {
                    if (sparks[i] == null) continue;
                    velocities[i] += Vector3.down * (9.8f * dt);
                    sparks[i].transform.position += velocities[i] * dt;
                    sparks[i].transform.Rotate(360f * dt, 240f * dt, 0f);
                    sparks[i].transform.localScale = Vector3.one * scale;
                }
                yield return null;
            }

            for (int i = 0; i < count; i++)
            {
                if (sparks[i] != null) Destroy(sparks[i]);
            }
        }

        private IEnumerator SpawnBulletHoleRoutine(Vector3 hitPoint, Vector3 hitNormal)
        {
            var hole = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hole.name = "BulletHole";
            Destroy(hole.GetComponent<Collider>());
            hole.transform.position = hitPoint + hitNormal * 0.015f;
            hole.transform.rotation = Quaternion.LookRotation(hitNormal);
            hole.transform.localScale = new Vector3(0.14f, 0.14f, 0.02f);
            hole.GetComponent<Renderer>().sharedMaterial = _bulletHoleMat;

            yield return new WaitForSeconds(4f);
            if (hole != null) Destroy(hole);
        }

        private Texture2D GetSniperMaskTexture()
        {
            if (_sniperMaskTex != null) return _sniperMaskTex;
            const int size = 256;
            _sniperMaskTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;
            float innerR = size * 0.44f;
            float outerR = size * 0.48f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                    float a = Mathf.InverseLerp(innerR, outerR, d);
                    _sniperMaskTex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
                }
            }
            _sniperMaskTex.Apply();
            return _sniperMaskTex;
        }

        private void OnGUI()
        {
            if (!IsOwner || !IsLocalPlayer || _state.IsBot.Value) return;

            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;
            Color prev = GUI.color;

            // Sniper Scope circular mask + mil-dot crosshairs
            if (_aimBlend > 0.65f)
            {
                float alpha = Mathf.InverseLerp(0.65f, 1f, _aimBlend);
                float lensSize = Mathf.Min(Screen.width, Screen.height) * 0.92f;
                float lensX = cx - lensSize * 0.5f;
                float lensY = cy - lensSize * 0.5f;

                // Blackout bars outside the square lens texture
                GUI.color = new Color(0f, 0f, 0f, alpha);
                if (lensX > 0f)
                {
                    GUI.DrawTexture(new Rect(0f, 0f, lensX, Screen.height), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(lensX + lensSize, 0f, Screen.width - (lensX + lensSize), Screen.height), Texture2D.whiteTexture);
                }
                if (lensY > 0f)
                {
                    GUI.DrawTexture(new Rect(0f, 0f, Screen.width, lensY), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(0f, lensY + lensSize, Screen.width, Screen.height - (lensY + lensSize)), Texture2D.whiteTexture);
                }

                // Circular scope vignette
                GUI.DrawTexture(new Rect(lensX, lensY, lensSize, lensSize), GetSniperMaskTexture());

                // Thin black sniper crosshairs + mil-dot ticks
                GUI.color = new Color(0f, 0f, 0f, 0.9f * alpha);
                GUI.DrawTexture(new Rect(lensX, cy - 1f, lensSize, 2f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - 1f, lensY, 2f, lensSize), Texture2D.whiteTexture);
                for (int i = 1; i <= 4; i++)
                {
                    float step = i * (lensSize * 0.06f);
                    GUI.DrawTexture(new Rect(cx + step - 1f, cy - 5f, 2f, 10f), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(cx - step - 1f, cy - 5f, 2f, 10f), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(cx - 5f, cy + step - 1f, 10f, 2f), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(cx - 5f, cy - step - 1f, 10f, 2f), Texture2D.whiteTexture);
                }

                // Glowing red sniper center dot
                GUI.color = new Color(1f, 0.15f, 0.15f, alpha);
                GUI.DrawTexture(new Rect(cx - 3f, cy - 3f, 6f, 6f), Texture2D.whiteTexture);

                // On-screen FIRE & UNSCOPE buttons when cursor is unlocked (Mobile / Editor UI mode)
                if (Cursor.lockState != CursorLockMode.Locked)
                {
                    GUI.color = new Color(0.88f, 0.22f, 0.24f, 0.92f);
                    if (GUI.Button(new Rect(Screen.width - 170f, Screen.height - 170f, 140f, 140f), "FIRE"))
                    {
                        if (Time.time >= _clientNextFireTime)
                        {
                            _clientNextFireTime = Time.time + fireCooldown;
                            Transform aim = Camera.main != null ? Camera.main.transform : (muzzleOrigin != null ? muzzleOrigin : transform);
                            FireServerRpc(aim.position, aim.forward);
                        }
                    }

                    GUI.color = new Color(0.14f, 0.45f, 0.82f, 0.92f);
                    if (GUI.Button(new Rect(Screen.width - 170f, Screen.height - 245f, 140f, 60f), "UNSCOPE"))
                    {
                        MobileTouchInput.Instance?.ToggleAim();
                    }
                }
            }

            if (_hitmarkerTimer > 0f)
            {
                GUI.color = new Color(1f, 0.2f, 0.2f, Mathf.Clamp01(_hitmarkerTimer * 6f));
                GUI.Box(new Rect(cx - 14f, cy - 14f, 10f, 3f), GUIContent.none);
                GUI.Box(new Rect(cx + 4f, cy - 14f, 10f, 3f), GUIContent.none);
                GUI.Box(new Rect(cx - 14f, cy + 11f, 10f, 3f), GUIContent.none);
                GUI.Box(new Rect(cx + 4f, cy + 11f, 10f, 3f), GUIContent.none);
            }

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
