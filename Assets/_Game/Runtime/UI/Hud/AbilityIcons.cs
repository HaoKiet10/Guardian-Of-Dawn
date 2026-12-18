using UnityEngine;

namespace GuardianOfDawn.UI
{
    // The ability icons of the map prototype (abilityIcon() in Docs/Final Project/Guardian of Dawn - Map
    // Prototype.html), painted once at runtime on its 48-unit grid (y down): a radial disc in the ability's
    // colours with a faint inner rim, and the symbol on top with a dark ink outline.
    public static class AbilityIcons
    {
        private const int Size = 192;
        private const float Grid = Size / 48f;
        private static readonly Color Ink = new Color(0x1a / 255f, 0x13 / 255f, 0x28 / 255f);

        private static Sprite bolt;
        private static Sprite sun;

        private static readonly Vector2[] BoltShape =
        {
            new Vector2(28, 6), new Vector2(13, 27), new Vector2(22, 27), new Vector2(18, 43),
            new Vector2(35, 19), new Vector2(26, 19), new Vector2(31, 6),
        };

        // Bão sét: a white-to-yellow bolt on a blue disc.
        public static Sprite Bolt => bolt != null ? bolt : (bolt = Paint("Lightning Storm Icon", Hex(0x5a7ad0), Hex(0x16204a), (p, c) =>
        {
            float edge = EdgeDistance(BoltShape, p);
            bool inside = Inside(BoltShape, p);
            if (!inside && edge >= 0.8f) return c;
            return inside && edge >= 0.8f ? Color.Lerp(Color.white, Hex(0xffe27a), Mathf.InverseLerp(6f, 43f, p.y)) : Ink;
        }));

        // Gương hội tụ: ten pale rays round a white-gold sun on an orange disc.
        public static Sprite Sun => sun != null ? sun : (sun = Paint("Sun Mirror Icon", Hex(0xffbe5a), Hex(0x5a260e), (p, c) =>
        {
            Vector2 d = p - new Vector2(24f, 24f);
            float r = d.magnitude;
            if (r <= 8.5f)
            {
                if (r > 8.5f - 1.4f) return Ink;
                float g = Mathf.Clamp01(Vector2.Distance(p, new Vector2(21f, 21f)) / 9f);
                return g < 0.5f ? Color.Lerp(Color.white, Hex(0xffd25a), g * 2f) : Color.Lerp(Hex(0xffd25a), Hex(0xf08a2a), g * 2f - 1f);
            }
            // A ray: a thin triangle from radius 10 (half-width 0.16 rad) to its tip at 18.
            if (r >= 10f && r <= 18f)
            {
                float a = Mathf.Atan2(d.y, d.x);
                float step = Mathf.PI / 5f;
                float off = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, Mathf.Round(a / step) * step * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
                float half = 0.16f * (18f - r) / 8f * 10f / r;
                if (off <= half) return Hex(0xfff0b0);
            }
            return c;
        }));

        private static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f);

        private static Sprite Paint(string name, Color light, Color deep, System.Func<Vector2, Color, Color> symbol)
        {
            var pixels = new Color[Size * Size];
            for (int py = 0; py < Size; py++)
            for (int px = 0; px < Size; px++)
            {
                var p = new Vector2((px + 0.5f) / Grid, (Size - py - 0.5f) / Grid);
                float r = Vector2.Distance(p, new Vector2(24f, 24f));
                var c = new Color(0f, 0f, 0f, 0f);
                if (r <= 24f)
                {
                    float g = Mathf.Clamp01((Vector2.Distance(p, new Vector2(17f, 15f)) - 2f) / 28f);
                    c = Color.Lerp(light, deep, g);
                    c.a = Mathf.Clamp01((24f - r) * Grid);
                    if (Mathf.Abs(r - 21.5f) < 0.5f) c = Color.Lerp(c, Color.white, 0.22f);
                }
                Color s = symbol(p, c);
                if (s != c) s.a = 1f;
                pixels[py * Size + px] = s;
            }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(pixels);
            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name;
            return sprite;
        }

        private static bool Inside(Vector2[] shape, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = shape.Length - 1; i < shape.Length; j = i++)
            {
                Vector2 a = shape[i], b = shape[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        private static float EdgeDistance(Vector2[] shape, Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0, j = shape.Length - 1; i < shape.Length; j = i++)
            {
                Vector2 a = shape[j], ab = shape[i] - shape[j];
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }
    }
}
