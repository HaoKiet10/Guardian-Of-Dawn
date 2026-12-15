using UnityEngine;

namespace GuardianOfDawn
{
    // Công binh – Dựng khẩn cấp (GDD 4.6): rebuilds the ruined structure nearest the squad at once, for
    // free, at tier 0 (rank 3: tier 1). Nothing to do while no structure lies in ruins.
    public class EmergencyBuildSkill : SquadSkill
    {
        [SerializeField, Min(0)] private int boostedTiers = 1;

        private Structure Target
        {
            get
            {
                Structure best = null;
                float bestDistance = float.MaxValue;
                foreach (Structure structure in Ruins())
                {
                    float distance = Vector2.Distance(structure.transform.position, Squad.transform.position);
                    if (distance < bestDistance)
                    {
                        best = structure;
                        bestDistance = distance;
                    }
                }
                return best;
            }
        }

        private System.Collections.Generic.IEnumerable<Structure> Ruins()
        {
            if (Squad.Run != null)
            {
                foreach (BuildPlot plot in Squad.Run.Plots)
                {
                    if (plot != null && plot.Occupant != null && plot.Occupant.State == StructureState.Rubble) yield return plot.Occupant;
                }
                yield break;
            }
            foreach (Structure structure in FindObjectsByType<Structure>())
            {
                if (structure.State == StructureState.Rubble) yield return structure;
            }
        }

        protected override bool FindTarget() => Target != null;

        protected override bool Activate()
        {
            Structure target = Target;
            if (target == null) return false;
            target.Rebuild();
            if (IsBoosted)
            {
                for (int i = 0; i < this.boostedTiers && target.CanUpgrade; i++) target.Upgrade();
            }
            PlayBeams(target.transform.position);
            PlayEffect(target.transform.position);
            return true;
        }
    }
}
