using UnityEngine;

namespace GuardianOfDawn
{
    // The effects the boss skills and auras share.
    public static class BossFx
    {
        // A shockwave with flying drops of wax.
        public static void Burst(Vector2 at, Color color, float radius)
        {
            Pulse(at, color, radius);
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = at + Vector2.up * 0.4f, lifetime = 0.35f, startScale = 0.5f, endScale = radius * 1.4f,
                color = new Color(color.r, color.g, color.b, 0.6f), fadeOutFrom = 0.2f, order = SortOrder.Tracer + 6,
            });
            for (int i = 0; i < 14; i++)
            {
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = at + Vector2.up * 0.4f, velocity = new Vector2(Random.Range(-1f, 1f) * radius, Random.Range(1.5f, 4f)),
                    gravity = new Vector2(0f, -8f), lifetime = Random.Range(0.5f, 0.9f), startScale = 0.28f, endScale = 0.12f,
                    color = color, fadeOutFrom = 0.7f, order = SortOrder.Tracer + 5,
                });
            }
        }

        // A ring that spreads over the ground to `radius`.
        public static void Pulse(Vector2 at, Color color, float radius)
        {
            FxRing.Spawn(new FxRing.Spec
            {
                center = at, startRadius = 0.2f, endRadius = radius, duration = 0.9f, width = 0.12f, color = color,
                ripples = 10, rippleSize = 0.05f, order = SortOrder.Tracer - 1,
            });
        }

        // Something pulled from one place into another.
        public static void Drawn(Vector2 from, Vector2 to, Color color)
        {
            const float seconds = 0.5f;
            for (int i = 0; i < 4; i++)
            {
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = from, velocity = (to - from) / seconds, delay = i * 0.06f, lifetime = seconds,
                    startScale = 0.4f - i * 0.06f, endScale = 0.15f, color = color, fadeOutFrom = 0.85f, order = SortOrder.Tracer + 5,
                });
            }
        }
    }
}
