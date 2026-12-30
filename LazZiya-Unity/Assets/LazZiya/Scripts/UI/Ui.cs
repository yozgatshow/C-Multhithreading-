using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LazZiya
{
    /// <summary>Short helpers for building the interface from code.</summary>
    public static class Ui
    {
        /// <summary>Thin frame of the menu buttons.</summary>
        public static readonly Color Line = Palette.Glass(0xefe6d2, .33f, .08f);

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>Hangs a rectangle with its own pivot at a point of the parent, both given as 0..1.</summary>
        public static RectTransform Anchor(this RectTransform rect, float x, float y, float pivotX, float pivotY)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(x, y);
            rect.pivot = new Vector2(pivotX, pivotY);
            return rect;
        }

        /// <summary>Same point for anchor and pivot, the usual case.</summary>
        public static RectTransform Anchor(this RectTransform rect, float x, float y) => rect.Anchor(x, y, x, y);

        public static RectTransform Box(this RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        /// <summary>Fills the parent apart from the given margins.</summary>
        public static RectTransform Stretch(this RectTransform rect, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        public static Image Picture(string name, Transform parent, Sprite sprite, Color color)
        {
            var image = Rect(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            if (sprite != null && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
            return image;
        }

        /// <summary>A plain coloured rectangle.</summary>
        public static Image Block(string name, Transform parent, Color color) => Picture(name, parent, null, color);

        public static Text Label(string name, Transform parent, Font font, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter, bool shadow = true)
        {
            var text = Rect(name, parent).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            if (!shadow) return text;
            var effect = text.gameObject.AddComponent<Shadow>();
            effect.effectColor = new Color(0f, 0f, 0f, .8f);
            effect.effectDistance = new Vector2(.6f, -1.1f);
            return text;
        }

        public static RectTransform Area(this Graphic graphic) => graphic.rectTransform;

        /// <summary>A menu button with the original's thin frame.</summary>
        public static MenuButton Button(string label, Transform parent, UnityAction onClick, bool main = false, int fontSize = 20)
        {
            var fill = Picture(label, parent, UiArt.Fill(3f), main ? Palette.Red : Color.clear);
            fill.raycastTarget = true;
            var frame = Picture("frame", fill.transform, UiArt.Frame(3f, 1.5f), main ? Palette.Red : Line);
            frame.Area().Stretch();
            var text = Label("text", fill.transform, UiArt.SemiBold, fontSize, Palette.Ink, TextAnchor.MiddleCenter, false);
            text.Area().Stretch();
            text.text = label;
            var button = fill.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            button.onClick.AddListener(onClick);
            return new MenuButton(button, fill, frame, text);
        }

        public static Canvas Canvas(string name, Transform parent, int order, bool clickable)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            if (clickable) go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>A canvas of its own inside another one, so that its changes do not rebuild the neighbours.</summary>
        public static void Isolate(RectTransform rect) => rect.gameObject.AddComponent<Canvas>();
    }

    /// <summary>A button of the menus with a label that can change.</summary>
    public sealed class MenuButton
    {
        readonly Image fill, frame;
        readonly Text text;

        public readonly Button Button;
        public RectTransform Rect => fill.rectTransform;
        public float Padding = 22f;

        public MenuButton(Button button, Image fill, Image frame, Text text)
        {
            Button = button;
            this.fill = fill;
            this.frame = frame;
            this.text = text;
        }

        public string Label
        {
            get => text.text;
            set => text.text = value;
        }

        /// <summary>Width the label needs.</summary>
        public float Width => Mathf.Ceil(text.preferredWidth) + Padding * 2f;

        public bool Visible
        {
            get => fill.gameObject.activeSelf;
            set => fill.gameObject.SetActive(value);
        }

        /// <summary>Marks the chosen one of a group.</summary>
        public void SetChosen(bool chosen)
        {
            fill.color = chosen ? Palette.Ink : Color.clear;
            frame.color = chosen ? Palette.Ink : Ui.Line;
            text.color = chosen ? Palette.Dark : Palette.Ink;
        }
    }
}
