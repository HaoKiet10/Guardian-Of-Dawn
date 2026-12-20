using UnityEngine;

namespace GuardianOfDawn
{
    // Draws the airstrike: the plane crossing the map at its altitude with its shadow on the ground and white
    // contrails off its wing tips, the bombs falling with short trails, and each blast: a local flash, two
    // shock rings, sparks and debris, smoke, a scorch left on the ground and a small camera shake that adds
    // up over the run of bombs. Display only; Airstrike does the damage. Design board: the "Hiệu ứng ngắm và
    // thả bom" artboard of the airstrike pattern canvas.
    //
    // Art (design/assets/specs/airstrike-assets.md), loaded from Resources/Airstrike:
    //   air_ca_voi_fly_e  9 rows S SSE SE ESE E ENE NE NNE N, 4 frames (ASSET-309)
    //   air_ca_voi_fly_w  7 rows SSW SW WSW W WNW NW NNW, 4 frames (ASSET-310)
    //   vfx_airstrike_bomb_heavy_fall  4 frames (ASSET-311)
    //   vfx_airstrike_blast            8 frames, ground point 42% up the cell (ASSET-312)
    // All 16 headings are drawn, none mirrored, so the light stays on the top left. The sheets are sliced by
    // their row and column counts, so a repainted sheet only has to keep the layout.
    [RequireComponent(typeof(Airstrike))]
    public class AirstrikeVisual : MonoBehaviour
    {
        private const string ArtFolder = "Airstrike/";
        private const int PlaneFrames = 4;
        // Sprite pixels per unit at the spec size (224 px cells).
        private const float PlanePpu = 128f;
        // Compass index (0 = E, counting anticlockwise in 22.5° steps) of each row of the two plane sheets.
        private static readonly int[] EastRows = { 12, 13, 14, 15, 0, 1, 2, 3, 4 };
        private static readonly int[] WestRows = { 11, 10, 9, 8, 7, 6, 5 };

        // The camera looks down at the ground at this angle (the art was projected at 38°): ground distances
        // up the screen are foreshortened by its sine, so a drag is turned into a ground heading with it.
        [SerializeField, Range(10f, 90f)] private float cameraElevation = 38f;
        [SerializeField, Min(0f)] private float altitude = 1.1f;
        [SerializeField, Min(1f)] private float planeFps = 24f;
        [SerializeField] private Vector2 shadowOffset = new Vector2(0.2f, -0.12f);
        [SerializeField, Range(0f, 1f)] private float shadowAlpha = 0.22f;
        [SerializeField, Min(1f)] private float blastFps = 24f;
        // The blast sheet's shockwave ring at frame 3 has this radius at scale 1 (77 px at PPU 128).
        [SerializeField, Min(0.1f)] private float blastArtRadius = 0.6f;
        [Header("Impact")]
        // How much wider each blast is drawn than the bomb's damage radius. Display only: what it hurts is
        // still Airstrike.BombRadius.
        [SerializeField, Min(1f)] private float blastSpread = 1.8f;
        [SerializeField] private bool screenShake = true;
        // Trauma each blast adds (0..1); the shake is its square times maxShake, in units.
        [SerializeField, Range(0f, 1f)] private float shakePerBomb = 0.35f;
        [SerializeField, Min(0f)] private float maxShake = 0.14f;
        [SerializeField, Min(0f)] private float shakeDecay = 1.8f;
        [SerializeField, Min(0f)] private float scorchSeconds = 7f;
        [Header("Contrails")]
        // Half the wingspan on the ground at scale 1, before the camera's foreshortening.
        [SerializeField, Min(0f)] private float wingTip = 0.75f;
        [SerializeField, Min(0.05f)] private float contrailSeconds = 0.5f;

