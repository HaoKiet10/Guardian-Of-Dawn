using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace GuardianOfDawn
{
    // Draws the supply drop. Display only; SupplyDrop gives the boosts.
    //   the Cá Voi transport crossing west to east at its altitude, with its shadow on the ground;
    //   each crate falling from it on a green chute (swaying), landing (the chute collapsing to the side, dust),
    //   then lying there with its beacon blinking until its boost is over, fading out over the last second;
    //   on landing a green ring bursting from the crate, a glow and +30% rising over the unit;
    //   while the unit is boosted a green ring breathing at its feet and +30% over it, blinking fast in the
    //   last two seconds (boosted towers also shoot green: TowerVisual).
    //
    // Art: the airstrike's plane sheet (Resources/Airstrike/air_ca_voi_fly_e, row 4 = heading E) and the crate
    // sheets rendered from the design canvas (Resources/SupplyDrop): crate_fall 6, crate_land 5, crate_idle 2
    // frames, 400 x 400 cells, ground point at (150, 330).
    [RequireComponent(typeof(SupplyDrop))]
    public class SupplyDropVisual : MonoBehaviour
    {
        private const string ArtFolder = "SupplyDrop/";
        private static readonly Color Ink = new Color32(0x2c, 0x22, 0x40, 0xff);
        private static readonly Color Pale = new Color32(0xe6, 0xf7, 0xd6, 0xff);

        [SerializeField, Min(10f)] private float cratePpu = 290f;
        [SerializeField, Min(0f)] private float altitude = 1.1f;
        [SerializeField, Min(1f)] private float planeFps = 24f;
        [SerializeField] private Vector2 shadowOffset = new Vector2(0.2f, -0.12f);

        private SupplyDrop drop;
        private Sprite[] planeFrames;
        private Sprite[] fallFrames;
        private Sprite[] landFrames;
        private Sprite[] idleFrames;
        private SpriteRenderer plane;
        private SpriteRenderer planeShadow;
        private readonly List<CrateView> views = new List<CrateView>();

        private void Awake()
        {
            this.drop = GetComponent<SupplyDrop>();
            LoadArt();
            this.plane = NewRenderer(this.transform, "Plane", SortOrder.Weather + 20);
            this.planeShadow = NewRenderer(this.transform, "PlaneShadow", SortOrder.GroundMarker + 5);
            this.planeShadow.color = new Color(0.17f, 0.13f, 0.25f, 0.22f);
        }

        private void OnEnable()
        {
            this.drop.Launched += OnLaunched;
            this.drop.CrateDropped += OnDropped;
            this.drop.CrateLanded += OnLanded;
        }

        private void OnDisable()
        {
            this.drop.Launched -= OnLaunched;
            this.drop.CrateDropped -= OnDropped;
            this.drop.CrateLanded -= OnLanded;
        }

        private static SpriteRenderer NewRenderer(Transform parent, string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = order;
            return renderer;
        }

        private void LoadArt()
        {
            // The plane sheet is 4 frames x 9 rows (S SSE SE ESE E ENE NE NNE N); row 4 heads east.
            Texture2D sheet = Resources.Load<Texture2D>("Airstrike/air_ca_voi_fly_e");
            this.planeFrames = new Sprite[0];
            if (sheet != null)
            {
                float w = sheet.width / 4f, h = sheet.height / 9f;
                this.planeFrames = new Sprite[4];
                for (int f = 0; f < 4; f++)
                    this.planeFrames[f] = Sprite.Create(sheet, new Rect(f * w, sheet.height - 5f * h, w, h), new Vector2(0.5f, 0.5f), 128f * w / 224f);
            }
            Vector2 pivot = new Vector2(150f / 400f, 70f / 400f);
            this.fallFrames = Strip("crate_fall", 6, pivot);
            this.landFrames = Strip("crate_land", 5, pivot);
            this.idleFrames = Strip("crate_idle", 2, pivot);
        }

        private Sprite[] Strip(string name, int count, Vector2 pivot)
        {
            Texture2D sheet = Resources.Load<Texture2D>(ArtFolder + name);
            if (sheet == null) return new Sprite[0];
            float w = sheet.width / (float)count;
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++) frames[i] = Sprite.Create(sheet, new Rect(i * w, 0f, w, sheet.height), pivot, this.cratePpu * w / 400f);
            return frames;
        }

        private void OnLaunched(SupplyDrop _)
        {
            foreach (CrateView v in this.views) if (v != null) Destroy(v.gameObject);
            this.views.Clear();
        }

        private void LateUpdate()
        {
            bool flying = this.drop.PlaneOut && this.planeFrames.Length > 0;
            this.plane.enabled = flying;
            this.planeShadow.enabled = flying;
            if (!flying) return;
            Vector2 ground = new Vector2(this.drop.PlaneX, this.drop.PlaneY);
            Sprite frame = this.planeFrames[Mathf.FloorToInt(Time.time * this.planeFps) % this.planeFrames.Length];
            this.plane.sprite = frame;
            this.planeShadow.sprite = frame;
            this.plane.transform.position = ground + new Vector2(0f, this.altitude);
            this.planeShadow.transform.position = ground + this.shadowOffset;
            this.planeShadow.transform.localScale = new Vector3(0.9f, 0.55f, 1f);
        }

        private void OnDropped(SupplyDrop _, SupplyDrop.Crate crate)
        {
            var go = new GameObject("SupplyCrate");
            go.transform.SetParent(this.transform, false);
            CrateView view = go.AddComponent<CrateView>();
            view.Init(this, crate, new Vector2(this.drop.PlaneX, this.drop.PlaneY + this.altitude - 0.15f));
            this.views.Add(view);
        }

        private void OnLanded(SupplyDrop _, SupplyDrop.Crate crate)
        {
            Color g = SupplyDrop.BoostColor;
            float squash = AbilityFx.GroundSquash;
            FxRing.Spawn(new FxRing.Spec
            {
                center = crate.land, startRadius = 0.1f, endRadius = 0.95f, duration = 0.55f, squash = squash,
                width = 0.07f, color = g, order = SortOrder.GroundMarker + 8,
            });
            FxRing.Spawn(new FxRing.Spec
            {
                center = crate.UnitPosition, startRadius = 0.2f, endRadius = 0.7f, duration = 0.6f, delay = 0.12f, squash = squash,
                width = 0.05f, color = new Color(Pale.r, Pale.g, Pale.b, 0.7f), order = SortOrder.GroundMarker + 8,
            });
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = crate.land + new Vector2(0f, 0.1f), lifetime = 0.35f,
                startScale = 0.4f, endScale = 1.1f, stretch = new Vector2(1f, 0.6f), color = new Color(g.r, g.g, g.b, 0.55f),
                fadeOutFrom = 0.1f, order = SortOrder.Tracer - 4,
            });
            float top = crate.tower != null ? AbilityFx.TopHeight(crate.tower, 0.9f) : 0.7f;
            AbilityFx.Float("+" + Mathf.RoundToInt(this.drop.BoostPercent) + "%", crate.UnitPosition + new Vector2(0f, top + 0.1f), g, 3f, 1.1f);
            // Green sparks lifting off the unit.
            for (int i = 0; i < 8; i++)
            {
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = crate.UnitPosition + new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.05f, top * 0.6f)),
                    velocity = new Vector2(0f, Random.Range(0.6f, 1.2f)), drag = 1f, lifetime = Random.Range(0.5f, 0.8f),
                    startScale = 0.08f, endScale = 0.03f, color = i % 2 == 0 ? g : Pale, fadeIn = 0.1f, fadeOutFrom = 0.4f,
                    order = SortOrder.Tracer + 3,
                });
            }
        }

        // One crate from the drop: falling, landing, lying there, then the boost ring and label on its unit.
        private class CrateView : MonoBehaviour
        {
            private SupplyDropVisual owner;
            private SupplyDrop.Crate crate;
            private Vector2 from;
            private SpriteRenderer body;
            private SpriteRenderer shade;
            private LineRenderer aura;
            private TextMeshPro label;
            private float unitTop;

            public void Init(SupplyDropVisual owner, SupplyDrop.Crate crate, Vector2 from)
            {
                this.owner = owner;
                this.crate = crate;
                this.from = from;
                this.shade = NewRenderer(this.transform, "Shadow", SortOrder.GroundMarker + 4);
                this.shade.sprite = FxShapes.SoftDot;
                this.body = NewRenderer(this.transform, "Crate", SortOrder.Weather + 8);
                this.aura = AbilityFx.Ellipse(this.transform, "BoostRing", 40, SortOrder.GroundMarker + 7);
                this.aura.enabled = false;
                this.unitTop = crate.tower != null ? AbilityFx.TopHeight(crate.tower, 0.9f) : 0.7f;
                this.label = AbilityFx.Label(this.transform, "+" + Mathf.RoundToInt(owner.drop.BoostPercent) + "%", 2.2f, SupplyDrop.BoostColor, SortOrder.HealthBar + 6);
                this.label.gameObject.SetActive(false);
                Step();
            }

            private void Update() => Step();

            private void Step()
            {
                SupplyDrop drop = this.owner.drop;
                float now = Time.time;
                if (!this.crate.landed)
                {
                    // Falling: drifts down from under the plane to its spot, the chute swaying.
                    float t = Mathf.Clamp01((now - this.crate.droppedAt) / drop.FallSeconds);
                    float ease = 1f - (1f - t) * (1f - t);
                    Vector2 at = Vector2.Lerp(this.from, this.crate.land, ease * 0.15f + t * 0.85f);
                    at.y = Mathf.Lerp(this.from.y, this.crate.land.y, t * t * 0.4f + t * 0.6f);
                    Show(this.owner.fallFrames, (now - this.crate.droppedAt) * 10f, true);
                    this.body.transform.position = at;
                    this.body.sortingOrder = SortOrder.Weather + 8;
                    this.body.color = Color.white;
                    SetShade(Mathf.Lerp(0.15f, 0.42f, t), 0.25f * t + 0.05f);
                    return;
                }

                float since = now - this.crate.landedAt, left = drop.BoostSeconds - since;
                if (left <= 0f)
                {
                    Destroy(this.gameObject);
                    return;
                }
                float landSeconds = this.owner.landFrames.Length / 12f;
                if (since < landSeconds) Show(this.owner.landFrames, since * 12f, false);
                else Show(this.owner.idleFrames, (since - landSeconds) * 3f, true);
                this.body.transform.position = this.crate.land;
                this.body.sortingOrder = SortOrder.ForY(this.crate.land.y);
                float fade = Mathf.Clamp01(left);
                this.body.color = new Color(1f, 1f, 1f, fade);
                SetShade(0.42f, 0.3f * fade);

                // The boost on its unit: a breathing ring at its feet and +30% over it; blinking in the last 2 s.
                Component unit = this.crate.Unit;
                bool shown = unit != null && (left > 2f || Mathf.Repeat(now * 6f, 1f) < 0.6f);
                this.aura.enabled = shown;
                this.label.gameObject.SetActive(shown);
                if (!shown) return;
                Vector2 feet = unit.transform.position;
                float breathe = 0.5f + 0.5f * Mathf.Sin(now * 4f);
                float rr = (this.crate.tower != null ? 0.5f : 0.38f) * (1f + 0.05f * breathe);
                AbilityFx.SetEllipse(this.aura, feet, rr, rr * 0.5f);
                Color g = SupplyDrop.BoostColor;
                AbilityFx.SetColor(this.aura, new Color(g.r, g.g, g.b, 0.55f + 0.4f * breathe), 0.055f);
                this.label.transform.position = feet + new Vector2(0f, this.unitTop + 0.12f + 0.04f * breathe);
            }

            private void Show(Sprite[] frames, float frame, bool loop)
            {
                if (frames.Length == 0) return;
                int i = Mathf.FloorToInt(frame);
                this.body.sprite = frames[loop ? i % frames.Length : Mathf.Min(i, frames.Length - 1)];
            }

            private void SetShade(float size, float alpha)
            {
                this.shade.transform.position = this.crate.land;
                this.shade.transform.localScale = new Vector3(size, size * 0.5f, 1f);
                this.shade.color = new Color(Ink.r, Ink.g, Ink.b, alpha);
            }
        }
    }
}
