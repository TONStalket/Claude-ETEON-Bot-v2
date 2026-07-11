using System;
using UnityEngine;
using UnityEngine.UI;

namespace Eteon.Client.UI
{
    /// <summary>
    /// Экран входа: адрес сервера, имя, пароль, кнопки «Войти» и
    /// «Регистрация», строка статуса. Собирается кодом на канвасе.
    /// </summary>
    public sealed class LoginScreen
    {
        public event Action<string, int, string, string> OnLoginClicked;
        public event Action<string, int, string, string> OnRegisterClicked;

        private readonly GameObject _root;
        private readonly InputField _hostField;
        private readonly InputField _usernameField;
        private readonly InputField _passwordField;
        private readonly Text _statusText;
        private readonly Button _loginButton;
        private readonly Button _registerButton;

        public LoginScreen(Transform canvas)
        {
            var backdrop = UiBuilder.CreatePanel(canvas, "LoginBackdrop", new Color(0.03f, 0.04f, 0.06f, 1f));
            UiBuilder.Stretch(backdrop);
            _root = backdrop.gameObject;

            var panel = UiBuilder.CreatePanel(backdrop, "LoginPanel", UiBuilder.PanelColor);
            UiBuilder.Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 720f));

            var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(48, 48, 40, 40);
            layout.spacing = 22f;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var title = UiBuilder.CreateText(panel, "ETEON RP", 56, UiBuilder.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            SetHeight(title.rectTransform, 80f);

            var subtitle = UiBuilder.CreateText(panel, "Открытый мир. Твоя история.", 26, UiBuilder.MutedTextColor, TextAnchor.MiddleCenter);
            SetHeight(subtitle.rectTransform, 40f);

            _hostField = UiBuilder.CreateInputField(panel, "Адрес сервера (127.0.0.1:7777)");
            _hostField.text = "127.0.0.1:7777";
            SetHeight((RectTransform)_hostField.transform, 76f);

            _usernameField = UiBuilder.CreateInputField(panel, "Имя персонажа");
            SetHeight((RectTransform)_usernameField.transform, 76f);

            _passwordField = UiBuilder.CreateInputField(panel, "Пароль", password: true);
            SetHeight((RectTransform)_passwordField.transform, 76f);

            _loginButton = UiBuilder.CreateButton(panel, "ВОЙТИ", UiBuilder.AccentColor,
                () => OnLoginClicked?.Invoke(Host, Port, _usernameField.text, _passwordField.text));
            SetHeight((RectTransform)_loginButton.transform, 86f);

            _registerButton = UiBuilder.CreateButton(panel, "РЕГИСТРАЦИЯ", new Color(1f, 1f, 1f, 0.10f),
                () => OnRegisterClicked?.Invoke(Host, Port, _usernameField.text, _passwordField.text));
            SetHeight((RectTransform)_registerButton.transform, 86f);

            _statusText = UiBuilder.CreateText(panel, "", 24, UiBuilder.MutedTextColor, TextAnchor.MiddleCenter);
            SetHeight(_statusText.rectTransform, 60f);
        }

        private string Host
        {
            get
            {
                var raw = _hostField.text.Trim();
                var idx = raw.LastIndexOf(':');
                return idx > 0 ? raw.Substring(0, idx) : raw;
            }
        }

        private int Port
        {
            get
            {
                var raw = _hostField.text.Trim();
                var idx = raw.LastIndexOf(':');
                return idx > 0 && int.TryParse(raw.Substring(idx + 1), out var port)
                    ? port
                    : Eteon.Shared.GameConstants.DefaultPort;
            }
        }

        public void SetStatus(string text, bool isError = false)
        {
            _statusText.text = text;
            _statusText.color = isError ? new Color(1f, 0.45f, 0.45f) : UiBuilder.MutedTextColor;
        }

        public void SetBusy(bool busy)
        {
            _loginButton.interactable = !busy;
            _registerButton.interactable = !busy;
        }

        public void Show() => _root.SetActive(true);
        public void Hide() => _root.SetActive(false);

        private static void SetHeight(RectTransform rect, float height)
        {
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;
        }
    }
}
