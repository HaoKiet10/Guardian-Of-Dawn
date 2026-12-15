using UnityEngine;

namespace GuardianOfDawn
{
    // A line from a tower to its target that fades out in a fraction of a second.
    public class ShotTracer : MonoBehaviour
    {
        private const float DefaultLifetime = 0.09f;
        private static Material material;

        private LineRenderer line;
        private Color color;
        private float age;
        private float lifetime = DefaultLifetime;

        public static void Draw(Vector2 from, Vector2 to, Color color) => Draw(from, to, color, 0.06f, DefaultLifetime);

        // A heavier line (a squad skill): `width` at the shooter, half that at the target.
        public static void Draw(Vector2 from, Vector2 to, Color color, float width, float lifetime)
        {
            if (material == null) material = new Material(Shader.Find("Sprites/Default"));

            var go = new GameObject("ShotTracer");
            var tracer = go.AddComponent<ShotTracer>();
            tracer.color = color;
            tracer.line = go.AddComponent<LineRenderer>();
            tracer.line.sharedMaterial = material;
            tracer.line.positionCount = 2;
            tracer.line.SetPosition(0, from);
            tracer.line.SetPosition(1, to);
            tracer.lifetime = Mathf.Max(0.01f, lifetime);
            tracer.line.startWidth = width;
            tracer.line.endWidth = width * 0.5f;
            tracer.line.sortingOrder = SortOrder.Tracer;
            tracer.Apply(1f);
        }

        private void Update()
        {
            this.age += Time.deltaTime;
            if (this.age >= this.lifetime)
            {
                Destroy(this.gameObject);
                return;
            }
            Apply(1f - this.age / this.lifetime);
        }

        private void Apply(float alpha)
        {
            Color c = this.color;
            c.a *= alpha;
            this.line.startColor = c;
            this.line.endColor = c;
        }
    }
}
