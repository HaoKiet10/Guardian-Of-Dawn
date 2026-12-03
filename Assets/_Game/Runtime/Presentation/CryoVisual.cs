using System;
using UnityEngine;

namespace GuardianOfDawn
{
    // The cryo tower's cold (Assets/Art/Towers/CryoTower/README.md). While wax are inside its range:
    //   - every few seconds a cold wave spreads from the tower to the edge of the range, its edge rippling,
    //     and ice crystals spring up on the ground where it passes;
    //   - cold mist drifts over the area, which shows as a faint frosted ellipse;
    //   - slowed wax get the slowed badge (WaxVisual) and a frosty tint.
    // Each tier looks colder: more waves per pulse, more crystals and mist, snowflakes from tier 1 and a
    // deeper blue at tier 2.
    [RequireComponent(typeof(CryoAura))]
    public class CryoVisual : MonoBehaviour
    {
        [Serializable]
        public class TierLook
        {
            [Min(1)] public int waves = 1;
            public Color wave = new Color(0.75f, 0.95f, 1f, 0.9f);
            [Min(0)] public int crystals = 4;
            [Min(0f)] public float mistPerSecond = 5f;
            [Min(0f)] public float flakesPerSecond;
            public Color mist = new Color(0.85f, 0.95f, 1f, 0.3f);
            [Range(0f, 1f)] public float areaAlpha = 0.18f;
        }

        [SerializeField] private Sprite[] ring = new Sprite[0];
        // vfx_frozen: frame 0 is an ice cluster, the last frame its shards.
        [SerializeField] private Sprite[] crystal = new Sprite[0];
        // vfx_slow: snowflakes.
        [SerializeField] private Sprite[] flake = new Sprite[0];
        [SerializeField, Min(0.1f)] private float pulseEvery = 1.8f;
        [SerializeField, Min(0.05f)] private float waveSeconds = 0.75f;
        // Radius (x) of the ring's last frame at scale 1: 120 px.
        [SerializeField, Min(0.01f)] private float ringRadiusAtScale1 = 0.9375f;
        [SerializeField] private TierLook[] tiers =
        {
            new TierLook(),
            new TierLook { waves = 2, wave = new Color(0.6f, 0.88f, 1f, 0.95f), crystals = 7, mistPerSecond = 8f, flakesPerSecond = 4f, areaAlpha = 0.24f },
            new TierLook { waves = 3, wave = new Color(0.45f, 0.72f, 1f, 1f), crystals = 11, mistPerSecond = 12f, flakesPerSecond = 9f,
                mist = new Color(0.75f, 0.88f, 1f, 0.36f), areaAlpha = 0.32f },
        };

        private Structure structure;
        private SpriteRenderer area;
        private float sincePulse = float.MaxValue;
        private float mistClock;
        private float flakeClock;
        private float areaShown;

        private void Awake()
        {
            this.structure = GetComponent<Structure>();
            var go = new GameObject("Frost Area");
            this.area = go.AddComponent<SpriteRenderer>();
            this.area.sortingOrder = SortOrder.GroundMarker + 2;
            this.area.enabled = false;
        }

        private void OnDestroy()
        {
            if (this.area != null) Destroy(this.area.gameObject);
        }

        private void LateUpdate()
        {
            float delta = Time.deltaTime;
            this.sincePulse += delta;
            bool active = this.structure != null && this.structure.IsActive;
            float range = this.structure != null ? this.structure.Range : 3f;
            Vector2 center = this.transform.position;
            bool waxInRange = active && TargetSelector.ClosestToWall(center, range) != null;
            int tier = this.structure != null ? this.structure.Tier : 0;
            TierLook look = this.tiers.Length > 0 ? this.tiers[Mathf.Clamp(tier, 0, this.tiers.Length - 1)] : new TierLook();

            if (waxInRange)
            {
                if (this.sincePulse >= this.pulseEvery)
                {
                    this.sincePulse = 0f;
                    Pulse(center, range, look);
                }
                this.mistClock += delta * look.mistPerSecond;
                while (this.mistClock >= 1f)
                {
                    this.mistClock -= 1f;
                    Mist(center, range, look);
                }
                this.flakeClock += delta * look.flakesPerSecond;
                while (this.flakeClock >= 1f)
                {
                    this.flakeClock -= 1f;
                    Flake(center, range);
                }
            }

            this.areaShown = Mathf.MoveTowards(this.areaShown, waxInRange ? 1f : 0f, delta * 3f);
            bool show = this.areaShown > 0.001f && this.ring.Length > 0;
            this.area.enabled = show;
            if (!show) return;
            this.area.sprite = this.ring[this.ring.Length - 1];
            this.area.transform.position = center;
            float scale = range / this.ringRadiusAtScale1;
            this.area.transform.localScale = new Vector3(scale, scale, 1f);
            this.area.color = new Color(0.85f, 0.95f, 1f, look.areaAlpha * this.areaShown);
        }

