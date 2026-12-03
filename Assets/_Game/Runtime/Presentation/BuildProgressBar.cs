using UnityEngine;

namespace GuardianOfDawn
{
    // The bar over a structure while it goes up (built, rebuilt or upgraded): a dark frame with a fill that runs
    // from amber to green as the work gets done, and a bright tip on the leading edge. Presentation only.
    public class BuildProgressBar : MonoBehaviour
    {
        private const float Width = 0.9f;
        private const float Height = 0.13f;
        private const float Border = 0.035f;

        private static readonly Color Frame = new Color(0.16f, 0.12f, 0.1f, 0.95f);
        private static readonly Color Back = new Color(0.32f, 0.26f, 0.2f, 0.95f);
        private static readonly Color Start = new Color(1f, 0.72f, 0.2f, 1f);
        private static readonly Color Done = new Color(0.45f, 0.9f, 0.35f, 1f);

        private SpriteRenderer fill;
        private SpriteRenderer shine;
        private SpriteRenderer tip;

        public static BuildProgressBar Show(Vector3 center)
        {
            var go = new GameObject("Build Progress");
            go.transform.position = center;
            var bar = go.AddComponent<BuildProgressBar>();
            float left = -Width * 0.5f;
            bar.Piece("Frame", left - Border, Width + Border * 2f, Height + Border * 2f, Frame, 0);
            bar.Piece("Back", left, Width, Height, Back, 1);
            bar.fill = bar.Piece("Fill", left, 0f, Height, Start, 2);
            // A lighter strip along the top of the fill, so it reads as a raised bar.
            bar.shine = bar.Piece("Shine", left, 0f, Height * 0.3f, new Color(1f, 1f, 1f, 0.35f), 3);
            bar.shine.transform.localPosition += new Vector3(0f, Height * 0.25f, 0f);
            bar.tip = bar.Piece("Tip", left, 0.04f, Height, new Color(1f, 1f, 0.85f, 0.9f), 4);
            bar.Set(0f);
            return bar;
        }

        public static void Hide(BuildProgressBar bar)
        {
            if (bar != null) Destroy(bar.gameObject);
        }

        public void Set(float progress)
        {
            progress = Mathf.Clamp01(progress);
            float left = -Width * 0.5f;
            float width = Width * progress;
            this.fill.transform.localScale = new Vector3(width, Height, 1f);
            this.fill.color = Color.Lerp(Start, Done, progress);
            this.shine.transform.localScale = new Vector3(width, Height * 0.3f, 1f);
            this.tip.enabled = progress > 0.02f && progress < 0.99f;
            this.tip.transform.localPosition = new Vector3(left + Mathf.Max(0f, width - 0.04f), 0f, 0f);
            // A soft pulse on the tip, so the bar looks busy.
            Color tipColor = this.tip.color;
            tipColor.a = 0.6f + 0.35f * Mathf.Sin(Time.time * 14f);
            this.tip.color = tipColor;
        }

        private SpriteRenderer Piece(string name, float left, float width, float height, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(this.transform, false);
            go.transform.localPosition = new Vector3(left, 0f, 0f);
            go.transform.localScale = new Vector3(width, height, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = FxShapes.Square;
            renderer.color = color;
            renderer.sortingOrder = SortOrder.HealthBar + order;
            return renderer;
        }
    }
}
