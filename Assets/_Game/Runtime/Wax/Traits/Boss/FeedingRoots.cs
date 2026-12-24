using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Trùm 3 – Cây Sáp Mẹ, "Rễ nuôi" (GDD 5.3): the wax around it heal slowly while it walks. Fire and solvent
    // stop the healing. A green ring on the ground shows how far it reaches.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Wax Traits/Boss/Feeding Roots")]
    public class FeedingRoots : WaxTrait
    {
        [SerializeField, Min(0.1f)] private float radius = 2.2f;
        [SerializeField, Min(0f)] private float healPerSecond = 4f;

        public override WaxTraitInstance CreateInstance(Wax wax) => new Instance(this, wax);

        private class Instance : WaxTraitInstance
        {
            private const float RingEvery = 1.4f;
            private const float PoseEvery = 7f;

            private readonly FeedingRoots trait;
            private readonly List<Wax> nearby = new List<Wax>();
            private float ring;
            private float pose = 2f;

            public Instance(FeedingRoots trait, Wax wax) : base(wax)
            {
                this.trait = trait;
            }

            public override void OnUpdate(float deltaTime)
            {
                TargetSelector.InRange(this.wax.transform.position, this.trait.radius, this.nearby);
                foreach (Wax other in this.nearby)
                {
                    if (other != this.wax) other.Heal(this.trait.healPerSecond * deltaTime);
                }
                this.ring -= deltaTime;
                if (this.ring <= 0f)
                {
                    this.ring = RingEvery;
                    BossFx.Pulse(this.wax.transform.position, new Color(0.35f, 1f, 0.45f, 0.8f), this.trait.radius);
                }
                this.pose -= deltaTime;
                if (this.pose > 0f) return;
                this.pose = PoseEvery;
                this.wax.ShowPassive(WaxSkill.Roots, 2f);
            }
        }
    }
}
