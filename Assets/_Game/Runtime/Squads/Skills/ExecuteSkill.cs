using UnityEngine;

namespace GuardianOfDawn
{
    // Thợ săn – Hạ sát (GDD 4.6): one big hit on the wax nearest the wall within the squad's range, doing
    // more to wax that heal (HealAura, SelfRegen).
    public class ExecuteSkill : SquadSkill
    {
        // Times one shot of the squad (at its rank).
        [SerializeField, Min(1f)] private float shotMultiplier = 10f;
        [SerializeField, Min(1f)] private float healerMultiplier = 2f;
        [SerializeField, Min(1f)] private float boostedMultiplier = 1.5f;

        private Wax Target => TargetSelector.ClosestToWall(Squad.transform.position, Squad.Definition.Range);

        // The damage the skill would do to `wax`.
        public float DamageTo(Wax wax)
        {
            float damage = Squad.Damage * this.shotMultiplier;
            if (wax != null && (wax.HasTrait<HealAura>() || wax.HasTrait<SelfRegen>())) damage *= this.healerMultiplier;
            if (IsBoosted) damage *= this.boostedMultiplier;
            return damage;
        }

        protected override bool FindTarget() => Target != null;

        protected override bool Activate()
        {
            Wax target = Target;
            if (target == null) return false;
            Vector3 at = target.transform.position;
            PlayBeams(at);
            Vector2 direction = ((Vector2)(at - Squad.transform.position)).normalized;
            target.TakeHit(new Hit(DamageTo(target), Squad.Definition.DamageType, direction));
            if (target.State == WaxState.Dead) Squad.RegisterKill();
            PlayEffect(at);
            return true;
        }
    }
}
