using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // One storm bolt, drawn the way lightning looks rather than as a zigzag: a fractal path (midpoint
    // displacement) with forked branches that thin to their tips, each path in three soft-edged layers (a
    // wide blue glow, a pale blue body, a white-hot core). It plays like a real strike: a dim leader grows
    // down from the cloud in a few hundredths of a second, the return stroke lights the whole bolt at full
    // strength, it flickers off and on once or twice, then fades. The shape holds still; only the light moves.
    // Arcs between wax use the same look, flatter and shorter.
    public class StormBolt : MonoBehaviour
    {
        private static Material softLine;

        private static readonly Color Glow = new Color(0.35f, 0.55f, 1f, 0.45f);
        private static readonly Color Body = new Color(0.66f, 0.83f, 1f, 0.85f);
        private static readonly Color Core = new Color(0.97f, 0.99f, 1f, 1f);
        // Brightness after the return stroke: (time since it, brightness), straight lines between.
        private static readonly Vector2[] Flicker =
        {
            new Vector2(0f, 1f), new Vector2(0.05f, 0.25f), new Vector2(0.08f, 1f), new Vector2(0.14f, 0.45f),
            new Vector2(0.17f, 0.85f),
        };

        private class Path
        {
            public List<Vector3> points;
            // Index on the main path where it starts (branches), and how bright and thick it is.
            public int from;
            public float weight;
            public LineRenderer[] layers;
        }

        private readonly List<Path> paths = new List<Path>();
        private float width;
        private float grow;
        private float life;
        private float age;

        // A bolt from the cloud at `top` down to `ground`.
        public static void Strike(Vector2 top, Vector2 ground, bool big)
        {
            var bolt = new GameObject("Storm Bolt").AddComponent<StormBolt>();
            bolt.width = big ? 0.07f : 0.045f;
            bolt.grow = big ? 0.08f : 0.05f;
            bolt.life = big ? 0.65f : 0.42f;
            float length = Vector2.Distance(top, ground);
            List<Vector3> main = Fractal(top, ground, length * 0.12f, 0.08f);
            bolt.Add(main, 0, 1f, true);

            // Forks off the upper three quarters, angled down and away, a sub-fork on the big one.
            int forks = big ? Random.Range(5, 8) : Random.Range(2, 4);
            for (int i = 0; i < forks; i++)
            {
                int at = Random.Range(Mathf.FloorToInt(main.Count * 0.12f), Mathf.FloorToInt(main.Count * 0.75f));
                Vector2 start = main[at];
                float side = Random.value < 0.5f ? -1f : 1f;
                Vector2 down = ((Vector2)ground - start).normalized;
                Vector2 way = Rotate(down, side * Random.Range(22f, 50f));
                float reach = Vector2.Distance(start, ground) * Random.Range(0.25f, 0.5f);
                List<Vector3> fork = Fractal(start, start + way * reach, reach * 0.15f, 0.07f);
                bolt.Add(fork, at, Random.Range(0.45f, 0.65f), false);
                if (big && Random.value < 0.5f && fork.Count > 4)
                {
                    Vector2 s2 = fork[fork.Count / 2];
                    Vector2 w2 = Rotate(way, side * Random.Range(15f, 35f));
                    float r2 = reach * Random.Range(0.3f, 0.5f);
                    bolt.Add(Fractal(s2, s2 + w2 * r2, r2 * 0.15f, 0.07f), at + fork.Count / 2, 0.35f, false);
                }
            }
            bolt.Apply();
        }

        // A short arc jumping from one wax to the next.
        public static void Arc(Vector2 from, Vector2 to)
        {
            var bolt = new GameObject("Storm Arc").AddComponent<StormBolt>();
            bolt.width = 0.028f;
            bolt.grow = 0.04f;
            bolt.life = 0.3f;
            float length = Vector2.Distance(from, to);
            bolt.Add(Fractal(from, to, length * 0.18f, 0.06f), 0, 0.8f, true);
            bolt.Apply();
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        // Midpoint displacement: split every segment, push its middle sideways, halve the push, repeat until
        // the segments are shorter than `detail`.
        private static List<Vector3> Fractal(Vector2 a, Vector2 b, float roughness, float detail)
        {
            var points = new List<Vector3> { a, b };
            Vector2 along = (b - a).normalized, side = new Vector2(-along.y, along.x);
            float push = roughness;
            for (int guard = 0; guard < 8; guard++)
            {
                float longest = 0f;
                for (int i = 0; i + 1 < points.Count; i++) longest = Mathf.Max(longest, Vector3.Distance(points[i], points[i + 1]));
                if (longest <= detail) break;
                var next = new List<Vector3>(points.Count * 2);
                for (int i = 0; i + 1 < points.Count; i++)
                {
                    next.Add(points[i]);
                    Vector2 mid = (Vector2)(points[i] + points[i + 1]) * 0.5f + side * Random.Range(-push, push);
                    next.Add(mid);
                }
                next.Add(points[points.Count - 1]);
                points = next;
                push *= 0.55f;
            }
            return points;
        }

        // A white line texture whose alpha falls off like a glow across its width.
        private static Material SoftLine
        {
            get
            {
                if (softLine != null) return softLine;
                const int h = 64;
                var texture = new Texture2D(4, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[4 * h];
                for (int y = 0; y < h; y++)
                {
                    float v = ((y + 0.5f) / h - 0.5f) / 0.22f;
                    byte a = (byte)(Mathf.Exp(-v * v) * 255f);
                    for (int x = 0; x < 4; x++) pixels[y * 4 + x] = new Color32(255, 255, 255, a);
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                softLine = new Material(Shader.Find("Sprites/Default")) { mainTexture = texture, name = "Storm Bolt" };
                return softLine;
            }
        }

        private void Add(List<Vector3> points, int from, float weight, bool main)
        {
            var path = new Path { points = points, from = from, weight = weight };
            // The main bolt widens a little toward the ground; forks thin to nothing at their tips.
            AnimationCurve taper = main ? AnimationCurve.Linear(0f, 0.6f, 1f, 1f) : AnimationCurve.Linear(0f, 1f, 1f, 0.1f);
            path.layers = new[]
            {
                Layer(this.width * 7f * weight, taper, SortOrder.Tracer),
                Layer(this.width * 2.4f * weight, taper, SortOrder.Tracer + 1),
                Layer(this.width * 1.1f * weight, taper, SortOrder.Tracer + 2),
            };
            this.paths.Add(path);
        }

        private LineRenderer Layer(float w, AnimationCurve taper, int order)
        {
            var go = new GameObject("Layer");
            go.transform.SetParent(this.transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = SoftLine;
            line.textureMode = LineTextureMode.Stretch;
            line.useWorldSpace = true;
            line.numCornerVertices = 2;
            line.numCapVertices = 2;
            line.widthMultiplier = w;
            line.widthCurve = taper;
            line.sortingOrder = order;
            return line;
        }

        private void Update()
        {
            this.age += Time.deltaTime;
            if (this.age >= this.life)
            {
                Destroy(this.gameObject);
                return;
            }
            Apply();
        }

        private void Apply()
        {
            // How far down the main path the leader has reached, in points.
            Path main = this.paths[0];
            float reached = Mathf.Clamp01(this.age / this.grow) * (main.points.Count - 1);
            float bright;
            if (this.age < this.grow) bright = 0.45f;
            else
            {
                float t = this.age - this.grow;
                bright = Flicker[Flicker.Length - 1].y;
                for (int i = 0; i + 1 < Flicker.Length; i++)
                {
                    if (t < Flicker[i + 1].x)
                    {
                        bright = Mathf.Lerp(Flicker[i].y, Flicker[i + 1].y, (t - Flicker[i].x) / (Flicker[i + 1].x - Flicker[i].x));
                        break;
                    }
                }
                // The tail fades out over the last 40 % of the life.
                float tail = Mathf.Clamp01((this.life - this.age) / (this.life * 0.4f));
                bright *= tail;
            }

            foreach (Path path in this.paths)
            {
                // A branch shows once the leader has passed its root, growing out at the same pace.
                float own = path == main ? reached : (reached - path.from) * (path.points.Count - 1) / Mathf.Max(1f, main.points.Count - 1 - path.from) * 1.6f;
                int count = Mathf.Clamp(Mathf.FloorToInt(own) + 2, 0, path.points.Count);
                if (this.age >= this.grow) count = path.points.Count;
                foreach (LineRenderer line in path.layers)
                {
                    line.enabled = count >= 2;
                    if (!line.enabled) continue;
                    line.positionCount = count;
                    for (int i = 0; i < count; i++) line.SetPosition(i, path.points[i]);
                }
                float b = bright * path.weight;
                Tint(path.layers[0], Glow, b);
                Tint(path.layers[1], Body, b);
                Tint(path.layers[2], Core, Mathf.Min(1f, b * 1.2f));
            }
        }

        private static void Tint(LineRenderer line, Color color, float alpha)
        {
            color.a *= Mathf.Clamp01(alpha);
            line.startColor = color;
            line.endColor = color;
        }
    }
}
