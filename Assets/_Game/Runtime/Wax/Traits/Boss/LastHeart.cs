using UnityEngine;

namespace GuardianOfDawn
{
    // Trùm 5 – Khối Sáp Vạn Người, "Trái tim cuối cùng" (GDD 5.3): almost dead, its hide turns to stone and only the
    // squads can hurt the open heart. It hurries to the wall and drains it. The stone does not last for ever,
    // and falls off sooner when the player has no squad (the GDD's open question).
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Wax Traits/Boss/Last Heart")]
    public class LastHeart : WaxTrait
    {
        [SerializeField, Range(0.01f, 1f)] private float hpThreshold = 0.1f;
        [SerializeField, Min(0f)] private float windUp = 3f;
        [SerializeField, Min(1f)] private float speedMultiplier = 1.8f;
        [SerializeField, Min(0f)] private float extraWallDamagePerSecond = 16f;
        [SerializeField, Min(1f)] private float stoneSeconds = 30f;
        [SerializeField, Min(1f)] private float stoneSecondsWithoutSquads = 20f;

        public override WaxTraitInstance CreateInstance(Wax wax) => new Instance(this, wax);

        private class Instance : WaxTraitInstance
        {
            private readonly LastHeart trait;
            private bool started;
            private bool open;
            private float clock;

            public Instance(LastHeart trait, Wax wax) : base(wax)
            {
                this.trait = trait;
            }

            private bool IsStone => this.started && this.clock < this.trait.windUp + (SoldierRegistry.Soldiers.Count > 0 ? this.trait.stoneSeconds : this.trait.stoneSecondsWithoutSquads);

            public override float HpFloor => this.open ? 0f : this.trait.hpThreshold * 0.8f;

            public override Hit ModifyHit(Hit hit) => this.IsStone && !hit.bySquad ? hit.WithAmount(0f) : hit;

            public override void OnHpChanged(float oldHp, float newHp)
            {
                if (this.started || newHp <= 0f || newHp > this.trait.hpThreshold * this.wax.MaxHp) return;
                this.started = true;
                this.wax.ShowSkill(WaxSkill.LastHeart, 0f, this.trait.windUp);
                // The heart does not grow back.
                this.wax.AddEffect(new HealBlocked(10000f));
            }

            public override void OnUpdate(float deltaTime)
            {
                if (!this.started) return;
                this.clock += deltaTime;
                if (this.clock < this.trait.windUp)
                {
                    this.wax.HoldPosition(0.1f);
                    return;
                }
                if (!this.open)
                {
                    this.open = true;
                    BossFx.Burst(this.wax.transform.position, new Color(1f, 0.8f, 0.25f, 1f), 3f);
                    this.wax.AddEffect(new Hastened(this.trait.speedMultiplier, 10000f));
                    this.wax.ShowSkill(WaxSkill.Charge, 0f, 10000f);
                }
                Wall wall = this.wax.Path.Wall;
                if (this.wax.State == WaxState.AttackingTheWall && wall != null && !wall.IsDestroyed) wall.TakeDamage(this.trait.extraWallDamagePerSecond * deltaTime);
            }
        }
    }
}
