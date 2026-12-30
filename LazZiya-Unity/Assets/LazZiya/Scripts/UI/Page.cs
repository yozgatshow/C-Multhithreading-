using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LazZiya
{
    /// <summary>A full-screen page above the game, laid out in layout pixels.</summary>
    public abstract class Page
    {
        protected readonly Game game;
        protected readonly RectTransform root;
        UiMetrics metrics;

        protected Page(Game game, Transform parent, string name)
        {
            this.game = game;
            var background = Ui.Block(name, parent, Palette.Night);
            background.raycastTarget = true;
            root = background.Area();
            root.Stretch();
            root.gameObject.SetActive(false);
        }

        public bool Visible => root.gameObject.activeSelf;

        public virtual void Show(bool visible)
        {
            if (Visible != visible) root.gameObject.SetActive(visible);
            if (visible) Layout(metrics);
        }

        public void SetMetrics(in UiMetrics m)
        {
            metrics = m;
            if (Visible) Layout(m);
        }

        protected abstract void Layout(in UiMetrics m);

        protected void Relayout() => Layout(metrics);

        /* ---------- helpers for pages that stack things from the top ---------- */

        /// <summary>Puts a rectangle at a distance from the upper left corner of its parent.</summary>
        protected static void Put(RectTransform rect, float x, float top, float width, float height) => rect.Anchor(0f, 1f).Box(x, -top, width, height);

        /// <summary>Sets width and height of a text block; returns the height.</summary>
        protected static float PutText(Text text, float x, float top, float width)
        {
            Put(text.Area(), x, top, width, 10f);
            float height = Mathf.Ceil(text.preferredHeight);
            text.Area().sizeDelta = new Vector2(width, height);
            return height;
        }

        /// <summary>Buttons in a row that breaks when it gets too long; returns the height.</summary>
        protected static float PutRow(IReadOnlyList<MenuButton> buttons, float x, float top, float width, float height, float gap = 8f)
        {
            float left = 0f, y = top;
            foreach (var button in buttons)
            {
                if (!button.Visible) continue;
                float w = Mathf.Min(width, button.Width);
                if (left > 0f && left + w > width)
                {
                    left = 0f;
                    y += height + gap;
                }
                Put(button.Rect, x + left, y, w, height);
                left += w + gap;
            }
            return y + height - top;
        }
    }

    /// <summary>A picture that fills its frame; like CSS object-fit: cover with object-position.</summary>
    public sealed class CoverPicture
    {
        readonly RawImage image;
        Vector2 focus = new Vector2(.5f, .5f);

        public RectTransform Area => image.rectTransform;

        public CoverPicture(string name, Transform parent)
        {
            image = Ui.Rect(name, parent).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.color = Color.clear;
        }

        /// <summary>The focus is measured from the upper left corner, 0..1.</summary>
        public void Set(Texture texture, float focusX, float focusY)
        {
            image.texture = texture;
            image.color = texture != null ? Color.white : Color.clear;
            focus = new Vector2(focusX, focusY);
        }

        public void Fit(float width, float height)
        {
            var texture = image.texture;
            if (texture == null || width <= 0f || height <= 0f) return;
            float scale = Mathf.Max(width / texture.width, height / texture.height);
            float w = width / (texture.width * scale), h = height / (texture.height * scale);
            image.uvRect = new Rect((1f - w) * focus.x, (1f - h) * (1f - focus.y), w, h);
        }
    }

    /// <summary>The three picture quality buttons; used on the title and in the pause menu.</summary>
    public sealed class QualityRow
    {
        public readonly List<MenuButton> Buttons = new List<MenuButton>();
        readonly Game game;

        public QualityRow(Game game, Transform parent)
        {
            this.game = game;
            Add("Hızlı", QualityTier.Fast, parent);
            Add("Dengeli", QualityTier.Balanced, parent);
            Add("En iyi görüntü", QualityTier.Best, parent);
        }

        void Add(string label, QualityTier tier, Transform parent)
        {
            var button = Ui.Button(label, parent, () =>
            {
                game.SetQuality(tier);
                Refresh();
            }, false, 17);
            button.Padding = 14f;
            Buttons.Add(button);
        }

        public void Refresh()
        {
            for (int i = 0; i < Buttons.Count; i++) Buttons[i].SetChosen((int)game.Settings.Tier == i);
        }

        public bool Visible
        {
            set
            {
                foreach (var b in Buttons) b.Visible = value;
            }
        }
    }
}