        private static readonly Color FireColor = new Color32(0xff, 0x8a, 0x2a, 0xff);
        private static readonly Color FlashColor = new Color32(0xff, 0xf3, 0xd0, 0xff);
        private static readonly Color ShockColor = new Color32(0xff, 0xe3, 0xa8, 0xff);
        private static readonly Color DustColor = new Color(0.73f, 0.69f, 0.67f, 0.8f);
        private static readonly Color SparkColor = new Color32(0xff, 0xc2, 0x4b, 0xff);
        private static readonly Color SmokeColor = new Color(0.58f, 0.55f, 0.54f, 0.6f);
        private static readonly Color ScorchColor = new Color(0.16f, 0.11f, 0.09f, 0.7f);
        private static readonly Color[] DebrisColors = { new Color32(0xc3, 0xd0, 0xda, 0xff), new Color32(0x8d, 0x8a, 0x82, 0xff) };

        private Airstrike strike;
        private Sprite[][] planeFrames;
        private Sprite[] bombFrames;
        private Sprite[] blastFrames;
        private Sprite dot;
        private SpriteRenderer plane;
        private SpriteRenderer shadow;
        private TrailRenderer[] contrails;
        private int heading;
        private float trauma;
        private Vector3 shakeApplied;
        private Camera shakeCamera;

        private void Awake()
        {
            this.strike = GetComponent<Airstrike>();
            LoadArt();
            this.plane = NewRenderer("Plane", SortOrder.Weather + 20);
            this.shadow = NewRenderer("PlaneShadow", SortOrder.GroundMarker + 5);
            this.shadow.color = new Color(0.17f, 0.13f, 0.25f, this.shadowAlpha);
            this.plane.enabled = false;
            this.shadow.enabled = false;
            this.contrails = new[] { NewTrail("ContrailLeft"), NewTrail("ContrailRight") };
        }

        private TrailRenderer NewTrail(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(this.transform, false);
            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = FxShapes.LineMaterial;
            trail.time = this.contrailSeconds;
            trail.minVertexDistance = 0.05f;
            trail.widthCurve = AnimationCurve.Linear(0f, 0.06f, 1f, 0.015f);
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.45f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            trail.sortingOrder = SortOrder.Weather + 19;
            trail.emitting = false;
            return trail;
        }

        private void OnEnable()
        {
            this.strike.Launched += OnLaunched;
            this.strike.BombDropped += OnBombDropped;
            this.strike.BombLanded += OnBombLanded;
        }

        private void OnDisable()
        {
            this.strike.Launched -= OnLaunched;
            this.strike.BombDropped -= OnBombDropped;
            this.strike.BombLanded -= OnBombLanded;
        }

        private SpriteRenderer NewRenderer(string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(this.transform, false);
            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = order;
            return renderer;
        }

        private void LoadArt()
        {
            this.planeFrames = new Sprite[16][];
            Slice(Resources.Load<Texture2D>(ArtFolder + "air_ca_voi_fly_e"), EastRows);
            Slice(Resources.Load<Texture2D>(ArtFolder + "air_ca_voi_fly_w"), WestRows);
            this.bombFrames = Strip(Resources.Load<Texture2D>(ArtFolder + "vfx_airstrike_bomb_heavy_fall"), 4, new Vector2(0.5f, 0.1f), 32f);
            this.blastFrames = Strip(Resources.Load<Texture2D>(ArtFolder + "vfx_airstrike_blast"), 8, new Vector2(0.5f, 0.42f), 192f);
            this.dot = Dot();
        }

        // One plane sheet: a row per heading, PlaneFrames frames per row, top row first.
        private void Slice(Texture2D sheet, int[] rows)
        {
            if (sheet == null) return;
            float w = sheet.width / (float)PlaneFrames, h = sheet.height / (float)rows.Length;
            float ppu = PlanePpu * w / 224f;
            for (int r = 0; r < rows.Length; r++)
            {
                var frames = new Sprite[PlaneFrames];
                for (int f = 0; f < PlaneFrames; f++)
                {
                    var rect = new Rect(f * w, sheet.height - (r + 1) * h, w, h);
                    frames[f] = Sprite.Create(sheet, rect, new Vector2(0.5f, 0.5f), ppu);
                }
                this.planeFrames[rows[r]] = frames;
            }
        }

        // A one-row sheet of `count` frames; `specCell` is the frame width the spec draws at PPU 128.
        private static Sprite[] Strip(Texture2D sheet, int count, Vector2 pivot, float specCell)
        {
            if (sheet == null) return new Sprite[0];
            float w = sheet.width / (float)count;
            float ppu = 128f * w / specCell;
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++) frames[i] = Sprite.Create(sheet, new Rect(i * w, 0f, w, sheet.height), pivot, ppu);
            return frames;
        }

