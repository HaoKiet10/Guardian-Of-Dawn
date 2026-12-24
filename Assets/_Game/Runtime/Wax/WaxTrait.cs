using UnityEngine;

namespace GuardianOfDawn
{
    // A special ability of a wax type (front shell, healing aura, split on death...).
    // The trait asset holds the tuning numbers and is shared by every wax of that type,
    // so it creates one WaxTraitInstance per wax to hold that wax's own timers.
    public abstract class WaxTrait : ScriptableObject
    {
        public abstract WaxTraitInstance CreateInstance(Wax wax);
    }

    public abstract class WaxTraitInstance
    {
        protected readonly Wax wax;

        protected WaxTraitInstance(Wax wax)
        {
            this.wax = wax;
        }

        // Runs on every hit before HP goes down. Return the hit unchanged, reduced, or with amount 0.
        public virtual Hit ModifyHit(Hit hit) => hit;

        public virtual void OnUpdate(float deltaTime) { }

        // Runs after a hit changed HP (bosses use it for skills at HP thresholds).
        public virtual void OnHpChanged(float oldHp, float newHp) { }

        // Runs once when the wax dies, before it is removed from the scene.
        public virtual void OnDeath() { }

        // Runs instead of OnDeath when the wax is taken off the map without dying (demo mode skipping a day):
        // clean up what the trait put on the map, nothing more.
        public virtual void OnRemoved() { }

        // A blow that breaks off what the wax is doing (Thợ săn's Hạ sát).
        public virtual void OnInterrupted() { }

        // For Wax.ShowsEverySkill: the share of the full health the wax is kept at until this skill has been seen.
        public virtual float HpFloor => 0f;
    }
}
