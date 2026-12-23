using UnityEngine;

namespace GuardianOfDawn
{
    // Khiên cầu round one structure (TowerShield): a see-through sphere of light with a bright rim, a highlight
    // and a shimmer running round it. It pops up when raised, ripples and flashes where a blow lands on it
    // (Structure.ShieldBlocked), blinks faster and faster in its last seconds, and bursts into sparks when it ends.
    // Presentation only: whether the structure is covered is Structure.IsShielded.
    public class ShieldBubble : MonoBehaviour
    {
        private const float Diameter = 1.4f;
        private const float BodyHeight = 0.5f;
        private const float PopSeconds = 0.35f;
        private const float EndSeconds = 0.3f;
        private const float WarnSeconds = 5f;

        private static Sprite sphereSprite;
        private static Sprite arcSprite;

        private Structure structure;
        private Transform root;
        private SpriteRenderer sphere;
        private SpriteRenderer shimmer;
        private SpriteRenderer highlight;
        private float shownAt = float.NegativeInfinity;
        private float endedAt = float.NegativeInfinity;
        private float hitAt = float.NegativeInfinity;
        private bool up;

        // Puts the sphere on a structure that has just been shielded.
        public static void Show(Structure structure)
        {
            if (structure == null) return;
            ShieldBubble bubble = structure.GetComponent<ShieldBubble>();
            if (bubble == null) bubble = structure.gameObject.AddComponent<ShieldBubble>();
            bubble.Raise();
        }

        private void Awake()
        {
            this.structure = GetComponent<Structure>();
            this.root = new GameObject("Shield Bubble").transform;
            this.root.SetParent(this.transform, false);
            this.root.localPosition = new Vector3(0f, BodyHeight, 0f);
            this.sphere = Layer("Sphere", SphereSprite, 0);
            this.shimmer = Layer("Shimmer", ArcSprite, 1);
            this.highlight = Layer("Highlight", FxShapes.SoftDot, 2);
            // The root is scaled to the sphere's size, so these are shares of it.
            this.highlight.transform.localPosition = new Vector3(-0.3f, 0.28f, 0f);
            this.highlight.transform.localScale = new Vector3(0.32f, 0.2f, 1f);
            this.highlight.transform.localRotation = Quaternion.Euler(0f, 0f, 35f);
            this.root.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (this.structure != null) this.structure.ShieldBlocked += OnBlocked;
        }

        private void OnDisable()
        {
            if (this.structure != null) this.structure.ShieldBlocked -= OnBlocked;
        }

        private SpriteRenderer Layer(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(this.root, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = SortOrder.Tracer - 4 + order;
            return renderer;
        }

        private void Raise()
        {
            this.up = true;
            this.shownAt = Time.time;
            this.endedAt = float.NegativeInfinity;
            this.root.gameObject.SetActive(true);
            Vector2 body = (Vector2)this.transform.position + Vector2.up * BodyHeight;
            FxRing.Spawn(new FxRing.Spec
            {
                center = body, startRadius = 0.2f, endRadius = Diameter * 0.75f, duration = 0.45f, width = 0.1f,
                color = TowerShield.ShieldColor, order = SortOrder.Tracer - 1,
            });
        }

        private void OnBlocked(Structure _)
        {
            // A machine-gun stream of throws would flash every frame: one ripple a tenth of a second at most.
            if (Time.time - this.hitAt < 0.1f) return;
            this.hitAt = Time.time;
            Vector2 body = (Vector2)this.transform.position + Vector2.up * BodyHeight;
            FxRing.Spawn(new FxRing.Spec
            {
                center = body, startRadius = Diameter * 0.35f, endRadius = Diameter * 0.62f, duration = 0.3f, width = 0.06f,
                color = Color.white, order = SortOrder.Tracer - 1,
            });
            for (int i = 0; i < 6; i++)
            {
                Vector2 rim = body + Random.insideUnitCircle.normalized * Diameter * 0.48f;
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = rim, velocity = (rim - body).normalized * Random.Range(0.8f, 1.8f),
                    drag = 3f, lifetime = 0.35f, startScale = 0.1f, endScale = 0.02f,
                    color = Random.value < 0.5f ? Color.white : TowerShield.ShieldColor, order = SortOrder.Tracer + 1,
                });
            }
        }

