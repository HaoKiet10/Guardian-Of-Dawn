using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GuardianOfDawn
{
    // Trùm 4 – Lăng Kính Sống, "Hội tụ đa điểm" (GDD 5.3): once, when HP drops past the threshold, it stops,
    // marks several structures and after a charge strikes each like a storm bolt.
    // Targets (design/quick-specs/map-4-open-decisions-2026-11-29.md, Q5): the whole map; active structures with
    // the highest tier first, ties broken by distance to the boss, then build order; overheated ones only to fill
    // up. Freezing the boss during the charge cancels every beam, and the skill does not come back.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Wax Traits/Boss/Multi Focus")]
    public class MultiFocus : WaxTrait
    {
        [SerializeField, Range(0.01f, 1f)] private float hpThreshold = 0.5f;
        [SerializeField, Min(1)] private int targetCount = 3;
        [SerializeField, Min(0.1f)] private float chargeTime = 5f;

        public float HpThreshold => this.hpThreshold;
        public int TargetCount => this.targetCount;
        public float ChargeTime => this.chargeTime;

        public override WaxTraitInstance CreateInstance(Wax wax) => new Instance(this, wax);

        /// <summary>The structures the beams go to, in the order of the quick spec's Q5 rule.</summary>
        public static List<Structure> SelectTargets(IEnumerable<Structure> structures, Vector2 bossPosition, int count)
        {
            List<Structure> all = structures.Where(s => s != null && s.State != StructureState.Rubble).ToList();
            IEnumerable<Structure> Ranked(StructureState state) => all
                .Where(s => s.State == state)
                .OrderByDescending(s => s.Tier)
                .ThenBy(s => Vector2.Distance(bossPosition, s.transform.position));

            return Ranked(StructureState.Active).Concat(Ranked(StructureState.Overheated)).Take(count).ToList();
        }

        private class Instance : WaxTraitInstance
        {
            private readonly MultiFocus trait;
            private readonly List<Structure> targets = new List<Structure>();
            private readonly List<TargetMarker> markers = new List<TargetMarker>();
            private readonly List<FocusBeam> beams = new List<FocusBeam>();
            private bool used;
            private bool charging;
            private float charge;

            public Instance(MultiFocus trait, Wax wax) : base(wax)
            {
                this.trait = trait;
            }

            public override float HpFloor => this.charging ? this.trait.hpThreshold * 0.5f : this.used ? 0f : this.trait.hpThreshold * 0.97f;

            public override void OnHpChanged(float oldHp, float newHp)
            {
                if (this.used || this.wax.MaxHp <= 0f) return;

                float threshold = this.trait.hpThreshold * this.wax.MaxHp;
                if (oldHp > threshold && newHp <= threshold && newHp > 0f) Begin();
            }

            public override void OnUpdate(float deltaTime)
            {
                if (!this.charging) return;

                if (this.wax.HasEffect<Frozen>())
                {
                    End();
                    return;
                }

                this.wax.HoldPosition(0.1f);
                this.charge += deltaTime;
                if (this.charge < this.trait.chargeTime) return;

                foreach (Structure target in this.targets)
                {
                    if (target != null) LightStrike.Hit(target, (Vector2)this.wax.transform.position + Vector2.up * 0.6f);
                }
                End();
            }

            public override void OnDeath()
            {
                End();
            }

            public override void OnRemoved() => End();

            private void Begin()
            {
                this.used = true;
                this.targets.Clear();
                this.targets.AddRange(SelectTargets(StructureRegistry.Structures, this.wax.transform.position, this.trait.targetCount));
                if (this.targets.Count == 0) return;

                foreach (Structure target in this.targets)
                {
                    this.markers.Add(TargetMarker.Show(target.transform, new Color(1f, 0.35f, 0.9f), this.trait.chargeTime));
                    this.beams.Add(FocusBeam.Show(this.wax.transform, target.transform, this.trait.chargeTime, new Color(1f, 0.4f, 0.95f)));
                }
                this.charging = true;
                this.charge = 0f;
                this.wax.SetChannelingLight(this, true);
                this.wax.ShowSkill(WaxSkill.MultiFocus, 0f, this.trait.chargeTime);
            }

            private void End()
            {
                if (this.charging && this.wax.Skill == WaxSkill.MultiFocus) this.wax.StopSkill();
                foreach (TargetMarker marker in this.markers) TargetMarker.Hide(marker);
                this.markers.Clear();
                foreach (FocusBeam beam in this.beams) FocusBeam.Hide(beam);
                this.beams.Clear();
                this.targets.Clear();
                this.charging = false;
                this.wax.SetChannelingLight(this, false);
            }
        }
    }
}
