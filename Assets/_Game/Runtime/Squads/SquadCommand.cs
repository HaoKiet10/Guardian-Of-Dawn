using System;
using UnityEngine;

namespace GuardianOfDawn
{
    // Which squad the player has selected (GDD 9.3: its card, keys 1/2/3, or a click on it on the map), its
    // attack range drawn round it, and moving it: the free posts light up, and a click on one, or on any stretch
    // of road, sends it there on foot, a flag marking the place. A squad and a foundation are never selected
    // together. Map clicks come through PlotSelector, which asks here first.
    public class SquadCommand : MonoBehaviour
    {
        [SerializeField] private LevelRun run;
        [SerializeField] private PlotSelector plots;
        // The selected squad's attack range. Optional.
        [SerializeField] private LineRenderer rangeLine;
        // How close to a squad or a post a click must land, in units.
        [SerializeField, Min(0.1f)] private float pickRadius = 0.55f;

        public Squad Selected { get; private set; }
        public event Action<Squad> SelectionChanged;

        public void Select(Squad squad)
        {
            if (squad != null && squad.IsWiped) squad = null;
            if (this.Selected == squad) return;
            this.Selected = squad;
            if (squad != null && this.plots != null) this.plots.Select(null);
            SelectionChanged?.Invoke(squad);
        }

        // A left click on the map. True if it was meant for a squad (picked one, or sent the selected one to
        // a post), so the foundations leave it alone. Any other click drops the squad selection.
        public bool HandleClick(Vector2 point)
        {
            Squad squad = SquadAt(point);
            if (squad != null)
            {
                Select(squad);
                return true;
            }
            if (this.Selected != null && this.run.CanMoveSquad(this.Selected))
            {
                SquadPost post = PostAt(point, this.Selected);
                if (post != null ? this.run.MoveSquad(this.Selected, post) : this.run.MoveSquadTo(this.Selected, point, this.pickRadius)) return true;
            }
            Select(null);
            return false;
        }

        private void Update()
        {
            // The selected squad was wiped out or dismissed.
            if (this.Selected != null && (this.Selected.IsWiped || !this.Selected.isActiveAndEnabled)) Select(null);

            bool moving = this.Selected != null && this.run.CanMoveSquad(this.Selected);
            foreach (SquadPost post in this.run.SquadPosts)
            {
                if (post != null) post.ShowMarker(moving && post.IsFree && post.Accepts(this.Selected));
            }
            DrawRange();
        }

        private const int RangeSegments = 64;

        private void DrawRange()
        {
            if (this.rangeLine == null) return;
            bool show = this.Selected != null;
            if (this.rangeLine.enabled != show) this.rangeLine.enabled = show;
            if (!show) return;

            if (this.rangeLine.positionCount != RangeSegments)
            {
                this.rangeLine.positionCount = RangeSegments;
                this.rangeLine.loop = true;
            }
            // Each soldier shoots from where he stands; the circle is drawn round the squad's middle.
            Vector2 center = this.Selected.transform.position;
            float range = this.Selected.Definition.Range;
            for (int i = 0; i < RangeSegments; i++)
            {
                float angle = i * Mathf.PI * 2f / RangeSegments;
                this.rangeLine.SetPosition(i, center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * range);
            }
        }

        private Squad SquadAt(Vector2 point)
        {
            Squad best = null;
            float bestDistance = this.pickRadius;
            foreach (Squad squad in this.run.Squads)
            {
                if (squad == null || squad.IsWiped) continue;
                // Soldiers stand on the squad's point and reach up about half a unit.
                float distance = Mathf.Min(
                    Vector2.Distance(point, squad.transform.position),
                    Vector2.Distance(point, (Vector2)squad.transform.position + new Vector2(0f, 0.35f)));
                if (distance <= bestDistance)
                {
                    best = squad;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private SquadPost PostAt(Vector2 point, Squad squad)
        {
            SquadPost best = null;
            float bestDistance = this.pickRadius;
            foreach (SquadPost post in this.run.SquadPosts)
            {
                if (post == null || !post.IsFree || !post.Accepts(squad)) continue;
                float distance = Vector2.Distance(point, post.Position);
                if (distance <= bestDistance)
                {
                    best = post;
                    bestDistance = distance;
                }
            }
            return best;
        }
    }
}
