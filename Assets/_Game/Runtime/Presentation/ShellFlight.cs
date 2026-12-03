using UnityEngine;

namespace GuardianOfDawn
{
    // One mortar shell in the air (Assets/Art/Towers/Mortar/README.md): it rises from the barrel, arcs over and
    // falls on the impact point, with its shadow sliding along the ground and a blinking marker where it will
    // land. On landing it plays the blast and, for the top tier, throws bomblets that burst around it.
    // Presentation only: SplashShell deals the damage at the same moment.
    public class ShellFlight : MonoBehaviour
    {
        public struct Look
        {
            public Sprite[] shell;
            public Sprite[] blast;
            public Sprite[] marker;
            public Sprite shadow;
            public float shellScale;
            public float blastScale;
            public float markerScale;
            // Smoke puffs left along the arc (tier 1 and up).
            public bool trail;
            // Bomblets thrown out on landing (tier 2).
            public int bomblets;
            public float bombletSpread;
        }

        private const float ShellFps = 16f;
        private const float BlastFps = 14f;
        private const float TrailEvery = 0.06f;

        private Look look;
        private Vector2 groundFrom;
        private float startHeight;
        private Vector2 impact;
        private float duration;
        private float arcHeight;
        private float age;
        private float trailClock;
        private Vector2 lastPosition;
        private SpriteRenderer shell;
        private SpriteRenderer shadow;
        private SpriteRenderer marker;

        // from: the barrel tip as drawn; groundFrom: the ground under it (the tower's feet).
        public static void Launch(Look look, Vector2 from, Vector2 groundFrom, Vector2 impact, float duration, float arcHeight, bool showMarker)
        {
            var go = new GameObject("Shell");
            var flight = go.AddComponent<ShellFlight>();
            flight.look = look;
            flight.groundFrom = groundFrom;
            flight.startHeight = from.y - groundFrom.y;
            flight.impact = impact;
            flight.duration = Mathf.Max(0.05f, duration);
            flight.arcHeight = arcHeight;
            flight.lastPosition = from;

            flight.shell = Child(go.transform, "Body", look.shell.Length > 0 ? look.shell[0] : null, SortOrder.Tracer, look.shellScale);
            flight.shell.transform.position = from;
            if (look.shadow != null)
            {
                flight.shadow = Child(go.transform, "Shadow", look.shadow, SortOrder.GroundMarker + 1, 0.3f);
                flight.shadow.transform.position = groundFrom;
            }
            if (showMarker && look.marker.Length > 0)
            {
                flight.marker = Child(go.transform, "Marker", look.marker[0], SortOrder.GroundMarker, look.markerScale);
                flight.marker.transform.position = impact;
            }
        }

        private static SpriteRenderer Child(Transform parent, string name, Sprite sprite, int order, float scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        private void Update()
        {
            this.age += Time.deltaTime;
            float t = Mathf.Clamp01(this.age / this.duration);

            // README: ground g(t) = lerp(muzzle, target, t); height h(t) = h0 (1 - t) + 4 H t (1 - t).
            Vector2 ground = Vector2.Lerp(this.groundFrom, this.impact, t);
            float height = this.startHeight * (1f - t) + 4f * this.arcHeight * t * (1f - t);
            Vector2 position = ground + Vector2.up * height;
            this.shell.transform.position = position;
            Vector2 velocity = position - this.lastPosition;
            if (velocity.sqrMagnitude > 0.000001f)
            {
                this.shell.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
            }
            this.lastPosition = position;
            if (this.look.shell.Length > 0)
            {
                this.shell.sprite = this.look.shell[Mathf.FloorToInt(this.age * ShellFps) % this.look.shell.Length];
            }

            if (this.shadow != null)
            {
                // Smaller and fainter the higher the shell is.
                float lift = Mathf.Clamp01(height / Mathf.Max(0.01f, this.arcHeight));
                this.shadow.transform.position = ground;
                // The blob sheet is 1 unit wide and already flattened for the ground.
                float size = Mathf.Lerp(0.3f, 0.12f, lift) * this.look.shellScale;
                this.shadow.transform.localScale = new Vector3(size, size, 1f);
                this.shadow.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.8f, 0.3f, lift));
            }
            if (this.marker != null && this.look.marker.Length > 0)
            {
                // Blinks faster as the shell comes down.
                float blink = Mathf.Lerp(3f, 10f, t);
                this.marker.sprite = this.look.marker[Mathf.FloorToInt(this.age * blink) % this.look.marker.Length];
            }

            if (this.look.trail && this.look.blast.Length >= 2)
            {
                this.trailClock += Time.deltaTime;
                if (this.trailClock >= TrailEvery)
                {
                    this.trailClock = 0f;
                    var smoke = new[] { this.look.blast[this.look.blast.Length - 2], this.look.blast[this.look.blast.Length - 1] };
                    OneShotSprite.Play(smoke, 8f, position, false, SortOrder.Tracer - 1, 0.25f * this.look.shellScale);
                }
            }

            if (t >= 1f) Land();
        }

        private void Land()
        {
            OneShotSprite.Play(this.look.blast, BlastFps, this.impact, false, SortOrder.ForY(this.impact.y) + 5, this.look.blastScale);
            for (int i = 0; i < this.look.bomblets; i++)
            {
                float angle = (i + 0.5f) / this.look.bomblets * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.72f) * this.look.bombletSpread * Random.Range(0.7f, 1f);
                Look small = this.look;
                small.shellScale *= 0.55f;
                small.blastScale *= 0.5f;
                small.trail = false;
                small.bomblets = 0;
                Launch(small, this.impact, this.impact, this.impact + offset, Random.Range(0.25f, 0.4f), 0.45f, false);
            }
            Destroy(this.gameObject);
        }
    }
}
