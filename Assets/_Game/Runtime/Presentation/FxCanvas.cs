using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace GuardianOfDawn
{
    // A surface for effects whose shapes change every frame (the squads' skills): filled shapes, lines and soft
    // lights in plain colours, drawn over each other in the order they are called. Between Clear and Apply the
    // owner draws the whole frame again, in world units.
    public class FxCanvas : MonoBehaviour
    {
        // Lines fade out over this much on each side, so their edges stay smooth.
        private const float Feather = 0.012f;
        private const int Round = 40;

        // The dark line round the game's drawings.
        public static readonly Color Ink = new Color32(0x2c, 0x22, 0x40, 0xff);

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> triangles = new List<int>();
        private readonly List<Vector2> scratch = new List<Vector2>();
        private Mesh mesh;
        private MeshRenderer meshRenderer;

        public int Order { set => this.meshRenderer.sortingOrder = value; }

        public static FxCanvas Make(string name, Transform owner, int order)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<FxCanvas>();
            canvas.mesh = new Mesh { name = name };
            canvas.mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = canvas.mesh;
            canvas.meshRenderer = go.AddComponent<MeshRenderer>();
            canvas.meshRenderer.sharedMaterial = FxShapes.LineMaterial;
            canvas.meshRenderer.sortingOrder = order;
            // World coordinates: the owner has to stay at the origin.
            go.transform.SetParent(owner, false);
            return canvas;
        }

        private void OnDestroy() => Destroy(this.mesh);

        public void Clear()
        {
            this.vertices.Clear();
            this.colors.Clear();
            this.triangles.Clear();
        }

        public void Apply()
        {
            this.mesh.Clear();
            this.mesh.SetVertices(this.vertices);
            this.mesh.SetColors(this.colors);
            this.mesh.SetTriangles(this.triangles, 0);
        }

        // ── shapes ──

        public static Color Fade(Color color, float alpha)
        {
            color.a *= Mathf.Clamp01(alpha);
            return color;
        }

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            int first = Vertex(a, ca);
            Vertex(b, cb);
            Vertex(c, cc);
            Vertex(d, cd);
            Triangle(first, first + 1, first + 2);
            Triangle(first, first + 2, first + 3);
        }

        // A closed shape seen whole from its middle (anything round, starry or convex).
        public void Fill(IReadOnlyList<Vector2> outline, Color color)
        {
            Vector2 middle = Vector2.zero;
            foreach (Vector2 point in outline) middle += point;
            Fan(middle / outline.Count, outline, color, color);
        }

        public void Line(IReadOnlyList<Vector2> points, float width, Color color, bool closed = false)
        {
            int count = points.Count;
            if (count < 2 || width <= 0f || color.a <= 0f) return;
            Color clear = Fade(color, 0f);
            float half = width * 0.5f, edge = half + Feather;
            int first = this.vertices.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 before = points[i > 0 ? i - 1 : closed ? count - 1 : 0];
                Vector2 after = points[i < count - 1 ? i + 1 : closed ? 0 : count - 1];
                Vector2 a = (points[i] - before).normalized, b = (after - points[i]).normalized;
                Vector2 way = (a + b).normalized;
                if (way == Vector2.zero) way = a == Vector2.zero ? b : a;
                var side = new Vector2(-way.y, way.x);
                // Wider at a corner, so the line keeps its width round it (within reason).
                float miter = 1f / Mathf.Max(0.5f, Mathf.Abs(Vector2.Dot(side, new Vector2(-b.y, b.x))) + (b == Vector2.zero ? 1f : 0f));
                Vertex(points[i] + side * edge * miter, clear);
                Vertex(points[i] + side * half * miter, color);
                Vertex(points[i] - side * half * miter, color);
                Vertex(points[i] - side * edge * miter, clear);
            }
            for (int i = 0; i < (closed ? count : count - 1); i++)
            {
                int from = first + i * 4, to = first + (i + 1) % count * 4;
                for (int j = 0; j < 3; j++)
                {
                    Triangle(from + j, to + j, to + j + 1);
                    Triangle(from + j, to + j + 1, from + j + 1);
                }
            }
        }

        // A line with the dark line round it.
        public void Inked(IReadOnlyList<Vector2> points, float width, Color color, float ink = 0.03f, bool closed = false)
        {
            Line(points, width + ink, Fade(Ink, color.a), closed);
            Line(points, width, color, closed);
        }

        public void Line(Vector2 from, Vector2 to, float width, Color color)
        {
            this.scratch.Clear();
            this.scratch.Add(from);
            this.scratch.Add(to);
            Line(this.scratch, width, color);
        }

        // Thin at `from`, wide at `to`.
        public void Spike(Vector2 from, Vector2 to, float narrow, float wide, Color color)
        {
            Vector2 way = (to - from).normalized;
            var side = new Vector2(-way.y, way.x) * 0.5f;
            Quad(from + side * narrow, to + side * wide, to - side * wide, from - side * narrow, color, color, color, color);
        }

        public void Ring(Vector2 center, float radius, float squash, float width, Color color)
        {
            if (radius <= 0f || color.a <= 0f) return;
            Ellipse(center, radius, squash);
            Line(this.scratch, width, color, true);
        }

        public void Disc(Vector2 center, float radius, float squash, Color color)
        {
            if (radius <= 0f || color.a <= 0f) return;
            Ellipse(center, radius, squash);
            Fan(center, this.scratch, color, color);
        }

        // A soft light: full in the middle, nothing at the rim.
        public void Glow(Vector2 center, float radius, float squash, Color color)
        {
            if (radius <= 0f || color.a <= 0f) return;
            Ellipse(center, radius * 0.5f, squash);
            Color dim = Fade(color, 0.38f);
            Fan(center, this.scratch, color, dim);
            int first = this.vertices.Count;
            Color clear = Fade(color, 0f);
            foreach (Vector2 point in this.scratch)
            {
                Vertex(point, dim);
                Vertex(center + (point - center) * 2f, clear);
            }
            for (int i = 0; i < Round; i++)
            {
                int a = first + i * 2, b = first + (i + 1) % Round * 2;
                Triangle(a, a + 1, b + 1);
                Triangle(a, b + 1, b);
            }
        }

        public void Star(Vector2 center, float reach, float inner, int points, float turn, float squashX, Color color)
        {
            if (reach <= 0f || color.a <= 0f) return;
            this.scratch.Clear();
            for (int i = 0; i < points * 2; i++)
            {
                float a = turn + i * Mathf.PI / points, r = i % 2 == 0 ? reach : inner;
                this.scratch.Add(center + new Vector2(Mathf.Cos(a) * r * squashX, Mathf.Sin(a) * r));
            }
            Fan(center, this.scratch, color, color);
        }

        // A tall little diamond of light.
        public void Mote(Vector2 center, float size, Color color)
        {
            if (size <= 0f || color.a <= 0f) return;
            Quad(center + Vector2.up * size * 1.7f, center + Vector2.right * size, center + Vector2.down * size * 1.7f, center + Vector2.left * size, color, color, color, color);
        }

        private void Ellipse(Vector2 center, float radius, float squash)
        {
            this.scratch.Clear();
            for (int i = 0; i < Round; i++)
            {
                float a = i * Mathf.PI * 2f / Round;
                this.scratch.Add(center + new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * squash));
            }
        }

        private void Fan(Vector2 middle, IReadOnlyList<Vector2> outline, Color inside, Color rim)
        {
            int first = Vertex(middle, inside);
            foreach (Vector2 point in outline) Vertex(point, rim);
            for (int i = 0; i < outline.Count; i++) Triangle(first, first + 1 + i, first + 1 + (i + 1) % outline.Count);
        }

        private int Vertex(Vector2 at, Color color)
        {
            this.vertices.Add(at);
            // Mesh colours reach the shader as they are, unlike a sprite's.
            this.colors.Add(QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color);
            return this.vertices.Count - 1;
        }

        private void Triangle(int a, int b, int c)
        {
            this.triangles.Add(a);
            this.triangles.Add(b);
            this.triangles.Add(c);
        }
    }

    // Words that pop up on the map, rise a little and fade: a skill's damage, what it did to a tower.
    public class FxText : MonoBehaviour
    {
        private TextMeshPro label;
        private Vector2 from;
        private Color color;
        private float rise;
        private float seconds;
        private float delay;
        private float age;

        public static void Pop(string text, Vector2 at, float size, Color color, TMP_FontAsset font, float rise = 0.3f, float seconds = 1f, float delay = 0f)
        {
            var go = new GameObject("Fx Text");
            go.transform.position = at;
            var pop = go.AddComponent<FxText>();
            pop.from = at;
            pop.color = color;
            pop.rise = rise;
            pop.seconds = seconds;
            pop.delay = delay;
            TextMeshPro label = pop.label = go.AddComponent<TextMeshPro>();
            if (font != null) label.font = font;
            label.text = text;
            label.fontSize = size;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(3f, 0.6f);
            Material material = label.fontMaterial;
            material.EnableKeyword(ShaderUtilities.Keyword_Outline);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.3f);
            material.SetColor(ShaderUtilities.ID_OutlineColor, FxCanvas.Ink);
            label.sortingOrder = SortOrder.HealthBar + 12;
            label.alpha = 0f;
        }

        private void Update()
        {
            this.delay -= Time.deltaTime;
            if (this.delay > 0f) return;
            this.age += Time.deltaTime;
            float k = this.age / this.seconds;
            if (k >= 1f)
            {
                Destroy(this.gameObject);
                return;
            }
            this.transform.position = this.from + Vector2.up * this.rise * Ease.OutCubic(k);
            float pop = Mathf.Clamp01(this.age / 0.14f);
            this.transform.localScale = Vector3.one * (1f + 0.5f * Mathf.Sin(pop * Mathf.PI)) * Mathf.Max(0.05f, pop);
            Color now = this.color;
            now.a = k < 0.65f ? 1f : 1f - (k - 0.65f) / 0.35f;
            this.label.color = now;
        }

        private void OnDestroy()
        {
            if (this.label != null) Destroy(this.label.fontMaterial);
        }
    }
}
