using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // The sniper nest's shots (it kept the piercing cannon's PiercingShot). The round leaves the rifle's muzzle
    // and flies along the line PiercingShot reports:
    //   tiers 0 and 1: one aimed round with a gust of air — a burst of wind at the muzzle and a wake of air
    //     streaks behind the bullet — that stops in its one target;
    //   tier 2: the blue and red gunners fire in turn (blue first, as the head art plays them). Each round is a
    //     thin streak of its colour from that gunner's own muzzle through every wax on the line.
    [RequireComponent(typeof(PiercingShot))]
    public class PierceVisual : MonoBehaviour
    {
        [SerializeField] private Sprite[] bolt = new Sprite[0];
        // Frame 0 the muzzle flash, then the hit burst (vfx_cannon_blast).
        [SerializeField] private Sprite[] blast = new Sprite[0];
        [SerializeField, Min(1f)] private float boltSpeed = 22f;
        [SerializeField, Min(0.01f)] private float beamWidth = 0.13f;

        private static readonly Color Wind = new Color(0.93f, 0.97f, 1f, 0.75f);
        private static readonly Color Blue = new Color(0.36f, 0.66f, 1f, 1f);
        private static readonly Color Red = new Color(1f, 0.32f, 0.22f, 1f);

        // Where each tier-2 gunner's muzzle is drawn, from Tools/TowerMockups/towers/sniper_nest.js: the gunner
        // is drawn 1.45x around his feet (22 px under the head cell's centre, 4 px higher on tier 2), the rifle
        // tip 22 px ahead (shortened toward the north), 15 px up, and 6.4 / -9.6 px to the left of the facing.
        private const float GunnerScale = 1.45f;
        private const float GroundSquash = 0.72f;
        private const float TipAhead = 22f;
        private const float TipUp = 15f;
        private const float FeetBelowCentre = 22f - 4f;
        private const float BlueLeft = 6.4f;
        private const float RedLeft = -9.6f;

        private PiercingShot action;
        private Structure structure;
        private TowerVisual towerVisual;

        private void Awake()
        {
            this.action = GetComponent<PiercingShot>();
            this.structure = GetComponent<Structure>();
            this.towerVisual = GetComponent<TowerVisual>();
        }

        private void OnEnable()
        {
            this.action.Fired += OnFired;
        }

        private void OnDisable()
        {
            this.action.Fired -= OnFired;
        }

        private void OnFired(PiercingShot shot, Vector2 start, Vector2 end, IReadOnlyList<Vector2> hits)
        {
            int tier = this.structure != null ? this.structure.Tier : 0;
            if (tier >= 2) TeamShot(start, end, hits);
            else AimedShot(start, end, hits, tier);
        }

        // Tiers 0 and 1: a gust at the muzzle, the bullet with its wake of air, one hit.
        private void AimedShot(Vector2 start, Vector2 end, IReadOnlyList<Vector2> hits, int tier)
        {
            Vector2 target = hits.Count > 0 ? hits[0] + Vector2.up * 0.3f : end;
            Vector2 muzzle = this.towerVisual != null ? this.towerVisual.MuzzleToward(target) : start;
            Vector2 direction = (target - muzzle).normalized;
            float length = Vector2.Distance(muzzle, target);
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            float flight = length / this.boltSpeed;
            float size = tier == 0 ? 1f : 1.15f;

            Flash(muzzle, angle, 0.55f * size, Color.white);
            Gust(muzzle, direction, size);
            Wake(muzzle, direction, length, flight, Wind, size);
            Bolt(muzzle, direction, flight, 0.9f * size, Color.white);
            Hit(target, flight, Wind, 0.55f * size, false);
        }

        // Tier 2: blue and red in turn, each from its own gunner, through the whole line.
        private void TeamShot(Vector2 start, Vector2 end, IReadOnlyList<Vector2> hits)
        {
            bool blue = this.towerVisual == null || this.towerVisual.ShotCount % 2 == 0;
            Color colour = blue ? Blue : Red;
            Vector2 muzzle = this.towerVisual != null ? this.towerVisual.MuzzleToward(end) : start;
            if (this.towerVisual != null) muzzle = this.towerVisual.HeadPoint(GunnerTip(this.towerVisual.HeadRow, blue ? BlueLeft : RedLeft));
            Vector2 direction = (end - muzzle).normalized;
            float length = Vector2.Distance(muzzle, end);
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            float flight = length / this.boltSpeed;

            Flash(muzzle, angle, 0.7f, Color.Lerp(colour, Color.white, 0.55f));
            Gust(muzzle, direction, 1.2f);
            FxBeam.Spawn(muzzle, end, this.beamWidth, new Color(colour.r, colour.g, colour.b, 0.6f), Color.white, 0.3f, SortOrder.Tracer - 1);
            Wake(muzzle, direction, length, flight, Color.Lerp(colour, Color.white, 0.6f), 1.1f);
            Streak(muzzle, direction, flight, colour);

            for (int i = 0; i < hits.Count; i++)
            {
                Vector2 body = hits[i] + Vector2.up * 0.3f;
                Hit(body, Vector2.Distance(muzzle, body) / this.boltSpeed, colour, 0.7f, true);
            }
        }

        // The tip of a tier-2 gunner's rifle on a head row, in head pixels from the cell centre (y up).
        private static Vector2 GunnerTip(int row, float left)
        {
            float degrees = 90f - row * 45f; // rows S, SE, E, NE, N; +90 = toward the camera
            float dx = Mathf.Cos(degrees * Mathf.Deg2Rad), dy = Mathf.Sin(degrees * Mathf.Deg2Rad);
            float ahead = TipAhead * (dy < 0f ? 1f + dy * 0.45f : 1f);
            float x = GunnerScale * (dx * ahead + dy * left);
            float down = FeetBelowCentre + GunnerScale * ((dy * ahead - dx * left) * GroundSquash - TipUp);
            return new Vector2(x, -down);
        }

        private void Flash(Vector2 at, float angle, float scale, Color colour)
        {
            if (this.blast.Length == 0) return;
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = this.blast[0], position = at, angle = angle, lifetime = 0.09f,
                startScale = scale, endScale = scale * 1.2f, color = colour, fadeOutFrom = 0.4f, order = SortOrder.Tracer + 2,
            });
        }

        // The muzzle blast's air: a small pressure ring and puffs thrown forward and out to both sides.
        private static void Gust(Vector2 muzzle, Vector2 direction, float size)
        {
            FxRing.Spawn(new FxRing.Spec
            {
                center = muzzle, startRadius = 0.05f, endRadius = 0.32f * size, duration = 0.22f,
                squash = 0.55f, width = 0.035f, color = Wind, order = SortOrder.Tracer + 1,
            });
            Vector2 side = new Vector2(-direction.y, direction.x);
            for (int i = 0; i < 5; i++)
            {
                float spread = (i - 2) * 0.55f;
                Vector2 velocity = (direction * (2.6f - Mathf.Abs(spread)) + side * spread * 1.6f) * size;
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = muzzle, velocity = velocity, drag = 7f, lifetime = 0.32f,
                    startScale = 0.07f * size, endScale = 0.2f * size, color = Wind * new Color(1f, 1f, 1f, 0.55f),
                    fadeOutFrom = 0.3f, order = SortOrder.Tracer,
                });
            }
        }

        // Air torn behind the bullet: thin streaks left along the path as it passes, drifting apart and fading.
        private static void Wake(Vector2 muzzle, Vector2 direction, float length, float flight, Color colour, float size)
        {
            Vector2 side = new Vector2(-direction.y, direction.x);
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            int count = Mathf.Clamp(Mathf.RoundToInt(length / 0.45f), 3, 14);
            for (int i = 0; i < count; i++)
            {
                float along = (i + 0.5f) / count;
                float sign = i % 2 == 0 ? 1f : -1f;
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = muzzle + direction * (length * along) + side * sign * 0.05f,
                    velocity = side * sign * 0.5f, drag = 3f, delay = flight * along, lifetime = 0.28f,
                    startScale = 0.11f * size, endScale = 0.06f * size, stretch = new Vector2(4.5f, 0.45f), angle = angle,
                    color = colour, fadeIn = 0.1f, fadeOutFrom = 0.25f, order = SortOrder.Tracer,
                });
            }
        }

        private void Bolt(Vector2 from, Vector2 direction, float flight, float scale, Color colour)
        {
            if (this.bolt.Length == 0) return;
            FxParticle.Spawn(new FxParticle.Spec
            {
                frames = this.bolt, fps = 16f, position = from, velocity = direction * this.boltSpeed,
                lifetime = flight, startScale = scale, endScale = scale, stretch = new Vector2(1f, 0.7f),
                alignToVelocity = true, color = colour, fadeOutFrom = 0.9f, order = SortOrder.Tracer + 1,
            });
        }

        // Tier 2's round: a hot core of the team colour riding the beam.
        private void Streak(Vector2 from, Vector2 direction, float flight, Color colour)
        {
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = from, velocity = direction * this.boltSpeed, lifetime = flight,
                startScale = 0.16f, endScale = 0.16f, stretch = new Vector2(3.2f, 0.6f), alignToVelocity = true,
                color = Color.Lerp(colour, Color.white, 0.35f), fadeOutFrom = 0.9f, order = SortOrder.Tracer + 1,
            });
        }

        private void Hit(Vector2 at, float delay, Color colour, float scale, bool ring)
        {
            FxParticle.Spawn(new FxParticle.Spec
            {
                frames = this.blast.Length > 1 ? new[] { this.blast[1], this.blast[this.blast.Length - 1] } : this.blast,
                fps = 10f, position = at, delay = delay, lifetime = 0.2f, startScale = scale, endScale = scale * 1.3f,
                color = Color.Lerp(colour, Color.white, 0.5f), fadeOutFrom = 0.6f, order = SortOrder.Tracer + 2,
            });
            if (!ring) return;
            FxRing.Spawn(new FxRing.Spec
            {
                center = at + Vector2.down * 0.3f, startRadius = 0.05f, endRadius = 0.45f, duration = 0.28f,
                delay = delay, width = 0.04f, color = colour, order = SortOrder.Tracer,
            });
        }
    }
}