        // A soft round shadow for the falling bombs.
        private static Sprite Dot()
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, d < 1f ? 1f : 0f));
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 128f);
        }

        // The 16-way compass index of a flight direction on the map.
        public int HeadingIndex(Vector2 direction)
        {
            float squash = Mathf.Max(0.1f, Mathf.Sin(this.cameraElevation * Mathf.Deg2Rad));
            float angle = Mathf.Atan2(direction.y / squash, direction.x) * Mathf.Rad2Deg;
            return ((Mathf.RoundToInt(angle / 22.5f) % 16) + 16) % 16;
        }

        private void OnLaunched(Airstrike _, Vector2 target, Vector2 direction)
        {
            this.heading = HeadingIndex(direction);
            foreach (TrailRenderer trail in this.contrails) trail.Clear();
        }

        private void LateUpdate()
        {
            Shake();
            bool flying = this.strike.InFlight && Mathf.Abs(this.strike.PlaneProgress) < this.strike.ApproachDistance;
            this.plane.enabled = flying;
            this.shadow.enabled = flying;
            foreach (TrailRenderer trail in this.contrails) trail.emitting = flying;
            if (!flying) return;

            Vector2 ground = this.strike.StrikeTarget + this.strike.StrikeDirection * this.strike.PlaneProgress;
            Sprite[] frames = this.planeFrames[this.heading];
            if (frames == null) return;
            Sprite frame = frames[Mathf.FloorToInt(Time.time * this.planeFps) % frames.Length];
            this.plane.sprite = frame;
            this.shadow.sprite = frame;
            this.plane.transform.position = ground + new Vector2(0f, this.altitude);
            this.shadow.transform.position = ground + this.shadowOffset;
            this.shadow.transform.localScale = new Vector3(0.9f, 0.55f, 1f);

            // Wing tips: across the flight line on the ground, foreshortened up the screen.
            float squash = Mathf.Sin(this.cameraElevation * Mathf.Deg2Rad);
            Vector2 dir = this.strike.StrikeDirection;
            Vector2 across = new Vector2(-dir.y, dir.x * squash).normalized * this.wingTip;
            Vector2 body = ground + new Vector2(0f, this.altitude - 0.04f);
            this.contrails[0].transform.position = body + across;
            this.contrails[1].transform.position = body - across;
        }

        // A small shake that adds up over the run of bombs and settles. Moves the camera by an offset that it
        // takes back the next frame, so whatever else places the camera keeps working.
        private void Shake()
        {
            if (this.shakeCamera != null) this.shakeCamera.transform.position -= this.shakeApplied;
            this.shakeApplied = Vector3.zero;
            this.trauma = Mathf.Max(0f, this.trauma - this.shakeDecay * Time.deltaTime);
            if (!this.screenShake || this.trauma <= 0f) return;
            this.shakeCamera = Camera.main;
            if (this.shakeCamera == null) return;
            float t = Time.time, amount = this.maxShake * this.trauma * this.trauma;
            this.shakeApplied = new Vector3(Mathf.Sin(t * 71.3f) * Mathf.Cos(t * 23.1f), Mathf.Cos(t * 63.7f) * Mathf.Sin(t * 31.9f), 0f) * amount;
            this.shakeCamera.transform.position += this.shakeApplied;
        }

        private void OnDestroy()
        {
            if (this.shakeCamera != null) this.shakeCamera.transform.position -= this.shakeApplied;
        }

        private void OnBombDropped(Airstrike _, Vector2 point)
        {
            var go = new GameObject("AirstrikeBomb");
            go.transform.SetParent(this.transform, false);
            go.AddComponent<FallingBomb>().Init(this.bombFrames, this.dot, point, this.altitude, this.strike.FallSeconds);
        }

        private void OnBombLanded(Airstrike _, Vector2 point)
        {
            // Everything below is drawn at the bomb's radius times blastSpread: wider than what it hurts.
            float radius = this.strike.BombRadius * this.blastSpread;
            float k = this.blastSpread;
            float squash = Mathf.Sin(this.cameraElevation * Mathf.Deg2Rad);
            OneShotSprite.Play(this.blastFrames, this.blastFps, point, false, SortOrder.Tracer, radius / this.blastArtRadius);

            // A flash round this bomb only, never the whole screen.
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = point + new Vector2(0f, 0.12f * k), lifetime = 0.16f,
                startScale = radius * 4.4f, endScale = radius * 7f, color = FlashColor, fadeOutFrom = 0.01f,
                order = SortOrder.Tracer + 5,
            });
            // A fireball that swells and burns off, under the blast sheet's flame.
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = point + new Vector2(0f, 0.2f * k), velocity = new Vector2(0f, 0.6f),
                lifetime = 0.55f, startScale = radius * 1.4f, endScale = radius * 2.6f, color = FireColor,
                fadeOutFrom = 0.25f, order = SortOrder.Tracer - 3,
            });
            // A bright shock ring, a slower ring of dust, and a third faint ring that runs far out.
            FxRing.Spawn(new FxRing.Spec
            {
                center = point, startRadius = 0.1f, endRadius = radius * 1.9f, duration = 0.45f, squash = squash,
                width = 0.07f * k, color = ShockColor, order = SortOrder.Tracer - 1,
            });
            FxRing.Spawn(new FxRing.Spec
            {
                center = point, startRadius = 0.18f, endRadius = radius * 2.5f, duration = 0.85f, delay = 0.05f,
                squash = squash, width = 0.12f * k, color = DustColor, ripples = 7, rippleSize = 0.04f * k, order = SortOrder.Tracer - 2,
            });
            FxRing.Spawn(new FxRing.Spec
            {
                center = point, startRadius = radius * 0.5f, endRadius = radius * 3.4f, duration = 0.7f, delay = 0.03f,
                squash = squash, width = 0.05f * k, color = new Color(ShockColor.r, ShockColor.g, ShockColor.b, 0.45f),
                order = SortOrder.Tracer - 2,
            });
            for (int i = 0; i < 18; i++)
            {
                Vector2 way = Random.insideUnitCircle.normalized * Random.Range(2.1f, 4.5f) * k;
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = point + new Vector2(0f, 0.1f),
                    velocity = new Vector2(way.x, way.y * squash + 1.75f * k), gravity = new Vector2(0f, -7.7f * k), drag = 1.2f,
                    lifetime = Random.Range(0.38f, 0.68f), startScale = 0.11f, endScale = 0.05f, stretch = new Vector2(3f, 0.7f),
                    alignToVelocity = true, color = i % 3 == 0 ? FlashColor : SparkColor, fadeOutFrom = 0.3f,
                    order = SortOrder.Tracer + 6,
                });
            }
            for (int i = 0; i < 9; i++)
            {
                Vector2 way = Random.insideUnitCircle.normalized * Random.Range(1.1f, 2.6f) * k;
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.Square, position = point + new Vector2(0f, 0.08f),
                    velocity = new Vector2(way.x, way.y * squash + 2.4f * k), gravity = new Vector2(0f, -11f * k),
                    lifetime = 0.7f, startScale = Random.Range(0.08f, 0.15f), endScale = 0.08f, angle = Random.Range(0f, 90f),
                    spin = Random.Range(-450f, 450f), color = DebrisColors[i % 2], fadeOutFrom = 0.65f,
                    order = SortOrder.Tracer + 4,
                });
            }
            // A mushroom of smoke over the middle.
            for (int i = 0; i < 8; i++)
            {
                Vector2 off = Random.insideUnitCircle.normalized;
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = point + new Vector2(off.x * 0.18f * k, (0.12f + off.y * 0.1f) * k),
                    velocity = new Vector2(off.x * 0.33f * k, Random.Range(0.28f, 0.6f) * k), drag = 1.5f,
                    lifetime = Random.Range(1.3f, 1.9f), startScale = 0.35f * k, endScale = Random.Range(0.85f, 1.05f) * k,
                    color = SmokeColor, fadeIn = 0.1f, fadeOutFrom = 0.1f, order = SortOrder.Tracer + 2,
                });
            }
            // A skirt of dust rolling out along the ground to the edge of the blast.
            for (int i = 0; i < 12; i++)
            {
                float a = (i + Random.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / 12f;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * squash);
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = point + dir * radius * 0.3f,
                    velocity = dir * radius * Random.Range(2.6f, 3.4f), drag = 3.5f,
                    lifetime = Random.Range(0.9f, 1.3f), startScale = 0.25f * k, endScale = Random.Range(0.6f, 0.8f) * k,
                    stretch = new Vector2(1.4f, 0.7f), color = DustColor, fadeIn = 0.05f, fadeOutFrom = 0.2f,
                    order = SortOrder.Tracer - 4,
                });
            }
            // The scorch stays a while, then fades over its last second.
            if (this.scorchSeconds > 0f)
            {
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = point, lifetime = this.scorchSeconds,
                    startScale = radius * 2.3f, endScale = radius * 2.3f, stretch = new Vector2(1f, squash),
                    color = ScorchColor, fadeOutFrom = 1f - 1f / this.scorchSeconds, order = SortOrder.GroundMarker + 3,
                });
            }
            this.trauma = Mathf.Min(1f, this.trauma + this.shakePerBomb);
        }

        // One bomb on its way down from the plane to `ground`: it shrinks as it falls away from the camera and
        // its shadow grows under it.
        private class FallingBomb : MonoBehaviour
        {
            private Sprite[] frames;
            private SpriteRenderer body;
            private SpriteRenderer shade;
            private LineRenderer trail;
            private Vector2 ground;
            private float height;
            private float seconds;
            private float age;

            public void Init(Sprite[] frames, Sprite dot, Vector2 ground, float height, float seconds)
            {
                this.frames = frames;
                this.ground = ground;
                this.height = height;
                this.seconds = Mathf.Max(0.01f, seconds);
                this.shade = Child("Shadow", dot, SortOrder.GroundMarker + 4);
                this.shade.color = new Color(0.17f, 0.13f, 0.25f, 0.3f);
                this.body = Child("Body", frames.Length > 0 ? frames[0] : null, SortOrder.Weather + 10);
                // A short white streak above the bomb, shrinking as it falls.
                this.trail = new GameObject("Trail").AddComponent<LineRenderer>();
                this.trail.transform.SetParent(this.transform, false);
                this.trail.sharedMaterial = FxShapes.LineMaterial;
                this.trail.useWorldSpace = true;
                this.trail.positionCount = 2;
                this.trail.numCapVertices = 2;
                this.trail.startWidth = 0.035f;
                this.trail.endWidth = 0.01f;
                this.trail.startColor = new Color(1f, 1f, 1f, 0.55f);
                this.trail.endColor = new Color(1f, 1f, 1f, 0f);
                this.trail.sortingOrder = SortOrder.Weather + 9;
                Step();
            }

            private SpriteRenderer Child(string name, Sprite sprite, int order)
            {
                var go = new GameObject(name);
                go.transform.SetParent(this.transform, false);
                SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingOrder = order;
                return renderer;
            }

            private void Update()
            {
                this.age += Time.deltaTime;
                if (this.age >= this.seconds)
                {
                    Destroy(this.gameObject);
                    return;
                }
                Step();
            }

            private void Step()
            {
                float t = Mathf.Clamp01(this.age / this.seconds);
                Vector2 at = this.ground + new Vector2(0f, this.height * (1f - t * t));
                this.body.transform.position = at;
                this.trail.SetPosition(0, at + new Vector2(0f, 0.05f));
                this.trail.SetPosition(1, at + new Vector2(0f, 0.05f + 0.3f * (1f - t)));
                float s = Mathf.Lerp(1f, 0.7f, t);
                this.body.transform.localScale = new Vector3(s, s, 1f);
                if (this.frames.Length > 0) this.body.sprite = this.frames[Mathf.FloorToInt(this.age * 24f) % this.frames.Length];
                this.shade.transform.position = this.ground;
                float d = Mathf.Lerp(0.6f, 1.6f, t);
                this.shade.transform.localScale = new Vector3(d, d * 0.55f, 1f);
            }
        }
    }
}
