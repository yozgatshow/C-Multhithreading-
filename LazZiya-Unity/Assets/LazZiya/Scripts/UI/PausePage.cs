using UnityEngine;
using UnityEngine.UI;

namespace LazZiya
{
    /// <summary>The break: sound, hat, close-up, giving up a mission, camera speed and picture quality.</summary>
    public sealed class PausePage : Page
    {
        static readonly string[] Keys =
        {
            "W A S D", "yürü, sür", "Shift", "koş", "Fare", "kamera", "Sol tık", "ateş", "Sağ tık", "nişan", "E", "araba, konuş, al", "R", "şarjör",
            "Q", "silah değiştir", "Boşluk", "el freni", "H", "korna", "T", "şapka", "V", "yakın çekim", "M", "harita"
        };

        readonly RectTransform box;
        readonly Text title, sensitivityLabel, qualityLabel;
        readonly MenuButton resume, sound, hat, closeUp, giveUp;
        readonly MenuButton[] row;
        readonly Slider slider;
        readonly QualityRow quality;
        readonly Text[] help;

        public PausePage(Game game, Transform parent) : base(game, parent, "Mola")
        {
            box = Ui.Rect("Kutu", root);
            title = Ui.Label("Başlık", box, UiArt.Display, 44, Palette.Ink, TextAnchor.UpperLeft, false);
            title.text = "Mola";
            resume = Ui.Button("Devam et", box, game.Resume, true);
            sound = Ui.Button("Sesi kapat", box, ToggleSound);
            hat = Ui.Button("Şapkayı çıkar", box, FlipHat);
            closeUp = Ui.Button("Yakın çekim", box, () => LookAtFace(9f));
            giveUp = Ui.Button("Görevi bırak", box, GiveUp);
            row = new[] { resume, sound, hat, closeUp, giveUp };
            sensitivityLabel = Heading("Kamera hassasiyeti");
            slider = BuildSlider();
            qualityLabel = Heading("Görüntü kalitesi");
            quality = new QualityRow(game, box);
            help = new Text[Keys.Length / 2];
            for (int i = 0; i < help.Length; i++)
            {
                help[i] = Ui.Label("Tuş", box, UiArt.Medium, 17, Palette.Dim, TextAnchor.UpperLeft, false);
                help[i].text = "<b><color=#efe6d2>" + Keys[i * 2] + "</color></b> " + Keys[i * 2 + 1];
            }
        }

        Text Heading(string words)
        {
            var label = Ui.Label("Yazı", box, UiArt.Medium, 18, Palette.Ink, TextAnchor.UpperLeft, false);
            label.text = words;
            return label;
        }

        Slider BuildSlider()
        {
            var back = Ui.Block("Hassasiyet", box, Color.clear);
            back.raycastTarget = true;
            var line = Ui.Picture("Çizgi", back.transform, UiArt.Fill(3f), Palette.Glass(0xefe6d2, .25f, .05f)).Area();
            Middle(line, 0f, 1f, 6f);
            var fillArea = Ui.Rect("Dolu alan", back.transform);
            Middle(fillArea, 0f, 1f, 6f);
            var fill = Ui.Picture("Dolu", fillArea, UiArt.Fill(3f), Palette.Red).Area();
            fill.sizeDelta = Vector2.zero;
            var handleArea = Ui.Rect("Topuz alanı", back.transform);
            handleArea.Stretch(11f, 0f, 11f, 0f);
            var handle = Ui.Picture("Topuz", handleArea, UiArt.Fill(11f), Palette.Ink);
            handle.Area().sizeDelta = new Vector2(22f, -22f);
            var s = back.gameObject.AddComponent<Slider>();
            s.targetGraphic = handle;
            s.fillRect = fill;
            s.handleRect = handle.Area();
            s.minValue = GameSettings.MinSensitivity;
            s.maxValue = GameSettings.MaxSensitivity;
            s.value = game.Settings.Sensitivity;
            var navigation = s.navigation;
            navigation.mode = Navigation.Mode.None;
            s.navigation = navigation;
            s.onValueChanged.AddListener(game.Settings.SetSensitivity);
            return s;
        }

        static void Middle(RectTransform rect, float from, float to, float height)
        {
            rect.anchorMin = new Vector2(from, .5f);
            rect.anchorMax = new Vector2(to, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0f, height);
        }

        /* ---------- buttons ---------- */

        void ToggleSound()
        {
            game.SetMuted(!game.Settings.Muted);
            Refresh();
            Relayout();
        }

        void FlipHat()
        {
            game.Player.Human.FlipHat();
            if (game.Player.Human.Car == null) LookAtFace(6f);
            Refresh();
            Relayout();
        }

        void LookAtFace(float seconds)
        {
            game.Resume();
            if (game.Player.Human.Car == null) game.Camera.CloseUpTime = seconds;
        }

        void GiveUp()
        {
            game.Resume();
            game.Missions.Abort("Görev bırakıldı");
        }

        void Refresh()
        {
            sound.Label = game.Settings.Muted ? "Sesi aç" : "Sesi kapat";
            hat.Label = game.Player.Human.HatOn ? "Şapkayı çıkar" : "Şapkayı tak";
            giveUp.Visible = game.Missions.Busy;
            quality.Refresh();
        }

        public override void Show(bool visible)
        {
            if (visible)
            {
                Refresh();
                slider.SetValueWithoutNotify(game.Settings.Sensitivity);
            }
            base.Show(visible);
        }

        protected override void Layout(in UiMetrics m)
        {
            float safeWidth = m.Width - m.Left - m.Right, width = Mathf.Min(m.Compact ? 660f : 560f, safeWidth - 40f);
            float gap = m.Compact ? 10f : 16f, height = m.Compact ? 44f : 50f, y = 0f;
            title.fontSize = 44;
            Put(title.Area(), 0f, 0f, width, title.fontSize * 1.15f);
            y += title.fontSize * 1.15f + gap;
            y += PutRow(row, 0f, y, width, height) + gap;
            Put(sensitivityLabel.Area(), 0f, y, width, 24f);
            y += 24f;
            Put((RectTransform)slider.transform, 0f, y, width, 44f);
            y += 44f + gap * .5f;
            Put(qualityLabel.Area(), 0f, y, width, 24f);
            y += 28f;
            y += PutRow(quality.Buttons, 0f, y, width, 44f);
            for (int i = 0; i < help.Length; i++)
            {
                help[i].gameObject.SetActive(!m.Touch);
                if (m.Touch) continue;
                int columns = 2;
                Put(help[i].Area(), i % columns * (width + 22f) / columns, y + gap + i / columns * 28f, width / columns - 11f, 26f);
            }
            if (!m.Touch) y += gap + (help.Length + 1) / 2 * 28f;
            box.Anchor(.5f, .5f).Box((m.Left - m.Right) * .5f, (m.Bottom - m.Top) * .5f, width, y);
        }
    }
}