        // One cold wave (or a train of them) and the crystals it raises.
        private void Pulse(Vector2 center, float range, TierLook look)
        {
            for (int w = 0; w < look.waves; w++)
            {
                float delay = w * 0.18f;
                FxRing.Spawn(new FxRing.Spec
                {
                    center = center, startRadius = 0.15f, endRadius = range, duration = this.waveSeconds, delay = delay,
                    width = 0.11f - 0.02f * w, color = look.wave, ripples = 9 + 2 * w, rippleSize = 0.06f,
                    order = SortOrder.GroundMarker + 4,
                });
                // A softer, wider band just behind the edge: the cold air the wave pushes out.
                FxRing.Spawn(new FxRing.Spec
                {
                    center = center, startRadius = 0.1f, endRadius = range * 0.94f, duration = this.waveSeconds, delay = delay + 0.04f,
                    width = 0.3f, color = new Color(look.wave.r, look.wave.g, look.wave.b, 0.22f), ripples = 5, rippleSize = 0.04f,
                    order = SortOrder.GroundMarker + 3,
                });
            }

            if (this.crystal.Length == 0) return;
            for (int i = 0; i < look.crystals; i++)
            {
                float angle = (i + UnityEngine.Random.Range(0.1f, 0.9f)) / look.crystals * Mathf.PI * 2f;
                float share = UnityEngine.Random.Range(0.45f, 0.95f);
                Vector2 at = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.72f) * range * share;
                // Springs up as the wave's edge passes it (the wave slows toward the edge).
                float reach = 1f - Mathf.Sqrt(1f - share);
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = this.crystal[0], position = at, delay = reach * this.waveSeconds, lifetime = 0.9f,
                    startScale = 0.2f, endScale = 0.5f, color = new Color(1f, 1f, 1f, 0.95f), fadeIn = 0.12f, fadeOutFrom = 0.55f,
                    order = SortOrder.ForY(at.y) + 1,
                });
            }
        }

        private void Mist(Vector2 center, float range, TierLook look)
        {
            Vector2 offset = UnityEngine.Random.insideUnitCircle * range * 0.85f;
            offset.y *= 0.72f;
            Vector2 drift = offset.normalized * UnityEngine.Random.Range(0.1f, 0.3f) + Vector2.up * 0.08f;
            float size = UnityEngine.Random.Range(0.7f, 1.2f);
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = center + offset, velocity = drift, lifetime = 1.6f,
                startScale = size * 0.6f, endScale = size * 1.3f, stretch = new Vector2(1.4f, 0.8f),
                color = look.mist, fadeIn = 0.3f, fadeOutFrom = 0.5f, order = SortOrder.GroundMarker + 5,
            });
        }

        private void Flake(Vector2 center, float range)
        {
            if (this.flake.Length == 0) return;
            Vector2 offset = UnityEngine.Random.insideUnitCircle * range * 0.85f;
            offset.y *= 0.72f;
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = this.flake[UnityEngine.Random.Range(0, this.flake.Length)], position = center + offset + Vector2.up * 0.7f,
                velocity = new Vector2(UnityEngine.Random.Range(-0.15f, 0.15f), -0.4f), lifetime = 1.4f,
                startScale = 0.5f, endScale = 0.35f, spin = UnityEngine.Random.Range(-90f, 90f),
                color = new Color(1f, 1f, 1f, 0.9f), fadeIn = 0.15f, fadeOutFrom = 0.6f, order = SortOrder.Tracer - 4,
            });
        }
    }
}
