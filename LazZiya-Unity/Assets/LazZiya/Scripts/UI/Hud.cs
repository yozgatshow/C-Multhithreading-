using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LazZiya
{
    /// <summary>Everything drawn over the running game apart from the touch controls.</summary>
    public sealed class Hud
    {
        const float ObjectiveTop = 14f, TimerTop = 52f, TimerHeight = 40f;

        readonly Game game;
        readonly Canvas canvas, fadeCanvas;
        readonly RectTransform safe;
        readonly CanvasGroup quiet;              // steps aside during a close-up
        readonly Image hurt, black;
        readonly Crosshair crosshair;

        // top or bottom left
        readonly RectTransform mapCorner, healthFill, carBar, carFill;
        public readonly MiniMap MiniMap;
        float barWidth;

        // top right
        readonly Text money, gun, ammo;
        readonly Image[] stars = new Image[Police.MaxStars];
        readonly RectTransform starRow;
        int shownMoney = -1, shownStars = -1, shownLoaded = -1, shownSpare = -1;
        GunKind shownGun = (GunKind)(-1);
        float statusTop;

        // messages
        readonly Image objectiveBox, promptBox;
        readonly Text objective, prompt, timer, subtitle, note;
        readonly CanvasGroup noteGroup, bannerGroup;
        readonly RectTransform banner;
        readonly Text bannerTitle, bannerText;
        string shownObjective, shownPrompt;
        readonly Color starOff = Palette.Glass(0x000000, .5f), starLost = Palette.Glass(0xefe6d2, .33f);
        int shownSeconds = -1;
        float subtitleLeft, noteLeft, noteAge, bannerLeft, noteTop, timerTop;
        // the middle of the lower edge, between the stick and the buttons of a phone
        float safeWidth, columnWidth, columnRight, subtitleBottom, subtitleTop, promptBottom;
        float fadeTarget, fade;
        UiMetrics metrics;

        public RectTransform Safe => safe;
        /// <summary>Parent for controls that hide during a close-up.</summary>
        public RectTransform Quiet { get; }

        public Hud(Game game, Transform parent, Texture mapTexture)
        {
            this.game = game;
            canvas = Ui.Canvas("Oyun ekranı", parent, 3, false);
            hurt = Ui.Picture("Yara", canvas.transform, UiArt.HurtRim, new Color(.45f, .02f, .02f, 0f));
            hurt.Area().Stretch();
            safe = Ui.Rect("Güvenli alan", canvas.transform);
            Quiet = Ui.Rect("Göstergeler", safe);
            Quiet.Stretch();
            quiet = Quiet.gameObject.AddComponent<CanvasGroup>();

            mapCorner = Ui.Rect("Harita köşesi", Quiet);
            MiniMap = new MiniMap(game, mapCorner, mapTexture);
            healthFill = Bar("Can", Palette.Rgb(0xa92f33), out _);
            carFill = Bar("Araba", Palette.Rgb(0xa49a86), out carBar);

            money = Ui.Label("Para", Quiet, UiArt.Display, 30, Palette.Ink, TextAnchor.UpperRight);
            starRow = Ui.Rect("Yıldızlar", Quiet);
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i] = Ui.Picture("Yıldız", starRow, UiArt.Star, Palette.Ink);
                stars[i].Area().Anchor(1f, 1f).Box(-(stars.Length - 1 - i) * 24f, 0f, 20f, 20f);
            }
            gun = Ui.Label("Silah", Quiet, UiArt.Medium, 18, Palette.Ink, TextAnchor.UpperRight);
            ammo = Ui.Label("Mermi", Quiet, UiArt.Bold, 22, Palette.Ink, TextAnchor.UpperRight);

            objectiveBox = Ui.Picture("Hedef", Quiet, UiArt.Fill(3f), Palette.Glass(0x120d0b, .77f));
            objective = Ui.Label("Yazı", objectiveBox.transform, UiArt.SemiBold, 20, Palette.Ink);
            objective.horizontalOverflow = HorizontalWrapMode.Wrap;
            promptBox = Ui.Picture("Yapılacak", Quiet, UiArt.Fill(3f), Palette.Ink);
            prompt = Ui.Label("Yazı", promptBox.transform, UiArt.SemiBold, 20, Palette.Dark, TextAnchor.MiddleCenter, false);
            timer = Ui.Label("Süre", safe, UiArt.Display, 34, Palette.Ink, TextAnchor.UpperCenter);
            subtitle = Ui.Label("Konuşma", safe, UiArt.Medium, 21, Palette.Ink, TextAnchor.LowerCenter);
            subtitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            subtitle.lineSpacing = 1.08f;
            subtitle.supportRichText = true;
            note = Ui.Label("Not", safe, UiArt.SemiBold, 20, Palette.Ink, TextAnchor.UpperCenter);
            note.horizontalOverflow = HorizontalWrapMode.Wrap;
            noteGroup = note.gameObject.AddComponent<CanvasGroup>();

            var strip = Ui.Picture("Sonuç", canvas.transform, UiArt.Gradient("banner", false, x => Palette.Glass(0x120d0b, .88f * Mathf.Min(MathX.SStep(0f, .25f, x), MathX.SStep(1f, .75f, x))).a), Palette.Night);
            banner = strip.Area();
            bannerGroup = strip.gameObject.AddComponent<CanvasGroup>();
            bannerTitle = Ui.Label("Başlık", banner, UiArt.Display, 52, Palette.Ink, TextAnchor.UpperCenter);
            bannerText = Ui.Label("Yazı", banner, UiArt.Medium, 21, Palette.Rgb(0xddd3be), TextAnchor.LowerCenter);
            crosshair = new Crosshair(canvas.transform);

            fadeCanvas = Ui.Canvas("Karartma", parent, 9, false);
            black = Ui.Block("Siyah", fadeCanvas.transform, Color.black);
            black.Area().Stretch();
            fadeCanvas.gameObject.SetActive(false);

            Show(objectiveBox, false);
            Show(promptBox, false);
            Show(timer, false);
            Show(subtitle, false);
            Show(note, false);
            Show(strip, false);
            carBar.gameObject.SetActive(false);
        }

        RectTransform Bar(string name, Color color, out RectTransform bar)
        {
            var back = Ui.Picture(name, mapCorner, UiArt.Fill(2f), Palette.Glass(0x000000, .6f));
            bar = back.Area();
            var fill = Ui.Block("Dolu", back.transform, color).Area();
            fill.Anchor(0f, .5f);
            Ui.Picture("Çerçeve", back.transform, UiArt.Frame(2f, 1f), Palette.Glass(0xefe6d2, .33f, .15f)).Area().Stretch();
            return fill;
        }

        static void Show(Component part, bool visible)
        {
            if (part.gameObject.activeSelf != visible) part.gameObject.SetActive(visible);
        }

        /* ---------- layout ---------- */

        public void Layout(in UiMetrics m)
        {
            metrics = m;
            canvas.scaleFactor = m.Scale;
            fadeCanvas.scaleFactor = m.Scale;
            safe.Stretch(m.Left, m.Bottom, m.Right, m.Top);
            float width = m.Width - m.Left - m.Right, height = m.Height - m.Bottom - m.Top;

            float side = m.Touch ? 112f : 172f;
            barWidth = side;
            if (m.Touch) mapCorner.Anchor(0f, 1f).Box(12f, -12f, side, side + 30f);
            else mapCorner.Anchor(0f, 0f).Box(14f, 14f, side, side + 30f);
            MiniMap.Area.Anchor(0f, 1f).Box(0f, 0f, side, side);
            ((RectTransform)healthFill.parent).Anchor(0f, 1f).Box(0f, -side - 6f, side, 9f);
            carBar.Anchor(0f, 1f).Box(0f, -side - 21f, side, 9f);
            MiniMap.Layout(side);

            money.fontSize = m.Touch ? 24 : 30;
            shownStars = -1; // places the column again

            int objectiveSize = m.Touch ? 17 : 20;
            objective.fontSize = prompt.fontSize = objectiveSize;
            timerTop = -TimerTop;
            timer.Area().Anchor(.5f, 1f).Box(0f, timerTop, 200f, TimerHeight);
            safeWidth = width;
            bool narrow = m.Touch && m.Compact;
            float left = Mathf.Max(width * .1f, narrow ? TouchControls.LeftSide : 0f);
            columnRight = width - Mathf.Max(width * .1f, narrow ? TouchControls.RightSide : m.Touch ? TouchControls.RightSideHigh : 0f);
            columnWidth = Mathf.Min(640f, columnRight - left);
            subtitle.fontSize = narrow ? 18 : m.Touch ? 19 : 21;
            subtitle.Area().Anchor(.5f, 0f);
            subtitleBottom = height * (m.Compact ? .09f : m.Touch ? .33f : .11f);
            promptBottom = height * (m.Compact ? .25f : m.Touch ? .44f : .24f);
            noteTop = -height * .24f;
            note.Area().Anchor(.5f, 1f).Box(0f, noteTop, Mathf.Min(width * .6f, 640f), 60f);

            int titleSize = Mathf.RoundToInt(Mathf.Clamp(m.Width * .06f, 34f, 60f));
            bannerTitle.fontSize = titleSize;
            float bannerHeight = 36f + titleSize * 1.1f + 30f;
            banner.anchorMin = new Vector2(0f, 1f);
            banner.anchorMax = Vector2.one;
            banner.pivot = new Vector2(.5f, 1f);
            banner.anchoredPosition = new Vector2(0f, -m.Height * .36f);
            banner.sizeDelta = new Vector2(0f, bannerHeight);
            bannerTitle.Area().Anchor(.5f, 1f).Box(0f, -18f, width, titleSize * 1.2f);
            bannerText.Area().Anchor(.5f, 0f).Box(0f, 18f, width, 26f);

            FitMessages();
        }

        /// <summary>Boxes around texts are measured again. Letters have their true width only while the canvas is on.</summary>
        void FitMessages()
        {
            string text = shownObjective, ask = shownPrompt;
            shownObjective = shownPrompt = null;
            SetObjective(text);
            FitSubtitle();
            SetPrompt(ask);
        }

        /// <summary>Money, stars, weapon and rounds, one below the other.</summary>
        void LayoutStatus(bool starsVisible)
        {
            float y = -10f, line = money.fontSize * 1.2f;
            money.Area().Anchor(1f, 1f).Box(-16f, y, 200f, line);
            y -= line;
            starRow.Anchor(1f, 1f).Box(-16f, y - 1f, 116f, 20f);
            if (starsVisible) y -= 25f;
            gun.Area().Anchor(1f, 1f).Box(-16f, y, 200f, 22f);
            y -= 21f;
            ammo.Area().Anchor(1f, 1f).Box(-16f, y, 200f, 26f);
            statusTop = y - 26f;
        }

        /* ---------- messages ---------- */

        public void SetObjective(string text)
        {
            if (text == shownObjective) return;
            shownObjective = text;
            Show(objectiveBox, !string.IsNullOrEmpty(text));
            if (string.IsNullOrEmpty(text)) return;
            objective.text = text;
            float limit = metrics.Touch ? metrics.Width * .46f : Mathf.Min(520f, metrics.Width * .54f);
            FitBox(objectiveBox.Area(), objective, limit, 16f, 7f);
            objectiveBox.Area().Anchor(.5f, 1f).anchoredPosition = new Vector2(0f, -ObjectiveTop);
            timerTop = -Mathf.Max(TimerTop, ObjectiveTop + objectiveBox.Area().sizeDelta.y + 2f);
            timer.Area().anchoredPosition = new Vector2(0f, timerTop);
        }

        void SetPrompt(string text)
        {
            if (text == shownPrompt) return;
            shownPrompt = text;
            Show(promptBox, text != null);
            if (text == null) return;
            prompt.text = metrics.Touch ? text : "E  " + text;
            FitBox(promptBox.Area(), prompt, columnWidth, 14f, 5f);
            promptBox.Area().Anchor(.5f, 0f);
            PlacePrompt();
        }

        /// <summary>Above the spoken words, however many lines they take.</summary>
        void PlacePrompt()
        {
            var box = promptBox.Area();
            box.anchoredPosition = new Vector2(ColumnShift(box.sizeDelta.x), subtitleLeft > 0f ? Mathf.Max(promptBottom, subtitleTop + 6f) : promptBottom);
        }

        /// <summary>Zero in the middle of the screen; wide boxes move to the left as far as the buttons require.</summary>
        float ColumnShift(float boxWidth) => Mathf.Min(0f, columnRight - (safeWidth + boxWidth) * .5f);

        void FitSubtitle()
        {
            if (subtitleLeft <= 0f) return;
            float width = Mathf.Min(columnWidth, Mathf.Ceil(subtitle.preferredWidth) + 1f);
            subtitle.Area().Box(ColumnShift(width), subtitleBottom, width, 60f);
            subtitleTop = subtitleBottom + Mathf.Ceil(subtitle.preferredHeight);
        }

        /// <summary>Makes a box as large as its text plus padding, wrapping at the limit.</summary>
        static void FitBox(RectTransform box, Text text, float limit, float padX, float padY)
        {
            float width = Mathf.Min(limit - padX * 2f, Mathf.Ceil(text.preferredWidth) + 1f);
            text.Area().Anchor(.5f, .5f).Box(0f, 0f, width, text.fontSize * 1.3f);
            float height = Mathf.Ceil(text.preferredHeight);
            text.Area().sizeDelta = new Vector2(width, height);
            box.sizeDelta = new Vector2(width + padX * 2f, height + padY * 2f);
        }

        public void Say(string who, string text, float seconds = 4f)
        {
            subtitle.text = string.IsNullOrEmpty(who) ? text : "<b>" + who + ":</b> " + text;
            subtitleLeft = seconds;
            Show(subtitle, true);
            FitSubtitle();
            PlacePrompt();
        }

        public void Note(string text, float seconds = 2.6f)
        {
            note.text = text;
            noteLeft = seconds;
            noteAge = 0f;
            Show(note, true);
        }

        /// <summary>Remaining seconds, or a negative number to hide the clock.</summary>
        public void SetTimer(float seconds)
        {
            int whole = seconds < 0f ? -1 : Mathf.FloorToInt(seconds);
            if (whole == shownSeconds) return;
            shownSeconds = whole;
            Show(timer, whole >= 0);
            if (whole >= 0) timer.text = whole / 60 + ":" + (whole % 60).ToString("00");
        }

        public void HitMark(bool killed) => crosshair.Mark(killed);

        public void Banner(string title, string text)
        {
            bannerTitle.text = title;
            bannerText.text = text;
            bannerLeft = 4.2f;
            bannerGroup.alpha = 0f;
            banner.gameObject.SetActive(true);
        }

        /// <summary>Goes black, runs the action in the dark and comes back.</summary>
        public IEnumerator Fade(Action inTheDark)
        {
            fadeTarget = 1f;
            fadeCanvas.gameObject.SetActive(true);
            try
            {
                for (float left = .52f; left > 0f; left -= game.FrameTime) yield return Routine.NextFrame;
                inTheDark();
                for (float left = .12f; left > 0f; left -= game.FrameTime) yield return Routine.NextFrame;
            }
            finally
            {
                fadeTarget = 0f;
            }
        }

        /* ---------- updates ---------- */

        /// <summary>With every game step: message times stand still in the menus.</summary>
        public void Step(float dt)
        {
            if (subtitleLeft > 0f && (subtitleLeft -= dt) <= 0f)
            {
                Show(subtitle, false);
                PlacePrompt();
            }
            if (noteLeft > 0f && (noteLeft -= dt) <= 0f) Show(note, false);
            crosshair.Step(dt);
        }

        /// <summary>Once per frame while the game is on screen.</summary>
        public void Update()
        {
            var player = game.Player.Human;
            float dt = game.FrameTime;
            quiet.alpha = Mathf.MoveTowards(quiet.alpha, game.Camera.IsCloseUp ? 0f : 1f, dt / .3f);
            crosshair.SetVisible(player.Car == null && player.Weapon != GunKind.None && player.Aim >= .3f && !game.Camera.IsCloseUp);

            healthFill.Box(1f, 0f, Mathf.Clamp01(player.Hp / 100f) * (barWidth - 2f), 7f);
            Show(carBar, player.Car != null);
            if (player.Car != null) carFill.Box(1f, 0f, Mathf.Clamp01(player.Car.Hp / player.Car.Options.Hp) * (barWidth - 2f), 7f);

            UpdateStatus(player);
            SetPrompt(game.Shops.Prompt);
            if (noteLeft > 0f)
            {
                noteAge += dt;
                float t = Mathf.Clamp01(noteAge / .35f), ease = 1f - (1f - t) * (1f - t);
                noteGroup.alpha = ease;
                float top = shownSeconds >= 0 ? Mathf.Min(noteTop, timerTop - TimerHeight - 2f) : noteTop;
                note.Area().anchoredPosition = new Vector2(0f, top - 8f * (1f - ease));
            }
            float red = Mathf.Max(game.Player.HurtFlash * .5f, player.Hp < 30f && !player.Dead ? .12f + .05f * Mathf.Sin(game.Clock * 5f) : 0f);
            Show(hurt, red > .002f);
            if (red > .002f) hurt.color = new Color(.45f, .02f, .02f, red);
            MiniMap.Update();
        }

        void UpdateStatus(Human player)
        {
            if (shownMoney != game.Money)
            {
                shownMoney = game.Money;
                money.text = "$" + Money.Format(shownMoney);
            }
            int wanted = game.Police.Stars;
            if (wanted != shownStars)
            {
                shownStars = wanted;
                Show(starRow, wanted > 0);
                LayoutStatus(wanted > 0);
            }
            if (wanted > 0)
            {
                bool dim = game.Police.LostSight && Mathf.Repeat(game.Clock, 1f) > .5f;
                for (int i = 0; i < stars.Length; i++) stars[i].color = i >= wanted ? starOff : dim ? starLost : Palette.Ink;
            }
            if (player.Weapon != shownGun)
            {
                shownGun = player.Weapon;
                gun.text = shownGun == GunKind.None ? "Silahsız" : GunSpec.Of(shownGun).Name;
                shownLoaded = -1;
                if (shownGun == GunKind.None) ammo.text = "";
            }
            if (shownGun == GunKind.None) return;
            var count = game.Player.Arsenal.Of(shownGun);
            if (count.Loaded == shownLoaded && count.Spare == shownSpare) return;
            shownLoaded = count.Loaded;
            shownSpare = count.Spare;
            ammo.text = shownLoaded + " / " + shownSpare;
        }

        /// <summary>Runs in every mode: the blackout and the result banner do not care about menus.</summary>
        public void UpdateOverlays(float dt)
        {
            fade = Mathf.MoveTowards(fade, fadeTarget, dt / .5f);
            black.color = new Color(0f, 0f, 0f, MathX.SStep(0f, 1f, fade));
            if (fade <= 0f && fadeTarget <= 0f && fadeCanvas.gameObject.activeSelf) fadeCanvas.gameObject.SetActive(false);
            if (bannerLeft <= 0f) return;
            bannerLeft -= dt;
            bannerGroup.alpha = Mathf.MoveTowards(bannerGroup.alpha, 1f, dt / .5f);
            if (bannerLeft <= 0f) banner.gameObject.SetActive(false);
        }

        public void SetVisible(bool visible)
        {
            if (canvas.gameObject.activeSelf == visible) return;
            canvas.gameObject.SetActive(visible);
            if (visible) FitMessages();
        }
    }
}
