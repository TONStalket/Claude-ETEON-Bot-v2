using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Eteon.Client.UI
{
    /// <summary>
    /// Экранный джойстик для мобильных устройств: полупрозрачное основание,
    /// подвижная ручка, нормализованный вывод в <see cref="Value"/>.
    /// В редакторе параллельно работает WASD (см. LocalPlayerController).
    /// </summary>
    public sealed class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public Vector2 Value { get; private set; }

        private RectTransform _base;
        private RectTransform _knob;
        private float _radius;

        public static VirtualJoystick Create(Transform uiParent, float size = 260f)
        {
            var baseGo = new GameObject("Joystick", typeof(RectTransform), typeof(Image), typeof(VirtualJoystick));
            var baseRect = baseGo.GetComponent<RectTransform>();
            baseRect.SetParent(uiParent, false);
            baseRect.anchorMin = new Vector2(0f, 0f);
            baseRect.anchorMax = new Vector2(0f, 0f);
            baseRect.pivot = new Vector2(0.5f, 0.5f);
            baseRect.anchoredPosition = new Vector2(60f + size / 2f, 60f + size / 2f);
            baseRect.sizeDelta = new Vector2(size, size);

            var baseImage = baseGo.GetComponent<Image>();
            baseImage.color = new Color(1f, 1f, 1f, 0.08f);

            var knobGo = new GameObject("Knob", typeof(RectTransform), typeof(Image));
            var knobRect = knobGo.GetComponent<RectTransform>();
            knobRect.SetParent(baseRect, false);
            knobRect.sizeDelta = new Vector2(size * 0.42f, size * 0.42f);
            knobGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.35f);

            var joystick = baseGo.GetComponent<VirtualJoystick>();
            joystick._base = baseRect;
            joystick._knob = knobRect;
            joystick._radius = size / 2f;
            return joystick;
        }

        public void OnPointerDown(PointerEventData eventData) => OnDrag(eventData);

        public void OnDrag(PointerEventData eventData)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _base, eventData.position, eventData.pressEventCamera, out var local);

            var clamped = Vector2.ClampMagnitude(local, _radius);
            _knob.anchoredPosition = clamped;
            Value = clamped / _radius;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _knob.anchoredPosition = Vector2.zero;
            Value = Vector2.zero;
        }
    }
}
