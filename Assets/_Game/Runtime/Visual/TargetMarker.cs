using UnityEngine;

namespace GuardianOfDawn
{
    // A pulsing ring drawn on a structure that light is about to hit (storm, convergence, the Living Prism), so
    // every dangerous attack is telegraphed (GDD 4.4: marked 10 s ahead; GDD 5.3: warnings of at least 2 s).
    // The ring fills as the countdown runs out.
    public class TargetMarker : MonoBehaviour
    {
        private static Sprite ringSprite;

        private SpriteRenderer ring;
        private SpriteRenderer fill;
        private float duration;
        private float elapsed;

        /// <summary>Puts a marker on <paramref name="target"/> for <paramref name="seconds"/> (it stays until destroyed).</summary>
        public static TargetMarker Show(Transform target, Color color, float seconds)
        {
            var go = new GameObject("Target Marker");
            go.transform.SetParent(target, false);
            go.transform.localPosition = Vector3.zero;
            var marker = go.AddComponent<TargetMarker>();
            marker.duration = Mathf.Max(0.01f, seconds);
            marker.ring = marker.CreateLayer("Ring", color, 0.9f, SortOrder.Tracer + 11);
            marker.fill = marker.CreateLayer("Fill", new Color(color.r, color.g, color.b, 0.35f), 0f, SortOrder.Tracer + 10);
            return marker;
        }

        public static void Hide(TargetMarker marker)
        {
            if (marker != null) Destroy(marker.gameObject);
        }

        private SpriteRenderer CreateLayer(string layerName, Color color, float scale, int order)
        {
            var layer = new GameObject(layerName);
            layer.transform.SetParent(this.transform, false);
            layer.transform.localScale = Vector3.one * scale;
            var renderer = layer.AddComponent<SpriteRenderer>();
            renderer.sprite = Ring();
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        private void Update()
        {
            this.elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(this.elapsed / this.duration);
            float pulse = 0.9f + 0.08f * Mathf.Sin(this.elapsed * 10f);
            this.ring.transform.localScale = Vector3.one * pulse;
            this.fill.transform.localScale = Vector3.one * (0.9f * progress);
        }

        // A soft ring texture made once at runtime, so the marker needs no art asset.
        private static Sprite Ring()
        {
            if (ringSprite != null) return ringSprite;

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float centre = (size - 1) / 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Mathf.Sqrt((x - centre) * (x - centre) + (y - centre) * (y - centre)) / centre;
                    float alpha = Mathf.Clamp01(1f - Mathf.Abs(distance - 0.85f) / 0.15f);
                    if (distance < 0.7f) alpha = Mathf.Max(alpha, 0.25f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            texture.Apply();
            // 64 px over 64 px per unit = 1 unit across, one build tile.
            ringSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return ringSprite;
        }
    }
}
