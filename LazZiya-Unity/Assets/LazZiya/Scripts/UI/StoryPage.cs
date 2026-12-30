using UnityEngine;
using UnityEngine.UI;

namespace LazZiya
{
    /// <summary>A picture on the left, a piece of the story on the right.</summary>
    public sealed class StoryPage : Page
    {
        readonly CoverPicture picture;
        readonly RectTransform frame;
        readonly Text title, text;
        readonly MenuButton next;

        /// <summary>The player has read it and pressed the button.</summary>
        public bool Done { get; private set; } = true;

        public StoryPage(Game game, Transform parent) : base(game, parent, "Hikâye")
        {
            frame = Ui.Rect("Resim alanı", root);
            picture = new CoverPicture("Resim", frame);
            picture.Area.Stretch();
            title = Ui.Label("Başlık", root, UiArt.Display, 52, Palette.Ink, TextAnchor.UpperLeft, false);
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            text = Ui.Label("Yazı", root, UiArt.Medium, 22, Palette.Rgb(0xddd3be), TextAnchor.UpperLeft, false);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            next = Ui.Button("Devam", root, Continue, true);
        }

        void Continue()
        {
            if (Done) return;
            Done = true;
            game.Audio.Click();
        }

        public void Set(string image, string heading, string body, string button)
        {
            Done = false;
            var focus = image == "pusu" ? new Vector2(.42f, .40f) : image == "mahalle" ? new Vector2(.38f, .35f) : image == "don" ? new Vector2(.50f, .35f) : new Vector2(.35f, .40f);
            picture.Set(ResourceBank.Load<Texture>("Story/" + image), focus.x, focus.y);
            title.text = heading;
            text.text = body;
            next.Label = button;
        }

        protected override void Layout(in UiMetrics m)
        {
            float safeWidth = m.Width - m.Left - m.Right, available = m.Height - m.Top - m.Bottom;
            float padX = m.Compact ? 24f : m.Width * .034f, padY = m.Compact ? 14f : m.Height * .05f, gap = m.Compact ? 11f : 18f;
            float column = Mathf.Max(safeWidth / 2.7f, m.Compact ? 330f : 0f), pictureWidth = m.Width - m.Right - column;
            frame.anchorMin = Vector2.zero;
            frame.anchorMax = new Vector2(0f, 1f);
            frame.pivot = new Vector2(0f, .5f);
            frame.anchoredPosition = Vector2.zero;
            frame.sizeDelta = new Vector2(pictureWidth, 0f);
            picture.Fit(pictureWidth, m.Height);

            float x = pictureWidth + padX, width = column - padX * 2f, button = m.Compact ? 44f : 50f;
            title.fontSize = m.Compact ? 26 : Mathf.RoundToInt(Mathf.Clamp(m.Width * .036f, 30f, 52f));
            title.lineSpacing = .95f;
            text.lineSpacing = m.Compact ? 1.12f : 1.2f;
            text.fontSize = m.Compact ? 17 : Mathf.RoundToInt(Mathf.Clamp(m.Width * .016f, 18f, 22f));
            float titleHeight = PutText(title, x, 0f, width), textHeight = PutText(text, x, 0f, width);
            // long passages get smaller letters instead of a scroll bar
            while (titleHeight + textHeight + button + gap * 2f + padY * 2f > available && text.fontSize > 12)
            {
                text.fontSize--;
                textHeight = PutText(text, x, 0f, width);
            }
            float y = m.Top + Mathf.Max(padY, (available - titleHeight - textHeight - button - gap * 2f) * .5f);
            Put(title.Area(), x, y, width, titleHeight);
            y += titleHeight + gap;
            Put(text.Area(), x, y, width, textHeight);
            y += textHeight + gap;
            Put(next.Rect, x, y, Mathf.Min(width, next.Width), button);
        }
    }
}
