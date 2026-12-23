using UnityEngine;

namespace GuardianOfDawn
{
    // The bar under a built structure: how many storm bolts it can still take (Structure.StormHitsToShatter),
    // one segment per bolt, or the health the wax left it (StructureHealth) when that is less. A bolt that leaves it standing empties a segment with a jolt, a burst of embers and
    // smoke, and the cracked structure keeps smoking until it is destroyed or rebuilt. Presentation only.
    public class StructureHealthBar : MonoBehaviour
    {
        private const float Width = 0.8f;
        private const float Height = 0.1f;
        private const float Border = 0.03f;
        private const float BelowPivot = 0.28f;

        private static readonly Color Frame = new Color(0.12f, 0.09f, 0.08f, 0.95f);
        private static readonly Color Back = new Color(0.3f, 0.12f, 0.1f, 0.95f);
        private static readonly Color Healthy = new Color(0.45f, 0.9f, 0.35f, 1f);
        private static readonly Color Hurt = new Color(1f, 0.55f, 0.15f, 1f);
        private static readonly Color Mending = new Color(0.6f, 1f, 0.8f, 1f);
        private static readonly Color Hot = new Color(1f, 0.45f, 0.1f, 1f);

        private Structure structure;
        private Transform root;
        private SpriteRenderer fill;
        private SpriteRenderer shine;
        private SpriteRenderer[] dividers = new SpriteRenderer[0];
        private float shown = 1f;
        private float lastHealth = 1f;
        private float hitTime = float.NegativeInfinity;
        private float nextSmoke;

        private void Awake()
        {
            this.structure = GetComponent<Structure>();
            var go = new GameObject("Structure Health");
            this.root = go.transform;
            float left = -Width * 0.5f;
            Piece("Frame", left - Border, Width + Border * 2f, Height + Border * 2f, Frame, 0);
            Piece("Back", left, Width, Height, Back, 1);
            this.fill = Piece("Fill", left, Width, Height, Healthy, 2);
            this.shine = Piece("Shine", left, Width, Height * 0.3f, new Color(1f, 1f, 1f, 0.3f), 3);
            this.shine.transform.localPosition += new Vector3(0f, Height * 0.25f, 0f);
            int segments = Structure.StormHitsToShatter;
            this.dividers = new SpriteRenderer[Mathf.Max(0, segments - 1)];
            for (int i = 1; i < segments; i++)
            {
                this.dividers[i - 1] = Piece("Divider", left + Width * i / segments - Border * 0.5f, Border, Height, Frame, 4);
            }
        }

        private void OnEnable()
        {
            if (this.structure == null) return;
            this.structure.Cracked += OnHit;
            this.structure.Overheated += OnHit;
        }

        private void OnDisable()
        {
            if (this.structure == null) return;
            this.structure.Cracked -= OnHit;
            this.structure.Overheated -= OnHit;
        }

        private void OnDestroy()
        {
            if (this.root != null) Destroy(this.root.gameObject);
        }

        private float Health
        {
            get
            {
                if (this.structure.State == StructureState.Rubble) return 0f;
                return Mathf.Min(1f - (float)this.structure.StormHits / Structure.StormHitsToShatter, StructureHealth.ShareOf(this.structure));
            }
        }

