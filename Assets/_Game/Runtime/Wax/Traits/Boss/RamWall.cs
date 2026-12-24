using UnityEngine;

namespace GuardianOfDawn
{
    // Trùm 2 – Hổ Sáp Đầu Đàn, "Húc tường" (GDD 5.3): its first blow on the wall is a huge one, after lowering its
    // head. Lính trấn thủ's Giữ vững at the right moment takes it.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Wax Traits/Boss/Ram Wall")]
    public class RamWall : WaxTrait
    {
        [SerializeField, Min(0.1f)] private float windUp = 1.5f;
        [SerializeField, Min(0f)] private float damage = 40f;

        public override WaxTraitInstance CreateInstance(Wax wax) => new Instance(this, wax);

        private class Instance : WaxTraitInstance
        {
            private readonly RamWall trait;
            private float windUpLeft = -1f;
            private bool done;

            public Instance(RamWall trait, Wax wax) : base(wax)
            {
                this.trait = trait;
            }

            public override float HpFloor => this.done ? 0f : 0.1f;

            public override void OnUpdate(float deltaTime)
            {
                if (this.done || this.wax.State != WaxState.AttackingTheWall) return;
                if (this.windUpLeft < 0f)
                {
                    this.windUpLeft = this.trait.windUp;
                    this.wax.ShowSkill(WaxSkill.Headbutt, this.trait.windUp, 0.4f);
                }
                this.windUpLeft -= deltaTime;
                if (this.windUpLeft > 0f) return;
                this.done = true;
                if (this.wax.Path.Wall != null && !this.wax.Path.Wall.IsDestroyed) this.wax.Path.Wall.TakeDamage(this.trait.damage);
                BossFx.Burst((Vector2)this.wax.transform.position + this.wax.WallDirection * 0.8f, new Color(1f, 0.9f, 0.6f, 1f), 2.4f);
            }
        }
    }
}
