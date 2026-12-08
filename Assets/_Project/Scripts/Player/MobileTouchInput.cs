using UnityEngine;
using UnityEngine.InputSystem;

namespace DeathNoteBR.Player
{
    /// <summary>
    /// Unified input provider for Mobile Touch UI (virtual joystick + look pad) and Desktop Editor fallback.
    /// </summary>
    public class MobileTouchInput : MonoBehaviour
    {
        public static MobileTouchInput Instance { get; private set; }

        [Header("Desktop Editor Fallback")]
        [SerializeField] private bool enableDesktopFallback = true;
        [SerializeField] private float mouseSensitivity = 0.15f;

        public Vector2 MoveInput { get; private set; }
        public Vector2 LookDelta { get; private set; }
        public bool CrouchToggled { get; private set; }
        public bool FirePressed { get; private set; }

        private Vector2 _touchMove;
        private Vector2 _touchLook;
        private bool _touchFire;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void SetTouchMove(Vector2 move) => _touchMove = Vector2.ClampMagnitude(move, 1f);
        public void AddTouchLook(Vector2 delta) => _touchLook += delta;
        public void SetTouchFire(bool isFiring) => _touchFire = isFiring;
        public void ToggleCrouch() => CrouchToggled = !CrouchToggled;

        private void Update()
        {
            Vector2 move = _touchMove;
            Vector2 look = _touchLook;
            bool fire = _touchFire;

            if (enableDesktopFallback)
            {
                Keyboard kb = Keyboard.current;
                Mouse mouse = Mouse.current;

                if (kb != null)
                {
                    float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                    float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                    Vector2 kbMove = Vector2.ClampMagnitude(new Vector2(x, y), 1f);
                    if (kbMove.sqrMagnitude > 0.01f) move = kbMove;

                    if (kb.cKey.wasPressedThisFrame)
                    {
                        CrouchToggled = !CrouchToggled;
                    }

                    if (kb.escapeKey.wasPressedThisFrame)
                    {
                        Cursor.lockState = CursorLockMode.None;
                        Cursor.visible = true;
                    }
                }

                if (mouse != null)
                {
                    if (Cursor.lockState == CursorLockMode.Locked || mouse.rightButton.isPressed)
                    {
                        look += mouse.delta.ReadValue() * mouseSensitivity;
                    }
                    if (mouse.leftButton.isPressed && Cursor.lockState == CursorLockMode.Locked)
                    {
                        fire = true;
                    }
                }
            }

            MoveInput = move;
            LookDelta = look;
            FirePressed = fire;

            // Consume per-frame touch look delta
            _touchLook = Vector2.zero;
        }
    }
}
