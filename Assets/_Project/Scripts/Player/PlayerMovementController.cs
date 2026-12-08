using Unity.Netcode;
using UnityEngine;

namespace DeathNoteBR.Player
{
    /// <summary>
    /// Owner-driven CharacterController movement and camera pitch/yaw with Notebook movement lock.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerNetworkState))]
    public class PlayerMovementController : NetworkBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float walkSpeed = 5.5f;
        [SerializeField] private float crouchSpeed = 3.0f;
        [SerializeField] private float gravity = -20f;
        [SerializeField] private float standHeight = 1.8f;
        [SerializeField] private float crouchHeight = 1.1f;

        [Header("Camera")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private float minPitch = -70f;
        [SerializeField] private float maxPitch = 75f;

        private CharacterController _controller;
        private PlayerNetworkState _state;
        private float _verticalVelocity;
        private float _pitch;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _state = GetComponent<PlayerNetworkState>();
        }

        public override void OnNetworkSpawn()
        {
            _state.IsBot.OnValueChanged += HandleIsBotChanged;
            UpdateCameraState(_state.IsBot.Value);
        }

        public override void OnNetworkDespawn()
        {
            _state.IsBot.OnValueChanged -= HandleIsBotChanged;
        }

        private void HandleIsBotChanged(bool previous, bool next) => UpdateCameraState(next);

        private void UpdateCameraState(bool isBot)
        {
            bool isLocalHuman = IsOwner && IsLocalPlayer && !isBot;
            if (cameraPivot != null)
            {
                Camera cam = cameraPivot.GetComponentInChildren<Camera>(true);
                if (cam != null)
                {
                    if (isLocalHuman)
                    {
                        // Disable only the static scene Lobby/MainCamera, never another player's camera
                        foreach (Camera existing in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                        {
                            if (existing != cam && existing.CompareTag("MainCamera") && existing.GetComponentInParent<PlayerNetworkState>() == null)
                            {
                                existing.gameObject.SetActive(false);
                            }
                        }
                    }
                    cam.gameObject.SetActive(isLocalHuman);
                }

                AudioListener listener = cameraPivot.GetComponentInChildren<AudioListener>(true);
                if (listener != null) listener.enabled = isLocalHuman;
            }
        }

        private void Update()
        {
            if (!IsOwner || !IsSpawned || _state.IsBot.Value) return;

            bool canAct = _state.IsAlive.Value && !_state.IsWritingInNotebook.Value;
            MobileTouchInput input = MobileTouchInput.Instance;

            if (canAct && input != null)
            {
                HandleLook(input.LookDelta);
                HandleCrouch(input.CrouchToggled);
                HandleMove(input.MoveInput);
            }
            else
            {
                // Still apply gravity when movement is locked
                HandleMove(Vector2.zero);
            }
        }

        private void HandleLook(Vector2 lookDelta)
        {
            transform.Rotate(Vector3.up, lookDelta.x);
            _pitch = Mathf.Clamp(_pitch - lookDelta.y, minPitch, maxPitch);

            if (cameraPivot != null)
            {
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void HandleCrouch(bool crouch)
        {
            if (_state.IsCrouching.Value != crouch)
            {
                _state.IsCrouching.Value = crouch;
            }

            float targetHeight = crouch ? crouchHeight : standHeight;
            if (!Mathf.Approximately(_controller.height, targetHeight))
            {
                _controller.height = targetHeight;
                // Keep feet aligned at y = -0.9m (standHeight * 0.5f) so crouching never sinks the rig
                _controller.center = new Vector3(0f, (targetHeight - standHeight) * 0.5f, 0f);
            }

            if (cameraPivot != null)
            {
                Vector3 pivotPos = cameraPivot.localPosition;
                pivotPos.y = Mathf.Lerp(pivotPos.y, crouch ? 0.25f : 0.65f, Time.deltaTime * 12f);
                cameraPivot.localPosition = pivotPos;
            }
        }

        private void HandleMove(Vector2 moveInput)
        {
            float speed = _state.IsCrouching.Value ? crouchSpeed : walkSpeed;
            Vector3 moveDir = (transform.right * moveInput.x + transform.forward * moveInput.y) * speed;

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }
            _verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = moveDir + Vector3.up * _verticalVelocity;
            _controller.Move(velocity * Time.deltaTime);
        }
    }
}
