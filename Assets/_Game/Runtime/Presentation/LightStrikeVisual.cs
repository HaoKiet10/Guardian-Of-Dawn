using UnityEngine;

namespace GuardianOfDawn
{
    // Shows the light attacks that break structures (GDD 4.4): a storm bolt crashing down from the sky, or the
    // focused beam of a lens wax / the Living Prism, then what it did: a blast and smoke when the structure is
    // destroyed (TowerVisual then plays its collapse), a hot orange glow and steam when it only overheats.
    // Listens to LightStrike.Struck, so every light attack shows the same way, sun rod redirects included.
    public static class LightStrikeVisual
    {
        private static readonly Color BoltGlow = new Color(1f, 0.78f, 0.25f, 0.55f);
        private static readonly Color BoltCore = new Color(1f, 0.97f, 0.8f, 1f);
        private static readonly Color Gold = new Color(1f, 0.85f, 0.35f, 1f);
        private static readonly Color BeamGlow = new Color(1f, 0.9f, 0.45f, 0.6f);
        private static readonly Color Ember = new Color(1f, 0.55f, 0.15f, 1f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            LightStrike.Struck -= OnStruck;
            LightStrike.Struck += OnStruck;
        }

        private static void OnStruck(Structure aimed, Structure hit, Vector2? source)
        {
            if (hit == null) return;
            Vector2 ground = hit.transform.position;
            Vector2 body = ground + Vector2.up * 0.45f;

            if (source.HasValue)
            {
                FxBeam.Spawn(source.Value, body, 0.4f, BeamGlow, Color.white, 0.5f, SortOrder.Tracer + 4);
            }
            else
            {
                // The bolt falls from above the top of the screen, slightly slanted.
                var points = new[] { body + new Vector2(0.6f, 9f), body + new Vector2(0.25f, 4f), body };
                LightningBolt.Strike(points, 0.35f, BoltGlow, BoltCore, 2.6f);
                LightningBolt.Strike(points, 0.5f, BoltGlow, BoltCore, 1.2f);
            }

            Dot(body, 0.3f, 2.6f, new Color(1f, 0.97f, 0.85f, 0.9f), 0.35f, SortOrder.Tracer + 6);
            FxRing.Spawn(new FxRing.Spec
            {
                center = ground, startRadius = 0.2f, endRadius = 1.6f, duration = 0.5f, width = 0.14f,
                color = Gold, ripples = 10, rippleSize = 0.06f, order = SortOrder.Tracer - 1,
            });
            Sparks(body, 12, Gold, 3.5f);

            if (hit.State == StructureState.Rubble)
            {
                // Destroyed: a fiery blast, flying debris, then smoke rising off the wreck.
                Dot(body, 0.5f, 1.8f, new Color(1f, 0.5f, 0.12f, 0.85f), 0.45f, SortOrder.Tracer + 5);
                for (int i = 0; i < 10; i++)
                {
                    FxParticle.Spawn(new FxParticle.Spec
                    {
                        sprite = FxShapes.SoftDot, position = body, velocity = new Vector2(Random.Range(-2f, 2f), Random.Range(1.5f, 3.5f)),
                        gravity = new Vector2(0f, -7f), lifetime = Random.Range(0.5f, 0.8f), startScale = 0.13f, endScale = 0.1f,
                        color = new Color(0.3f, 0.27f, 0.3f, 1f), fadeOutFrom = 0.7f, order = SortOrder.Tracer + 3,
                    });
                }
                for (int i = 0; i < 8; i++)
                {
                    FxParticle.Spawn(new FxParticle.Spec
                    {
                        sprite = FxShapes.SoftDot, position = body + Random.insideUnitCircle * 0.3f,
                        velocity = new Vector2(Random.Range(-0.2f, 0.2f), Random.Range(0.4f, 0.8f)), delay = 0.15f + i * 0.12f,
                        lifetime = 1.8f, startScale = 0.5f, endScale = 1.4f, color = new Color(0.25f, 0.22f, 0.24f, 0.55f),
                        fadeIn = 0.15f, fadeOutFrom = 0.4f, order = SortOrder.Tracer + 2,
                    });
                }
            }
            else if (hit.State == StructureState.Overheated)
            {
                // Overheated (Giáp phản quang): glowing hot, venting steam.
                Dot(body, 0.6f, 1.2f, new Color(1f, 0.45f, 0.1f, 0.6f), 1.2f, SortOrder.Tracer + 2);
                for (int i = 0; i < 6; i++)
                {
                    FxParticle.Spawn(new FxParticle.Spec
                    {
                        sprite = FxShapes.SoftDot, position = body + new Vector2(Random.Range(-0.3f, 0.3f), 0f),
                        velocity = new Vector2(Random.Range(-0.15f, 0.15f), 0.9f), delay = i * 0.2f, lifetime = 1.2f,
                        startScale = 0.3f, endScale = 0.9f, color = new Color(1f, 1f, 1f, 0.45f), fadeIn = 0.2f, fadeOutFrom = 0.4f,
                        order = SortOrder.Tracer + 2,
                    });
                }
            }
        }

