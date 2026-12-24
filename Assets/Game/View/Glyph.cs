using Hexpunk.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexpunk.View
{
    public enum Icon { Habitat, Industry, Commerce, Food, Fun, Park, Science, Road, Maglev, Any, People, Cards, Recycle, Bolt, Star, Check, Cross }

    /// Small line icons, drawn as vectors so they stay sharp on any screen.
    public sealed class Glyph : VisualElement
    {
        Icon icon; Color color;
        public Glyph(Icon icon, Color color, float size = 22f)
        {
            this.icon = icon; this.color = color;
            style.width = size; style.height = size; style.flexShrink = 0;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public static Icon Of(Need n)
        {
            switch (n)
            {
                case Need.Jobs: return Icon.Industry;
                case Need.Food: return Icon.Food;
                case Need.Goods: return Icon.Commerce;
                case Need.Fun: return Icon.Fun;
                case Need.Green: return Icon.Park;
                default: return Icon.Maglev;
            }
        }

        public static Color ColorOf(Need n) => Palette.Main[(int)Of(n)];

        public void Set(Icon i, Color c) { icon = i; color = c; MarkDirtyRepaint(); }

        void Draw(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            float s = contentRect.width / 24f;
            p.strokeColor = color; p.fillColor = color; p.lineWidth = 2.1f * s; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            void Line(params float[] v)
            {
                p.BeginPath(); p.MoveTo(new Vector2(v[0], v[1]) * s);
                for (int i = 2; i < v.Length; i += 2) p.LineTo(new Vector2(v[i], v[i + 1]) * s);
                p.Stroke();
            }
            void Loop(params float[] v)
            {
                p.BeginPath(); p.MoveTo(new Vector2(v[0], v[1]) * s);
                for (int i = 2; i < v.Length; i += 2) p.LineTo(new Vector2(v[i], v[i + 1]) * s);
                p.ClosePath(); p.Stroke();
            }
            void Ring(float x, float y, float r, bool fill = false)
            {
                p.BeginPath(); p.Arc(new Vector2(x, y) * s, r * s, 0f, 360f);
                if (fill) p.Fill(); else p.Stroke();
            }
            switch (icon)
            {
                case Icon.Habitat: Loop(3, 12, 12, 4, 21, 12, 18, 12, 18, 20, 6, 20, 6, 12); Line(12, 20, 12, 15); break;
                case Icon.Industry: Loop(3, 20, 3, 10, 9, 14, 9, 10, 15, 14, 15, 4, 20, 4, 20, 20); break;
                case Icon.Commerce: Loop(5, 9, 19, 9, 20, 20, 4, 20); p.BeginPath(); p.Arc(new Vector2(12, 9) * s, 4 * s, 180f, 360f); p.Stroke(); break;
                case Icon.Food: Line(12, 21, 12, 9); Loop(12, 13, 6, 11, 4, 5, 10, 7); Loop(12, 10, 18, 9, 20, 3, 14, 4); break;
                case Icon.Fun: Loop(12, 3, 14.6f, 9, 21, 9.6f, 16, 14, 17.6f, 20.4f, 12, 17, 6.4f, 20.4f, 8, 14, 3, 9.6f, 9.4f, 9); break;
                case Icon.Park: Line(12, 21, 12, 14); Loop(12, 3, 18, 14, 6, 14); break;
                case Icon.Science: Line(9, 3, 15, 3); Loop(10, 3, 10, 9, 4.5f, 19, 6, 21, 18, 21, 19.5f, 19, 14, 9, 14, 3); Line(7.5f, 15, 16.5f, 15); break;
                case Icon.Road: Line(8, 3, 4, 21); Line(16, 3, 20, 21); Line(12, 4, 12, 7); Line(12, 11, 12, 14); Line(12, 18, 12, 21); break;
                case Icon.Maglev: Loop(6, 4, 18, 4, 19, 15, 16, 17, 8, 17, 5, 15); Line(5.5f, 11, 18.5f, 11); Line(3, 21, 21, 21); break;
                case Icon.Any: Loop(12, 2.5f, 20.5f, 7.2f, 20.5f, 16.8f, 12, 21.5f, 3.5f, 16.8f, 3.5f, 7.2f); Ring(12, 12, 3, true); break;
                case Icon.People: Ring(12, 8, 4); p.BeginPath(); p.Arc(new Vector2(12, 21) * s, 7.5f * s, 180f, 360f); p.Stroke(); break;
                case Icon.Cards: Loop(7, 6, 19, 6, 19, 21, 7, 21); Line(4, 17, 4, 3, 15, 3); break;
                case Icon.Recycle: p.BeginPath(); p.Arc(new Vector2(12, 12) * s, 8 * s, -60f, 200f); p.Stroke(); Line(16.5f, 1.5f, 16.5f, 6, 12, 6.5f); break;
                case Icon.Bolt: Loop(13, 2, 5, 14, 11, 14, 10, 22, 19, 9, 13, 9); break;
                case Icon.Check: p.lineWidth = 3.6f * s; Line(4, 13, 10, 19, 20, 5); break;
                case Icon.Cross: p.lineWidth = 3.6f * s; Line(6, 6, 18, 18); Line(18, 6, 6, 18); break;
                case Icon.Star: Loop(12, 3, 21, 12, 12, 21, 3, 12); break;
            }
        }
    }

    /// The round mood gauge.
    public sealed class Gauge : VisualElement
    {
        public float Value = 0.5f;
        public Gauge() { generateVisualContent += Draw; pickingMode = PickingMode.Ignore; }

        void Draw(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            var c = contentRect.center; float r = contentRect.width * 0.5f - 7f;
            p.lineCap = LineCap.Round;
            p.lineWidth = 9f; p.strokeColor = new Color(1, 1, 1, 0.1f);
            p.BeginPath(); p.Arc(c, r, 135f, 405f); p.Stroke();
            p.strokeColor = Palette.MoodColor(Value);
            p.BeginPath(); p.Arc(c, r, 135f, 135f + 270f * Mathf.Clamp(Value, 0.01f, 1f)); p.Stroke();
        }
    }
}
