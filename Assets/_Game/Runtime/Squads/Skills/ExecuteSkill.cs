using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Thợ săn – Hạ sát (GDD 4.6): marks many wax at once within the squad's range and shoots them one after
    // another, the ones that heal (HealAura, SelfRegen) first and hardest, then the ones nearest the wall. With
    // fewer wax than shots, the rest go into the healthiest one, so it is still worth using on a boss.
    public class ExecuteSkill : SquadSkill
    {
        // Seconds until the first shot, then between two shots.
        public const float Aiming = 0.45f, Gap = 0.085f;

        // Shots at rank 1, 2 and 3.
        [SerializeField] private int[] shots = { 4, 6, 9 };
        // Times one shot of the squad (at its rank).
        [SerializeField, Min(1f)] private float shotMultiplier = 5f;
        [SerializeField, Min(1f)] private float healerMultiplier = 2f;
        // On top of that at rank 3.
        [SerializeField, Min(1f)] private float boostedMultiplier = 1.15f;

        private readonly List<Wax> found = new List<Wax>();

        public int ShotsAt(int rank) => this.shots[Mathf.Clamp(rank, 1, this.shots.Length) - 1];
        // The damage of one shot of a squad at `rank`, on a wax that does not heal.
        public float ShotDamage(SquadDefinition definition, int rank) => Scaled(definition.DamageAt(rank), rank);

        public override string GuideText =>
            "Dùng khi quái dồn cục trên đường. Mỗi phát một con: quái hồi máu trước, rồi tới con gần tường nhất. Ít quái thì các phát dư dồn vào con nhiều máu nhất, nên vẫn dùng được với trùm.";
        public override string GuideTitle(SquadDefinition definition, int rank) => $"Bắn {ShotsAt(rank)} con";
        public override string GuideLine(SquadDefinition definition, int rank) =>
            $"Mỗi phát {ShotDamage(definition, rank):0} sát thương, quái hồi máu chịu {ShotDamage(definition, rank) * this.healerMultiplier:0}.";

        private float Scaled(float damage, int rank) =>
            damage * this.shotMultiplier * (rank >= SquadDefinition.MaxRank ? this.boostedMultiplier : 1f);

        // The damage one shot would do to `wax`.
        public float DamageTo(Wax wax) => Scaled(Squad.Damage, Squad.Rank) * (Heals(wax) ? this.healerMultiplier : 1f);

        private static bool Heals(Wax wax) => wax != null && (wax.HasTrait<HealAura>() || wax.HasTrait<SelfRegen>());
        private static bool CanBeShot(Wax wax) => wax != null && wax.isActiveAndEnabled && wax.State != WaxState.Dead;

        protected override float PlaySeconds => Aiming + ShotsAt(Squad.Rank) * Gap;

        protected override bool FindTarget() => TargetSelector.ClosestToWall(Squad.transform.position, Squad.Definition.Range) != null;

        // Every wax in range, in the order they are shot.
        private List<Wax> InOrder()
        {
            TargetSelector.InRange(Squad.transform.position, Squad.Definition.Range, this.found);
            this.found.Sort((a, b) => Heals(a) != Heals(b) ? (Heals(a) ? -1 : 1) : b.DistanceTraveled.CompareTo(a.DistanceTraveled));
            return this.found;
        }

        protected override bool Activate()
        {
            int count = ShotsAt(Squad.Rank);
            List<Wax> marks = InOrder().GetRange(0, Mathf.Min(count, this.found.Count));
            if (marks.Count == 0) return false;
            ExecuteVisual visual = ExecuteVisual.Begin(Squad);
            foreach (Wax wax in marks) visual.Mark(wax, Heals(wax));
            StartCoroutine(Burst(marks, count, visual));
            return true;
        }

        private IEnumerator Burst(List<Wax> marks, int count, ExecuteVisual visual)
        {
            int fired = 0;
            float time = 0f;
            var taken = new HashSet<Wax>(marks);
            foreach (Soldier soldier in Squad.Members) soldier.Occupy(Aiming + count * Gap);
            while (fired < count && !Squad.IsWiped)
            {
                yield return null;
                time += Time.deltaTime;
                for (int i = 0; i < Squad.Members.Count; i++)
                {
                    // Each soldier looks at the next mark that is his.
                    int next = fired;
                    while (next % Squad.Members.Count != i) next++;
                    if (next < marks.Count && CanBeShot(marks[next]) && Squad.Members[i].Animator != null)
                        Squad.Members[i].Animator.Aim(marks[next].transform.position - Squad.Members[i].transform.position, false);
                }
                while (fired < count && time >= Aiming + fired * Gap && !Squad.IsWiped)
                {
                    Wax target = fired < marks.Count && CanBeShot(marks[fired]) ? marks[fired] : Spare(taken);
                    if (target != null) Fire(Squad.Members[fired % Squad.Members.Count], target, visual);
                    fired++;
                }
            }
            if (visual != null) visual.ClearSights();
        }

        // Whom a shot without a mark goes to: one nobody is about to shoot, or else the healthiest.
        private Wax Spare(HashSet<Wax> taken)
        {
            Wax healthiest = null;
            foreach (Wax wax in InOrder())
            {
                if (taken.Add(wax)) return wax;
                if (healthiest == null || wax.Hp > healthiest.Hp) healthiest = wax;
            }
            return healthiest;
        }

        private void Fire(Soldier soldier, Wax target, ExecuteVisual visual)
        {
            float damage = DamageTo(target);
            if (visual != null) visual.Shoot(soldier.Muzzle(target.transform.position), target, damage, Heals(target));
            soldier.SkillShot(target, damage);
        }
    }
}
