using UnityEngine;

namespace GuardianOfDawn
{
    // A line from a tower to its target that fades out in a fraction of a second.
    public class ShotTracer : MonoBehaviour
    {
        private const float Lifetime = 0.09f;
        private static Material material;

        private LineRenderer line;
        private Color color;
        private float age;

        public static void Draw(Vector2 from, Vector2 to, Color color)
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
            tracer.line.startWidth = 0.06f;
            tracer.line.endWidth = 0.03f;
            tracer.line.sortingOrder = SortOrder.Tracer;
            tracer.Apply(1f);
        }

        private void Update()
        {
            this.age += Time.deltaTime;
            if (this.age >= Lifetime)
            {
                Destroy(this.gameObject);
                return;
            }
            Apply(1f - this.age / Lifetime);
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
