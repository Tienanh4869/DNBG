using DeathNoteBR.Player;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DeathNoteBR.UI
{
    /// <summary>
    /// Virtual thumbstick that drives MobileTouchInput.SetTouchMove.
    /// </summary>
    public class MobileJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private RectTransform knob;
        [SerializeField] private float maxRadius = 60f;

        private RectTransform _bg;

        private void Awake()
        {
            _bg = GetComponent<RectTransform>();
        }

        public void OnPointerDown(PointerEventData eventData) => OnDrag(eventData);

        public void OnDrag(PointerEventData eventData)
        {
            if (_bg == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_bg, eventData.position, eventData.pressEventCamera, out Vector2 localPos))
                return;

            Vector2 clamped = Vector2.ClampMagnitude(localPos, maxRadius);
            if (knob != null) knob.anchoredPosition = clamped;

            Vector2 normalized = clamped / Mathf.Max(1f, maxRadius);
            MobileTouchInput.Instance?.SetTouchMove(normalized);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            MobileTouchInput.Instance?.SetTouchMove(Vector2.zero);
        }

        private void OnDisable()
        {
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            MobileTouchInput.Instance?.SetTouchMove(Vector2.zero);
        }
    }

    /// <summary>
    /// Hold-to-fire button that drives MobileTouchInput.SetTouchFire.
    /// </summary>
    public class MobileFireButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public void OnPointerDown(PointerEventData eventData) => MobileTouchInput.Instance?.SetTouchFire(true);
        public void OnPointerUp(PointerEventData eventData) => MobileTouchInput.Instance?.SetTouchFire(false);
        private void OnDisable() => MobileTouchInput.Instance?.SetTouchFire(false);
    }

    /// <summary>
    /// Touch-drag look area for aiming camera pitch/yaw on mobile or mouse.
    /// </summary>
    public class MobileLookPad : MonoBehaviour, IDragHandler
    {
        [SerializeField] private float sensitivity = 0.25f;

        private void Awake()
        {
            // Only intercept pointer drags on touch devices so Desktop mouse-lock works anywhere on screen
            var img = GetComponent<UnityEngine.UI.Image>();
            if (img != null)
            {
                img.raycastTarget = Application.isMobilePlatform || UnityEngine.InputSystem.Touchscreen.current != null;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            MobileTouchInput.Instance?.AddTouchLook(eventData.delta * sensitivity);
        }
    }
}
