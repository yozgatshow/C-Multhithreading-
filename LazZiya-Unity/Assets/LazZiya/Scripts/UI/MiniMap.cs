using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LazZiya
{
    /// <summary>The round map: it turns with the camera, the arrow is Ziya.</summary>
    public sealed class MiniMap
    {
        // the original drew on a canvas of 300 pixels; its sizes are converted from there
        const float Reference = 300f;
        const float ScaleOnFoot = 1.9f, ScaleInCar = 1.35f;

        sealed class Dot
        {
            public Image Rim, Core;
        }

        static readonly Color PoliceColor = Palette.Rgb(0x5d8fd8), AllyColor = Palette.Rgb(0x8fc19a);

        readonly Game game;
        readonly RectTransform window, turning, map, arrow;
        readonly Image mask, outline, rim;
        readonly List<Dot> dots = new List<Dot>();
        int used;
        float size, metre;   // side of the window and length of a metre in layout pixels
        Vector3 center;

        public RectTransform Area { get; }

        public MiniMap(Game game, Transform parent, Texture mapTexture)
        {
            this.game = game;
            Area = Ui.Rect("Küçük harita", parent);
            Ui.Isolate(Area);
            mask = Ui.Picture("Cam", Area, null, Palette.Rgb(0x0d1a20));
            window = mask.Area();
            window.Stretch();
            mask.gameObject.AddComponent<Mask>();
            turning = Ui.Rect("Dönen", window).Anchor(.5f, .5f).Box(0f, 0f, 0f, 0f);
            var image = Ui.Rect("Harita", turning).gameObject.AddComponent<RawImage>();
            image.texture = mapTexture;
            image.raycastTarget = false;
            map = image.rectTransform;
            map.Anchor(.5f, .5f);
            arrow = Ui.Picture("Ok", Area, UiArt.Arrow, Palette.Ink).Area();
            arrow.Anchor(.5f, .5f);
            outline = Ui.Picture("Çerçeve", Area, null, Palette.Glass(0x100c0a, .9f));
            rim = Ui.Picture("İnce çerçeve", Area, null, Palette.Glass(0xefe6d2, .53f, .1f));
            outline.Area().Stretch();
            rim.Area().Stretch();
        }

        public void Layout(float side)
        {
            size = side;
            float k = side / Reference;
            Shape(mask, UiArt.Fill(side * .5f));
            Shape(outline, UiArt.Frame(side * .5f, Mathf.Max(1.5f, 4f * k)));
            Shape(rim, UiArt.Frame(side * .5f, Mathf.Max(.8f, 1.5f * k)));
            arrow.Box(0f, 0f, 20f * k * 1.15f, 20f * k * 1.15f);
        }

        static void Shape(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
        }

        public void Update()
        {
            var player = game.Player.Human;
            var car = player.Car;
            metre = (car != null ? ScaleInCar : ScaleOnFoot) * size / Reference;
            center = car != null ? car.Position : player.Pos;
            float view = game.Camera.Yaw * Mathf.Rad2Deg;
            turning.localRotation = Quaternion.Euler(0f, 0f, view);
            float side = CityMap.WorldSize * metre;
            map.Box(-center.x * metre, -center.z * metre, side, side);
            arrow.localRotation = Quaternion.Euler(0f, 0f, view - (car != null ? car.Yaw : player.Yaw) * Mathf.Rad2Deg);

            used = 0;
            if (game.Police.Heat >= 1f) ShowPolice();
            var humans = game.People.Humans;
            for (int i = 0; i < humans.Count; i++)
                if (humans[i].Kind == HumanKind.Ally && !humans[i].Dead) Mark(humans[i].Pos.x, humans[i].Pos.z, 5f, AllyColor, false);
            ShowBlips();
            for (int i = used; i < dots.Count; i++) SetActive(dots[i], false);
        }

        void ShowPolice()
        {
            var humans = game.People.Humans;
            for (int i = 0; i < humans.Count; i++)
                if (humans[i].Kind == HumanKind.Cop && !humans[i].Dead) Mark(humans[i].Pos.x, humans[i].Pos.z, 5f, PoliceColor, false);
            var cars = game.Fleet.Cars;
            for (int i = 0; i < cars.Count; i++)
                if (cars[i].Driver != null && cars[i].Driver.Cop) Mark(cars[i].X, cars[i].Z, 6.5f, PoliceColor, false);
        }

        /// <summary>Destinations outside the window stick to its edge.</summary>
        void ShowBlips()
        {
            var blips = game.Blips.All;
            float edge = (Reference * .5f - 12f) * size / Reference / metre;
            for (int i = 0; i < blips.Count; i++)
            {
                var blip = blips[i];
                if (blip.Hidden) continue;
                var p = blip.Position;
                float dx = p.x - center.x, dz = p.z - center.z, d = MathX.Hypot(dx, dz);
                if (d > edge)
                {
                    dx *= edge / d;
                    dz *= edge / d;
                }
                Mark(center.x + dx, center.z + dz, blip.IsDestination ? 8f : 5.5f, blip.Color, blip.IsDestination);
            }
        }

        void Mark(float x, float z, float radius, Color color, bool rimmed)
        {
            if (used == dots.Count)
            {
                var rimImage = Ui.Picture("Nokta", turning, UiArt.Disc, Palette.Ink);
                var core = Ui.Picture("Renk", rimImage.transform, UiArt.Disc, color);
                rimImage.Area().Anchor(.5f, .5f);
                core.Area().Anchor(.5f, .5f);
                dots.Add(new Dot { Rim = rimImage, Core = core });
            }
            var dot = dots[used++];
            SetActive(dot, true);
            // a little larger than the original, whose canvas was twice as dense
            float side = radius * 2f * size / Reference * 1.15f;
            dot.Rim.color = rimmed ? Palette.Ink : color;
            dot.Core.color = color;
            dot.Rim.Area().Box((x - center.x) * metre, (z - center.z) * metre, side + (rimmed ? 1.4f : 0f), side + (rimmed ? 1.4f : 0f));
            dot.Core.Area().Box(0f, 0f, side, side);
        }

        static void SetActive(Dot dot, bool active)
        {
            if (dot.Rim.gameObject.activeSelf != active) dot.Rim.gameObject.SetActive(active);
        }
    }
}
