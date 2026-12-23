using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Giữ vững on the map: the shields go into the ground, light cracks out of it, and a wall of panes rises on
    // the side the wax come from. A pane lights up where a blow meets it; at the end they fly apart. Each pane is
    // sorted by its own foot, so the far ones stand behind the men and the near ones before them.
    // Rank 2 stands taller, rank 3 has a second row of panes and a sun turning on the ground. Presentation only.
    public class HoldVisual : MonoBehaviour
    {
        private const float Slam = 0.32f, Gone = 0.45f;
        private const int Panes = 7;
        // The wall covers this much on each side of where the wax come from, in degrees.
        private const float Half = 76f;
        private const float Squash = Squad.WallSquash;
        private const float LayerGap = 0.2f;

        private static readonly Color Pale = new Color32(0xff, 0xfb, 0xe0, 0xff);
        private static readonly Color Sun = new Color32(0xff, 0xb5, 0x2e, 0xff);
        private static readonly Color Ember = new Color32(0xff, 0x8a, 0x3d, 0xff);
        private static readonly Color[] Golds = { new Color32(0xff, 0xe0, 0x8a, 0xff), new Color32(0xff, 0xc4, 0x6a, 0xff), new Color32(0xff, 0xcf, 0x57, 0xff) };

        private Squad squad;
        private int rank;
        private float seconds;
        private float facing;
        private float time;
        private bool slammed;
        private Vector2 center;
        private FxCanvas ground;
        private FxCanvas front;
        private FxCanvas[] panes;
        private readonly float[] struck = new float[Panes];
        private readonly List<Vector2> outline = new List<Vector2>();

        private int Layers => this.rank >= 3 ? 2 : 1;
        private Color Gold => Golds[this.rank - 1];
        private float Radius => RadiusAt(this.rank);
        private static float RadiusAt(int rank) => 1.25f + 0.1f * rank;
        public static float OuterRadius(int rank) => RadiusAt(rank) + (rank >= 3 ? LayerGap : 0f);

        public static HoldVisual Raise(Squad squad, float seconds)
        {
            var visual = new GameObject("Hold").AddComponent<HoldVisual>();
            visual.squad = squad;
            visual.rank = Mathf.Clamp(squad.Rank, 1, SquadDefinition.MaxRank);
            visual.seconds = Mathf.Max(seconds, Slam + 0.1f);
            Vector2 way = squad.WaxSide;
            visual.facing = Mathf.Atan2(way.y / Squash, way.x) * Mathf.Rad2Deg;
            visual.center = squad.transform.position;
            visual.ground = FxCanvas.Make("Ground", visual.transform, SortOrder.GroundMarker);
            visual.front = FxCanvas.Make("Front", visual.transform, SortOrder.Tracer);
            visual.panes = new FxCanvas[Panes * visual.Layers];
            for (int i = 0; i < visual.panes.Length; i++) visual.panes[i] = FxCanvas.Make("Pane", visual.transform, 0);
            for (int i = 0; i < Panes; i++) visual.struck[i] = -10f;
            squad.Shielded += visual.OnShielded;
            return visual;
        }

        private void OnDestroy()
        {
            if (this.squad != null) this.squad.Shielded -= OnShielded;
        }

        private Vector2 Rim(float degrees, float radius)
        {
            float a = degrees * Mathf.Deg2Rad;
            return this.center + new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * Squash);
        }

        private float AngleOf(float pane) => this.facing - Half + 2f * Half * pane / Panes;

        // A blow from `from` was turned away: the pane between lights up.
        private void OnShielded(Vector2 from)
        {
            if (this.time < Slam || this.time > this.seconds) return;
            Vector2 way = from - this.center;
            float off = Mathf.DeltaAngle(this.facing - Half, Mathf.Atan2(way.y / Squash, way.x) * Mathf.Rad2Deg);
            int pane = Mathf.Clamp(Mathf.FloorToInt(off / (2f * Half) * Panes), 0, Panes - 1);
            if (this.time - this.struck[pane] > 0.25f) this.struck[pane] = this.time;
        }

        private void Update()
        {
            this.time += Time.deltaTime;
            bool lost = this.squad == null || this.squad.IsWiped;
            // The squad is gone or walked away with nobody left: the light breaks at once.
            if (lost) this.seconds = Mathf.Min(this.seconds, this.time);
            else this.center = this.squad.transform.position;
            if (this.time > this.seconds + Gone + 0.15f)
            {
                Destroy(this.gameObject);
                return;
            }
            if (!lost) PoseSoldiers();

            DrawGround();
            for (int layer = 0; layer < Layers; layer++)
                for (int i = 0; i < Panes; i++) DrawPane(this.panes[layer * Panes + i], layer, i);
            DrawFront();
        }

        private void PoseSoldiers()
        {
            if (this.slammed || this.squad.IsMoving) return;
            Vector2 way = this.squad.WaxSide;
            bool slam = this.time >= Slam - 0.12f;
            foreach (Soldier soldier in this.squad.Members)
            {
                if (soldier == null || soldier.IsAway || soldier.IsStriking || soldier.Animator == null) continue;
                soldier.Animator.Aim(way, true);
                if (slam) soldier.Animator.PlayBlow(way);
            }
            if (!slam) return;
            this.slammed = true;
            foreach (Soldier soldier in this.squad.Members)
            {
                SoldierLook look = soldier != null && soldier.Animator != null ? soldier.Animator.Look : null;
                if (look != null && look.Effects != null && !soldier.IsAway) look.Effects.Thud(soldier.transform.position);
            }
        }

        private static float Part(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));
        // The same for the same number, so a crack keeps its shape while it is drawn again.
        private static float Noise(float n) => Mathf.Repeat(Mathf.Sin(n * 127.1f + 11.7f) * 43758.547f, 1f);

        private float Lit => Part(this.time, Slam, Slam + 0.15f) * (1f - Part(this.time, this.seconds, this.seconds + 0.4f));

        private void DrawGround()
        {
            FxCanvas c = this.ground;
            float t = this.time, lit = Lit, since = t - Slam;
            c.Clear();
            c.Glow(this.center, 2f, Squash, FxCanvas.Fade(Sun, 0.5f * lit));
            c.Ring(this.center, Radius, Squash, 0.03f, FxCanvas.Fade(Gold, 0.8f * lit));
            if (this.rank >= 3 && lit > 0f)
            {
                Color sun = FxCanvas.Fade(Gold, 0.75f * lit);
                c.Ring(this.center, 0.9f, Squash, 0.035f, sun);
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 30f + t * 28f;
                    this.outline.Clear();
                    this.outline.Add(Rim(a - 4f, 0.98f));
                    this.outline.Add(Rim(a, 1.24f));
                    this.outline.Add(Rim(a + 4f, 0.98f));
                    c.Fill(this.outline, sun);
                }
            }
            if (since > 0f && since < 1.1f)
            {
                Color[] waves = { Pale, Sun, Ember };
                for (int i = 0; i < this.rank; i++)
                {
                    float k = Part(since, 0.09f * i, 0.09f * i + 0.55f);
                    c.Ring(this.center, 2.6f * Ease.OutCubic(k), Squash, (0.16f - 0.05f * i) * (1f - k), FxCanvas.Fade(waves[i], k > 0f ? 1f - k : 0f));
                }
                float fade = 1f - Part(since, 0.5f, 1.1f);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 40f + 11f, length = (0.7f + Noise(i) * 0.8f) * Ease.OutCubic(Part(since, 0f, 0.16f));
                    this.outline.Clear();
                    for (int j = 0; j < 5; j++) this.outline.Add(Rim(a + (Noise(i * 7 + j) - 0.5f) * 17f, 0.25f + length * j / 4f));
                    c.Inked(this.outline, 0.035f, FxCanvas.Fade(Gold, fade));
                }
            }
            c.Apply();
        }

        private void DrawPane(FxCanvas c, int layer, int i)
        {
            c.Clear();
            float t = this.time, off = Mathf.Abs(i - (Panes - 1) / 2f), start = Slam + 0.04f + off * 0.06f + layer * 0.08f;
            float gone = Part(t, this.seconds + off * 0.03f, this.seconds + off * 0.03f + Gone);
            if (t > start && gone < 1f)
            {
                float up = Ease.OutBack(Part(t, start, start + 0.27f)), radius = Radius + layer * LayerGap;
                float tall = (0.8f + 0.17f * this.rank - layer * 0.35f) * up;
                Vector2 a = Rim(AngleOf(i), radius), b = Rim(AngleOf(i + 1), radius), middle = (a + b) * 0.5f;
                // Broken: it flies outward and sinks into nothing.
                Vector2 fly = (middle - this.center) * Ease.OutCubic(gone) * 0.7f + Vector2.up * gone * 0.25f;
                a += fly;
                b += fly;
                Vector2 topA = a + Vector2.up * tall * (1f - 0.1f * Mathf.Abs(i - Panes / 2f)), topB = b + Vector2.up * tall * (1f - 0.1f * Mathf.Abs(i + 1 - Panes / 2f));
                Vector2 peak = (topA + topB) * 0.5f + Vector2.up * 0.09f * up;
                c.Order = SortOrder.ForY(middle.y) + 3;

                float hit = 0f;
                for (int p = 0; p < Panes; p++)
                    hit = Mathf.Max(hit, Mathf.Max(0f, 1f - Mathf.Abs(p - i) * 0.45f) * (1f - Part(t, this.struck[p], this.struck[p] + 0.38f)));
                float sheen = Mathf.Max(0f, 1f - Mathf.Abs(Mathf.Repeat(t * 5.5f, 13f) - i) * 0.8f), show = 1f - gone;
                Color light = Color.Lerp(Gold, Pale, Mathf.Clamp01(sheen * 0.35f + hit * 0.8f));
                Color foot = FxCanvas.Fade(light, 0.8f * show), waist = FxCanvas.Fade(light, (0.32f + 0.4f * hit) * show), top = FxCanvas.Fade(Color.Lerp(light, Pale, 0.6f), (0.6f + 0.3f * hit) * show);
                Vector2 midA = (a + topA) * 0.5f, midB = (b + topB) * 0.5f;
                c.Quad(a, b, midB, midA, foot, foot, waist, waist);
                c.Quad(midA, midB, topB, topA, waist, waist, top, top);
                c.Quad(topA, topB, peak, topA, top, top, top, top);
                Facet(c, a, b, topB, topA, FxCanvas.Fade(Pale, (0.35f + 0.5f * hit) * show));

                this.outline.Clear();
                this.outline.Add(a);
                this.outline.Add(b);
                this.outline.Add(topB);
                this.outline.Add(peak);
                this.outline.Add(topA);
                c.Line(this.outline, 0.055f, FxCanvas.Fade(FxCanvas.Ink, 0.75f * show), true);
                c.Line(this.outline, 0.026f, FxCanvas.Fade(hit > 0.3f ? Color.white : Pale, show), true);
            }
            c.Apply();
        }

        // Cut like a gem: seams from the corners to an inner diamond.
        private static void Facet(FxCanvas c, Vector2 a, Vector2 b, Vector2 topB, Vector2 topA, Color color)
        {
            Vector2 low = Vector2.Lerp((a + b) * 0.5f, (topA + topB) * 0.5f, 0.24f), high = Vector2.Lerp((a + b) * 0.5f, (topA + topB) * 0.5f, 0.76f);
            Vector2 left = Vector2.Lerp((a + topA) * 0.5f, (b + topB) * 0.5f, 0.24f), right = Vector2.Lerp((a + topA) * 0.5f, (b + topB) * 0.5f, 0.76f);
            const float width = 0.012f;
            c.Line(low, right, width, color);
            c.Line(right, high, width, color);
            c.Line(high, left, width, color);
            c.Line(left, low, width, color);
            c.Line(a, low, width, color);
            c.Line(b, low, width, color);
            c.Line(topA, high, width, color);
            c.Line(topB, high, width, color);
        }

        private void DrawFront()
        {
            FxCanvas c = this.front;
            float t = this.time, lit = Lit;
            c.Clear();
            // The emblem over the middle of the wall.
            float rise = Ease.OutBack(Part(t, Slam + 0.1f, Slam + 0.4f)) * (1f - Part(t, this.seconds, this.seconds + 0.3f));
            if (t > Slam + 0.1f && rise > 0f)
            {
                Vector2 at = Rim(this.facing, Radius) + Vector2.up * 0.55f;
                float size = 0.15f * rise;
                c.Star(at, size * 1.95f, size * 1.3f, 10, t * 0.5f, 0.75f, FxCanvas.Ink);
                c.Star(at, size * 1.75f, size * 1.12f, 10, t * 0.5f, 0.72f, Sun);
                c.Star(at, size * 0.8f, size * 0.8f, 12, 0f, 0.75f, Pale);
            }
            for (int i = 0; i < Panes; i++)
            {
                float k = Part(t, this.struck[i], this.struck[i] + 0.34f);
                if (k <= 0f || k >= 1f) continue;
                float a = AngleOf(i + 0.5f);
                Vector2 at = Rim(a, Radius + 0.1f) + Vector2.up * 0.5f;
                c.Ring(at, 0.08f + 0.42f * Ease.OutCubic(k), 1.2f, 0.07f * (1f - k), FxCanvas.Fade(Color.white, 1f - k));
                for (int j = 0; j < 6; j++)
                {
                    float way = (a + (j - 2.5f) * 22f) * Mathf.Deg2Rad, far = 0.12f + 0.5f * Ease.OutCubic(k);
                    c.Mote(at + new Vector2(Mathf.Cos(way), Mathf.Sin(way)) * far, 0.035f * (1f - k), Pale);
                }
            }
            for (int i = 0; i < 8 * this.rank && lit > 0f; i++)
            {
                float k = Mathf.Repeat(t * 0.55f + Noise(i), 1f), far = 0.3f + Noise(i * 5);
                c.Mote(Rim(Noise(i * 3) * 360f, far) + Vector2.up * k * 1.3f, 0.032f * Mathf.Sin(k * Mathf.PI), FxCanvas.Fade(Gold, lit));
            }
            c.Apply();
        }
    }
}
