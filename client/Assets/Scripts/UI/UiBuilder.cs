using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Eteon.Client.UI
{
    /// <summary>
    /// Фабрика uGUI-элементов из кода — сцена не требует ручной сборки
    /// в редакторе. Единый стиль: тёмные полупрозрачные панели, акцентный
    /// цвет, крупные элементы под палец.
    /// </summary>
    public static class UiBuilder
    {
        public static readonly Color PanelColor = new Color(0.07f, 0.08f, 0.11f, 0.92f);
        public static readonly Color PanelSoftColor = new Color(0.07f, 0.08f, 0.11f, 0.55f);
        public static readonly Color AccentColor = new Color(0.28f, 0.62f, 1f, 1f);
        public static readonly Color TextColor = new Color(0.94f, 0.96f, 1f, 1f);
        public static readonly Color MutedTextColor = new Color(0.62f, 0.67f, 0.78f, 1f);
        public static readonly Color FieldColor = new Color(1f, 1f, 1f, 0.06f);

        public static Font DefaultFont =>
            Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static Canvas CreateCanvas(string name = "Canvas")
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            if (Object.FindObjectOfType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            return canvas;
        }

        public static RectTransform CreatePanel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return rect;
        }

        public static Text CreateText(Transform parent, string content, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);

            var text = go.GetComponent<Text>();
            text.font = DefaultFont;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.fontStyle = style;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        public static Button CreateButton(Transform parent, string label, Color background, System.Action onClick)
        {
            var go = new GameObject("Button_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);

            go.GetComponent<Image>().color = background;
            var button = go.GetComponent<Button>();
            button.onClick.AddListener(() => onClick?.Invoke());

            var text = CreateText(go.transform, label, 30, TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(text.rectTransform);
            return button;
        }

        public static InputField CreateInputField(Transform parent, string placeholder, bool password = false)
        {
            var go = new GameObject("Input_" + placeholder, typeof(RectTransform), typeof(Image), typeof(InputField));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            go.GetComponent<Image>().color = FieldColor;

            var input = go.GetComponent<InputField>();

            var textComp = CreateText(go.transform, "", 28, TextColor);
            Stretch(textComp.rectTransform, 18f, 6f);

            var placeholderComp = CreateText(go.transform, placeholder, 28, MutedTextColor, TextAnchor.MiddleLeft, FontStyle.Italic);
            Stretch(placeholderComp.rectTransform, 18f, 6f);

            input.textComponent = textComp;
            input.placeholder = placeholderComp;
            if (password)
                input.contentType = InputField.ContentType.Password;
            return input;
        }

        /// <summary>Растягивает Rect на всю площадь родителя с отступами.</summary>
        public static void Stretch(RectTransform rect, float horizontalPadding = 0f, float verticalPadding = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(horizontalPadding, verticalPadding);
            rect.offsetMax = new Vector2(-horizontalPadding, -verticalPadding);
        }

        public static void Place(RectTransform rect, Vector2 anchor, Vector2 anchoredPosition, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }
    }
}
