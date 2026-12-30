using UnityEngine;
using UnityEngine.UI;

namespace LazZiya
{
    /// <summary>Four short lines; they turn and swell for a moment on a hit, red when it was the last one.</summary>
    public sealed class Crosshair
    {
        const float Size = 26f, Length = 8.3f, Thickness = 2f, MarkTime = .14f;

        readonly RectTransform root;
        readonly Image[] lines = new Image[4];
        readonly Color normal = Palette.Glass(0xefe6d2, .82f), kill = Palette.Rgb(0xff4a42);
        float markLeft;

        public Crosshair(Transform parent)
        {
            root = Ui.Rect("Nişangâh", parent).Anchor(.5f, .5f).Box(0f, 0f, Size, Size);
            const float reach = (Size - Length) * .5f;
            for (int i = 0; i < 4; i++)
            {
                bool upright = i < 2;
                float side = i % 2 == 0 ? 1f : -1f;
                lines[i] = Ui.Block("Çizgi", root, normal);
                lines[i].Area().Anchor(.5f, .5f).Box(upright ? 0f : side * reach, upright ? side * reach : 0f, upright ? Thickness : Length, upright ? Length : Thickness);
                var shadow = lines[i].gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, .7f);
                shadow.effectDistance = new Vector2(.5f, -.5f);
            }
            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
        }

        public void Mark(bool killed)
        {
            markLeft = MarkTime;
            root.localRotation = Quaternion.Euler(0f, 0f, 45f);
            root.localScale = new Vector3(1.15f, 1.15f, 1f);
            foreach (var line in lines) line.color = killed ? kill : normal;
        }

        public void Step(float dt)
        {
            if (markLeft <= 0f || (markLeft -= dt) > 0f) return;
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one;
            foreach (var line in lines) line.color = normal;
        }
    }
}
