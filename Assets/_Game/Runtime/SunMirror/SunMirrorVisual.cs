using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Draws the sun mirror the way the map prototype does (drawSunBeams(), drawLava() and the molten, ember
    // and smoke particles of sunBeamUpdate() in Docs/Final Project/Guardian of Dawn - Map Prototype.html).
    // The sun sits off the top right corner of the screen with a warm halo in that corner.
    //   Charge: thin rays from the sun close in on the point, a gold ring shrinks onto it and a glow grows
    //           there while embers rise along the strip and the screen dims a little.
    //   Beam:   a flash and a splash of molten drops where it lands, then a beam from the sun to the ground in
    //           four layers (wide orange to a white-hot core) that flickers, a white-gold hot spot with rings
    //           pulsing out of it and heat shimmer above, a faint orange cast over the whole screen and a
    //           small shake. Molten drops, embers and smoke fly off as it sweeps.
    //   Ground: every pool it leaves glows white-orange, cools to a dark crust with a dull glow at the edges,
    //           and leaves a scorch.
    // Display only; SunMirror does the damage.
    [RequireComponent(typeof(SunMirror))]
    public class SunMirrorVisual : MonoBehaviour
    {
        private const int ChargeRays = 7, PulseRings = 3, ShimmerLines = 4, ShimmerPoints = 17, RingPoints = 48;

        // World units per prototype pixel, and how much of the prototype's beam width to keep.
        [SerializeField, Min(0.001f)] private float pixel = 0.014f;
        [SerializeField, Range(0.2f, 1.5f)] private float beamWidthScale = 0.8f;
        [SerializeField] private Vector2 sunOffset = new Vector2(0.6f, 1.2f);
        [Header("Impact")]
        [SerializeField] private bool screenShake = true;
        [SerializeField, Min(0f)] private float maxShake = 0.12f;
        [SerializeField, Min(0f)] private float scorchSeconds = 9f;

        private static readonly Color HaloInner = new Color(1f, 0.925f, 0.667f, 1f);
        private static readonly Color HaloOuter = new Color(1f, 0.667f, 0.275f, 1f);
        private static readonly Color RayColor = new Color(1f, 0.886f, 0.588f, 1f);
        private static readonly Color RingGold = new Color(1f, 0.824f, 0.47f, 1f);
        private static readonly Color[] BandColors =
        {
            new Color(1f, 0.43f, 0.12f, 0.22f),
            new Color(1f, 0.667f, 0.235f, 0.4f),
            new Color(1f, 0.9f, 0.55f, 0.7f),
            new Color(1f, 1f, 0.96f, 1f),
        };
        // Half-widths at the sun and at the ground, in prototype pixels.
        private static readonly Vector2[] BandWidths = { new Vector2(70f, 30f), new Vector2(40f, 17f), new Vector2(18f, 8f), new Vector2(6f, 3.2f) };
        private static readonly Color SpotCore = new Color(1f, 1f, 0.94f, 1f);
        private static readonly Color SpotWarm = new Color(1f, 0.86f, 0.47f, 1f);
        private static readonly Color SpotOuter = new Color(1f, 0.47f, 0.12f, 1f);
        private static readonly Color PulseColor = new Color(1f, 0.78f, 0.47f, 1f);
        private static readonly Color ShimmerColor = new Color(1f, 0.925f, 0.784f, 1f);
        private static readonly Color Cast = new Color(1f, 0.47f, 0.16f, 1f);
        private static readonly Color DimColor = new Color32(0x1a, 0x12, 0x10, 0xff);
        private static readonly Color FlashColor = new Color(1f, 0.886f, 0.627f, 1f);
        private static readonly Color Crust = new Color32(0x1a, 0x0d, 0x08, 0xff);
        private static readonly Color CrustTop = new Color(0.27f, 0.16f, 0.12f, 0.6f);
        private static readonly Color Ember = new Color32(0xff, 0xcf, 0x6a, 0xff);
        private static readonly Color Smoke = new Color(0.36f, 0.32f, 0.3f, 0.55f);
        private static readonly Color Scorch = new Color(0.08f, 0.05f, 0.03f, 0.55f);
        private static readonly Color[] Molten = { new Color32(0xff, 0xf4, 0xc0, 0xff), new Color32(0xff, 0xb0, 0x40, 0xff), new Color32(0xe2, 0x55, 0x2c, 0xff) };

        private class PoolView
        {
            public SunMirror.Pool pool;
            public SpriteRenderer crust;
            public SpriteRenderer top;
            public SpriteRenderer glow;
        }

        private SunMirror mirror;
        private SpriteRenderer halo;
        private SpriteRenderer haloWide;
        private SpriteRenderer dim;
        private SpriteRenderer cast;
        private SpriteRenderer screenFlash;
        private SpriteRenderer chargeGlow;
        private SpriteRenderer spotOuter;
        private SpriteRenderer spotWarm;
        private SpriteRenderer spotCore;
        private readonly LineRenderer[] rays = new LineRenderer[ChargeRays];
        private LineRenderer chargeRing;
        private readonly LineRenderer[] bands = new LineRenderer[4];
        private readonly LineRenderer[] pulses = new LineRenderer[PulseRings];
        private readonly LineRenderer[] shimmer = new LineRenderer[ShimmerLines];
        private readonly List<PoolView> views = new List<PoolView>();
        private float flash;
        private float trauma;
        private float particleClock;
        private Vector3 shakeApplied;
        private Camera shakeCamera;

        private void Awake()
        {
            this.mirror = GetComponent<SunMirror>();
            this.dim = Dot("Dim", SortOrder.Tracer - 20);
            this.cast = Dot("Cast", SortOrder.Weather + 4);
            this.screenFlash = Dot("Flash", SortOrder.Weather + 30);
            this.haloWide = Dot("HaloWide", SortOrder.Weather + 5);
            this.halo = Dot("Halo", SortOrder.Weather + 6);
            this.chargeGlow = Dot("ChargeGlow", SortOrder.Tracer + 3);
            this.spotOuter = Dot("SpotOuter", SortOrder.Tracer + 2);
            this.spotWarm = Dot("SpotWarm", SortOrder.Tracer + 3);
            this.spotCore = Dot("SpotCore", SortOrder.Tracer + 4);
            for (int i = 0; i < ChargeRays; i++) this.rays[i] = Line("Ray", 2, false, SortOrder.Weather + 7);
            this.chargeRing = Line("ChargeRing", RingPoints, true, SortOrder.Tracer - 1);
            for (int i = 0; i < 4; i++) this.bands[i] = Line("Band", 2, false, SortOrder.Weather + 7 + i);
            for (int i = 0; i < PulseRings; i++) this.pulses[i] = Line("Pulse", RingPoints, true, SortOrder.Tracer + 1);
            for (int i = 0; i < ShimmerLines; i++) this.shimmer[i] = Line("Shimmer", ShimmerPoints, false, SortOrder.Tracer + 5);
            HideAll();
        }

        private SpriteRenderer Dot(string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(this.transform, false);
            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = FxShapes.SoftDot;
            renderer.sortingOrder = order;
            return renderer;
        }

        private LineRenderer Line(string name, int points, bool loop, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(this.transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = FxShapes.LineMaterial;
            line.useWorldSpace = true;
            line.positionCount = points;
            line.loop = loop;
            line.numCapVertices = 2;
            line.sortingOrder = order;
            return line;
        }

        private void HideAll()
        {
            foreach (SpriteRenderer r in GetComponentsInChildren<SpriteRenderer>(true)) r.enabled = false;
            foreach (LineRenderer l in GetComponentsInChildren<LineRenderer>(true)) l.enabled = false;
        }

        private void OnEnable()
        {
            this.mirror.Landed += OnLanded;
            this.mirror.PoolDropped += OnPoolDropped;
        }

        private void OnDisable()
        {
            this.mirror.Landed -= OnLanded;
            this.mirror.PoolDropped -= OnPoolDropped;
        }

        private void OnDestroy()
        {
            if (this.shakeCamera != null) this.shakeCamera.transform.position -= this.shakeApplied;
        }

        // ---- events ----

        private void OnLanded(SunMirror _, Vector2 at)
        {
            this.flash = 0.45f;
            this.trauma = Mathf.Max(this.trauma, 0.75f);
            for (int i = 0; i < 26; i++)
            {
                float a = -Mathf.PI * Random.value;
                float speed = Random.Range(0.6f, 1.8f);
                MoltenDrop(at, new Vector2(Mathf.Cos(a), -Mathf.Sin(a) * 0.8f) * speed, 1.1f);
            }
        }

        private void OnPoolDropped(SunMirror _, SunMirror.Pool pool)
        {
            var view = new PoolView { pool = pool };
            view.crust = Dot("Pool", SortOrder.GroundMarker + 3);
            view.top = Dot("PoolTop", SortOrder.GroundMarker + 4);
            view.glow = Dot("PoolGlow", SortOrder.GroundMarker + 5);
            this.views.Add(view);
        }

        // ---- every frame ----

        private void LateUpdate()
        {
            Shake();
            Camera camera = Camera.main;
            DrawPools();
            this.flash = Mathf.Max(0f, this.flash - Time.deltaTime * 3f);

            if (camera == null || !this.mirror.Active)
            {
                HideBeam();
                Place(this.screenFlash, camera != null ? (Vector2)camera.transform.position : Vector2.zero, ScreenSize(camera), 1f, FlashColor, this.flash);
                return;
            }

            float u = this.pixel;
            Vector2 view = camera.transform.position;
            float h = camera.orthographicSize, w = h * camera.aspect;
            Vector2 corner = view + new Vector2(w, h);
            Vector2 sun = corner + this.sunOffset;
            Vector2 center = this.mirror.Center;
            Vector2 pathStart = this.mirror.Start, pathEnd = this.mirror.End;
            Vector2 pathDir = (pathEnd - pathStart).normalized;
            float pathAngle = Mathf.Atan2(pathDir.y, pathDir.x);
            float t = this.mirror.Elapsed - this.mirror.Charge;
            float half = Vector2.Distance(pathStart, pathEnd) * 0.5f;
            float screen = ScreenSize(camera);

            // The sun's halo in the top right corner, strongest while the light is gathered.
            float haloAmount = t < 0f ? 1f + t / this.mirror.Charge : Mathf.Min(1f, (this.mirror.Duration - this.mirror.Elapsed) * 2f);
            Place(this.halo, corner, 140f * u * 2f, 1f, HaloInner, 0.6f * haloAmount);
            Place(this.haloWide, corner, 280f * u * 2f, 1f, HaloOuter, 0.25f * haloAmount);
            Place(this.screenFlash, view, screen, 1f, FlashColor, this.flash);

            if (t < 0f)
            {
                // Charge: the light gathers on the point.
                float q = 1f + t / this.mirror.Charge;
                Place(this.dim, view, screen, 1f, DimColor, 0.32f * q);
                for (int i = 0; i < ChargeRays; i++)
                {
                    int k = i - ChargeRays / 2;
                    LineRenderer ray = this.rays[i];
                    ray.enabled = true;
                    ray.SetPosition(0, sun + new Vector2(k * 14f * u, 0f));
                    ray.SetPosition(1, center + pathDir * (k * (1f - q) * half * 0.7f / (ChargeRays / 2)));
                    ray.widthMultiplier = (0.6f + q) * u * 1.5f;
                    Tint(ray, RayColor, 0.15f + q * 0.45f);
                }
                float rx = half * (1f - q * 0.85f) + 0.08f;
                Ellipse(this.chargeRing, center, rx, rx * 0.55f, 1.2f * u * 1.5f, RingGold, 0.4f + q * 0.5f, pathAngle);
                Place(this.chargeGlow, center, 36f * u * 1.4f, 1f, SpotWarm, q * 0.7f);
                Particles(pathStart, pathEnd, true);
                foreach (LineRenderer band in this.bands) band.enabled = false;
                foreach (LineRenderer ring in this.pulses) ring.enabled = false;
                foreach (LineRenderer line in this.shimmer) line.enabled = false;
                this.cast.enabled = false;
                this.spotCore.enabled = this.spotWarm.enabled = this.spotOuter.enabled = false;
                return;
            }

            // The beam.
            foreach (LineRenderer ray in this.rays) ray.enabled = false;
            this.chargeRing.enabled = false;
            this.chargeGlow.enabled = false;
            this.dim.enabled = false;
            float a = Mathf.Min(1f, t * 7f, (this.mirror.Duration - this.mirror.Elapsed) * 3f);
            float now = Time.time * 1000f;
            float flicker = 1f + Mathf.Sin(now / 35f) * 0.12f + Mathf.Sin(now / 13f) * 0.06f;
            Vector2 spot = this.mirror.BeamPoint;
            for (int i = 0; i < 4; i++)
            {
                LineRenderer band = this.bands[i];
                band.enabled = true;
                band.SetPosition(0, sun);
                band.SetPosition(1, spot);
                band.startWidth = BandWidths[i].x * 2f * u * this.beamWidthScale;
                band.endWidth = BandWidths[i].y * 2f * u * this.beamWidthScale * flicker;
                Tint(band, BandColors[i], a);
            }
            Place(this.spotOuter, spot, 58f * u * 3.2f, 0.66f, SpotOuter, 0.35f * a);
            Place(this.spotWarm, spot, 58f * u * 2.2f, 0.66f, SpotWarm, 0.75f * a);
            Place(this.spotCore, spot, 58f * u * 1.1f, 0.66f, SpotCore, 0.95f * a);
            for (int k = 0; k < PulseRings; k++)
            {
                float ph = (now / 420f + k / (float)PulseRings) % 1f;
                float r = (8f + ph * 48f) * u;
                Ellipse(this.pulses[k], spot, r, r * 0.5f, 1.4f * u * 1.4f, PulseColor, 0.55f * (1f - ph) * a);
            }
            for (int k = 0; k < ShimmerLines; k++)
            {
                LineRenderer line = this.shimmer[k];
                line.enabled = true;
                line.widthMultiplier = 0.7f * u * 1.4f;
                float yy = spot.y + (12f + k * 7f) * u, ph = now / 120f + k;
                for (int p = 0; p < ShimmerPoints; p++)
                {
                    float x = -16f + p * 2f;
                    line.SetPosition(p, new Vector3(spot.x + x * u, yy + Mathf.Sin(ph + x * 0.35f) * 1.4f * u, 0f));
                }
                Tint(line, ShimmerColor, 0.22f * a);
            }
            Place(this.cast, view, screen, 1f, Cast, 0.07f * a);
            this.trauma = Mathf.Max(this.trauma, 0.3f);
            Particles(spot, spot, false);
        }

        private static float ScreenSize(Camera camera) =>
            camera != null ? camera.orthographicSize * 2f * Mathf.Max(1f, camera.aspect) * 3.2f : 1f;

        private void HideBeam()
        {
            this.halo.enabled = this.haloWide.enabled = this.dim.enabled = this.cast.enabled = false;
            this.chargeGlow.enabled = this.spotOuter.enabled = this.spotWarm.enabled = this.spotCore.enabled = false;
            this.chargeRing.enabled = false;
            foreach (LineRenderer l in this.rays) l.enabled = false;
            foreach (LineRenderer l in this.bands) l.enabled = false;
            foreach (LineRenderer l in this.pulses) l.enabled = false;
            foreach (LineRenderer l in this.shimmer) l.enabled = false;
        }

        // Embers rising along the strip while charging; molten drops, embers and smoke off the beam's spot.
        private void Particles(Vector2 at, Vector2 to, bool charging)
        {
            this.particleClock += Time.deltaTime * (charging ? 40f : 45f);
            while (this.particleClock >= 1f)
            {
                this.particleClock -= 1f;
                if (charging)
                {
                    Vector2 p = Vector2.Lerp(at, to, Random.Range(0.1f, 0.9f)) + new Vector2(0f, Random.Range(-0.17f, 0.17f));
                    EmberAt(p, new Vector2(Random.Range(-0.04f, 0.04f), Random.Range(0.2f, 0.34f)), 0.7f);
                    continue;
                }
                for (int k = 0; k < 2; k++)
                {
                    float a = Mathf.PI * Random.Range(0.1f, 0.9f);
                    MoltenDrop(at, new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.9f) * Random.Range(0.4f, 1f), 1f);
                }
                if (Random.value < 0.3f)
                {
                    FxParticle.Spawn(new FxParticle.Spec
                    {
                        sprite = FxShapes.SoftDot, position = at + new Vector2(Random.Range(-0.07f, 0.07f), 0.06f),
                        velocity = new Vector2(Random.Range(-0.04f, 0.04f), Random.Range(0.22f, 0.36f)), lifetime = 1.6f,
                        startScale = 0.12f, endScale = 0.4f, color = Smoke, fadeIn = 0.1f, fadeOutFrom = 0.3f,
                        order = SortOrder.Tracer + 2,
                    });
                }
                if (Random.value < 0.5f)
                {
                    EmberAt(at + new Vector2(Random.Range(-0.1f, 0.1f), 0f), new Vector2(Random.Range(-0.1f, 0.1f), Random.Range(0.42f, 0.84f)), 1.1f);
                }
            }
        }

        private static void EmberAt(Vector2 at, Vector2 velocity, float life)
        {
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = at, velocity = velocity, lifetime = life,
                startScale = 0.035f, endScale = 0.02f, color = Ember, fadeOutFrom = 0.2f, order = SortOrder.Tracer + 6,
            });
        }

        private static void MoltenDrop(Vector2 at, Vector2 velocity, float life)
        {
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = at, velocity = velocity, gravity = new Vector2(0f, -3.5f),
                lifetime = life * Random.Range(0.5f, 0.8f), startScale = 0.05f, endScale = 0.02f,
                color = Molten[Random.Range(0, Molten.Length)], fadeOutFrom = 0.6f, order = SortOrder.Tracer + 5,
            });
        }

        // ---- the molten pools ----

        private void DrawPools()
        {
            float hotSeconds = this.mirror.PoolHotSeconds;
            float now = Time.time * 1000f;
            for (int i = this.views.Count - 1; i >= 0; i--)
            {
                PoolView v = this.views[i];
                SunMirror.Pool p = v.pool;
                if (p.age >= p.life)
                {
                    if (this.scorchSeconds > 0f && p.radius > 0.05f)
                    {
                        FxParticle.Spawn(new FxParticle.Spec
                        {
                            sprite = FxShapes.SoftDot, position = p.position, lifetime = this.scorchSeconds,
                            startScale = p.radius * 2.2f, endScale = p.radius * 2.2f, stretch = new Vector2(1f, 0.55f),
                            color = Scorch, fadeOutFrom = 1f - 1f / this.scorchSeconds, order = SortOrder.GroundMarker + 2,
                        });
                    }
                    Destroy(v.crust.gameObject);
                    Destroy(v.top.gameObject);
                    Destroy(v.glow.gameObject);
                    this.views.RemoveAt(i);
                    continue;
                }
                float hot = Mathf.Max(0f, 1f - p.age / hotSeconds);
                float fade = Mathf.Min(1f, (p.life - p.age) / 1.2f);
                float crustAlpha = fade * Mathf.Min(1f, 0.35f + p.age * 1.5f);
                Place(v.crust, p.position + new Vector2(0f, -0.008f), p.radius * 2.1f * 1.15f, 0.55f, Crust, crustAlpha);
                Place(v.top, p.position + new Vector2(-p.radius * 0.2f, p.radius * 0.1f), p.radius * 1.2f * 1.15f, 0.5f, CrustTop, crustAlpha);
                // Hot: a white-orange glow that reddens as it cools; afterwards a dull ember glow at the rim.
                float glow = Mathf.Max(hot, 0.25f * fade * Mathf.Max(0f, 1f - (p.age - hotSeconds) / 3f));
                float flick = 0.85f + Mathf.Sin(now / 90f + p.seed) * 0.15f;
                var color = new Color(1f, (110f + 90f * hot + 55f * hot * hot) / 255f, (150f * hot) / 255f, 1f);
                Place(v.glow, p.position, p.radius * 3.2f * 1.15f, 0.55f, color, (hot > 0f ? 0.95f * hot * flick : 0f) + glow * 0.35f);
            }
        }

        // ---- helpers ----

        private static void Place(SpriteRenderer renderer, Vector2 at, float size, float squash, Color color, float alpha)
        {
            renderer.enabled = alpha > 0.002f;
            if (!renderer.enabled) return;
            renderer.transform.position = at;
            renderer.transform.localScale = new Vector3(size, size * squash, 1f);
            color.a *= alpha;
            renderer.color = color;
        }

        private static void Tint(LineRenderer line, Color color, float alpha)
        {
            color.a *= alpha;
            line.startColor = color;
            line.endColor = color;
        }

        private static void Ellipse(LineRenderer line, Vector2 center, float rx, float ry, float width, Color color, float alpha, float angle = 0f)
        {
            line.enabled = alpha > 0.002f;
            if (!line.enabled) return;
            line.widthMultiplier = width;
            for (int i = 0; i < RingPoints; i++)
            {
                float a = i * Mathf.PI * 2f / RingPoints;
                float ex = Mathf.Cos(a) * rx, ey = Mathf.Sin(a) * ry, c = Mathf.Cos(angle), sn = Mathf.Sin(angle);
                line.SetPosition(i, new Vector3(center.x + ex * c - ey * sn, center.y + ex * sn + ey * c, 0f));
            }
            Tint(line, color, alpha);
        }

        // A shake that settles; takes its offset back the next frame.
        private void Shake()
        {
            if (this.shakeCamera != null) this.shakeCamera.transform.position -= this.shakeApplied;
            this.shakeApplied = Vector3.zero;
            this.trauma = Mathf.Max(0f, this.trauma - 2f * Time.deltaTime);
            if (!this.screenShake || this.trauma <= 0f) return;
            this.shakeCamera = Camera.main;
            if (this.shakeCamera == null) return;
            float t = Time.time, amount = this.maxShake * this.trauma * this.trauma;
            this.shakeApplied = new Vector3(Mathf.Sin(t * 73.1f) * Mathf.Cos(t * 19.7f), Mathf.Cos(t * 61.3f) * Mathf.Sin(t * 29.4f), 0f) * amount;
            this.shakeCamera.transform.position += this.shakeApplied;
        }
    }
}
