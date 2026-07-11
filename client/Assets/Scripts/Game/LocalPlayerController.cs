using Eteon.Client.UI;
using Eteon.Shared;
using Eteon.Shared.Protocol;
using UnityEngine;

namespace Eteon.Client.Game
{
    /// <summary>
    /// Управление локальным игроком: джойстик на мобильных, WASD в
    /// редакторе. Движение — относительно направления камеры.
    /// </summary>
    public sealed class LocalPlayerController : MonoBehaviour
    {
        public const float WalkSpeed = 3.2f;
        public const float RunSpeed = 7.5f;
        private const float RotateLerp = 14f;
        private const float Gravity = -22f;

        public VirtualJoystick Joystick;
        public Transform CameraTransform;
        public System.Func<bool> IsInputBlocked;

        public MoveState CurrentMoveState { get; private set; } = MoveState.Idle;
        public float Yaw => transform.eulerAngles.y;

        private CharacterController _controller;
        private float _verticalVelocity;

        private void Awake()
        {
            _controller = gameObject.AddComponent<CharacterController>();
            _controller.height = 1.9f;
            _controller.radius = 0.4f;
            _controller.center = new Vector3(0f, 1f, 0f);
        }

        private void Update()
        {
            var input = ReadInput();
            float magnitude = Mathf.Clamp01(input.magnitude);

            var move = Vector3.zero;
            if (magnitude > 0.05f)
            {
                // Направление ввода в системе координат камеры (по горизонтали).
                var forward = CameraTransform != null ? CameraTransform.forward : Vector3.forward;
                var right = CameraTransform != null ? CameraTransform.right : Vector3.right;
                forward.y = 0f;
                right.y = 0f;
                forward.Normalize();
                right.Normalize();

                var direction = (forward * input.y + right * input.x).normalized;
                bool running = magnitude > 0.7f;
                float speed = running ? RunSpeed : WalkSpeed;
                move = direction * (speed * magnitude);

                var targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, RotateLerp * Time.deltaTime);
                CurrentMoveState = running ? MoveState.Run : MoveState.Walk;
            }
            else
            {
                CurrentMoveState = MoveState.Idle;
            }

            _verticalVelocity = _controller.isGrounded ? -1f : _verticalVelocity + Gravity * Time.deltaTime;
            move.y = _verticalVelocity;
            _controller.Move(move * Time.deltaTime);
        }

        private Vector2 ReadInput()
        {
            if (IsInputBlocked != null && IsInputBlocked())
                return Vector2.zero;

            var joystick = Joystick != null ? Joystick.Value : Vector2.zero;
            if (joystick.sqrMagnitude > 0.001f)
                return joystick;

            // Клавиатура для тестов в редакторе/на ПК.
            var keyboard = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (keyboard.sqrMagnitude > 1f)
                keyboard.Normalize();
            // Shift — бег, без него — шаг (джойстик регулирует это отклонением).
            if (keyboard.sqrMagnitude > 0.001f && !Input.GetKey(KeyCode.LeftShift))
                keyboard *= 0.6f;
            return keyboard;
        }

        public Vec3 SharedPosition => new Vec3(transform.position.x, transform.position.y, transform.position.z);
    }
}
