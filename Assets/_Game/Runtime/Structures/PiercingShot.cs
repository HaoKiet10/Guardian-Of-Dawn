using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Sniper nest (it replaced the piercing cannon and kept this action). Tiers 0 and 1: one gunner's aimed
    // shot that hits only its target. Tier 2: the blue and red gunners' rounds fly in a straight line to the
    // end of the range through every wax in their way. Damage is a share of each wax's max HP (plus the
    // definition's flat Damage), so it is strong against big wax and bosses and wasted on tiny swarms.
    public class PiercingShot : StructureAction
    {
        [SerializeField, Range(0f, 1f)] private float percentOfMaxHp = 0.25f;
        // How close to the line a wax must be to get hit.
        [SerializeField, Min(0.05f)] private float beamWidth = 0.35f;

        private readonly List<Wax> hits = new List<Wax>();
        private readonly List<Vector2> hitPoints = new List<Vector2>();

        // The first tier whose rounds go through every wax on the line.
        [SerializeField, Min(0)] private int piercingFromTier = 2;

        // Raised once per shot after its damage: the line it flew along (tower to the target, or to the end of
        // the range for a piercing round) and the feet of every wax it hit, nearest first.
        public event System.Action<PiercingShot, Vector2, Vector2, IReadOnlyList<Vector2>> Fired;

        public override void Act(Structure structure, Wax target)
        {
            Vector2 start = structure.transform.position;
            Vector2 direction = ((Vector2)target.transform.position - start).normalized;
            bool piercing = structure.Tier >= this.piercingFromTier;
            Vector2 end = piercing ? start + direction * structure.Range : (Vector2)target.transform.position;

            // Collect first, damage after: a dying wax can spawn new ones, which changes WaxRegistry.
            this.hits.Clear();
            if (!piercing) this.hits.Add(target);
            else
            {
                foreach (Wax wax in WaxRegistry.Waxes)
                {
                    if (wax.State == WaxState.Dead) continue;
                    if (DistanceToSegment(wax.transform.position, start, end) <= this.beamWidth) this.hits.Add(wax);
                }
            }

            this.hits.Sort((a, b) => Vector2.Distance(start, a.transform.position).CompareTo(Vector2.Distance(start, b.transform.position)));
            this.hitPoints.Clear();
            foreach (Wax wax in this.hits) this.hitPoints.Add(wax.transform.position);
            foreach (Wax wax in this.hits)
            {
                float damage = structure.Damage + this.percentOfMaxHp * wax.MaxHp;
                wax.TakeHit(new Hit(damage, structure.Definition.DamageType, direction));
            }

            Fired?.Invoke(this, start, end, this.hitPoints);
        }

        private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(point, a + ab * t);
        }
    }
}
