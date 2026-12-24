using UnityEngine;

namespace GuardianOfDawn
{
    // Trùm 4 – Lăng Kính Sống, "Mở lõi" (GDD 5.3): while it focuses light its core glows and it takes extra damage
    // (x2), so the player defends first and then pours damage in. The Mirror trait lets bullets through meanwhile.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Wax Traits/Boss/Open Core")]
    public class OpenCore : WaxTrait
    {
        [SerializeField, Min(1f)] private float damageMultiplier = 2f;

        public override WaxTraitInstance CreateInstance(Wax wax) => new Instance(this, wax);

        private class Instance : WaxTraitInstance
        {
            private readonly OpenCore trait;
            private bool open;

            public Instance(OpenCore trait, Wax wax) : base(wax)
            {
                this.trait = trait;
            }

            public override void OnUpdate(float deltaTime)
            {
                if (this.open == this.wax.IsChannelingLight) return;
                this.open = !this.open;
                if (this.open) this.wax.ShowPassive(WaxSkill.OpenCore, 1.5f);
            }

            public override Hit ModifyHit(Hit hit)
            {
                return this.wax.IsChannelingLight ? hit.WithAmount(hit.amount * this.trait.damageMultiplier) : hit;
            }
        }
    }
}
