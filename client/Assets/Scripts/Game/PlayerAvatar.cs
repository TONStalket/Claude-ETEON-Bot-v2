using UnityEngine;

namespace Eteon.Client.Game
{
    /// <summary>
    /// Фабрика временной модели персонажа: капсула + табличка с именем.
    /// Позже заменяется на полноценную модель с анимациями — интерфейс
    /// (корневой Transform) не изменится.
    /// </summary>
    public static class PlayerAvatar
    {
        public static GameObject Create(string username, Color bodyColor)
        {
            var root = new GameObject($"Player_{username}");

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            Object.Destroy(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().material.color = bodyColor;

            // Нос-указатель, чтобы было видно направление взгляда.
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "Nose";
            nose.transform.SetParent(root.transform, false);
            nose.transform.localPosition = new Vector3(0f, 1.55f, 0.45f);
            nose.transform.localScale = new Vector3(0.2f, 0.15f, 0.35f);
            Object.Destroy(nose.GetComponent<Collider>());
            nose.GetComponent<Renderer>().material.color = bodyColor * 0.7f;

            var labelGo = new GameObject("NameLabel");
            labelGo.transform.SetParent(root.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 2.35f, 0f);

            var label = labelGo.AddComponent<TextMesh>();
            label.text = username;
            label.fontSize = 48;
            label.characterSize = 0.045f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = Color.white;

            labelGo.AddComponent<FaceCamera>();
            return root;
        }
    }

    /// <summary>Разворачивает табличку с именем к камере.</summary>
    public sealed class FaceCamera : MonoBehaviour
    {
        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null)
                transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
        }
    }
}
