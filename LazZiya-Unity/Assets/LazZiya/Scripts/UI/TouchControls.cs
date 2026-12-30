using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LazZiya
{
    /// <summary>
    /// The controls of the phone: a floating stick under the left thumb, looking around with the right one,
    /// and round buttons. Every finger is followed on its own, so all of it works at the same time.
    /// </summary>
    public sealed class TouchControls
    {
        /// <summary>Width of the strips at the left and right edge that belong to the stick and the buttons.
        /// The last one is for tablets, where the texts in the middle stand above most of the buttons.</summary>
        public const float LeftSide = 160f, RightSide = 272f, RightSideHigh = 116f;

        const float StickSize = 120f, NubSize = 50f, StickTravel = 52f, RunBeyond = 65f;
        const float StickZone = .45f;        // share of the screen, from the left
        const float LookSpeed = 1.9f, FireLookSpeed = 1.7f;
        const float Slop = 7f;               // fingers are not precise
        const float PadAtRest = .38f;        // looks like the page's .45

        sealed class Button
        {
            public RectTransform Rect;
            public Image Fill;
            public Text Label;
            public Shadow Shadow;
            public Color Color;
            public Action Press, Release;
            public Rect Area;                // layout pixels, origin at the bottom left of the screen
            public bool Shown, Lit;
            public int Finger = -1;
        }

        readonly Game game;
        readonly GameInput input;
        readonly RectTransform root;
        readonly List<Button> buttons = new List<Button>();
        readonly Button fire, aim, gun, reload, car, act, gas, brake, handbrake, horn;
        readonly RectTransform pad, nub;
        readonly CanvasGroup padGroup;
        UiMetrics metrics;
        Vector2 stickHome;
        bool inCar, visible = true;
        string actText;

        int stickFinger = -1, lookFinger = -1, tapFinger = -1;
        Vector2 stickStart, lookLast, fireLast;
        Action tapAction;
        Rect tapArea;

        // small targets outside the button group
        readonly RectTransform pause;
        Rect pauseArea, mapArea;

        public TouchControls(Game game, Hud hud)
        {
            this.game = game;
            input = game.Input;
            root = Ui.Rect("Dokunmatik", hud.Quiet);
            root.Stretch();

            pad = Ui.Picture("Çubuk", root, UiArt.Fill(StickSize * .5f), Palette.Glass(0x120d0b, .33f)).Area();
            Ui.Picture("Çerçeve", pad, UiArt.Frame(StickSize * .5f, 1.5f), Palette.Glass(0xefe6d2, .33f, .2f)).Area().Stretch();
            nub = Ui.Picture("Topuz", pad, UiArt.Fill(NubSize * .5f), Palette.Glass(0xefe6d2, .69f, .2f)).Area();
            nub.Anchor(.5f, .5f).Box(0f, 0f, NubSize, NubSize);
            pad.Anchor(0f, 0f, .5f, .5f).sizeDelta = new Vector2(StickSize, StickSize);
            padGroup = pad.gameObject.AddComponent<CanvasGroup>();
            padGroup.alpha = PadAtRest;

            fire = Add("ATEŞ", Palette.Glass(0xb3262c, .8f), Palette.Ink, () => input.FireButton = true, () => input.FireButton = false);
            aim = Add("NİŞAN", () => input.AimToggle = !input.AimToggle);
            gun = Add("SİLAH", () => game.Player.SwapGun());
            reload = Add("DOLDUR", () => game.Player.Reload());
            car = Add("BİN", () => game.Player.ToggleCar());
            act = Add("", () => game.Shops.Current?.Run());
            gas = Add("GAZ", () => input.Gas = 1f, () => input.Gas = 0f);
            brake = Add("FREN", () => input.Brake = 1f, () => input.Brake = 0f);
            handbrake = Add("EL FRENİ", () => input.HandbrakeButton = true, () => input.HandbrakeButton = false);
            horn = Add("KORNA", () => game.Player.Horn());

            var box = Ui.Picture("Duraklat", hud.Safe, UiArt.Fill(3f), Palette.Glass(0x120d0b, .6f));
            pause = box.Area();
            Ui.Picture("Çerçeve", pause, UiArt.Frame(3f, 1.5f), Palette.Glass(0xefe6d2, .33f, .2f)).Area().Stretch();
            for (int i = -1; i <= 1; i += 2) Ui.Block("Çizgi", pause, Palette.Ink).Area().Anchor(.5f, .5f).Box(i * 5f, 0f, 4f, 16f);
        }

        Button Add(string label, Action press, Action release = null) => Add(label, Palette.Glass(0x120d0b, .5f), Palette.Glass(0xefe6d2, .53f, .2f), press, release);

        Button Add(string label, Color fill, Color border, Action press, Action release = null)
        {
            var image = Ui.Picture(label, root, null, fill);
            var frame = Ui.Picture("Çerçeve", image.transform, null, border);
            frame.Area().Stretch();
            var text = Ui.Label("Yazı", image.transform, UiArt.Bold, 16, Palette.Ink);
            text.Area().Stretch();
            text.text = label;
            var button = new Button { Rect = image.Area(), Fill = image, Label = text, Shadow = text.GetComponent<Shadow>(), Color = fill, Press = press, Release = release };
            button.Rect.Anchor(1f, 0f);
            buttons.Add(button);
            return button;
        }

        /* ---------- layout ---------- */

        public void Layout(in UiMetrics m)
        {
            metrics = m;
            root.gameObject.SetActive(m.Touch && visible);
            pause.gameObject.SetActive(m.Touch && visible);
            if (!m.Touch) return;
            stickHome = new Vector2(92f, 110f);
            if (stickFinger < 0) pad.anchoredPosition = stickHome;
            pause.Anchor(1f, 1f).Box(-16f, -112f, 44f, 44f);
            pauseArea = FromCorner(16f, m.Height - m.Bottom - m.Top - 112f - 44f, 44f, 44f);
            mapArea = new Rect(m.Left + 12f, m.Height - m.Top - 12f - 112f, 112f, 112f);
            actText = null;
            Arrange();
        }

        /// <summary>Hidden while Ziya lies on the ground, because nothing works then.</summary>
        public void SetVisible(bool value)
        {
            if (visible == value) return;
            visible = value;
            root.gameObject.SetActive(metrics.Touch && value);
            pause.gameObject.SetActive(metrics.Touch && value);
        }

        /// <summary>Layout rectangle from the distances to the lower right corner of the safe area.</summary>
        Rect FromCorner(float right, float bottom, float width, float height) =>
            new Rect(metrics.Width - metrics.Right - right - width, metrics.Bottom + bottom, width, height);

        void Place(Button button, float right, float bottom, float width, float height, float radius, int fontSize)
        {
            button.Rect.Box(-right, bottom, width, height);
            button.Area = FromCorner(right, bottom, width, height);
            button.Label.fontSize = fontSize;
            Shape(button.Fill, UiArt.Fill(radius));
            Shape(button.Rect.GetChild(0).GetComponent<Image>(), UiArt.Frame(radius, 1.5f));
        }

        void PlaceRound(Button button, float right, float bottom, float size, int fontSize) => Place(button, right, bottom, size, size, size * .5f, fontSize);

        static void Shape(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
        }

        /// <summary>The numbers are the original page's distances from the lower right corner.</summary>
        void Arrange()
        {
            if (inCar)
            {
                Place(gas, 22f, 26f, 84f, 100f, 14f, 16);
                Place(brake, 116f, 26f, 74f, 78f, 14f, 16);
                PlaceRound(handbrake, 118f, 116f, 64f, 13);
                PlaceRound(horn, 200f, 32f, 52f, 13);
                PlaceRound(fire, 28f, 134f, 70f, 16);
                if (metrics.Compact) PlaceRound(car, 200f, 100f, 64f, 16);
                else PlaceRound(car, 28f, 218f, 64f, 16);
            }
            else
            {
                PlaceRound(fire, 22f, 34f, 88f, 19);
                PlaceRound(aim, 122f, 26f, 64f, 16);
                PlaceRound(car, 118f, 102f, 64f, 16);
                PlaceRound(gun, 40f, 134f, 56f, 14);
                PlaceRound(reload, 192f, 32f, 60f, 13);
            }
            car.Label.text = inCar ? "İN" : "BİN";
            actText = null;
        }

        void PlaceAct(string text)
        {
            if (text == actText) return;
            actText = text;
            act.Label.text = text;
            act.Label.fontSize = 16;
            float width = Mathf.Max(64f, Mathf.Ceil(act.Label.preferredWidth) + 28f);
            if (metrics.Compact) Place(act, 210f, inCar ? 172f : 104f, width, 64f, 32f, 16);
            else Place(act, 34f, inCar ? 294f : 206f, width, 64f, 32f, 16);
        }

        void Show(Button button, bool shown)
        {
            if (button.Shown == shown && button.Rect.gameObject.activeSelf == shown) return;
            button.Shown = shown;
            button.Rect.gameObject.SetActive(shown);
            if (!shown && button.Finger >= 0) LetGo(button);
        }

        void Refresh()
        {
            bool driving = game.Player.Human.Car != null;
            if (driving != inCar)
            {
                inCar = driving;
                Arrange();
            }
            Show(aim, !inCar);
            Show(gun, !inCar);
            Show(reload, !inCar);
            Show(gas, inCar);
            Show(brake, inCar);
            Show(handbrake, inCar);
            Show(horn, inCar);
            Show(fire, true);
            Show(car, inCar || game.Shops.CarInReach);
            var offer = game.Shops.Current;
            if (offer != null) PlaceAct(offer.Button);
            Show(act, offer != null);
            foreach (var b in buttons) Light(b, b.Finger >= 0 || b == aim && input.AimToggle);
        }

        static void Light(Button button, bool lit)
        {
            if (button.Lit == lit) return;
            button.Lit = lit;
            button.Fill.color = lit ? Palette.Ink : button.Color;
            button.Label.color = lit ? Palette.Dark : Palette.Ink;
            button.Shadow.enabled = !lit; // dark letters would look smeared
        }

        /* ---------- fingers ---------- */

        /// <summary>Reads all fingers; call once per frame while playing.</summary>
        public void Update()
        {
            if (!metrics.Touch) return;
            Refresh();
            int count = Input.touchCount;
            for (int i = 0; i < count; i++)
            {
                var touch = Input.GetTouch(i);
                Vector2 at = touch.position / metrics.Scale;
                if (touch.phase == TouchPhase.Began) Down(touch.fingerId, at);
                else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) Up(touch.fingerId, at, touch.phase == TouchPhase.Ended);
                else Drag(touch.fingerId, at);
                if (game.Mode != GameMode.Play) return; // the tap opened a page
            }
            ForgetLostFingers(count);
        }

        void Down(int finger, Vector2 at)
        {
            if (StartTap(finger, at, pauseArea, game.Pause) || !game.Camera.IsCloseUp && StartTap(finger, at, mapArea, game.OpenMap)) return;
            var button = game.Camera.IsCloseUp ? null : ButtonAt(at);
            if (button != null)
            {
                button.Finger = finger;
                if (button == fire) fireLast = at;
                Light(button, true);
                button.Press();
            }
            else if (at.x < metrics.Width * StickZone && stickFinger < 0)
            {
                stickFinger = finger;
                stickStart = at;
                pad.anchoredPosition = new Vector2(at.x - metrics.Left, at.y - metrics.Bottom);
                padGroup.alpha = 1f;
            }
            else if (lookFinger < 0)
            {
                lookFinger = finger;
                lookLast = at;
            }
        }

        bool StartTap(int finger, Vector2 at, Rect area, Action action)
        {
            if (!area.Contains(at)) return false;
            tapFinger = finger;
            tapArea = area;
            tapAction = action;
            return true;
        }

        /// <summary>The nearest visible button under the finger.</summary>
        Button ButtonAt(Vector2 at)
        {
            Button best = null;
            float bestDistance = Slop;
            foreach (var b in buttons)
            {
                if (!b.Shown || b.Finger >= 0) continue;
                // distance to a box with round corners
                float radius = b.Area.width == b.Area.height || b == act ? b.Area.height * .5f : 14f;
                float dx = Mathf.Max(0f, Mathf.Abs(at.x - b.Area.center.x) - (b.Area.width * .5f - radius));
                float dy = Mathf.Max(0f, Mathf.Abs(at.y - b.Area.center.y) - (b.Area.height * .5f - radius));
                float distance = MathX.Hypot(dx, dy) - radius;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = b;
            }
            return best;
        }

        void Drag(int finger, Vector2 at)
        {
            if (finger == stickFinger)
            {
                Vector2 way = at - stickStart;
                float length = way.magnitude;
                input.StickRun = length > RunBeyond;
                if (length > StickTravel) way *= StickTravel / length;
                nub.anchoredPosition = way;
                input.Stick = way / StickTravel;
            }
            else if (finger == lookFinger)
            {
                Vector2 way = (at - lookLast) * LookSpeed;
                input.AddLook(way.x, -way.y);
                lookLast = at;
            }
            else if (finger == fire.Finger)
            {
                Vector2 way = (at - fireLast) * FireLookSpeed;
                input.AddLook(way.x, -way.y);
                fireLast = at;
            }
        }

        void Up(int finger, Vector2 at, bool regular)
        {
            if (finger == stickFinger) ReleaseStick();
            if (finger == lookFinger) lookFinger = -1;
            foreach (var b in buttons)
                if (b.Finger == finger) LetGo(b);
            if (finger != tapFinger) return;
            tapFinger = -1;
            if (regular && tapArea.Contains(at)) tapAction();
        }

        void LetGo(Button button)
        {
            button.Finger = -1;
            button.Release?.Invoke();
        }

        void ReleaseStick()
        {
            stickFinger = -1;
            input.Stick = Vector2.zero;
            input.StickRun = false;
            nub.anchoredPosition = Vector2.zero;
            padGroup.alpha = PadAtRest;
        }

        /// <summary>A call or the notification centre can swallow the end of a touch.</summary>
        void ForgetLostFingers(int count)
        {
            if (stickFinger >= 0 && !IsDown(stickFinger, count)) ReleaseStick();
            if (lookFinger >= 0 && !IsDown(lookFinger, count)) lookFinger = -1;
            if (tapFinger >= 0 && !IsDown(tapFinger, count)) tapFinger = -1;
            foreach (var b in buttons)
                if (b.Finger >= 0 && !IsDown(b.Finger, count)) LetGo(b);
        }

        static bool IsDown(int finger, int count)
        {
            for (int i = 0; i < count; i++)
                if (Input.GetTouch(i).fingerId == finger) return true;
            return false;
        }

        /// <summary>Forgets all fingers when a page covers the game. The aim button keeps its state.</summary>
        public void ReleaseAll()
        {
            ReleaseStick();
            lookFinger = tapFinger = -1;
            foreach (var b in buttons)
                if (b.Finger >= 0) LetGo(b);
        }
    }
}
