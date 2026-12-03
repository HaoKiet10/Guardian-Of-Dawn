using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Cryo tower: an aura with no target. Every wax inside its range is slowed, and stays slowed for a while
    // after it walks out (the cold lingers). Each upgrade slows harder and makes the cold last longer.
    // Lens wax (tier 4, Convergence trait) are frozen solid instead, which also interrupts their convergence.
    public class CryoAura : StructureAction
    {
        // Tier 0 slow; each tier above takes slowStepPerTier more off the speed.
        [SerializeField, Range(0f, 1f)] private float slowMultiplier = 0.5f;
        [SerializeField, Range(0f, 0.3f)] private float slowStepPerTier = 0.08f;
        // A little longer than the tower's TBA, so the slow doesn't flicker off between pulses.
        [SerializeField, Min(0.05f)] private float effectDuration = 0.5f;
        // Extra seconds the slow lasts after the last pulse that reached the wax, at tier 0 and per tier above.
        [SerializeField, Min(0f)] private float lingerSeconds = 0.8f;
        [SerializeField, Min(0f)] private float lingerStepPerTier = 0.5f;

        private readonly List<Wax> hits = new List<Wax>();

        public override bool NeedsTarget => false;

        public float SlowAt(int tier) => Mathf.Max(0.1f, this.slowMultiplier - this.slowStepPerTier * Mathf.Max(0, tier));
        public float SlowSecondsAt(int tier) => this.effectDuration + this.lingerSeconds + this.lingerStepPerTier * Mathf.Max(0, tier);

        public override void Act(Structure structure, Wax target)
        {
            TargetSelector.InRange(structure.transform.position, structure.Range, this.hits);

            foreach (Wax wax in this.hits)
            {
                if (wax.HasTrait<Convergence>())
                {
                    wax.AddEffect(new Frozen(this.effectDuration));
                }
                else
                {
                    wax.AddEffect(new Slowed(SlowAt(structure.Tier), SlowSecondsAt(structure.Tier)));
                }
            }
        }
    }
}
