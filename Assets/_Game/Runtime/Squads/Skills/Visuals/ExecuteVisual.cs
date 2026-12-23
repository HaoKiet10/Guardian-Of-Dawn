using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Hạ sát on the map: a sight closes on every marked wax (pink on the ones that heal), each shot is a green
    // streak that ends in a small star and a few drops of solvent, with the damage over it. Presentation only.
    public class ExecuteVisual : MonoBehaviour
    {
        private const float StreakSeconds = 0.24f, BurstSeconds = 0.6f;

        private static readonly Color Acid = new Color32(0xa6, 0xff, 0x4d, 0xff);
        private static readonly Color Leaf = new Color32(0x5f, 0xae, 0x24, 0xff);
        private static readonly Color Gold = new Color32(0xff, 0xcf, 0x57, 0xff);
        private static readonly Color Pink = new Color32(0xff, 0x7a, 0xb0, 0xff);
        private static readonly Color Pale = new Color32(0xf1, 0xff, 0xd8, 0xff);

        private class Sight
        {
            public Wax wax;
            public bool healer;
            public float opens;
        }

        private struct Hit
        {
            public Vector2 from, at, feet;
            public float time;
            public int seed;
        }

        private readonly List<Sight> sights = new List<Sight>();
        private readonly List<Hit> hits = new List<Hit>();
        private readonly List<Vector2> corner = new List<Vector2>();
        private FxCanvas ground;
        private FxCanvas front;
        private TMPro.TMP_FontAsset font;
        private int rank;
        private float time;
        private float idle;

        public static ExecuteVisual Begin(Squad squad)
        {
            var visual = new GameObject("Execute").AddComponent<ExecuteVisual>();
            visual.rank = Mathf.Clamp(squad.Rank, 1, SquadDefinition.MaxRank);
            visual.ground = FxCanvas.Make("Ground", visual.transform, SortOrder.GroundMarker);
            visual.front = FxCanvas.Make("Front", visual.transform, SortOrder.Tracer + 1);
            SquadPlate plate = squad.GetComponent<SquadPlate>();
            visual.font = plate != null ? plate.Font : null;
            return visual;
        }

        public static Vector2 Body(Wax wax)
        {
            WaxVisual visual = wax.GetComponent<WaxVisual>();
            float height = visual != null && visual.BodyHeight > 0f ? visual.BodyHeight : 0.8f;
            return (Vector2)wax.transform.position + Vector2.up * height * 0.45f;
        }

        public void Mark(Wax wax, bool healer) =>
            this.sights.Add(new Sight { wax = wax, healer = healer, opens = 0.06f + this.sights.Count * 0.035f });

        // The shot at `wax`: drawn from `from`, with its damage over the wax.
        public void Shoot(Vector2 from, Wax wax, float damage, bool healer)
        {
            Vector2 at = Body(wax);
            this.hits.Add(new Hit { from = from, at = at, feet = wax.transform.position, time = this.time, seed = this.hits.Count });
            this.sights.RemoveAll(s => s.wax == wax);
            FxText.Pop(damage.ToString("0"), at + new Vector2(0f, 0.3f + 0.1f * (this.hits.Count % 3)), healer ? 3.4f : 2.7f, healer ? Gold : Pale, this.font, 0.35f, 1f);
        }

        public void ClearSights() => this.sights.Clear();

        private void LateUpdate()
        {
            this.time += Time.deltaTime;
            this.ground.Clear();
            this.front.Clear();
            this.sights.RemoveAll(s => s.wax == null || !s.wax.isActiveAndEnabled || s.wax.State == WaxState.Dead);
            foreach (Sight sight in this.sights) DrawSight(sight);
            bool busy = this.sights.Count > 0;
            foreach (Hit hit in this.hits)
            {
                float since = this.time - hit.time;
                if (since >= BurstSeconds) continue;
                busy = true;
                DrawHit(hit, since);
            }
            this.ground.Apply();
            this.front.Apply();
            this.idle = busy ? 0f : this.idle + Time.deltaTime;
            if (this.idle > 1.5f) Destroy(this.gameObject);
        }

        private void DrawSight(Sight sight)
        {
            float on = Mathf.Clamp01((this.time - sight.opens) / 0.1f);
            if (on <= 0f) return;
            Vector2 at = Body(sight.wax);
            float size = Mathf.LerpUnclamped(0.62f, 0.3f, Ease.OutBack(on)), turn = (1f - on) * 1.2f;
            for (int i = 0; i < 4; i++)
            {
                Quaternion way = Quaternion.Euler(0f, 0f, i * 90f + turn * Mathf.Rad2Deg);
                this.corner.Clear();
                this.corner.Add(at + (Vector2)(way * new Vector3(size, size * 0.45f)));
                this.corner.Add(at + (Vector2)(way * new Vector3(size, size)));
                this.corner.Add(at + (Vector2)(way * new Vector3(size * 0.45f, size)));
                this.front.Inked(this.corner, 0.042f, FxCanvas.Fade(sight.healer ? Pink : Acid, on), 0.043f);
            }
        }

        private void DrawHit(Hit hit, float since)
        {
            Color light = this.rank >= 3 ? Gold : Acid;
            float die = Mathf.Clamp01(since / StreakSeconds);
            if (die < 1f)
            {
                float wide = (0.035f + 0.016f * this.rank) * (1f - die);
                this.front.Spike(hit.from, hit.at, wide * 0.4f, wide + 0.05f * (1f - die), FxCanvas.Fade(FxCanvas.Ink, 1f - die));
                this.front.Spike(hit.from, hit.at, wide * 0.3f, wide, FxCanvas.Fade(light, 1f - die));
                this.front.Spike(hit.from, hit.at, wide * 0.1f, wide * 0.45f, FxCanvas.Fade(Color.white, 1f - die));
            }
            float ring = Mathf.Clamp01(since / 0.4f);
            this.ground.Ring(hit.feet, 0.7f * Ease.OutCubic(ring), 0.5f, 0.08f * (1f - ring), FxCanvas.Fade(this.rank >= 3 ? Gold : Leaf, 1f - ring));
            float burst = Mathf.Clamp01(since / 0.22f);
            if (burst < 1f)
            {
                float size = (0.3f + 0.04f * this.rank) * (1f - burst * burst * burst), turn = hit.seed + burst * 0.3f;
                this.front.Star(hit.at, size * 1.18f, size * 0.5f, 8, turn, 1f, FxCanvas.Ink);
                this.front.Star(hit.at, size, size * 0.42f, 8, turn, 1f, Acid);
                this.front.Star(hit.at, size * 0.6f, size * 0.25f, 8, turn, 1f, Color.white);
            }
            for (int i = 0; i < 6 + this.rank; i++)
            {
                float a = i * 2.39f + hit.seed, speed = 0.5f + Mathf.Repeat(a * 7.3f, 1f), k = Mathf.Clamp01(since / (0.35f + 0.2f * Mathf.Repeat(a * 3.1f, 1f)));
                if (k >= 1f) continue;
                Vector2 at = hit.at + new Vector2(Mathf.Cos(a) * (0.12f + speed * since), Mathf.Sin(a) * 0.12f + (Mathf.Sin(a) * speed * 0.7f + 0.9f) * since - 3.4f * since * since);
                at.y = Mathf.Max(at.y, hit.feet.y - 0.08f);
                float size = (0.028f + 0.02f * Mathf.Repeat(a * 5.7f, 1f)) * (1f - k * 0.6f);
                this.front.Disc(at, size + 0.014f, 1f, FxCanvas.Ink);
                this.front.Disc(at, size, 1f, i % 3 == 0 ? Gold : Acid);
            }
        }
    }
}
