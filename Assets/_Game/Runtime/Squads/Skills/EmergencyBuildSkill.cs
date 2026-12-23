using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Công binh – Dựng khẩn cấp (GDD 4.6), free, on one structure anywhere on the map:
    //   rank 1  puts a ruin up again, at level 1;
    //   rank 2  puts a ruin up again or mends a hurt one, and raises it to level 2 (one already there or higher
    //           is only mended);
    //   rank 3  the same, and it does 20% more damage until it is destroyed.
    // The ruin nearest the squad comes first, then the nearest hurt one. The structure is done when it lands in
    // its place (EmergencyRaise), about a second after the skill is used.
    public class EmergencyBuildSkill : SquadSkill
    {
        // Levels above the first that ranks 2 and 3 raise it to.
        [SerializeField, Min(0)] private int raisedTier = 1;
        [SerializeField, Min(1f)] private float power = 1.2f;
        [SerializeField] private string raisedNoTargetHint = "CHƯA CÓ THÁP HỎNG";

        public override string GuideText =>
            "Dùng khi một tháp quan trọng vừa sập giữa ngày. Không tốn tài nguyên. Ưu tiên tháp đã vỡ gần đội nhất.";
        public override string GuideTitle(SquadDefinition definition, int rank) =>
            rank >= 3 ? $"Level {this.raisedTier + 1}, thêm {(this.power - 1f) * 100f:0}% sát thương" : rank == 2 ? $"Dựng hoặc sửa, lên level {this.raisedTier + 1}" : "Dựng lại tháp vỡ";
        public override string GuideLine(SquadDefinition definition, int rank) =>
            rank >= 3 ? "Tăng tới khi tháp bị phá. Tháp đang được tăng có viền vàng."
            : rank == 2 ? $"Tháp đã từ level {this.raisedTier + 1} trở lên thì chỉ sửa đầy máu." : "Tháp đứng dậy ở level 1, đầy máu.";

        protected override string NoTargetHint => Squad.Rank >= 2 ? this.raisedNoTargetHint : base.NoTargetHint;

        private Structure Target
        {
            get
            {
                Structure best = null;
                bool bestRuin = false;
                float bestDistance = float.MaxValue;
                foreach (Structure structure in Standing())
                {
                    // Also one a soldier has begun to put back up: the skill finishes it at once.
                    bool ruin = structure.State == StructureState.Rubble || structure.IsRebuilding;
                    if (!ruin && (Squad.Rank < 2 || !IsHurt(structure)) || EmergencyRaise.IsRaising(structure)) continue;
                    float distance = Vector2.Distance(structure.transform.position, Squad.transform.position);
                    if (bestRuin && !ruin || bestRuin == ruin && distance >= bestDistance) continue;
                    best = structure;
                    bestRuin = ruin;
                    bestDistance = distance;
                }
                return best;
            }
        }

        private static bool IsHurt(Structure structure) => !structure.IsBuilding
            && (structure.IsCracked || structure.State == StructureState.Overheated || StructureHealth.ShareOf(structure) < 1f);

        private IEnumerable<Structure> Standing()
        {
            if (Squad.Run != null)
            {
                foreach (BuildPlot plot in Squad.Run.Plots)
                {
                    if (plot != null && plot.Occupant != null) yield return plot.Occupant;
                }
                yield break;
            }
            foreach (Structure structure in FindObjectsByType<Structure>()) yield return structure;
        }

        protected override bool FindTarget() => Target != null;

        protected override bool Activate()
        {
            Structure target = Target;
            if (target == null) return false;
            EmergencyRaise.Begin(target, Squad, Squad.Rank >= 2 ? this.raisedTier : 0, IsBoosted ? this.power : 1f);
            return true;
        }

        // What the skill does once the structure lands: whole, at least at `tier`, stronger by `power`.
        public static void Finish(Structure target, int tier, float power)
        {
            if (target.State == StructureState.Overheated) target.CoolDown();
            target.Rebuild();
            // A soldier may have begun on it meanwhile.
            target.FinishConstruction();
            target.MendCracks();
            while (target.Tier < tier && target.Upgrade()) { }
            StructureHealth health = StructureHealth.Of(target);
            health.Heal(health.MaxHp);
            // Nothing to strengthen on one that does no damage.
            if (power <= 1f || target.Damage <= 0f) return;
            target.Empower(power);
            TowerPower.Show(target);
        }
    }
}
