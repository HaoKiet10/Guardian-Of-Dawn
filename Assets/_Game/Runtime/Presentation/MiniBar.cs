using UnityEngine;

namespace GuardianOfDawn
{
    // A small health bar over one soldier or tower: a dark frame and a fill that shortens to the left.
    public class MiniBar : MonoBehaviour
    {
        private const float Border = 0.018f;
        private static readonly Color Frame = new Color32(0x2c, 0x22, 0x40, 0xff);
        private static readonly Color Back = new Color32(0x5b, 0x4b, 0x6e, 0xff);

        private Transform fill;
        private SpriteRenderer fillRenderer;
        private float width;
        private float height;

        public bool Visible => this.gameObject.activeSelf;
        public float Share { get; private set; } = 1f;

        public static MiniBar Over(Transform owner, float width, float height)
        {
            var go = new GameObject("Health Bar");
            go.transform.SetParent(owner, false);
            var bar = go.AddComponent<MiniBar>();
            bar.width = width;
            bar.height = height;
            float left = -width * 0.5f;
            bar.Piece("Frame", left - Border, width + Border * 2f, height + Border * 2f, Frame, 0);
            bar.Piece("Back", left, width, height, Back, 1);
            bar.fillRenderer = bar.Piece("Fill", left, width, height, Color.white, 2);
            bar.fill = bar.fillRenderer.transform;
            return bar;
        }

        // `up`: height over the owner's feet.
        public void Set(float share, bool visible, float up, Color color)
        {
            this.Share = Mathf.Clamp01(share);
            if (this.gameObject.activeSelf != visible) this.gameObject.SetActive(visible);
            if (!visible) return;
            this.transform.localPosition = new Vector3(0f, up, 0f);
            this.fill.localScale = new Vector3(this.width * this.Share, this.height, 1f);
            this.fillRenderer.color = color;
        }

        // Green, then amber, then red for the last third.
        public static Color HealthColor(float share) =>
            share > 0.67f ? new Color32(0x73, 0xe6, 0x59, 0xff) : share > 0.34f ? new Color32(0xff, 0xcf, 0x57, 0xff) : new Color32(0xff, 0x5a, 0x3d, 0xff);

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
