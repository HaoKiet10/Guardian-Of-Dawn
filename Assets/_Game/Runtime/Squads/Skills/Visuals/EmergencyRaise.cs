using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Dựng khẩn cấp on the map: a plan of light on the ground, the tower drawn in it from the foot up while parts
    // fly in from the engineers, then the tower drops into its place. It applies the skill when the tower lands
    // (EmergencyBuildSkill.Finish), whatever happens to the squad meanwhile.
    public class EmergencyRaise : MonoBehaviour
    {
        // From the use of the skill to the tower being there.
        public const float Seconds = 1.1f;
        private const float After = 1.3f, Squash = 0.56f;

        private static readonly Color Teal = new Color32(0x7a, 0xf3, 0xe4, 0xff);
        private static readonly Color Deep = new Color32(0x1b, 0x8f, 0x8a, 0xff);
        private static readonly Color Pale = new Color32(0xe8, 0xff, 0xfb, 0xff);
        private static readonly Color Gold = new Color32(0xff, 0xcf, 0x57, 0xff);
        private static readonly Color[] Metal = { new Color32(0xf5, 0xa9, 0x2c, 0xff), new Color32(0x82, 0x91, 0xb3, 0xff), new Color32(0x4a, 0x6f, 0xb0, 0xff), new Color32(0xc3, 0xd0, 0xe4, 0xff) };
        private static readonly HashSet<Structure> raising = new HashSet<Structure>();

        private Structure target;
        private Squad squad;
        private int tier;
        private float power;
        private int rank;
        private bool ruin;
        private bool done;
        private bool raised;
        private float time;
        private Vector2 site;
        private float height = 1.1f;
        private SoldierEffects effects;
        private TMPro.TMP_FontAsset font;
        private FxCanvas ground;
        private FxCanvas front;
        private Material planMaterial;
        private readonly List<SpriteRenderer> plan = new List<SpriteRenderer>();
        private readonly List<Vector2> points = new List<Vector2>();

        public static bool IsRaising(Structure structure) => raising.Contains(structure);

        public static void Begin(Structure target, Squad squad, int tier, float power)
        {
            var raise = new GameObject("Emergency Build").AddComponent<EmergencyRaise>();
            raising.Add(target);
            raise.target = target;
            raise.squad = squad;
            raise.tier = tier;
            raise.power = power;
            raise.rank = Mathf.Clamp(squad.Rank, 1, SquadDefinition.MaxRank);
            raise.ruin = target.State == StructureState.Rubble || target.IsRebuilding;
            raise.site = target.transform.position;
            foreach (Soldier soldier in squad.Members)
            {
                if (soldier.Animator != null && soldier.Animator.Look != null) raise.effects = soldier.Animator.Look.Effects;
                if (!soldier.IsAway) soldier.Occupy(Seconds);
            }
            SquadPlate plate = squad.GetComponent<SquadPlate>();
            raise.font = plate != null ? plate.Font : null;
            raise.ground = FxCanvas.Make("Ground", raise.transform, SortOrder.ForY(raise.site.y) - 2);
            raise.front = FxCanvas.Make("Front", raise.transform, SortOrder.Tracer);
            raise.DrawPlan();
        }

        // The finished tower as a hologram over the ruin.
        private void DrawPlan()
        {
            TowerVisual visual = this.target.GetComponent<TowerVisual>();
            if (visual == null || this.effects == null || this.effects.SpriteLight == null) return;
            Sprite body = visual.Picture(Mathf.Max(this.tier, this.target.Tier), out Sprite head);
            if (body == null) return;
            this.height = body.bounds.max.y * visual.Base.transform.lossyScale.y;
            this.planMaterial = new Material(this.effects.SpriteLight);
            this.planMaterial.SetColor("_Tint", new Color(0.24f, 0.86f, 0.84f, 0.75f));
            this.planMaterial.SetFloat("_Lines", 22f);
            this.planMaterial.SetFloat("_Fade", 0f);
            Copy(visual.Base, body, 5);
            if (head != null && visual.Head != null) Copy(visual.Head, head, 6);
        }

        private void Copy(SpriteRenderer from, Sprite sprite, int above)
        {
            var copy = new GameObject("Plan").AddComponent<SpriteRenderer>();
            copy.transform.SetParent(this.transform, false);
            copy.transform.position = from.transform.position;
            copy.transform.localScale = from.transform.lossyScale;
            copy.sprite = sprite;
            copy.flipX = from.flipX;
            copy.sharedMaterial = this.planMaterial;
            copy.sortingOrder = SortOrder.ForY(this.site.y) + above;
            this.plan.Add(copy);
        }

        private void OnDestroy()
        {
            raising.Remove(this.target);
            if (this.planMaterial != null) Destroy(this.planMaterial);
        }

        private void Update()
        {
            this.time += Time.deltaTime;
            // Taken away meanwhile (sold, the level over).
            if (this.target == null || this.time > Seconds + After)
            {
                Destroy(this.gameObject);
                return;
            }
            if (!this.done && this.time >= Seconds) Land();
            if (!this.done) PoseSoldiers();
            Draw();
        }

        private void Land()
        {
            this.done = true;
            raising.Remove(this.target);
            bool fell = this.target.State == StructureState.Rubble;
            int before = this.target.Tier;
            float damage = this.target.Damage;
            EmergencyBuildSkill.Finish(this.target, this.tier, this.power);
            this.raised = this.target.Tier > before;
            foreach (SpriteRenderer copy in this.plan) copy.enabled = false;
            TowerVisual visual = this.target.GetComponent<TowerVisual>();
            if (fell && visual != null) visual.DropIn();
            if (this.effects != null) this.effects.Landed(this.site);
            if (this.raised) FxText.Pop("Level " + (this.target.Tier + 1), this.site + Vector2.down * 0.55f, 3.2f, Gold, this.font, 0.12f, 1.2f, 0.25f);
            if (this.power > 1f && damage > 0f)
                FxText.Pop("+" + Mathf.RoundToInt((this.power - 1f) * 100f) + "% sát thương", this.site + Vector2.up * (this.height + 0.25f), 3f, Gold, this.font, 0.2f, 1.6f, 0.55f);
        }

        private void PoseSoldiers()
        {
            if (this.squad == null || this.squad.IsMoving) return;
            foreach (Soldier soldier in this.squad.Members)
            {
                if (soldier != null && !soldier.IsAway && soldier.Animator != null)
                    soldier.Animator.Work(this.site - (Vector2)soldier.transform.position);
            }
            if (this.time < Seconds - 0.05f) return;
            foreach (Soldier soldier in this.squad.Members) if (soldier != null && !soldier.IsAway && soldier.Animator != null) soldier.Animator.StopWork();
        }

        private static float Part(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));
        private static float Noise(float n) => Mathf.Repeat(Mathf.Sin(n * 127.1f + 11.7f) * 43758.547f, 1f);

        private void Draw()
        {
            float t = this.time, since = t - Seconds - (this.ruin ? TowerVisual.FallSeconds : 0f);
            this.ground.Clear();
            this.front.Clear();

            float on = Part(t, 0.1f, 0.4f) * (1f - Part(since, 0.1f, 0.5f));
            if (on > 0f) DrawBlueprint(on, 1.05f * Ease.OutCubic(Part(t, 0.1f, 0.45f)));
            if (since > 0f)
            {
                float a = Part(since, 0f, 0.5f), b = Part(since, 0.1f, 0.6f), c = Part(since, 0.3f, 0.9f);
                this.ground.Ring(this.site, 0.4f + 1.6f * Ease.OutCubic(a), Squash, 0.14f * (1f - a), FxCanvas.Fade(Color.white, 1f - a));
                this.ground.Ring(this.site, 0.4f + 1.6f * Ease.OutCubic(b), Squash, 0.1f * (1f - b), FxCanvas.Fade(Teal, b > 0f ? 1f - b : 0f));
                if (this.raised) this.ground.Ring(this.site, 0.4f + 1.8f * Ease.OutCubic(c), Squash, 0.11f * (1f - c), FxCanvas.Fade(Gold, c > 0f ? 1f - c : 0f));
                this.front.Glow(this.site + Vector2.up * 0.4f, 1.2f, 1f, FxCanvas.Fade(Teal, 0.6f * (1f - Part(since, 0f, 0.35f))));
                if (this.raised) DrawChevrons(since);
            }

            if (this.planMaterial != null && !this.done)
            {
                this.planMaterial.SetFloat("_Fade", 0.85f * Part(t, 0.25f, 0.35f));
                this.planMaterial.SetFloat("_Top", this.site.y - 0.4f + (this.height + 0.45f) * Part(t, 0.25f, Seconds - 0.2f));
            }
            if (!this.done && this.squad != null) DrawWork(t);
            this.ground.Apply();
            this.front.Apply();
        }

        private void DrawBlueprint(float on, float radius)
        {
            FxCanvas c = this.ground;
            c.Glow(this.site, 1.4f, Squash, FxCanvas.Fade(Deep, 0.7f * on));
            Color thin = FxCanvas.Fade(Teal, 0.5f * on);
            for (int i = -4; i <= 4; i++)
            {
                float at = i * 0.2f;
                if (Mathf.Abs(at) >= radius) continue;
                float reach = Mathf.Sqrt(radius * radius - at * at);
                c.Line(this.site + new Vector2(at, -reach * Squash), this.site + new Vector2(at, reach * Squash), 0.012f, thin);
                c.Line(this.site + new Vector2(-reach, at * Squash), this.site + new Vector2(reach, at * Squash), 0.012f, thin);
            }
            c.Ring(this.site, radius, Squash, 0.045f, FxCanvas.Fade(Teal, on));
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI / 12f + this.time * 1.2f;
                var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * Squash);
                c.Line(this.site + way * radius * 1.05f, this.site + way * radius * (i % 6 == 0 ? 1.2f : 1.1f), 0.025f, FxCanvas.Fade(Pale, on));
            }
        }

        // The engineers feed the plan with light and throw the parts in.
        private void DrawWork(float t)
        {
            IReadOnlyList<Soldier> crew = this.squad.Members;
            if (crew.Count == 0) return;
            float on = Part(t, 0.08f, 0.28f);
            for (int i = 0; i < crew.Count; i++)
            {
                if (crew[i] == null || crew[i].IsAway) continue;
                Vector2 from = Hand(crew[i]), to = this.site + new Vector2((i - 1) * 0.28f, 0.15f + this.height * 0.8f * Part(t, 0.25f, Seconds - 0.2f));
                Vector2 way = (to - from).normalized;
                this.points.Clear();
                for (int j = 0; j <= 9; j++)
                {
                    float k = j / 9f, off = (Noise(Mathf.Floor(t * 22f) * 13f + j * 3 + i * 7) - 0.5f) * 0.24f * Mathf.Sin(k * Mathf.PI);
                    this.points.Add(Vector2.Lerp(from, to, k) + new Vector2(-way.y, way.x) * off);
                }
                this.front.Line(this.points, 0.07f, FxCanvas.Fade(Deep, 0.6f * on));
                this.front.Line(this.points, 0.025f, FxCanvas.Fade(Pale, on));
                this.front.Glow(from, 0.22f, 1f, FxCanvas.Fade(Teal, 0.8f * on));
                this.front.Glow(to, 0.26f, 1f, FxCanvas.Fade(Teal, 0.8f * on));
            }
            int parts = 5 + 2 * this.rank;
            for (int i = 0; i < parts; i++)
            {
                Soldier thrower = crew[i % crew.Count];
                float start = 0.16f + i * (0.6f / parts), k = Part(t, start, start + 0.32f);
                if (k <= 0f || thrower == null) continue;
                Vector2 from = Hand(thrower), to = this.site + new Vector2((Noise(i) - 0.5f) * 0.6f, 0.1f + Noise(i * 3) * this.height * 0.7f);
                if (k < 1f)
                {
                    for (int j = 3; j > 0; j--) if (k - j * 0.06f > 0f) this.front.Mote(Arc(from, to, k - j * 0.06f), 0.05f - j * 0.01f, FxCanvas.Fade(Teal, 0.7f - j * 0.15f));
                    DrawPart(i, Arc(from, to, k), t * 9f + i);
                    continue;
                }
                float burst = Part(t, start + 0.32f, start + 0.52f);
                for (int j = 0; j < 6 && burst < 1f; j++)
                {
                    float a = j * Mathf.PI / 3f + i;
                    this.front.Mote(to + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.28f * Ease.OutCubic(burst), 0.035f * (1f - burst), Color.white);
                }
            }
        }

        private static Vector2 Hand(Soldier soldier)
        {
            SoldierAnimator animator = soldier.Animator;
            Vector2 hand = animator != null && animator.Look != null ? animator.Look.WeldAt(animator.Heading) : new Vector2(0f, 0.35f);
            return (Vector2)soldier.transform.position + hand;
        }

        private static Vector2 Arc(Vector2 from, Vector2 to, float k) => Vector2.Lerp(from, to, k) + Vector2.up * Mathf.Sin(k * Mathf.PI) * 0.7f;

        // A cog, a beam or a plate.
        private void DrawPart(int i, Vector2 at, float turn)
        {
            Color metal = Metal[i % Metal.Length];
            if (i % 2 == 0)
            {
                this.front.Star(at, 0.14f, 0.1f, 8, turn, 1f, FxCanvas.Ink);
                this.front.Star(at, 0.115f, 0.08f, 8, turn, 1f, metal);
                this.front.Disc(at, 0.035f, 1f, FxCanvas.Ink);
                return;
            }
            Vector2 way = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * 0.14f;
            this.front.Line(at - way * 1.15f, at + way * 1.15f, 0.12f, FxCanvas.Ink);
            this.front.Line(at - way, at + way, 0.075f, metal);
        }

        private void DrawChevrons(float since)
        {
            for (int i = 0; i < 2; i++)
            {
                float k = Part(since, 0.25f + i * 0.12f, 0.95f + i * 0.12f);
                if (k <= 0f || k >= 1f) continue;
                Vector2 at = this.site + Vector2.up * (0.55f + 0.65f * Ease.OutCubic(k) - i * 0.22f);
                this.points.Clear();
                this.points.Add(at + new Vector2(-0.24f, -0.14f));
                this.points.Add(at + new Vector2(0f, 0.07f));
                this.points.Add(at + new Vector2(0.24f, -0.14f));
                this.front.Inked(this.points, 0.095f, FxCanvas.Fade(Gold, 1f - k * k * k), 0.075f);
            }
        }
    }
}
