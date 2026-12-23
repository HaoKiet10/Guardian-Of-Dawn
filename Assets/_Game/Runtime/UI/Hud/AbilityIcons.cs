using UnityEngine;

namespace GuardianOfDawn.UI
{
    // Pictures for the ability tiles that have no painted art yet, drawn once in code: a glowing plus sign for
    // Hồi máu toàn quân, on its own dark backdrop.
    public static class AbilityIcons
    {
        private const int Size = 128;

        private static Sprite healIcon, healBack;

        public static Sprite HealIcon => healIcon != null ? healIcon : healIcon = Draw(HealPixel);
        public static Sprite HealBack => healBack != null ? healBack : healBack = Draw((x, y) => Backdrop(x, y, new Color(0.05f, 0.2f, 0.1f), new Color(0.02f, 0.06f, 0.04f)));

        private delegate Color Pixel(float x, float y);

        // x and y run from -1 to 1 across the picture.
        private static Sprite Draw(Pixel pixel)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                pixels[y * Size + x] = pixel((x + 0.5f) / Size * 2f - 1f, (y + 0.5f) / Size * 2f - 1f);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Color Backdrop(float x, float y, Color middle, Color edge)
        {
            float r = Mathf.Clamp01(Mathf.Sqrt(x * x + y * y) / 1.3f);
            return Color.Lerp(middle, edge, r);
        }

        private static Color Over(Color under, Color over)
        {
            float a = over.a + under.a * (1f - over.a);
            if (a <= 0f) return Color.clear;
            Color c = (over * over.a + under * under.a * (1f - over.a)) / a;
            c.a = a;
            return c;
        }

        private static Color HealPixel(float x, float y)
        {
            Color green = MassHeal.HealColor;
            float dx = Mathf.Abs(x), dy = Mathf.Abs(y);
            // Distance outside the plus sign (bars 0.62 long, 0.2 thick); 0 inside it.
            float outH = Mathf.Max(0f, Mathf.Max(dx - 0.62f, dy - 0.2f));
            float outV = Mathf.Max(0f, Mathf.Max(dx - 0.2f, dy - 0.62f));
            float outside = Mathf.Min(outH, outV);
            Color glow = green;
            glow.a = Mathf.Clamp01(1f - outside / 0.28f) * 0.55f;
            Color c = glow;
            if (outside <= 0.02f)
            {
                // The sign itself: white in the middle, green toward its edges.
                float inner = Mathf.Min(0.62f - Mathf.Max(dx, dy), 0.2f - Mathf.Min(dx, dy));
                Color sign = Color.Lerp(green, Color.white, Mathf.Clamp01(inner / 0.12f));
                sign.a = Mathf.Clamp01((0.02f - outside) / 0.02f);
                c = Over(c, sign);
            }
            return c;
        }
    }
}
