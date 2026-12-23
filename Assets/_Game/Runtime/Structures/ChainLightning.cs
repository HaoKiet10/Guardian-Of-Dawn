using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Chain tesla: a bolt hits the target, then jumps to the nearest wax that hasn't been hit yet,
    // losing some damage on every jump. Great against groups, weak against wax walking alone.
    // Upgrades: from tier 1 the bolt spreads wider (more jumps, longer reach); from tier 2 it also shoves
    // every wax it hits back along its path.
    public class ChainLightning : StructureAction
    {
        [SerializeField, Range(1, 10)] private int maxTargets = 4;
        // How far the bolt can jump from one wax to the next.
        [SerializeField, Min(0.1f)] private float jumpRange = 1.5f;
        // Damage kept on each jump: 0.7 = the next wax takes 70% of what the previous one took.
        [SerializeField, Range(0f, 1f)] private float damageFalloff = 0.7f;
        [SerializeField, Min(0)] private int extraTargetsPerTier = 2;
        [SerializeField, Min(0f)] private float extraJumpPerTier = 0.5f;
        [SerializeField, Min(0)] private int knockbackFromTier = 2;
        [SerializeField, Min(0f)] private float knockbackDistance = 0.25f;

        private readonly List<Wax> alreadyHit = new List<Wax>();

        private readonly List<Vector2> lastChain = new List<Vector2>();

        // Where the last bolt went, in order: the feet of each wax it hit.
        public IReadOnlyList<Vector2> LastChain => this.lastChain;
        // Raised once per bolt, after its damage, with LastChain filled.
        public event System.Action<ChainLightning> Chained;

        public override void Act(Structure structure, Wax target)
        {
            this.alreadyHit.Clear();
            this.lastChain.Clear();
            Vector2 from = structure.transform.position;
            Wax current = target;
            float damage = structure.Damage;
            int tier = structure.Tier;
            int targets = this.maxTargets + this.extraTargetsPerTier * tier;
            float jump = this.jumpRange + this.extraJumpPerTier * tier;
            bool knockback = tier >= this.knockbackFromTier && this.knockbackDistance > 0f;

            for (int i = 0; i < targets && current != null; i++)
            {
                Vector2 to = current.transform.position;
                current.TakeHit(new Hit(damage, structure.Definition.DamageType, (to - from).normalized));
                if (knockback) current.KnockBack(this.knockbackDistance);
                this.alreadyHit.Add(current);
                this.lastChain.Add(to);

                from = to;
                current = NearestNotHit(to, jump);
                damage *= this.damageFalloff;
            }
            Chained?.Invoke(this);
        }

        private Wax NearestNotHit(Vector2 position, float jump)
        {
            Wax nearest = null;
            float nearestDistance = jump;

            foreach (Wax wax in WaxRegistry.Waxes)
            {
                if (wax.State == WaxState.Dead || this.alreadyHit.Contains(wax)) continue;

                float distance = Vector2.Distance(position, wax.transform.position);
                if (distance <= nearestDistance)
                {
                    nearest = wax;
                    nearestDistance = distance;
                }
            }
            return nearest;
        }
    }
}