        private void OnHit(Structure hit)
        {
            this.hitTime = Time.time;
            Vector2 body = (Vector2)this.transform.position + Vector2.up * 0.45f;
            // A jolt of embers and a puff of dark smoke where the bolt went in.
            for (int i = 0; i < 14; i++)
            {
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = body,
                    velocity = new Vector2(Random.Range(-2.2f, 2.2f), Random.Range(0.8f, 3.2f)), gravity = new Vector2(0f, -6f),
                    drag = 1.2f, lifetime = Random.Range(0.5f, 0.9f), startScale = 0.11f, endScale = 0.03f,
                    color = Random.value < 0.5f ? new Color(1f, 0.85f, 0.35f, 1f) : new Color(1f, 0.5f, 0.12f, 1f),
                    order = SortOrder.Tracer + 5,
                });
            }
            for (int i = 0; i < 5; i++)
            {
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = body + Random.insideUnitCircle * 0.2f,
                    velocity = new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.5f, 0.9f)), delay = i * 0.08f,
                    lifetime = 1.1f, startScale = 0.35f, endScale = 1f, color = new Color(0.3f, 0.27f, 0.28f, 0.6f),
                    fadeIn = 0.1f, fadeOutFrom = 0.35f, order = SortOrder.Tracer + 2,
                });
            }
        }

        private void LateUpdate()
        {
            if (this.structure == null) return;
            bool visible = this.structure.State != StructureState.Rubble && !this.structure.IsBuilding;
            this.root.gameObject.SetActive(visible);
            if (!visible)
            {
                this.shown = this.lastHealth = this.Health;
                return;
            }

            // The bar drains smoothly after a hit and shakes for a moment.
            float health = this.Health;
            this.shown = Mathf.MoveTowards(this.shown, health, Time.deltaTime * 2.5f);
            if (health > this.shown) this.shown = health;
            // A wax's throw shakes it too (a storm bolt does it with sparks, in OnHit).
            if (health < this.lastHealth - 0.001f) this.hitTime = Time.time;
            this.lastHealth = health;
            float sinceHit = Time.time - this.hitTime;
            Vector3 shake = sinceHit < 0.35f ? (Vector3)(Random.insideUnitCircle * 0.05f * (1f - sinceHit / 0.35f)) : Vector3.zero;
            this.root.position = this.transform.position + Vector3.down * BelowPivot + shake;

            float left = -Width * 0.5f;
            float width = Width * this.shown;
            this.fill.transform.localScale = new Vector3(width, Height, 1f);
            this.shine.transform.localScale = new Vector3(width, Height * 0.3f, 1f);
            bool hot = this.structure.State == StructureState.Overheated;
            Color color = hot ? Hot : Color.Lerp(Hurt, Healthy, health);
            if (StructureHealth.IsBeingMended(this.structure)) color = Color.Lerp(color, Mending, 0.6f + 0.4f * Mathf.Sin(Time.time * 8f));
            if (sinceHit < 0.25f) color = Color.Lerp(Color.white, color, sinceHit / 0.25f);
            this.fill.color = color;
            this.fill.transform.localPosition = new Vector3(left, 0f, 0f);

            // A cracked structure keeps smoking, now and then throwing a spark.
            if (this.structure.IsCracked && Time.time >= this.nextSmoke)
            {
                this.nextSmoke = Time.time + Random.Range(0.35f, 0.6f);
                Vector2 top = (Vector2)this.transform.position + new Vector2(Random.Range(-0.2f, 0.2f), 0.6f);
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = top, velocity = new Vector2(Random.Range(-0.1f, 0.15f), 0.6f),
                    lifetime = 1.4f, startScale = 0.2f, endScale = 0.65f, color = new Color(0.28f, 0.26f, 0.27f, 0.45f),
                    fadeIn = 0.2f, fadeOutFrom = 0.4f, order = SortOrder.Tracer + 1,
                });
                if (Random.value < 0.35f)
                {
                    FxParticle.Spawn(new FxParticle.Spec
                    {
                        sprite = FxShapes.SoftDot, position = top, velocity = Random.insideUnitCircle * 1.2f + Vector2.up * 0.6f,
                        gravity = new Vector2(0f, -4f), lifetime = 0.4f, startScale = 0.08f, endScale = 0.02f,
                        color = new Color(1f, 0.8f, 0.3f, 1f), order = SortOrder.Tracer + 5,
                    });
                }
            }
        }

        private SpriteRenderer Piece(string name, float left, float width, float height, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(this.root, false);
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
