using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Eteon.Client.UI
{
    /// <summary>
    /// Игровой HUD: баланс, онлайн, пинг, лог чата с полем ввода
    /// и экранный джойстик. Всё создаётся кодом.
    /// </summary>
    public sealed class HudScreen
    {
        public event Action<string> OnChatSubmitted;

        public VirtualJoystick Joystick { get; }

        private readonly GameObject _root;
        private readonly Text _moneyText;
        private readonly Text _onlineText;
        private readonly Text _pingText;
        private readonly Text _chatLogText;
        private readonly InputField _chatInput;
        private readonly Queue<string> _chatLines = new Queue<string>();
        private const int MaxChatLines = 9;

        public HudScreen(Transform canvas)
        {
            var rootRect = UiBuilder.CreatePanel(canvas, "HUD", Color.clear);
            UiBuilder.Stretch(rootRect);
            _root = rootRect.gameObject;

            // --- Верхняя правая плашка: баланс / онлайн / пинг ---
            var statsPanel = UiBuilder.CreatePanel(rootRect, "Stats", UiBuilder.PanelSoftColor);
            UiBuilder.Place(statsPanel, new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(360f, 150f));

            var statsLayout = statsPanel.gameObject.AddComponent<VerticalLayoutGroup>();
            statsLayout.padding = new RectOffset(20, 20, 12, 12);
            statsLayout.spacing = 4f;
            statsLayout.childControlWidth = true;
            statsLayout.childControlHeight = true;
            statsLayout.childForceExpandWidth = true;
            statsLayout.childForceExpandHeight = true;

            _moneyText = UiBuilder.CreateText(statsPanel, "₽ 0", 34, new Color(0.55f, 0.95f, 0.6f), TextAnchor.MiddleRight, FontStyle.Bold);
            _onlineText = UiBuilder.CreateText(statsPanel, "Онлайн: —", 24, UiBuilder.TextColor, TextAnchor.MiddleRight);
            _pingText = UiBuilder.CreateText(statsPanel, "Пинг: —", 24, UiBuilder.MutedTextColor, TextAnchor.MiddleRight);

            // --- Чат слева сверху ---
            var chatPanel = UiBuilder.CreatePanel(rootRect, "Chat", UiBuilder.PanelSoftColor);
            UiBuilder.Place(chatPanel, new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(680f, 320f));

            _chatLogText = UiBuilder.CreateText(chatPanel, "", 24, UiBuilder.TextColor, TextAnchor.LowerLeft);
            _chatLogText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _chatLogText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _chatLogText.rectTransform.offsetMin = new Vector2(16f, 66f);
            _chatLogText.rectTransform.offsetMax = new Vector2(-16f, -10f);

            _chatInput = UiBuilder.CreateInputField(chatPanel, "Сообщение… (Enter — отправить)");
            var inputRect = (RectTransform)_chatInput.transform;
            inputRect.anchorMin = new Vector2(0f, 0f);
            inputRect.anchorMax = new Vector2(1f, 0f);
            inputRect.pivot = new Vector2(0.5f, 0f);
            inputRect.anchoredPosition = new Vector2(0f, 8f);
            inputRect.offsetMin = new Vector2(10f, 8f);
            inputRect.offsetMax = new Vector2(-10f, 58f);
            _chatInput.onEndEdit.AddListener(text =>
            {
                if (!_chatInput.wasCanceled)
                    SubmitChat(text);
            });

            // --- Джойстик слева снизу ---
            Joystick = VirtualJoystick.Create(rootRect);
        }

        private void SubmitChat(string text)
        {
            text = (text ?? "").Trim();
            _chatInput.text = "";
            if (text.Length > 0)
                OnChatSubmitted?.Invoke(text);
        }

        public void AddChatLine(string line)
        {
            _chatLines.Enqueue(line);
            while (_chatLines.Count > MaxChatLines)
                _chatLines.Dequeue();
            _chatLogText.text = string.Join("\n", _chatLines);
        }

        public void SetMoney(int money) => _moneyText.text = $"₽ {money:N0}";
        public void SetOnline(int online) => _onlineText.text = $"Онлайн: {online}";
        public void SetPing(int pingMs) => _pingText.text = $"Пинг: {pingMs} мс";

        public bool IsChatFocused => _chatInput.isFocused;

        public void Show() => _root.SetActive(true);
        public void Hide() => _root.SetActive(false);
    }
}
