using UnityEngine;

namespace GuardianOfDawn
{
    // Shapes the tower effects share when the art has no sheet for them: a soft round dot (fire blobs, cold mist,
    // glows) drawn once at runtime, and the plain material line effects use.
    public static class FxShapes
    {
        private static Sprite softDot;
        private static Material lineMaterial;

        // White, fully opaque in the middle and fading to nothing at the rim; 1 world unit across. Tint it.
        public static Sprite SoftDot
        {
            get
            {
                if (softDot != null) return softDot;
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f;
                        float dy = (y + 0.5f) / size * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - r);
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * (3f - 2f * a) * 255f));
                    }
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                softDot = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                softDot.name = "Soft Dot";
                return softDot;
            }
        }

        private static Sprite square;

        // Plain white square, 1 world unit wide, pivot at its left-middle so a fill grows rightward. Tint it.
        public static Sprite Square
        {
            get
            {
                if (square != null) return square;
                var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
                var pixels = new Color32[16];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
                texture.SetPixels32(pixels);
                texture.Apply();
                square = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0f, 0.5f), 4);
                square.name = "Square";
                return square;
            }
        }

        public static Material LineMaterial
        {
            get
            {
                if (lineMaterial == null) lineMaterial = new Material(Shader.Find("Sprites/Default"));
                return lineMaterial;
            }
        }
    }

    // One short-lived sprite that moves, grows and fades on its own, then removes itself: a fire blob, a puff of
    // mist, an ice shard, a snowflake, a cannon bolt. Presentation only.
    public class FxParticle : MonoBehaviour
    {
        public struct Spec
        {
            public Sprite sprite;
            // Animated instead of a single sprite when set.
            public Sprite[] frames;
            public float fps;
            public Vector2 position;
            public Vector2 velocity;
            // Share of the speed lost per second (0 = none).
            public float drag;
            public Vector2 gravity;
            public float lifetime;
            // Waits this long, hidden, before it starts.
            public float delay;
            public float startScale;
            public float endScale;
            // Stretch along x / y on top of the scale (1, 1 when left at zero).
            public Vector2 stretch;
            public Color color;
            // Share of the life spent fading in, and the point after which it fades out.
            public float fadeIn;
            public float fadeOutFrom;
            public float angle;
            public float spin;
            public bool alignToVelocity;
            public int order;
        }

        private Spec spec;
        private SpriteRenderer spriteRenderer;
        private float age;

        public static FxParticle Spawn(Spec spec)
        {
            var go = new GameObject("Fx");
            go.transform.position = spec.position;
            var particle = go.AddComponent<FxParticle>();
            if (spec.stretch == Vector2.zero) spec.stretch = Vector2.one;
            if (spec.lifetime <= 0f) spec.lifetime = 0.5f;
            if (spec.fadeOutFrom <= 0f) spec.fadeOutFrom = 0.5f;
            particle.spec = spec;
            particle.spriteRenderer = go.AddComponent<SpriteRenderer>();
            particle.spriteRenderer.sprite = spec.frames != null && spec.frames.Length > 0 ? spec.frames[0] : spec.sprite;
            particle.spriteRenderer.sortingOrder = spec.order;
            particle.spriteRenderer.enabled = spec.delay <= 0f;
            particle.Apply(0f);
            return particle;
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            if (this.spec.delay > 0f)
            {
                this.spec.delay -= delta;
                if (this.spec.delay > 0f) return;
                this.spriteRenderer.enabled = true;
            }
            this.age += delta;
            float t = this.age / this.spec.lifetime;
            if (t >= 1f)
            {
                Destroy(this.gameObject);
                return;
            }
            this.spec.velocity += this.spec.gravity * delta;
            this.spec.velocity *= Mathf.Max(0f, 1f - this.spec.drag * delta);
            this.spec.position += this.spec.velocity * delta;
            this.spec.angle += this.spec.spin * delta;
            if (this.spec.frames != null && this.spec.frames.Length > 0)
            {
                this.spriteRenderer.sprite = this.spec.frames[Mathf.FloorToInt(this.age * this.spec.fps) % this.spec.frames.Length];
            }
            Apply(t);
        }

        private void Apply(float t)
        {
            this.transform.position = this.spec.position;
            float scale = Mathf.Lerp(this.spec.startScale, this.spec.endScale, t);
            this.transform.localScale = new Vector3(scale * this.spec.stretch.x, scale * this.spec.stretch.y, 1f);
            float angle = this.spec.angle;
            if (this.spec.alignToVelocity && this.spec.velocity.sqrMagnitude > 0.0001f)
            {
                angle = Mathf.Atan2(this.spec.velocity.y, this.spec.velocity.x) * Mathf.Rad2Deg;
            }
            this.transform.rotation = Quaternion.Euler(0f, 0f, angle);

            float alpha = this.spec.fadeIn > 0f ? Mathf.Clamp01(t / this.spec.fadeIn) : 1f;
            if (t > this.spec.fadeOutFrom) alpha *= 1f - (t - this.spec.fadeOutFrom) / (1f - this.spec.fadeOutFrom);
            Color color = this.spec.color;
            color.a *= alpha;
            this.spriteRenderer.color = color;
        }
    }

    // A straight beam that flashes on and thins away: a wide glow under a bright core. The top-tier cannon's shot.
    public class FxBeam : MonoBehaviour
    {
        private LineRenderer glow;
        private LineRenderer core;
        private Color glowColor;
        private Color coreColor;
        private float width;
        private float duration;
        private float age;

        public static void Spawn(Vector2 from, Vector2 to, float width, Color glow, Color core, float duration, int order)
        {
            var go = new GameObject("Fx Beam");
            var beam = go.AddComponent<FxBeam>();
            beam.glowColor = glow;
            beam.coreColor = core;
            beam.width = width;
            beam.duration = Mathf.Max(0.05f, duration);
            beam.glow = beam.Line(from, to, order);
            beam.core = beam.Line(from, to, order + 1);
            beam.Apply(0f);
        }

        private LineRenderer Line(Vector2 from, Vector2 to, int order)
        {
            var go = new GameObject("Line");
            go.transform.SetParent(this.transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = FxShapes.LineMaterial;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.numCapVertices = 4;
            line.sortingOrder = order;
            return line;
        }

        private void Update()
        {
            this.age += Time.deltaTime;
            float t = this.age / this.duration;
            if (t >= 1f)
            {
                Destroy(this.gameObject);
                return;
            }
            Apply(t);
        }

        private void Apply(float t)
        {
            // Snaps to full width, then thins out.
            float thin = 1f - t * t;
            Set(this.glow, this.width * thin, this.glowColor, 1f - t);
            Set(this.core, this.width * 0.3f * thin, this.coreColor, 1f - t * t);
        }

        private static void Set(LineRenderer line, float width, Color color, float alpha)
        {
            line.startWidth = width;
            line.endWidth = width * 0.7f;
            color.a *= alpha;
            line.startColor = color;
            line.endColor = color;
        }
    }

    // A ring on the ground that spreads out from a point and fades: the cryo tower's cold wave, the tesla's
    // electric shock, the cannon's muzzle shockwave. Drawn as a flattened ellipse whose edge can ripple.
    public class FxRing : MonoBehaviour
    {
        public struct Spec
        {
            public Vector2 center;
            public float startRadius;
            public float endRadius;
            public float duration;
            public float delay;
            // Ground depth: the ellipse's height / width (the tower art draws the ground at 0.72).
            public float squash;
            public float width;
            public Color color;
            // Bumps around the edge and how far they reach out, in units; they drift round as it spreads.
            public int ripples;
            public float rippleSize;
            public int order;
        }

        private const int Points = 72;
        private Spec spec;
        private LineRenderer line;
        private float age;
        private float phase;

        public static void Spawn(Spec spec)
        {
            var go = new GameObject("Fx Ring");
            var ring = go.AddComponent<FxRing>();
            if (spec.squash <= 0f) spec.squash = 0.72f;
            if (spec.duration <= 0f) spec.duration = 0.5f;
            ring.spec = spec;
            ring.phase = Random.Range(0f, Mathf.PI * 2f);
            ring.line = go.AddComponent<LineRenderer>();
            ring.line.sharedMaterial = FxShapes.LineMaterial;
            ring.line.useWorldSpace = true;
            ring.line.loop = true;
            ring.line.positionCount = Points;
            ring.line.numCornerVertices = 1;
            ring.line.sortingOrder = spec.order;
            ring.line.enabled = spec.delay <= 0f;
            ring.Apply(0f);
        }

        private void Update()
        {
            if (this.spec.delay > 0f)
            {
                this.spec.delay -= Time.deltaTime;
                if (this.spec.delay > 0f) return;
                this.line.enabled = true;
            }
            this.age += Time.deltaTime;
            float t = this.age / this.spec.duration;
            if (t >= 1f)
            {
                Destroy(this.gameObject);
                return;
            }
            Apply(t);
        }

        private void Apply(float t)
        {
            // Fast at first, slowing toward the edge.
            float spread = 1f - (1f - t) * (1f - t);
            float radius = Mathf.Lerp(this.spec.startRadius, this.spec.endRadius, spread);
            for (int i = 0; i < Points; i++)
            {
                float a = i / (float)Points * Mathf.PI * 2f;
                float r = radius + this.spec.rippleSize * Mathf.Sin(a * this.spec.ripples + this.phase + t * 6f) * Mathf.Min(1f, radius);
                this.line.SetPosition(i, new Vector3(this.spec.center.x + Mathf.Cos(a) * r, this.spec.center.y + Mathf.Sin(a) * r * this.spec.squash, 0f));
            }
            float width = this.spec.width * Mathf.Lerp(1f, 0.4f, t);
            this.line.startWidth = width;
            this.line.endWidth = width;
            Color color = this.spec.color;
            color.a *= t < 0.15f ? t / 0.15f : 1f - (t - 0.15f) / 0.85f;
            this.line.startColor = color;
            this.line.endColor = color;
        }
    }
}
