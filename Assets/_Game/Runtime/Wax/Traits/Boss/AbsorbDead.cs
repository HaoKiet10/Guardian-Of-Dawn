using UnityEngine;

namespace GuardianOfDawn
{
    // Trùm 5 – Khối Sáp Vạn Người, "Hấp thụ" (GDD 5.3): wax that die near it are drawn in and heal it. Fire and
    // solvent on the boss stop the healing; killing the small ones away from it gives it nothing.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Wax Traits/Boss/Absorb Dead")]
    public class AbsorbDead : WaxTrait
    {
        [SerializeField, Min(0.1f)] private float radius = 3f;
        // Of the dead wax's full health.
        [SerializeField, Range(0f, 1f)] private float healShare = 0.25f;

        public override WaxTraitInstance CreateInstance(Wax wax) => new Instance(this, wax);

        private class Instance : WaxTraitInstance
        {
            private const float PoseEvery = 6f;

            private readonly AbsorbDead trait;
            private float pose;

            public Instance(AbsorbDead trait, Wax wax) : base(wax)
            {
                this.trait = trait;
                WaxRegistry.Died += OnOtherDied;
            }

            public override void OnUpdate(float deltaTime) => this.pose -= deltaTime;

            public override void OnDeath() => WaxRegistry.Died -= OnOtherDied;
            public override void OnRemoved() => WaxRegistry.Died -= OnOtherDied;

            private void OnOtherDied(Wax dead)
            {
                // Its scene was unloaded with the boss still alive.
                if (this.wax == null)
                {
                    WaxRegistry.Died -= OnOtherDied;
                    return;
                }
                if (dead == this.wax || dead.Definition.IsBoss) return;
                Vector2 from = dead.transform.position, to = this.wax.transform.position;
                if (Vector2.Distance(from, to) > this.trait.radius) return;
                if (!this.wax.Heal(dead.MaxHp * this.trait.healShare)) return;
                BossFx.Drawn(from, to + Vector2.up * 0.4f, new Color(0.8f, 0.5f, 1f, 0.95f));
                if (this.pose > 0f) return;
                this.pose = PoseEvery;
                this.wax.ShowPassive(WaxSkill.Absorb, 1.5f);
            }
        }
    }
}
