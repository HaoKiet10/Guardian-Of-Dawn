using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The tutorial's dimmer (GDD 9.5): a dark veil over the whole screen with soft lit holes where the current
    // step points, so the eye goes straight to them. It also takes every click that is not inside a hole the
    // step marks as usable, so the player can only press what the tutorial asks for; the tutorial panel sits
    // above it and always stays clickable.
    //
    // The veil is a small texture drawn on the CPU (a soft-edged rounded-rect cut-out per hole) and stretched over
    // the screen, so no custom shader is needed and it looks the same on every platform. It is redrawn only when
    // the holes move; when a step changes, the holes glide to their new place.
    [RequireComponent(typeof(RawImage))]
    public class TutorialSpotlight : MonoBehaviour, ICanvasRaycastFilter
    {
        private struct Hole
        {
            public Rect rect;
            public float radius;
            public bool usable;
        }

        // One texel per this many canvas pixels: the edges are soft anyway, and a small texture redraws fast.
        private const float PixelsPerTexel = 6f;
        // Width of the soft edge, in canvas pixels.
        private const float Feather = 26f;
        private const float GlideSpeed = 14f;
        private const float FadeSpeed = 5f;

        private RawImage image;
        private RectTransform rectTransform;
        private Texture2D texture;
        private Color32[] pixels;
        private readonly List<Hole> wanted = new List<Hole>();
        private readonly List<Hole> shown = new List<Hole>();
        private readonly List<Hole> drawn = new List<Hole>();
        private Vector2 drawnSize;
        private float targetAlpha;
        private float alpha;
        private Color tint = Color.black;

        public void Setup(Color veil)
        {
            this.tint = veil;
            this.image = GetComponent<RawImage>();
            this.rectTransform = (RectTransform)this.transform;
            this.image.color = new Color(veil.r, veil.g, veil.b, 0f);
            this.image.raycastTarget = false;
        }

        private void OnDestroy()
        {
            if (this.texture != null) Destroy(this.texture);
        }

        // ---------- what the step asks for, every frame ----------

        public void Begin() => this.wanted.Clear();

        // A lit hole over `rect` (in this object's local space, which is the overlay's). `usable`: clicks inside
        // reach what is under it; otherwise the hole is only for looking.
        public void Add(Rect rect, float radius, bool usable)
        {
            this.wanted.Add(new Hole { rect = rect, radius = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f), usable = usable });
        }

        // `dim` 0 lifts the veil and lets every click through.
        public void End(float dim) => this.targetAlpha = Mathf.Clamp01(dim);

        public bool HasUsableHole
        {
            get
            {
                foreach (Hole hole in this.wanted)
                {
                    if (hole.usable) return true;
                }
                return false;
            }
        }

        // ---------- clicks ----------

        // The veil takes a click unless it falls in a usable hole (then the HUD or the map below gets it).
        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (this.targetAlpha <= 0f) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(this.rectTransform, screenPoint, eventCamera, out Vector2 local)) return true;
            foreach (Hole hole in this.wanted)
            {
                if (hole.usable && Distance(local, hole) <= 0f) return false;
            }
            return true;
        }

        // ---------- drawing ----------

        private void LateUpdate()
        {
            if (this.image == null) return;
            float dt = Time.unscaledDeltaTime;

            this.alpha = Mathf.MoveTowards(this.alpha, this.targetAlpha, dt * FadeSpeed);
            this.image.color = new Color(this.tint.r, this.tint.g, this.tint.b, this.alpha);
            this.image.raycastTarget = this.targetAlpha > 0f;
            if (this.alpha <= 0f && this.targetAlpha <= 0f)
            {
                // Nothing to see: the next veil starts from where the step wants it, with no glide from stale holes.
                this.shown.Clear();
                return;
            }

            Glide(dt);
            Vector2 size = this.rectTransform.rect.size;
            if (size.x < 1f || size.y < 1f) return;
            if (this.texture == null || size != this.drawnSize || !SameAs(this.drawn, this.shown)) Draw(size);
        }

        // Holes slide from where they were to where the step wants them; a different number of holes snaps.
        private void Glide(float dt)
        {
            if (this.shown.Count != this.wanted.Count)
            {
                this.shown.Clear();
                this.shown.AddRange(this.wanted);
                return;
            }
            float t = 1f - Mathf.Exp(-GlideSpeed * dt);
            for (int i = 0; i < this.shown.Count; i++)
            {
                Hole from = this.shown[i];
                Hole to = this.wanted[i];
                Vector2 min = Vector2.Lerp(from.rect.min, to.rect.min, t);
                Vector2 max = Vector2.Lerp(from.rect.max, to.rect.max, t);
                if ((to.rect.min - min).sqrMagnitude < 0.25f && (to.rect.max - max).sqrMagnitude < 0.25f)
                {
                    min = to.rect.min;
                    max = to.rect.max;
                }
                this.shown[i] = new Hole { rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y), radius = Mathf.Lerp(from.radius, to.radius, t), usable = to.usable };
            }
        }

        private void Draw(Vector2 size)
        {
            int width = Mathf.Max(8, Mathf.CeilToInt(size.x / PixelsPerTexel));
            int height = Mathf.Max(8, Mathf.CeilToInt(size.y / PixelsPerTexel));
            if (this.texture == null || this.texture.width != width || this.texture.height != height)
            {
                if (this.texture != null) Destroy(this.texture);
                this.texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    name = "Tutorial Spotlight",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontSave,
                };
                this.pixels = new Color32[width * height];
                this.image.texture = this.texture;
            }

            Rect area = this.rectTransform.rect;
            Vector2 texel = new Vector2(area.width / width, area.height / height);
            for (int y = 0; y < height; y++)
            {
                float ly = area.yMin + (y + 0.5f) * texel.y;
                for (int x = 0; x < width; x++)
                {
                    Vector2 local = new Vector2(area.xMin + (x + 0.5f) * texel.x, ly);
                    float cover = 1f;
                    foreach (Hole hole in this.shown)
                    {
                        float d = Distance(local, hole);
                        if (d >= Feather) continue;
                        float k = Mathf.Clamp01(d / Feather);
                        cover = Mathf.Min(cover, k * k * (3f - 2f * k));
                        if (cover <= 0f) break;
                    }
                    this.pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(cover * 255f));
                }
            }
            this.texture.SetPixels32(this.pixels);
            this.texture.Apply(false);

            this.drawn.Clear();
            this.drawn.AddRange(this.shown);
            this.drawnSize = size;
        }

        // Signed distance from a point to a hole's rounded rectangle: negative inside.
        private static float Distance(Vector2 point, Hole hole)
        {
            Vector2 half = hole.rect.size * 0.5f;
            Vector2 q = new Vector2(Mathf.Abs(point.x - hole.rect.center.x), Mathf.Abs(point.y - hole.rect.center.y)) - half + Vector2.one * hole.radius;
            Vector2 outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f));
            return outside.magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - hole.radius;
        }

        private static bool SameAs(List<Hole> a, List<Hole> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if ((a[i].rect.min - b[i].rect.min).sqrMagnitude > 0.25f || (a[i].rect.max - b[i].rect.max).sqrMagnitude > 0.25f) return false;
                if (Mathf.Abs(a[i].radius - b[i].radius) > 0.5f) return false;
            }
            return true;
        }
    }
}
