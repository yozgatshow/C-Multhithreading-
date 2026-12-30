using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LazZiya
{
    /// <summary>The whole town on one sheet.</summary>
    public sealed class MapPage : Page
    {
        // sizes of the original drawing, which was 1000 pixels wide
        const float Reference = 1000f;

        sealed class Pin
        {
            public RectTransform Root;
            public Image Dot;
            public Text Label;
            public Vector3 Place;
        }

        static readonly Color Edge = Palette.Rgb(0x120d0a), Words = Palette.Rgb(0xf0e7d4), RouteColor = Palette.Rgb(0xff5a4e);

        readonly Text title;
        readonly MenuButton close;
        readonly RectTransform map;
        readonly List<Pin> pins = new List<Pin>();
        readonly Pin route, you;

        public MapPage(Game game, Transform parent, Texture mapTexture) : base(game, parent, "Harita")
        {
            var image = Ui.Rect("Harita", root).gameObject.AddComponent<RawImage>();
            image.texture = mapTexture;
            image.raycastTarget = false;
            map = image.rectTransform;
            title = Ui.Label("Başlık", root, UiArt.Display, 28, Palette.Ink, TextAnchor.UpperLeft, false);
            title.text = "Karaliman";
            close = Ui.Button("Kapat", root, game.CloseMap);

            var places = game.City.Places;
            AddPin("Zöboslai", places.Club.Pos, Blips.Red);
            AddPin("Silahçı", places.Gunsmith.Pos, Blips.Steel);
            AddPin("Lokanta", places.Restaurant.Pos, Blips.Green);
            AddPin("Garaj", places.Garage.Pos, Blips.Brass);
            AddPin("Kuzgun Oteli", places.Hotel.Pos, Blips.Dust);
            AddPin("Depo", places.Yard.Pos, Blips.Dust);
            route = AddPin("Hedef", Vector3.zero, RouteColor);
            you = AddPin("Sen", Vector3.zero, Palette.Ink);
        }

        Pin AddPin(string words, Vector3 place, Color color)
        {
            var pin = new Pin { Root = Ui.Rect(words, map), Place = place };
            pin.Root.Anchor(.5f, .5f);
            var edge = Ui.Picture("Kenar", pin.Root, UiArt.Disc, Edge);
            edge.Area().Anchor(.5f, .5f);
            pin.Dot = Ui.Picture("Nokta", pin.Root, UiArt.Disc, color);
            pin.Dot.Area().Anchor(.5f, .5f);
            pin.Label = Ui.Label("Yazı", pin.Root, UiArt.SemiBold, 16, Words, TextAnchor.LowerCenter, false);
            var outline = pin.Label.gameObject.AddComponent<Outline>();
            outline.effectColor = Edge;
            outline.effectDistance = new Vector2(1f, -1f);
            pin.Label.text = words;
            pin.Label.Area().Anchor(.5f, .5f, .5f, 0f);
            pins.Add(pin);
            return pin;
        }

        public override void Show(bool visible)
        {
            if (visible)
            {
                var target = game.Missions.Route;
                route.Root.gameObject.SetActive(target != null);
                if (target != null) route.Place = target.Position;
                var player = game.Player.Human;
                you.Place = player.Car != null ? player.Car.Position : player.Pos;
            }
            base.Show(visible);
        }

        protected override void Layout(in UiMetrics m)
        {
            float width = m.Width - m.Left - m.Right, height = m.Height - m.Top - m.Bottom;
            float side = Mathf.Min(height - 16f, width - 2f * 120f);
            map.Anchor(.5f, .5f).Box((m.Left - m.Right) * .5f, (m.Bottom - m.Top) * .5f, side, side);
            Put(title.Area(), m.Left + 14f, m.Top + 14f, 200f, 34f);
            close.Rect.Anchor(1f, 1f).Box(-m.Right - 14f, -m.Top - 14f, close.Width, m.Compact ? 44f : 50f);

            float k = side / Reference, metre = side / CityMap.WorldSize, dot = Mathf.Max(20f * k, 9f), edge = dot + Mathf.Max(3f * k, 1.6f);
            foreach (var pin in pins)
            {
                pin.Root.Box(pin.Place.x * metre, pin.Place.z * metre, 0f, 0f);
                pin.Dot.Area().Box(0f, 0f, dot, dot);
                ((RectTransform)pin.Root.GetChild(0)).Box(0f, 0f, edge, edge);
                pin.Label.fontSize = Mathf.RoundToInt(Mathf.Max(26f * k, 13f));
                pin.Label.Area().Box(0f, dot * .5f + 1f, 160f, pin.Label.fontSize * 1.25f);
            }
        }
    }
}
