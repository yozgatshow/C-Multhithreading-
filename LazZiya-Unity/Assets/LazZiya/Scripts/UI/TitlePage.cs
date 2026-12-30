using UnityEngine;
using UnityEngine.UI;

namespace LazZiya
{
    /// <summary>First page: loading bar, then the start buttons.</summary>
    public sealed class TitlePage : Page
    {
        readonly CoverPicture picture;
        readonly RectTransform box, barBack, barFill;
        readonly Image shadeRight, shadeBottom;
        readonly Text title, subtitle, status;
        readonly MenuButton begin, resume;
        readonly QualityRow quality;
        readonly MenuButton[] row;
        bool ready;
        float progress, barWidth;

        public TitlePage(Game game, Transform parent) : base(game, parent, "Başlık")
        {
            picture = new CoverPicture("Resim", root);
            picture.Area.Stretch();
            picture.Set(ResourceBank.Load<Texture>("Story/kulup"), .26f, .40f);
            shadeRight = Ui.Picture("Sağ gölge", root, UiArt.Gradient("titleRight", false, x => Shade(.85f * Mathf.Clamp01((x - .30f) / .42f))), Palette.Night);
            shadeRight.Area().Stretch();
            shadeBottom = Ui.Picture("Alt gölge", root, UiArt.Gradient("titleBottom", true, y => Shade(.9f * Mathf.Clamp01(1f - y / .45f))), Palette.Night);
            shadeBottom.Area().Stretch();

            box = Ui.Rect("Kutu", root);
            title = Ui.Label("Başlık", box, UiArt.Display, 92, Palette.Ink, TextAnchor.UpperLeft, false);
            title.text = "Laz Ziya";
            subtitle = Ui.Label("Alt başlık", box, UiArt.Medium, 18, Palette.Dim, TextAnchor.UpperLeft, false);
            subtitle.text = "Zöboslai ailesi. Karaliman, 1934.";
            subtitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            status = Ui.Label("Durum", box, UiArt.Medium, 18, Palette.Dim, TextAnchor.UpperLeft, false);
            status.horizontalOverflow = HorizontalWrapMode.Wrap;
            status.text = "Yükleniyor";
            barBack = Ui.Picture("Çubuk", box, UiArt.Fill(3f), Palette.Glass(0xefe6d2, .2f, .08f)).Area();
            barFill = Ui.Picture("Dolu", barBack, UiArt.Fill(3f), Palette.Ink).Area();
            barFill.Anchor(0f, .5f);

            begin = Ui.Button("Yeni oyun", box, () => game.StartGame(false), true);
            resume = Ui.Button("", box, () => game.StartGame(true));
            row = new[] { begin, resume };
            quality = new QualityRow(game, box);
            SetReady(false, null);
        }

        /// <summary>The picture is bright, the text on it needs the page's full darkness.</summary>
        static float Shade(float opacity) => Palette.Glass(0x120d0b, opacity, .5f).a;

        /// <summary>0..1, with a word about what is going on.</summary>
        public void SetProgress(float value, string text)
        {
            progress = Mathf.Clamp01(value);
            if (text != null && status.text != text) status.text = text;
            barFill.gameObject.SetActive(progress > .02f);
            barFill.Box(0f, 0f, barWidth * progress, 6f);
        }

        /// <summary>Loading failed; the text stays on screen.</summary>
        public void ShowError(string text)
        {
            status.text = text;
            barBack.gameObject.SetActive(false);
            Relayout();
        }

        /// <summary>Swaps the bar for the buttons. The second one appears when there is a saved game.</summary>
        public void SetReady(bool ready, string resumeLabel)
        {
            this.ready = ready;
            status.gameObject.SetActive(!ready);
            barBack.gameObject.SetActive(!ready);
            begin.Visible = ready;
            resume.Visible = ready && resumeLabel != null;
            if (resumeLabel != null) resume.Label = resumeLabel;
            quality.Visible = ready;
            quality.Refresh();
            if (Visible) Relayout();
        }

        protected override void Layout(in UiMetrics m)
        {
            picture.Fit(m.Width, m.Height);
            float gap = m.Compact ? 9f : 14f, height = m.Compact ? 44f : 50f;
            float safeWidth = m.Width - m.Left - m.Right;
            float width = m.Compact ? Mathf.Min(420f, safeWidth * .47f) : Mathf.Min(420f, m.Width * .44f);
            title.fontSize = m.Compact ? 44 : Mathf.RoundToInt(Mathf.Clamp(m.Width * .074f, 46f, 92f));

            float y = 0f;
            Put(title.Area(), 0f, y, width, title.fontSize * 1.12f);
            y += title.fontSize * 1.12f + gap * .6f;
            y += PutText(subtitle, 0f, y, width) + gap;
            if (ready)
            {
                y += PutRow(row, 0f, y, width, height) + 12f;
                y += PutRow(quality.Buttons, 0f, y, width, 44f);
            }
            else
            {
                y += PutText(status, 0f, y, width) + 8f;
                barWidth = width;
                Put(barBack, 0f, y, width, 6f);
                SetProgress(progress, null);
                y += 6f;
            }
            float middle = (m.Bottom - m.Top) * .5f;
            box.Anchor(1f, .5f).Box(-Mathf.Max(m.Width * .06f, m.Right + 20f), middle, width, y);
        }
    }
}
