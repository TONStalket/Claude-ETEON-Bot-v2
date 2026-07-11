using Eteon.Shared;
using Eteon.Shared.Protocol;
using UnityEngine;

namespace Eteon.Client.Game
{
    /// <summary>
    /// Удалённый игрок: плавная интерполяция к последнему состоянию
    /// из снапшота сервера (позиция + поворот).
    /// </summary>
    public sealed class RemotePlayer : MonoBehaviour
    {
        private const float PositionLerp = 12f;
        private const float RotationLerp = 10f;
        private const float TeleportThreshold = 8f;

        public int PlayerId;
        public string Username;

        private Vector3 _targetPosition;
        private float _targetYaw;

        public void Initialize(int playerId, string username, Vector3 position, float yaw)
        {
            PlayerId = playerId;
            Username = username;
            _targetPosition = position;
            _targetYaw = yaw;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        }

        public void ApplySnapshot(Vec3 position, float yaw, MoveState moveState)
        {
            _targetPosition = new Vector3(position.X, position.Y, position.Z);
            _targetYaw = yaw;
        }

        private void Update()
        {
            // Большой скачок (спавн/телепорт) не интерполируем.
            if (Vector3.Distance(transform.position, _targetPosition) > TeleportThreshold)
                transform.position = _targetPosition;
            else
                transform.position = Vector3.Lerp(transform.position, _targetPosition, PositionLerp * Time.deltaTime);

            var targetRotation = Quaternion.Euler(0f, _targetYaw, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, RotationLerp * Time.deltaTime);
        }
    }
}