        private void LateUpdate()
        {
            if (this.structure == null) return;
            float now = Time.time;
            if (this.up && !this.structure.IsShielded) End(now);
            float sinceEnd = now - this.endedAt;
            if (!this.up && sinceEnd >= EndSeconds)
            {
                if (this.root.gameObject.activeSelf) this.root.gameObject.SetActive(false);
                return;
            }

            // Pops up with a little overshoot; ends by swelling and fading.
            float age = now - this.shownAt;
            float scale = age < PopSeconds ? Overshoot(age / PopSeconds) : 1f + 0.02f * Mathf.Sin(now * 2.6f);
            float alpha = 1f;
            if (!this.up)
            {
                float k = sinceEnd / EndSeconds;
                scale *= 1f + 0.25f * k;
                alpha = 1f - k;
            }
            else
            {
                // The last seconds blink, faster as it runs out.
                float left = this.structure.ShieldLeft;
                if (left < WarnSeconds)
                {
                    float rate = Mathf.Lerp(10f, 4f, left / WarnSeconds);
                    alpha *= Mathf.Sin(now * rate * Mathf.PI) > 0f ? 1f : 0.3f;
                }
            }
            this.root.localScale = new Vector3(scale * Diameter, scale * Diameter, 1f);

            float flash = Mathf.Clamp01(1f - (now - this.hitAt) / 0.25f);
            Color tint = Color.Lerp(TowerShield.ShieldColor, Color.white, flash * 0.8f);
            tint.a = alpha * (0.85f + 0.15f * flash);
            this.sphere.color = tint;
            this.shimmer.transform.localRotation = Quaternion.Euler(0f, 0f, -now * 90f);
            this.shimmer.color = new Color(1f, 1f, 1f, alpha * 0.55f);
            this.highlight.color = new Color(1f, 1f, 1f, alpha * 0.5f);
        }

        private void End(float now)
        {
            this.up = false;
            this.endedAt = now;
            Vector2 body = (Vector2)this.transform.position + Vector2.up * BodyHeight;
            for (int i = 0; i < 10; i++)
            {
                Vector2 rim = body + Random.insideUnitCircle.normalized * Diameter * 0.5f;
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = rim, velocity = (rim - body).normalized * Random.Range(0.5f, 1.3f) + Vector2.up * 0.4f,
                    drag = 2f, lifetime = 0.6f, startScale = 0.09f, endScale = 0.02f, color = TowerShield.ShieldColor,
                    fadeOutFrom = 0.4f, order = SortOrder.Tracer + 1,
                });
            }
        }

        private static float Overshoot(float t)
        {
            const float c = 1.7f;
            t -= 1f;
            return 1f + t * t * ((c + 1f) * t + c);
        }

        // A sphere seen from the side: faint inside, brighter toward a sharp rim, 1 world unit across. Tint it.
        private static Sprite SphereSprite
        {
            get
            {
                if (sphereSprite != null) return sphereSprite;
                const int size = 128;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 0f;
                    if (r < 1f)
                    {
                        // A thin film inside that thickens toward the edge (Fresnel), then the rim line.
                        a = 0.1f + 0.35f * Mathf.Pow(r, 4f);
                        float rim = 1f - Mathf.Abs(r - 0.94f) / 0.06f;
                        if (rim > 0f) a = Mathf.Max(a, rim * rim);
                        // Soft outer edge.
                        a *= Mathf.Clamp01((1f - r) / 0.02f);
                    }
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                return sphereSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            }
        }

        // A bright arc of the rim, fading along its length; turned round the sphere as a shimmer.
        private static Sprite ArcSprite
        {
            get
            {
                if (arcSprite != null) return arcSprite;
                const int size = 128;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float band = 1f - Mathf.Abs(r - 0.9f) / 0.05f;
                    float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    if (angle < 0f) angle += 360f;
                    float along = angle < 80f ? angle / 80f : 0f;
                    float a = band > 0f ? band * along * along : 0f;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                return arcSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            }
        }
    }
}
