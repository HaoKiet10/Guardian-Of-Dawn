using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Draws the chain tesla's bolt: a flickering zigzag lightning (LightningBolt) from the sphere on top of the
    // tower (TowerVisual's muzzle) to each wax ChainLightning hit, with an electric flash on every one of them,
    // bigger on the first. The tower's discharge animation is played by TowerVisual. By tier:
    //   tier 0: the violet bolt;
    //   tier 1: the bolt spreads: thicker, with sparks crackling out of every wax it hits and a ring of charge;
    //   tier 2: the bolt turns blue, and every hit bursts in a shock ring that shoves the wax back (ChainLightning).
    [RequireComponent(typeof(ChainLightning))]
    public class TeslaVisual : MonoBehaviour
    {
        [SerializeField] private Sprite[] hit = new Sprite[0];
        [SerializeField, Min(1f)] private float hitFps = 14f;
        // How far the zigzag swings off the straight line, in world units.
        [SerializeField, Min(0f)] private float jitter = 0.14f;
        // The bolt strikes the body, not the feet.
        [SerializeField] private float bodyHeight = 0.3f;

        private static readonly Color Violet = new Color(0.8f, 0.6f, 1f, 1f);
        private static readonly Color Blue = new Color(0.45f, 0.75f, 1f, 1f);

        private ChainLightning action;
        private Structure structure;
        private TowerVisual towerVisual;
        private readonly List<Vector2> points = new List<Vector2>();
        private readonly List<Vector2> spark = new List<Vector2>();

        private void Awake()
        {
            this.action = GetComponent<ChainLightning>();
            this.structure = GetComponent<Structure>();
            this.towerVisual = GetComponent<TowerVisual>();
        }

        private void OnEnable()
        {
            this.action.Chained += OnChained;
        }

        private void OnDisable()
        {
            this.action.Chained -= OnChained;
        }

        private void OnChained(ChainLightning chain)
        {
            if (chain.LastChain.Count == 0) return;
            int tier = this.structure != null ? this.structure.Tier : 0;
            bool blue = tier >= 2;
            Color glow = blue ? LightningBolt.BlueGlow : LightningBolt.VioletGlow;
            Color core = blue ? LightningBolt.BlueCore : LightningBolt.VioletCore;
            Color tint = blue ? Blue : Violet;

            this.points.Clear();
            Vector2 sphere = this.towerVisual != null ? this.towerVisual.Muzzle() : (Vector2)this.transform.position;
            this.points.Add(sphere);
            foreach (Vector2 feet in chain.LastChain) this.points.Add(feet + Vector2.up * this.bodyHeight);
            LightningBolt.Strike(this.points, this.jitter * (1f + 0.25f * tier), glow, core, 1f + 0.3f * tier);

            Flash(sphere, 0.9f + 0.2f * tier, tint, blue);
            for (int i = 1; i < this.points.Count; i++)
            {
                Vector2 body = this.points[i];
                float scale = Mathf.Lerp(1.3f, 0.75f, (i - 1) / 4f);
                Flash(body, scale, tint, blue);
                if (tier >= 1) Spread(body, glow, core, tier);
                if (tier >= 2)
                {
                    // The shock that throws the wax back: a ring on the ground and a jolt of light.
                    FxRing.Spawn(new FxRing.Spec
                    {
                        center = body - Vector2.up * this.bodyHeight, startRadius = 0.1f, endRadius = 0.75f, duration = 0.35f,
                        width = 0.09f, color = Blue, ripples = 12, rippleSize = 0.05f, order = SortOrder.Tracer - 1,
                    });
                    FxParticle.Spawn(new FxParticle.Spec
                    {
                        sprite = FxShapes.SoftDot, position = body, lifetime = 0.25f, startScale = 0.5f, endScale = 1.1f,
                        color = new Color(0.55f, 0.8f, 1f, 0.6f), fadeOutFrom = 0.2f, order = SortOrder.Tracer - 1,
                    });
                }
            }
        }

        private void Flash(Vector2 at, float scale, Color tint, bool blue)
        {
            if (this.hit.Length == 0) return;
            // The hit sheet is violet; the blue tier draws a blue glow under it and tints it toward white-blue.
            if (blue)
            {
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = at, lifetime = 0.2f, startScale = 0.45f * scale, endScale = 0.7f * scale,
                    color = new Color(tint.r, tint.g, tint.b, 0.7f), fadeOutFrom = 0.3f, order = SortOrder.Tracer + 2,
                });
            }
            FxParticle.Spawn(new FxParticle.Spec
            {
                frames = this.hit, fps = this.hitFps, position = at, lifetime = this.hit.Length / this.hitFps,
                startScale = scale, endScale = scale, angle = Random.Range(0f, 360f),
                color = blue ? new Color(0.7f, 0.9f, 1f, 1f) : Color.white, fadeOutFrom = 0.9f, order = SortOrder.Tracer + 3,
            });
        }

        // Tier 1 and up: short arcs crackle out of the wax in every direction and a ring of charge spreads round it.
        private void Spread(Vector2 at, Color glow, Color core, int tier)
        {
            int arcs = tier >= 2 ? 4 : 3;
            for (int a = 0; a < arcs; a++)
            {
                float angle = (a + Random.Range(0.2f, 0.8f)) / arcs * Mathf.PI * 2f;
                float reach = Random.Range(0.35f, 0.6f);
                this.spark.Clear();
                this.spark.Add(at);
                this.spark.Add(at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.72f) * reach);
                LightningBolt.Strike(this.spark, this.jitter * 0.6f, glow, core, 0.45f);
            }
            FxRing.Spawn(new FxRing.Spec
            {
                center = at - Vector2.up * this.bodyHeight, startRadius = 0.1f, endRadius = 0.55f, duration = 0.3f,
                width = 0.05f, color = new Color(core.r, core.g, core.b, 0.8f), ripples = 10, rippleSize = 0.04f,
                order = SortOrder.Tracer - 1,
            });
        }
    }
}
