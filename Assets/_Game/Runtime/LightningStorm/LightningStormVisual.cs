using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Draws the lightning storm the way the map prototype does (strike(), drawStormClouds(), drawCracks(),
    // drawBolt() in Docs/Final Project/Guardian of Dawn - Map Prototype.html): the screen dims, dark blue
    // clouds gather and drift over the storm, slanted rain falls through it, and every strike is a forked bolt
    // from the sky in three layers (blue glow, pale core, white thread) with a flash, a cold shock ring, sparks
    // and debris, a cloud lighting up overhead, glowing cracks that cool to a dark scar, and a camera shake.
    // Chain arcs jump between the wax it hit. The final bolt is the same, thicker, with a second, wider ring.
    // Display only; LightningStorm does the damage.
    [RequireComponent(typeof(LightningStorm))]
    public class LightningStormVisual : MonoBehaviour
    {
        private const int CloudCount = 11;

        [SerializeField, Range(0f, 1f)] private float screenDim = 0.42f;
        [SerializeField, Min(0f)] private float cloudLift = 0.28f;
        [SerializeField, Min(0f)] private float rainPerSecond = 140f;
        [Header("Impact")]
        [SerializeField] private bool screenShake = true;
        [SerializeField, Min(0f)] private float maxShake = 0.16f;
        [SerializeField, Min(0f)] private float shakeDecay = 2.2f;
        [SerializeField, Min(0f)] private float scarSeconds = 6f;

        private static readonly Color BoltGlow = new Color(0.35f, 0.55f, 1f, 0.55f);
        private static readonly Color BoltCore = new Color(0.6f, 0.8f, 1f, 1f);
        private static readonly Color DimColor = new Color32(0x0e, 0x10, 0x24, 0xff);
        // Storm grey-blue, lighter than the prototype's navy so the clouds read over the dark roads, with a
        // paler top lit from above.
        private static readonly Color CloudColor = new Color32(0x2c, 0x33, 0x55, 0xff);
        private static readonly Color CloudTopColor = new Color32(0x6a, 0x76, 0x9c, 0xff);
        private static readonly Color CloudFlashColor = new Color32(0xbe, 0xd7, 0xff, 0xff);
        private static readonly Color FlashColor = new Color32(0xc8, 0xe1, 0xff, 0xff);
        private static readonly Color RingColor = new Color32(0xd2, 0xeb, 0xff, 0xff);
        private static readonly Color WideRingColor = new Color32(0x96, 0xc8, 0xff, 0xff);
        private static readonly Color SparkColor = new Color32(0xe8, 0xfb, 0xff, 0xff);
        private static readonly Color ArcSparkColor = new Color32(0xbf, 0xf6, 0xff, 0xff);
        private static readonly Color RainColor = new Color(0.69f, 0.76f, 0.9f, 0.7f);
        private static readonly Color DebrisColor = new Color32(0x5a, 0x52, 0x50, 0xff);
        private static readonly Color ScorchColor = new Color(0.06f, 0.04f, 0.09f, 0.6f);

        private struct Cloud
        {
            public float angle, distance, size, speed;
        }

        private LightningStorm storm;
        private SpriteRenderer dim;
        private SpriteRenderer screenFlash;
        private readonly SpriteRenderer[] cloudRenderers = new SpriteRenderer[CloudCount];
        private readonly SpriteRenderer[] cloudTops = new SpriteRenderer[CloudCount];
        private readonly Cloud[] clouds = new Cloud[CloudCount];
        private SpriteRenderer cloudFlash;
        private float flash;
        private float cloudFlashAmount;
        private float rainClock;
        private float trauma;
        private Vector3 shakeApplied;
        private Camera shakeCamera;

        private void Awake()
        {
            this.storm = GetComponent<LightningStorm>();
            // Over the map and the wax, under the bolts and their sparks.
            this.dim = NewDot("Dim", SortOrder.Tracer - 20);
            this.screenFlash = NewDot("Flash", SortOrder.Weather + 30);
            for (int i = 0; i < CloudCount; i++) this.cloudRenderers[i] = NewDot("Cloud", SortOrder.Weather + 1);
            for (int i = 0; i < CloudCount; i++) this.cloudTops[i] = NewDot("CloudTop", SortOrder.Weather + 2);
            this.cloudFlash = NewDot("CloudFlash", SortOrder.Weather + 3);
            HideAll();
        }

        private SpriteRenderer NewDot(string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(this.transform, false);
            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = FxShapes.SoftDot;
            renderer.sortingOrder = order;
            return renderer;
        }

        private void HideAll()
        {
            this.dim.enabled = false;
            this.screenFlash.enabled = false;
            this.cloudFlash.enabled = false;
            foreach (SpriteRenderer cloud in this.cloudRenderers) cloud.enabled = false;
            foreach (SpriteRenderer cloud in this.cloudTops) cloud.enabled = false;
        }

        private void OnEnable()
        {
            this.storm.Started += OnStarted;
            this.storm.Struck += OnStruck;
        }

        private void OnDisable()
        {
            this.storm.Started -= OnStarted;
            this.storm.Struck -= OnStruck;
        }

        private void OnDestroy()
        {
            if (this.shakeCamera != null) this.shakeCamera.transform.position -= this.shakeApplied;
        }

        private void OnStarted(LightningStorm _, Vector2 center)
        {
            float r = this.storm.Radius;
            for (int i = 0; i < CloudCount; i++)
            {
                this.clouds[i] = new Cloud
                {
                    angle = Random.Range(0f, Mathf.PI * 2f),
                    distance = Mathf.Sqrt(Random.value) * r * 1.1f,
                    size = Random.Range(0.45f, 0.75f) * r,
                    speed = Random.Range(-0.5f, 0.5f),
                };
            }
        }

        // ---- every frame: darkness, clouds, rain, flashes, shake ----

        private void LateUpdate()
        {
            Shake();
            Camera camera = Camera.main;
            bool active = this.storm.Active;
            float life = this.storm.Elapsed, max = this.storm.Duration;
            // Fades in fast, out over the last half second.
            float fade = active ? Mathf.Min(1f, life * 2.5f, (max - life) * 2f) : 0f;

            Vector2 center = this.storm.Center;
            float r = this.storm.Radius, squash = this.storm.Squash;

            // The whole screen dims, deepest over the storm.
            if (camera != null && (fade > 0f || this.flash > 0f))
            {
                float view = camera.orthographicSize * 2f * Mathf.Max(1f, camera.aspect);
                Vector3 at = camera.transform.position;
                Place(this.dim, at, view * 3.2f, 1f, DimColor, this.screenDim * fade);
                Place(this.screenFlash, at, view * 3.2f, 1f, FlashColor, this.flash);
            }
            else
            {
                this.dim.enabled = false;
                this.screenFlash.enabled = false;
            }

            float t = Time.time;
            for (int i = 0; i < CloudCount; i++)
            {
                Cloud c = this.clouds[i];
                Vector2 p = CloudAt(center, c, t, squash);
                Place(this.cloudRenderers[i], p, c.size * 2.6f, 0.65f, CloudColor, 0.88f * fade);
                Place(this.cloudTops[i], p + new Vector2(-0.06f, c.size * 0.22f), c.size * 1.7f, 0.55f, CloudTopColor, 0.5f * fade);
            }
            if (active && this.cloudFlashAmount > 0f)
            {
                Cloud c = this.clouds[Mathf.FloorToInt(t / 0.09f) % CloudCount];
                Place(this.cloudFlash, CloudAt(center, c, t, squash), c.size * 2.4f, 0.7f, CloudFlashColor, 0.45f * this.cloudFlashAmount);
            }
            else this.cloudFlash.enabled = false;

            this.flash = Mathf.Max(0f, this.flash - Time.deltaTime * 4f);
            this.cloudFlashAmount = Mathf.Max(0f, this.cloudFlashAmount - Time.deltaTime * 3f);

            if (active) Rain(center, r * 1.1f, squash);
        }

        private Vector2 CloudAt(Vector2 center, Cloud c, float t, float squash)
        {
            float a = c.angle + t * c.speed;
            return center + new Vector2(Mathf.Cos(a) * c.distance, this.cloudLift + Mathf.Sin(a) * c.distance * squash * 0.75f);
        }

        private static void Place(SpriteRenderer renderer, Vector2 at, float size, float squash, Color color, float alpha)
        {
            renderer.enabled = alpha > 0.001f;
            if (!renderer.enabled) return;
            renderer.transform.position = at;
            renderer.transform.localScale = new Vector3(size, size * squash, 1f);
            color.a *= alpha;
            renderer.color = color;
        }

        private void Rain(Vector2 center, float r, float squash)
        {
            this.rainClock += Time.deltaTime * this.rainPerSecond;
            while (this.rainClock >= 1f)
            {
                this.rainClock -= 1f;
                Vector2 spot = Random.insideUnitCircle * r;
                Vector2 ground = center + new Vector2(spot.x, spot.y * squash);
                const float fall = 0.22f;
                var velocity = new Vector2(-0.85f, -4.2f);
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = ground - velocity * fall, velocity = velocity, lifetime = fall,
                    startScale = 0.05f, endScale = 0.05f, stretch = new Vector2(4.5f, 0.35f), alignToVelocity = true,
                    color = RainColor, fadeIn = 0.2f, fadeOutFrom = 0.85f, order = SortOrder.Weather - 1,
                });
            }
        }

        // A shake that adds up over the strikes and settles; takes its offset back the next frame.
        private void Shake()
        {
            if (this.shakeCamera != null) this.shakeCamera.transform.position -= this.shakeApplied;
            this.shakeApplied = Vector3.zero;
            this.trauma = Mathf.Max(0f, this.trauma - this.shakeDecay * Time.deltaTime);
            if (!this.screenShake || this.trauma <= 0f) return;
            this.shakeCamera = Camera.main;
            if (this.shakeCamera == null) return;
            float t = Time.time, amount = this.maxShake * this.trauma * this.trauma;
            this.shakeApplied = new Vector3(Mathf.Sin(t * 67.1f) * Mathf.Cos(t * 21.7f), Mathf.Cos(t * 59.3f) * Mathf.Sin(t * 33.4f), 0f) * amount;
            this.shakeCamera.transform.position += this.shakeApplied;
        }

        // ---- one strike ----

        private void OnStruck(LightningStorm _, Vector2 point, float radius, bool big, IReadOnlyList<Vector2> arcs)
        {
            float squash = this.storm.Squash;

            // The bolt drops from above the top of the screen, slanted a little, and forks on the way down.
            Vector2 top = point + new Vector2(Random.Range(-0.6f, 0.6f), 7f);
            Vector2 mid = Vector2.Lerp(top, point, 0.55f) + new Vector2(Random.Range(-0.3f, 0.3f), 0f);
            var bolt = new[] { top, mid, point };
            if (big)
            {
                LightningBolt.Strike(bolt, 0.4f, BoltGlow, BoltCore, 2.8f);
                LightningBolt.Strike(bolt, 0.55f, BoltGlow, BoltCore, 1.3f);
            }
            else
            {
                LightningBolt.Strike(bolt, 0.3f, BoltGlow, BoltCore, 1.5f);
            }
            for (int i = 0; i + 1 < arcs.Count; i += 2)
            {
                Vector2 from = arcs[i] + Vector2.up * 0.1f, to = arcs[i + 1] + Vector2.up * 0.1f;
                LightningBolt.Strike(new[] { from, to }, 0.12f, BoltGlow, BoltCore, 0.8f);
                Sparks(to, 5, ArcSparkColor, 2f);
            }

            this.flash = Mathf.Max(this.flash, big ? 0.4f : 0.1f);
            this.cloudFlashAmount = 1f;
            this.trauma = Mathf.Min(1f, this.trauma + (big ? 0.9f : 0.3f));

            // The hot spot and the shock rings on the ground.
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = point + new Vector2(0f, 0.06f), lifetime = big ? 0.3f : 0.18f,
                startScale = radius * 2.2f, endScale = radius * 3.4f, stretch = new Vector2(1f, 0.75f),
                color = FlashColor, fadeOutFrom = 0.05f, order = SortOrder.Tracer + 5,
            });
            FxRing.Spawn(new FxRing.Spec
            {
                center = point, startRadius = 0.06f, endRadius = radius + 0.22f, duration = 0.45f, squash = squash,
                width = big ? 0.08f : 0.05f, color = RingColor, ripples = 9, rippleSize = 0.03f, order = SortOrder.Tracer - 1,
            });
            if (big)
            {
                FxRing.Spawn(new FxRing.Spec
                {
                    center = point, startRadius = 0.06f, endRadius = radius * 2.2f, duration = 0.7f, squash = squash,
                    width = 0.1f, color = WideRingColor, order = SortOrder.Tracer - 2,
                });
            }

            Sparks(point + new Vector2(0f, 0.05f), big ? 26 : 12, SparkColor, big ? 4f : 3f);
            for (int i = 0; i < (big ? 12 : 5); i++)
            {
                float a = Random.Range(0f, Mathf.PI);
                float speed = Random.Range(1.2f, 2.6f);
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.Square, position = point, velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.7f) * speed + Vector2.up,
                    gravity = new Vector2(0f, -9f), lifetime = 0.6f, startScale = 0.06f, endScale = 0.05f,
                    angle = Random.Range(0f, 90f), spin = Random.Range(-400f, 400f), color = DebrisColor, fadeOutFrom = 0.6f,
                    order = SortOrder.Tracer + 3,
                });
            }

            // A scorch, and cracks that glow blue-white and cool to a dark scar.
            if (this.scarSeconds > 0f)
            {
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = point, lifetime = this.scarSeconds,
                    startScale = radius * 2.1f, endScale = radius * 2.1f, stretch = new Vector2(1f, 0.64f),
                    color = ScorchColor, fadeOutFrom = 1f - 1f / this.scarSeconds, order = SortOrder.GroundMarker + 3,
                });
                GroundCrack.Spawn(point, big, squash, big ? this.scarSeconds * 0.7f : this.scarSeconds * 0.45f);
            }
        }

        private static void Sparks(Vector2 at, int count, Color color, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 way = Random.insideUnitCircle.normalized * speed * Random.Range(0.4f, 1f);
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = at, velocity = way + Vector2.up * 0.6f, gravity = new Vector2(0f, -5f),
                    drag = 2.5f, lifetime = Random.Range(0.18f, 0.43f), startScale = 0.08f, endScale = 0.02f,
                    stretch = new Vector2(2.2f, 0.7f), alignToVelocity = true, color = color, fadeOutFrom = 0.4f,
                    order = SortOrder.Tracer + 6,
                });
            }
        }

        // Jagged cracks running out from a strike: hot (a blue glow under a white thread) at first, cooling to
        // dark lines that fade at the end of their life.
        private class GroundCrack : MonoBehaviour
        {
            private static readonly Color Dark = new Color(0.06f, 0.04f, 0.1f, 0.8f);
            private static readonly Color HotGlow = new Color(0.43f, 0.67f, 1f, 0.4f);
            private static readonly Color HotCore = new Color(0.9f, 0.97f, 1f, 1f);

            private readonly List<LineRenderer[]> arms = new List<LineRenderer[]>();
            private float life;
            private float max;
            private bool big;

            public static void Spawn(Vector2 at, bool big, float squash, float seconds)
            {
                var go = new GameObject("Storm Crack");
                var crack = go.AddComponent<GroundCrack>();
                crack.big = big;
                crack.max = Mathf.Max(0.5f, seconds);
                int count = big ? 7 : 4;
                float reach = big ? 0.4f : 0.21f;
                var points = new List<Vector3>();
                for (int i = 0; i < count; i++)
                {
                    float a = i / (float)count * Mathf.PI * 2f + Random.Range(0f, 0.5f);
                    float length = reach * Random.Range(0.6f, 1.2f);
                    Vector2 p = at;
                    points.Clear();
                    points.Add(p);
                    for (float run = 0f; run < length; run += 0.035f)
                    {
                        a += Random.Range(-0.35f, 0.35f);
                        p += new Vector2(Mathf.Cos(a) * 0.035f, Mathf.Sin(a) * 0.035f * squash);
                        points.Add(p);
                    }
                    crack.arms.Add(new[]
                    {
                        crack.Line(points, SortOrder.GroundMarker + 4),
                        crack.Line(points, SortOrder.GroundMarker + 5),
                        crack.Line(points, SortOrder.GroundMarker + 6),
                    });
                }
                crack.Apply();
            }

            private LineRenderer Line(List<Vector3> points, int order)
            {
                var go = new GameObject("Arm");
                go.transform.SetParent(this.transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = FxShapes.LineMaterial;
                line.useWorldSpace = true;
                line.positionCount = points.Count;
                line.SetPositions(points.ToArray());
                line.numCapVertices = 2;
                line.numCornerVertices = 1;
                line.sortingOrder = order;
                return line;
            }

            private void Update()
            {
                this.life += Time.deltaTime;
                if (this.life >= this.max)
                {
                    Destroy(this.gameObject);
                    return;
                }
                Apply();
            }

            private void Apply()
            {
                float hot = Mathf.Max(0f, 1f - this.life / (this.max * 0.35f));
                float fade = Mathf.Min(1f, (this.max - this.life) / 0.8f);
                float w = this.big ? 0.022f : 0.015f;
                foreach (LineRenderer[] arm in this.arms)
                {
                    Set(arm[0], w, Dark, fade);
                    Set(arm[1], 0.06f, HotGlow, hot);
                    Set(arm[2], w * 0.7f, HotCore, hot);
                }
            }

            private static void Set(LineRenderer line, float width, Color color, float alpha)
            {
                line.enabled = alpha > 0.001f;
                line.startWidth = width;
                line.endWidth = width * 0.4f;
                color.a *= alpha;
                line.startColor = color;
                line.endColor = color;
            }
        }
    }
}
