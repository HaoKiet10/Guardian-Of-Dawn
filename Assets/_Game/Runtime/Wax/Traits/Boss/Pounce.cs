using UnityEngine;

namespace GuardianOfDawn
{
    // Trùm 2 – Hổ Sáp Đầu Đàn, "Vồ" (GDD 5.3): every so often it crouches, a red mark shows where it will land, and
    // it leaps that far down the road past the towers. Thợ săn's Hạ sát while it crouches cancels the leap;
    // anything that slows it draws the crouch out.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Wax Traits/Boss/Pounce")]
    public class Pounce : WaxTrait
    {
        [SerializeField, Min(0f)] private float firstAfter = 3f;
        [SerializeField, Min(0.1f)] private float interval = 15f;
        [SerializeField, Min(0.1f)] private float crouchSeconds = 2f;
        [SerializeField, Min(0.1f)] private float distance = 5f;
        [SerializeField, Min(0.1f)] private float leapSeconds = 0.6f;
        [SerializeField] private Sprite[] landingMark = new Sprite[0];

        public override WaxTraitInstance CreateInstance(Wax wax) => new Instance(this, wax);

        private class Instance : WaxTraitInstance
        {
            // Too close to the wall to be worth a leap.
            private const float ShortestLeap = 1.5f;

            private readonly Pounce trait;
            private float cooldown;
            private float crouchLeft;
            private bool leaping;
            private bool done;
            private FxParticle mark;

            public Instance(Pounce trait, Wax wax) : base(wax)
            {
                this.trait = trait;
                this.cooldown = trait.firstAfter;
            }

            public override float HpFloor => this.wax.State == WaxState.Walking && !this.done ? 0.15f : 0f;

            public override void OnUpdate(float deltaTime)
            {
                if (this.leaping)
                {
                    if (this.wax.IsLeaping) return;
                    this.leaping = false;
                    this.done = true;
                    HideMark();
                    BossFx.Burst(this.wax.transform.position, new Color(1f, 0.85f, 0.55f, 0.9f), 1.8f);
                    return;
                }
                if (this.wax.State != WaxState.Walking)
                {
                    Cancel();
                    return;
                }
                if (this.crouchLeft > 0f)
                {
                    this.wax.HoldPosition(0.1f);
                    this.crouchLeft -= deltaTime * Mathf.Clamp(this.wax.SpeedMultiplier, 0.25f, 1f);
                    if (this.crouchLeft > 0f) return;
                    this.leaping = true;
                    this.wax.ShowSkill(WaxSkill.Pounce, this.trait.leapSeconds, 0.2f);
                    this.wax.Leap(this.trait.distance, this.trait.leapSeconds);
                    return;
                }
                this.cooldown -= deltaTime;
                if (this.cooldown > 0f || this.wax.IsUsingSkill) return;
                this.cooldown = this.trait.interval;
                if (this.wax.DistanceLeft < ShortestLeap)
                {
                    this.done = true;
                    return;
                }
                this.crouchLeft = this.trait.crouchSeconds;
                this.wax.ShowSkill(WaxSkill.Crouch, 0f, this.trait.crouchSeconds * 1.5f);
                if (this.trait.landingMark.Length == 0) return;
                this.mark = FxParticle.Spawn(new FxParticle.Spec
                {
                    frames = this.trait.landingMark, fps = 6f, position = this.wax.PointAlong(this.trait.distance, out _, out _),
                    lifetime = 30f, startScale = 1.8f, endScale = 1.8f, color = Color.white, fadeOutFrom = 0.99f, order = SortOrder.Tracer - 1,
                });
            }

            public override void OnInterrupted() => Cancel();
            public override void OnDeath() => HideMark();
            public override void OnRemoved() => HideMark();

            private void Cancel()
            {
                if (this.crouchLeft <= 0f) return;
                this.crouchLeft = 0f;
                this.done = true;
                this.wax.StopSkill();
                HideMark();
            }

            private void HideMark()
            {
                if (this.mark != null) Object.Destroy(this.mark.gameObject);
                this.mark = null;
            }
        }
    }
}
