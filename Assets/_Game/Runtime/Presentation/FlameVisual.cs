using System;
using UnityEngine;

namespace GuardianOfDawn
{
    // The flamethrower's fire: while ConeSpray sprays, the nozzle (TowerVisual's muzzle) spits fire blobs one
    // after another along the way the spray aims, each flying out to the end of the range, swelling and burning
    // out. ConeSpray swings the aim slowly, so the blobs sweep across the path instead of jumping.
    // Every tier fires differently:
    //   tier 0: single orange blobs;
    //   tier 1: twin blobs, hotter (red rim, white-yellow core), trailing embers;
    //   tier 2: big deep-red fireballs trailing embers that burst in a ring of flame where they land.
    [RequireComponent(typeof(ConeSpray))]
    public class FlameVisual : MonoBehaviour
    {
        [Serializable]
        public class TierLook
        {
            [Min(0.02f)] public float every = 0.17f;
            [Min(0.05f)] public float size = 0.34f;
            [Min(1)] public int perShot = 1;
            public Color glow = new Color(1f, 0.45f, 0.1f, 0.85f);
            public Color core = new Color(1f, 0.92f, 0.6f, 1f);
            // Draw the flame sheet (vfx_burning) on each blob.
            public bool flameSheet = true;
            public bool embers;
            public bool burst;
        }

        // The flame drawn on each blob (vfx_burning); the blob's glow is a soft dot.
        [SerializeField] private Sprite[] flame = new Sprite[0];
        [SerializeField, Min(1f)] private float flameFps = 12f;
        [SerializeField, Min(0.05f)] private float blobSeconds = 0.5f;
        // Blobs leave within this share of the cone's angle around the aim.
        [SerializeField, Range(0f, 1f)] private float spreadShare = 0.3f;
        [SerializeField] private TierLook[] tiers =
        {
            new TierLook(),
            new TierLook { every = 0.15f, size = 0.4f, perShot = 2, glow = new Color(1f, 0.28f, 0.05f, 0.9f),
                core = new Color(1f, 0.97f, 0.75f, 1f), embers = true },
            new TierLook { every = 0.14f, size = 0.62f, perShot = 1, glow = new Color(0.95f, 0.12f, 0.03f, 0.92f),
                core = new Color(1f, 0.8f, 0.35f, 1f), embers = true, burst = true },
        };

        private ConeSpray spray;
        private Structure structure;
        private TowerVisual towerVisual;
        private float clock;

        private void Awake()
        {
            this.spray = GetComponent<ConeSpray>();
            this.structure = GetComponent<Structure>();
            this.towerVisual = GetComponent<TowerVisual>();
        }

        private void LateUpdate()
        {
            bool on = this.spray.IsSpraying && (this.structure == null || this.structure.IsActive);
            if (!on)
            {
                this.clock = float.MaxValue;
                return;
            }
            int tier = this.structure != null ? this.structure.Tier : 0;
            TierLook look = this.tiers.Length > 0 ? this.tiers[Mathf.Clamp(tier, 0, this.tiers.Length - 1)] : new TierLook();
            this.clock += Time.deltaTime;
            if (this.clock < look.every) return;
            this.clock = 0f;

            Vector2 root = this.towerVisual != null ? this.towerVisual.Muzzle() : (Vector2)this.transform.position;
            Vector2 aim = this.spray.Aim.sqrMagnitude > 0.0001f ? this.spray.Aim : Vector2.right;
            float spread = this.spray.ConeAngle * 0.5f * this.spreadShare;
            for (int i = 0; i < look.perShot; i++)
            {
                // Twin blobs leave on either side of the aim; a single one anywhere in the spread.
                float angle = look.perShot == 1 ? UnityEngine.Random.Range(-spread, spread)
                    : Mathf.Lerp(-spread, spread, (i + UnityEngine.Random.Range(0.2f, 0.8f)) / look.perShot);
                Spit(root, Quaternion.Euler(0f, 0f, angle) * aim, look);
            }
        }

