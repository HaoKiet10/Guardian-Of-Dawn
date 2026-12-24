using UnityEngine;

namespace GuardianOfDawn
{
    // Sáp gương: salt-crystal skin reflects part of every single-target bullet.
    // Fire, electricity, explosions and piercing rounds are not reflected.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Wax Traits/Mirror")]
    public class Mirror : WaxTrait
    {
        [SerializeField, Range(0f, 1f)] private float reflectedShare = 0.5f;

        public override WaxTraitInstance CreateInstance(Wax wax) => new Instance(this, wax);

        private class Instance : WaxTraitInstance
        {
            private readonly Mirror trait;
            private float nextFlash;

            public Instance(Mirror trait, Wax wax) : base(wax)
            {
                this.trait = trait;
            }

            // A boss's skin glints now and then even when nothing bounces off it.
            public override void OnUpdate(float deltaTime)
            {
                if (!this.wax.Definition.IsBoss || Time.time < this.nextFlash + 2f || this.wax.IsUsingSkill) return;
                this.nextFlash = Time.time + 4f;
                this.wax.ShowPassive(WaxSkill.MirrorSkin, 0.6f);
            }

            public override Hit ModifyHit(Hit hit)
            {
                if (hit.damageType != DamageType.Bullet) return hit;
                // The Living Prism's core is open while it focuses light: bullets go through (GDD 5.3, "Mở lõi").
                if (this.wax.IsChannelingLight) return hit;

                if (Time.time >= this.nextFlash)
                {
                    this.nextFlash = Time.time + (this.wax.Definition.IsBoss ? 4f : 0.6f);
                    this.wax.ShowPassive(WaxSkill.MirrorSkin, 0.6f);
                    // The shot glancing off the way it came.
                    Vector2 body = (Vector2)this.wax.transform.position + Vector2.up * 0.4f;
                    FxBeam.Spawn(body, body - hit.direction * 0.9f, 0.12f, new Color(0.7f, 0.95f, 1f, 0.6f), Color.white, 0.2f, SortOrder.Tracer + 3);
                }

                return hit.WithAmount(hit.amount * (1f - this.trait.reflectedShare));
            }
        }
    }
}