        private static void Dot(Vector2 at, float from, float to, Color color, float seconds, int order)
        {
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = at, lifetime = seconds, startScale = from, endScale = to,
                color = color, fadeOutFrom = 0.25f, order = order,
            });
        }

        private static void Sparks(Vector2 at, int count, Color color, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = at, velocity = Random.insideUnitCircle.normalized * speed * Random.Range(0.5f, 1f),
                    drag = 3f, gravity = new Vector2(0f, -2f), lifetime = 0.45f, startScale = 0.12f, endScale = 0.03f,
                    color = Random.value < 0.5f ? color : Ember, order = SortOrder.Tracer + 5,
                });
            }
        }
    }

    // The thin beam a lens wax or the Living Prism holds on a structure while it charges (GDD 4.4: 5 s): it
    // flickers and grows brighter and thicker until the strike, so the player sees which wax to stop.
    public class FocusBeam : MonoBehaviour
    {
        private Transform from;
        private Transform to;
        private float seconds;
        private float age;
        private Color color;
        private LineRenderer glow;
        private LineRenderer core;

        public static FocusBeam Show(Transform from, Transform to, float seconds, Color color)
        {
            if (from == null || to == null) return null;
            var go = new GameObject("Focus Beam");
            var beam = go.AddComponent<FocusBeam>();
            beam.from = from;
            beam.to = to;
            beam.seconds = Mathf.Max(0.1f, seconds);
            beam.color = color;
            beam.glow = beam.Line(SortOrder.Tracer + 4);
            beam.core = beam.Line(SortOrder.Tracer + 5);
            beam.LateUpdate();
            return beam;
        }

        public static void Hide(FocusBeam beam)
        {
            if (beam != null) Destroy(beam.gameObject);
        }

        private LineRenderer Line(int order)
        {
            var go = new GameObject("Line");
            go.transform.SetParent(this.transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = FxShapes.LineMaterial;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.numCapVertices = 3;
            line.sortingOrder = order;
            return line;
        }

        private void LateUpdate()
        {
            if (this.from == null || this.to == null)
            {
                Destroy(this.gameObject);
                return;
            }
            this.age += Time.deltaTime;
            float charge = Mathf.Clamp01(this.age / this.seconds);
            float flicker = 0.75f + 0.25f * Mathf.Sin(this.age * 40f) * Mathf.Sin(this.age * 23f);
            Vector3 a = this.from.position + Vector3.up * 0.35f;
            Vector3 b = this.to.position + Vector3.up * 0.45f;
            Set(this.glow, a, b, Mathf.Lerp(0.04f, 0.26f, charge) * flicker, new Color(this.color.r, this.color.g, this.color.b, Mathf.Lerp(0.15f, 0.5f, charge)));
            Set(this.core, a, b, Mathf.Lerp(0.015f, 0.08f, charge) * flicker, new Color(1f, 1f, 1f, Mathf.Lerp(0.35f, 1f, charge)));
        }

        private static void Set(LineRenderer line, Vector3 a, Vector3 b, float width, Color color)
        {
            line.SetPosition(0, a);
            line.SetPosition(1, b);
            line.startWidth = width * 0.6f;
            line.endWidth = width;
            line.startColor = color;
            line.endColor = color;
        }
    }
}
