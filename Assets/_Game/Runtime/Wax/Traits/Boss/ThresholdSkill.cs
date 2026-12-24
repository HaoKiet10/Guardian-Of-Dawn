using UnityEngine;

namespace GuardianOfDawn
{
    // A boss skill used once each time the health falls past a mark (GDD 5.3): it winds up, so the player is
    // warned, then happens. Killing the boss during the wind-up stops it.
    public abstract class ThresholdSkill : WaxTrait
    {
        [SerializeField] private WaxSkill skill;
        // Shares of the full health, highest first.
        [SerializeField] private float[] thresholds = { 0.66f, 0.33f };
        [SerializeField, Min(0f)] private float windUp = 3f;
        [SerializeField] private bool standStill = true;

        public float[] Thresholds => this.thresholds;

        public override WaxTraitInstance CreateInstance(Wax wax) => new Instance(this, wax);

        protected abstract void Use(Wax wax);

        private class Instance : WaxTraitInstance
        {
            private readonly ThresholdSkill trait;
            private int used;
            // Marks passed but not used yet: one big hit can pass two.
            private int waiting;
            private bool windingUp;
            private float windUpLeft;

            public Instance(ThresholdSkill trait, Wax wax) : base(wax)
            {
                this.trait = trait;
            }

            public override float HpFloor
            {
                get
                {
                    float[] marks = this.trait.thresholds;
                    if (this.waiting > 0) return marks[this.used] * 0.85f;
                    return this.used < marks.Length ? marks[this.used] * 0.97f : 0f;
                }
            }

            public override void OnHpChanged(float oldHp, float newHp)
            {
                float[] marks = this.trait.thresholds;
                while (newHp > 0f && this.used + this.waiting < marks.Length && newHp <= marks[this.used + this.waiting] * this.wax.MaxHp) this.waiting++;
            }

            public override void OnUpdate(float deltaTime)
            {
                if (this.waiting == 0) return;
                if (!this.windingUp)
                {
                    this.windingUp = true;
                    this.windUpLeft = this.trait.windUp;
                    this.wax.ShowSkill(this.trait.skill, this.trait.windUp, 0.6f);
                }
                if (this.trait.standStill) this.wax.HoldPosition(0.1f);
                this.windUpLeft -= deltaTime;
                if (this.windUpLeft > 0f) return;
                this.windingUp = false;
                this.waiting--;
                this.used++;
                this.trait.Use(this.wax);
            }
        }
    }
}
