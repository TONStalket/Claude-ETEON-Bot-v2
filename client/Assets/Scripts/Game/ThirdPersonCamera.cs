using UnityEngine;

namespace Eteon.Client.Game
{
    /// <summary>
    /// Камера третьего лица: следует за целью, вращается перетаскиванием
    /// по правой половине экрана (тач) или правой кнопкой мыши.
    /// </summary>
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        public Transform Target;
        public float Distance = 6.5f;
        public float Height = 2.4f;
        public float Sensitivity = 0.25f;

        private float _yaw;
        private float _pitch = 18f;
        private Vector2 _lastPointer;
        private bool _dragging;

        private void LateUpdate()
        {
            if (Target == null) return;

            ReadRotationInput();

            var rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            var focus = Target.position + Vector3.up * Height * 0.6f;
            transform.position = focus + rotation * new Vector3(0f, Height * 0.4f, -Distance);
            transform.LookAt(focus);
        }

        private void ReadRotationInput()
        {
            // Тач: правая половина экрана.
            if (Input.touchCount > 0)
            {
                foreach (var touch in Input.touches)
                {
                    if (touch.position.x < Screen.width * 0.5f) continue;
                    if (touch.phase == TouchPhase.Moved)
                        Apply(touch.deltaPosition);
                    return;
                }
                return;
            }

            // Мышь: правая кнопка.
            if (Input.GetMouseButtonDown(1))
            {
                _dragging = true;
                _lastPointer = Input.mousePosition;
            }
            else if (Input.GetMouseButtonUp(1))
            {
                _dragging = false;
            }
            else if (_dragging)
            {
                Vector2 current = Input.mousePosition;
                Apply(current - _lastPointer);
                _lastPointer = current;
            }
        }

        private void Apply(Vector2 delta)
        {
            _yaw += delta.x * Sensitivity;
            _pitch = Mathf.Clamp(_pitch - delta.y * Sensitivity, -10f, 65f);
        }
    }
}