        private void Spit(Vector2 root, Vector2 direction, TierLook look)
        {
            float range = this.structure != null ? this.structure.Range : 2.5f;
            float distance = Mathf.Max(0.4f, range - Vector2.Distance(root, this.transform.position));
            // Leaves fast and slows down as it burns out (drag), ending near the edge of the range.
            const float drag = 1.6f;
            Vector2 velocity = direction * (distance / this.blobSeconds * 1.6f);
            // A little lift, so the blob arcs and then sinks onto the path.
            Vector2 gravity = new Vector2(0f, -0.6f);
            float size = look.size;

            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = root, velocity = velocity, drag = drag, gravity = gravity,
                lifetime = this.blobSeconds, startScale = size * 0.6f, endScale = size * 1.5f,
                color = look.glow, fadeIn = 0.1f, fadeOutFrom = 0.55f, order = SortOrder.Tracer - 2,
            });
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = root, velocity = velocity, drag = drag, gravity = gravity,
                lifetime = this.blobSeconds * 0.8f, startScale = size * 0.35f, endScale = size * 0.5f,
                color = look.core, fadeIn = 0.05f, fadeOutFrom = 0.4f, order = SortOrder.Tracer - 1,
            });
            if (look.flameSheet && this.flame.Length > 0)
            {
                FxParticle.Spawn(new FxParticle.Spec
                {
                    frames = this.flame, fps = this.flameFps, position = root, velocity = velocity, drag = drag, gravity = gravity,
                    lifetime = this.blobSeconds * 0.9f, startScale = size * 1.2f, endScale = size * 2f,
                    color = Color.white, fadeIn = 0.1f, fadeOutFrom = 0.5f, order = SortOrder.Tracer,
                });
            }
            if (look.embers)
            {
                // Sparks shed behind the blob, falling away.
                for (int e = 0; e < 3; e++)
                {
                    FxParticle.Spawn(new FxParticle.Spec
                    {
                        sprite = FxShapes.SoftDot, position = root, velocity = velocity * UnityEngine.Random.Range(0.55f, 0.85f)
                            + UnityEngine.Random.insideUnitCircle * 0.4f,
                        drag = drag, gravity = new Vector2(0f, -1.5f), delay = e * 0.05f, lifetime = this.blobSeconds * 0.9f,
                        startScale = 0.09f, endScale = 0.03f, color = look.core, fadeOutFrom = 0.5f, order = SortOrder.Tracer,
                    });
                }
            }

            float travel = (1f - Mathf.Exp(-drag * this.blobSeconds)) / drag;
            Vector2 end = root + velocity * travel + gravity * (this.blobSeconds * this.blobSeconds * 0.35f);
            if (look.burst)
            {
                // Lands in a ring of flame.
                FxRing.Spawn(new FxRing.Spec
                {
                    center = end, startRadius = 0.08f, endRadius = 0.45f, duration = 0.3f, delay = this.blobSeconds * 0.8f,
                    width = 0.08f, color = look.glow, ripples = 7, rippleSize = 0.05f, order = SortOrder.Tracer - 2,
                });
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = end, delay = this.blobSeconds * 0.8f, lifetime = 0.25f,
                    startScale = size * 0.8f, endScale = size * 1.6f, color = look.core, fadeOutFrom = 0.3f, order = SortOrder.Tracer - 1,
                });
            }
            // A wisp of smoke where it burns out.
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = end, velocity = new Vector2(0f, 0.35f),
                delay = this.blobSeconds * 0.75f, lifetime = 0.5f, startScale = size * 0.6f, endScale = size * 1.4f,
                color = new Color(0.35f, 0.3f, 0.3f, 0.35f), fadeIn = 0.2f, fadeOutFrom = 0.3f, order = SortOrder.Tracer - 3,
            });
        }
    }
}
