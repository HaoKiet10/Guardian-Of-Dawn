using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // In the day, wax walking past a structure throw a lump of themselves at it now and then: one throw at a time
    // for the whole map, so the pressure does not grow with the crowd. At dusk every standing structure is whole
    // again. Added by LevelRun (not in the tutorial).
    public class TowerSiege : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float interval = 2.5f;
        [SerializeField, Min(0f)] private float damage = 8f;
        [SerializeField, Min(0f)] private float reach = 2.2f;
        // Before this day the wax leave structures alone, so the first days teach building in peace.
        [SerializeField, Min(1)] private int fromDay = 3;

        private LevelRun run;
        private float nextIn;
        private readonly List<(Wax wax, Structure structure)> pairs = new List<(Wax, Structure)>();

        public void Begin(LevelRun level)
        {
            this.run = level;
            level.PhaseChanged += OnPhaseChanged;
        }

        private void OnDestroy()
        {
            if (this.run != null) this.run.PhaseChanged -= OnPhaseChanged;
        }

        private void OnPhaseChanged(LevelPhase phase)
        {
            this.nextIn = this.interval;
            if (phase != LevelPhase.Night) return;
            foreach (BuildPlot plot in this.run.Plots)
            {
                Structure structure = plot != null ? plot.Occupant : null;
                if (structure != null && StructureHealth.ShareOf(structure) < 1f) StructureHealth.Of(structure).Heal(float.MaxValue);
            }
        }

        private void Update()
        {
            if (this.run == null || this.run.Phase != LevelPhase.Day || this.run.Day < this.fromDay) return;
            this.nextIn -= Time.deltaTime;
            if (this.nextIn > 0f) return;
            this.nextIn = this.interval;

            this.pairs.Clear();
            foreach (Wax wax in WaxRegistry.Waxes)
            {
                // Netted or frozen wax can't throw, as they can't strike.
                if (wax == null || !wax.IsTargetable || wax.State != WaxState.Walking || wax.IsFightingSquad || wax.SpeedMultiplier <= 0f) continue;
                foreach (BuildPlot plot in this.run.Plots)
                {
                    Structure structure = plot != null ? plot.Occupant : null;
                    if (structure == null || !structure.IsActive) continue;
                    if (Vector2.Distance(wax.transform.position, structure.transform.position) <= this.reach) this.pairs.Add((wax, structure));
                }
            }
            if (this.pairs.Count == 0) return;
            (Wax thrower, Structure target) = this.pairs[Random.Range(0, this.pairs.Count)];
            WaxLump.Throw((Vector2)thrower.transform.position + Vector2.up * 0.5f, target, this.damage);
        }
    }

    // A lump of wax in the air: it arcs to the structure and hurts it on landing.
    public class WaxLump : MonoBehaviour
    {
        private const float Seconds = 0.55f, Arc = 0.7f;

        private Vector2 from;
        private Structure target;
        private float damage;
        private float age;

        public static void Throw(Vector2 from, Structure target, float damage)
        {
            var go = new GameObject("Wax Lump");
            go.transform.position = from;
            var lump = go.AddComponent<WaxLump>();
            lump.from = from;
            lump.target = target;
            lump.damage = damage;
            Dot(go.transform, 0.3f, new Color32(0x2c, 0x22, 0x40, 0xff), 0);
            Dot(go.transform, 0.22f, new Color32(0xff, 0xb5, 0x2e, 0xff), 1);
        }

        private static void Dot(Transform parent, float size, Color color, int order)
        {
            var go = new GameObject("Dot");
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(size, size * 0.85f, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = FxShapes.SoftDot;
            renderer.color = color;
            renderer.sortingOrder = SortOrder.Tracer + order;
        }

        private void Update()
        {
            this.age += Time.deltaTime;
            if (this.target == null)
            {
                Destroy(this.gameObject);
                return;
            }
            Vector2 goal = (Vector2)this.target.transform.position + Vector2.up * 0.4f;
            float k = this.age / Seconds;
            if (k < 1f)
            {
                this.transform.position = Vector2.Lerp(this.from, goal, k) + Vector2.up * (Mathf.Sin(k * Mathf.PI) * Arc);
                return;
            }
            Destroy(this.gameObject);
            StructureHealth.Of(this.target).TakeDamage(this.damage);
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3f;
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = goal, velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.7f) * 1.1f,
                    gravity = Vector2.down * 3f, lifetime = 0.35f, startScale = 0.16f, endScale = 0.05f,
                    color = new Color32(0xff, 0xb5, 0x2e, 0xff), fadeOutFrom = 0.5f, order = SortOrder.Tracer,
                });
            }
        }
    }
}
