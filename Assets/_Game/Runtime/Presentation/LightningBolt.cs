using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // A chain lightning bolt that lives for a moment (Assets/Art/Towers/ChainTesla/README.md): zigzag segments
    // from the tesla's sphere to each wax it jumped to, redrawn with a new zigzag every 0.05 s, each in three
    // layers (wide glow, bright core, white-hot thread) plus a short side fork, thinner and fainter on every jump.
    public class LightningBolt : MonoBehaviour
    {
        private const float Lifetime = 0.28f;
        private const float RejitterEvery = 0.05f;
        private const float StepLength = 0.14f;
        private static readonly float[] BranchWidth = { 1f, 0.78f, 0.6f, 0.46f, 0.36f };
        private static readonly float[] BranchAlpha = { 1f, 0.82f, 0.66f, 0.52f, 0.4f };
        // The tesla's own violet, and the blue of its top tier.
        public static readonly Color VioletGlow = new Color32(0xc5, 0x8c, 0xff, 0x60);
        public static readonly Color VioletCore = new Color32(0xdc, 0xb8, 0xff, 0xff);
        public static readonly Color BlueGlow = new Color32(0x4a, 0x9c, 0xff, 0x70);
        public static readonly Color BlueCore = new Color32(0x9c, 0xd4, 0xff, 0xff);
        private static readonly Color Hot = new Color(1f, 1f, 1f, 1f);

        private Color glowColor = VioletGlow;
        private Color coreColor = VioletCore;

        private readonly List<Vector2> points = new List<Vector2>();
        private readonly List<LineRenderer[]> segments = new List<LineRenderer[]>();
        private readonly List<LineRenderer> forks = new List<LineRenderer>();
        private float age;
        private float rejitterClock;
        private float jitter;

        // points[0] is the spark point on the tower; every next point is a wax the bolt hit.
        public static void Strike(IReadOnlyList<Vector2> points, float jitter) =>
            Strike(points, jitter, VioletGlow, VioletCore, 1f);

        // widthScale thickens every layer (1 = the README's widths).
        public static void Strike(IReadOnlyList<Vector2> points, float jitter, Color glow, Color core, float widthScale)
        {
            if (points.Count < 2) return;

            var go = new GameObject("Lightning");
            var bolt = go.AddComponent<LightningBolt>();
            bolt.jitter = jitter;
            bolt.glowColor = glow;
            bolt.coreColor = core;
            for (int i = 0; i < points.Count; i++) bolt.points.Add(points[i]);
            for (int i = 0; i < points.Count - 1; i++)
            {
                float width = BranchWidth[Mathf.Min(i, BranchWidth.Length - 1)] * widthScale;
                bolt.segments.Add(new[]
                {
                    bolt.Line(0.2f * width, bolt.glowColor, SortOrder.Tracer),
                    bolt.Line(0.075f * width, bolt.coreColor, SortOrder.Tracer + 1),
                    bolt.Line(0.03f * width, Hot, SortOrder.Tracer + 2),
                });
                bolt.forks.Add(bolt.Line(0.035f * width, bolt.coreColor, SortOrder.Tracer + 1));
            }
            bolt.Redraw();
            bolt.Fade(1f);
        }

        private LineRenderer Line(float width, Color color, int order)
        {
            var go = new GameObject("Line");
            go.transform.SetParent(this.transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = FxShapes.LineMaterial;
            line.useWorldSpace = true;
            line.startWidth = width;
            line.endWidth = width * 0.8f;
            line.startColor = color;
            line.endColor = color;
            line.numCapVertices = 2;
            line.numCornerVertices = 1;
            line.sortingOrder = order;
            return line;
        }

        private void Update()
        {
            this.age += Time.deltaTime;
            if (this.age >= Lifetime)
            {
                Destroy(this.gameObject);
                return;
            }
            this.rejitterClock += Time.deltaTime;
            if (this.rejitterClock >= RejitterEvery)
            {
                this.rejitterClock = 0f;
                Redraw();
            }
            // Full brightness, then a quick fade over the last third.
            Fade(Mathf.Clamp01((Lifetime - this.age) / (Lifetime * 0.35f)));
        }

        private void Redraw()
        {
            var zigzag = new List<Vector3>();
            for (int i = 0; i < this.segments.Count; i++)
            {
                Vector2 a = this.points[i];
                Vector2 b = this.points[i + 1];
                Zigzag(a, b, this.jitter, zigzag);
                foreach (LineRenderer line in this.segments[i])
                {
                    line.positionCount = zigzag.Count;
                    line.SetPositions(zigzag.ToArray());
                }

                // A short fork off a point along the bolt, bending away from it.
                Vector2 start = zigzag[Random.Range(1, Mathf.Max(2, zigzag.Count - 1))];
                Vector2 along = (b - a).normalized;
                Vector2 side = new Vector2(-along.y, along.x) * (Random.value < 0.5f ? -1f : 1f);
                Vector2 end = start + (along * 0.25f + side * 0.3f) * Random.Range(0.6f, 1.2f);
                var fork = new List<Vector3>();
                Zigzag(start, end, this.jitter * 0.6f, fork);
                this.forks[i].positionCount = fork.Count;
                this.forks[i].SetPositions(fork.ToArray());
            }
        }

        private static void Zigzag(Vector2 a, Vector2 b, float jitter, List<Vector3> into)
        {
            into.Clear();
            float distance = Vector2.Distance(a, b);
            int steps = Mathf.Max(3, Mathf.CeilToInt(distance / StepLength));
            Vector2 along = distance > 0.0001f ? (b - a) / distance : Vector2.right;
            Vector2 side = new Vector2(-along.y, along.x);
            for (int s = 0; s <= steps; s++)
            {
                float t = (float)s / steps;
                // The ends stay pinned; the middle swings most.
                float swing = (s == 0 || s == steps) ? 0f : Random.Range(-jitter, jitter) * Mathf.Sin(t * Mathf.PI);
                Vector2 p = Vector2.Lerp(a, b, t) + side * swing;
                into.Add(new Vector3(p.x, p.y, 0f));
            }
        }

        private void Fade(float alpha)
        {
            for (int i = 0; i < this.segments.Count; i++)
            {
                float branch = BranchAlpha[Mathf.Min(i, BranchAlpha.Length - 1)] * alpha;
                Tint(this.segments[i][0], glowColor, branch);
                Tint(this.segments[i][1], coreColor, branch);
                Tint(this.segments[i][2], Hot, branch);
                Tint(this.forks[i], coreColor, branch * 0.8f);
            }
        }

        private static void Tint(LineRenderer line, Color color, float alpha)
        {
            color.a *= alpha;
            line.startColor = color;
            line.endColor = color;
        }
    }
}
