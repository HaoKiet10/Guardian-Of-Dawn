using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static GuardianOfDawn.UI.HudWaxIntro;

namespace GuardianOfDawn.UI
{
    // Soft points of light on a canvas, drawn as one mesh: a steady rise out of Area (Rate a second), a Burst
    // from a point, single ones (Emit) and ones that follow a curve (Flow). Positions are in its own rect's
    // units. Runs on unscaled time. Also holds the light shapes the celebration screens share.
    [RequireComponent(typeof(CanvasRenderer))]
    public class UiSparks : MaskableGraphic
    {
        private struct Spark
        {
            public Vector2 position, velocity;
            // A flowing spark's curve; `flows` is false for the rest.
            public Vector2 from, control, to;
            public bool flows;
            public float age, life, size, sway;
            public Color color;
        }

        private const int Most = 400;
        private static Sprite rays, ring;

        private readonly List<Spark> sparks = new List<Spark>();
        private float owed;

        // How many rise a second, out of where, how fast (units a second), how big and in which colours.
        public float Rate { get; set; }
        public Rect Area { get; set; }
        public float Rise { get; set; } = 80f;
        public Vector2 Size { get; set; } = new Vector2(10f, 26f);
        public Vector2 Life { get; set; } = new Vector2(1.6f, 3.4f);
        public Color[] Colors { get; set; } = { Color.white };
        public int Count => this.sparks.Count;

        public override Texture mainTexture => GlowSprite.texture;

        public static UiSparks Create(string name, Transform parent)
        {
            UiSparks made = Child(name, parent).gameObject.AddComponent<UiSparks>();
            made.raycastTarget = false;
            return made;
        }

        public void Emit(Vector2 position, Vector2 velocity, float life, float size, Color color, float sway = 0f)
        {
            Add(new Spark { position = position, velocity = velocity, life = life, size = size, color = color, sway = sway });
        }

        public void Burst(Vector2 position, int count, float speed, float life, float size, Color color)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Random.value) / count * Mathf.PI * 2f;
                Vector2 velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (speed * Random.Range(0.45f, 1.1f));
                Emit(position, velocity, life * Random.Range(0.6f, 1.1f), size * Random.Range(0.5f, 1.2f), color);
            }
        }

        // One that travels from `from` to `to`, bending towards `control`.
        public void Flow(Vector2 from, Vector2 control, Vector2 to, float life, float size, Color color)
        {
            Add(new Spark { position = from, from = from, control = control, to = to, flows = true, life = life, size = size, color = color });
        }

        public void Clear()
        {
            this.sparks.Clear();
            this.owed = 0f;
            SetVerticesDirty();
        }

        private void Add(Spark spark)
        {
            if (this.sparks.Count < Most) this.sparks.Add(spark);
        }

        private void Update()
        {
            // A hitch must not fling them across the screen.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            this.owed += this.Rate * dt;
            while (this.owed >= 1f)
            {
                this.owed -= 1f;
                var at = new Vector2(Random.Range(this.Area.xMin, this.Area.xMax), Random.Range(this.Area.yMin, this.Area.yMax));
                Emit(at, new Vector2(0f, this.Rise * Random.Range(0.6f, 1.4f)), Random.Range(this.Life.x, this.Life.y),
                    Random.Range(this.Size.x, this.Size.y), this.Colors[Random.Range(0, this.Colors.Length)], Random.Range(-26f, 26f));
            }
            if (this.sparks.Count == 0) return;
            for (int i = this.sparks.Count - 1; i >= 0; i--)
            {
                Spark spark = this.sparks[i];
                spark.age += dt;
                if (spark.age >= spark.life)
                {
                    this.sparks[i] = this.sparks[this.sparks.Count - 1];
                    this.sparks.RemoveAt(this.sparks.Count - 1);
                    continue;
                }
                if (spark.flows)
                {
                    float t = spark.age / spark.life;
                    t = t * t * (3f - 2f * t);
                    spark.position = Curve(spark.from, spark.control, spark.to, t);
                }
                else
                {
                    spark.position += spark.velocity * dt;
                    spark.position.x += spark.sway * Mathf.Cos(spark.age * 2.4f) * dt;
                    // The fast ones of a burst slow down; the slow risers hardly change.
                    if (spark.velocity.sqrMagnitude > 14400f) spark.velocity *= Mathf.Exp(-2.4f * dt);
                }
                this.sparks[i] = spark;
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            foreach (Spark spark in this.sparks)
            {
                float t = spark.age / spark.life;
                Color32 tint = Fade(spark.color, spark.color.a * this.color.a * Mathf.Min(1f, t / 0.15f) * Mathf.Min(1f, (1f - t) / 0.45f));
                float half = spark.size * (1f - 0.4f * t);
                Quad(mesh, spark.position, half, tint);
                // A small bright heart in the soft glow.
                Quad(mesh, spark.position, half * 0.45f, new Color32(255, 255, 255, tint.a));
            }
        }

        private static void Quad(VertexHelper mesh, Vector2 at, float half, Color32 tint)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(new Vector3(at.x - half, at.y - half), tint, new Vector2(0f, 0f));
            mesh.AddVert(new Vector3(at.x - half, at.y + half), tint, new Vector2(0f, 1f));
            mesh.AddVert(new Vector3(at.x + half, at.y + half), tint, new Vector2(1f, 1f));
            mesh.AddVert(new Vector3(at.x + half, at.y - half), tint, new Vector2(1f, 0f));
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }

        // ---------- shared shapes and curves ----------

        // Twelve soft wedges of light around a centre, fading out to the edge.
        internal static Sprite Rays => rays != null ? rays : rays = Shape(512, (radius, angle) =>
        {
            float wedge = Mathf.SmoothStep(0f, 1f, (Mathf.Cos(angle * 12f) + 0.35f) / 0.9f);
            return wedge * Mathf.Clamp01(1f - radius) * Mathf.SmoothStep(0f, 1f, radius / 0.25f);
        });

        // A thin circle, for a shock wave.
        internal static Sprite Ring => ring != null ? ring : ring = Shape(256, (radius, angle) =>
            Mathf.Clamp01(1f - Mathf.Abs(radius - 0.9f) / 0.07f));

        // A square white sprite whose alpha is alpha(radius, angle): radius 0 in the middle, 1 at the sides.
        private static Sprite Shape(int size, System.Func<float, float, float> alpha)
        {
            var texture = new Texture2D(size, size) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(Mathf.Sqrt(u * u + v * v), Mathf.Atan2(v, u))) * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        internal static Color Fade(Color color, float alpha) => new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha));

        internal static Vector2 Curve(Vector2 from, Vector2 control, Vector2 to, float t) =>
            Vector2.Lerp(Vector2.Lerp(from, control, t), Vector2.Lerp(control, to, t), t);

        // 0 to 1, overshooting a little before it settles.
        internal static float OutBack(float t)
        {
            float u = Mathf.Clamp01(t) - 1f;
            return 1f + 2.70158f * u * u * u + 1.70158f * u * u;
        }
    }
}
