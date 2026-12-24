using UnityEngine;

namespace GuardianOfDawn
{
    // Bậc 4 – Dị Thể Sáp thấu kính (GDD 4.4, proposal): its watery body focuses sunlight. When it reaches a standing
    // structure it stops and channels; after enough seconds next to the same structure, that structure is
    // hit as if by a storm (LightStrike: a sun rod in range takes it, reflective plating overheats it).
    // Freezing it (cryo tower) interrupts the channel and resets it. The target is marked while it charges.
    // The Living Prism uses the same trait with a longer reach and a cooldown between beams.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Wax Traits/Convergence")]
    public class Convergence : WaxTrait
    {
        [SerializeField, Min(0.1f)] private float channelTime = 5f;
        [SerializeField, Min(0.1f)] private float reach = 1.2f;
        // Seconds after a strike before it can channel again (0 = at once). GDD 5.3: the prism focuses every ~20 s.
        [SerializeField, Min(0f)] private float cooldown = 0f;

        public override WaxTraitInstance CreateInstance(Wax wax) => new Instance(this, wax);

        private class Instance : WaxTraitInstance
        {
            private readonly Convergence trait;
            private Structure channelTarget;
            private TargetMarker marker;
            private FocusBeam beam;
            private float progress;
            private float cooldownLeft;
            private bool struck;

            public Instance(Convergence trait, Wax wax) : base(wax)
            {
                this.trait = trait;
            }

            public override float HpFloor => this.wax.State == WaxState.Walking && !this.struck ? 0.2f : 0f;

            public override void OnUpdate(float deltaTime)
            {
                if (this.cooldownLeft > 0f)
                {
                    this.cooldownLeft -= deltaTime;
                    return;
                }
                if (this.wax.HasEffect<Frozen>() || this.wax.State != WaxState.Walking)
                {
                    Reset();
                    return;
                }

                // Told to move on (Wax.BreaksFree): one beam, or one try cut short, is enough. Otherwise it would stand
                // there for every rebuilt tower, or for ever beside a cryo tower.
                Structure nearest = this.struck && this.wax.BreaksFree ? null : NearestActiveStructure();
                if (nearest == null)
                {
                    Reset();
                    return;
                }
                if (nearest != this.channelTarget)
                {
                    Reset();
                    if (this.struck && this.wax.BreaksFree) return;
                    this.channelTarget = nearest;
                    this.marker = TargetMarker.Show(nearest.transform, new Color(1f, 0.95f, 0.5f), this.trait.channelTime);
                    this.beam = FocusBeam.Show(this.wax.transform, nearest.transform, this.trait.channelTime, new Color(1f, 0.92f, 0.45f));
                    this.wax.SetChannelingLight(this, true);
                    this.wax.ShowSkill(WaxSkill.Focus, 0f, this.trait.channelTime);
                }

                this.wax.HoldPosition(0.1f);
                this.progress += deltaTime;

                if (this.progress >= this.trait.channelTime)
                {
                    LightStrike.Hit(this.channelTarget, (Vector2)this.wax.transform.position + Vector2.up * 0.35f);
                    this.struck = true;
                    Reset();
                    this.cooldownLeft = this.trait.cooldown;
                }
            }

            public override void OnDeath()
            {
                Reset();
            }

            public override void OnRemoved() => Reset();

            private Structure NearestActiveStructure()
            {
                Structure nearest = null;
                float nearestDistance = this.trait.reach;
                Vector2 position = this.wax.transform.position;

                foreach (Structure structure in StructureRegistry.Structures)
                {
                    if (!structure.IsActive) continue;
                    float distance = Vector2.Distance(position, structure.transform.position);
                    if (distance <= nearestDistance)
                    {
                        nearest = structure;
                        nearestDistance = distance;
                    }
                }
                return nearest;
            }

            private void Reset()
            {
                if (this.channelTarget != null && this.wax.BreaksFree) this.struck = true;
                TargetMarker.Hide(this.marker);
                this.marker = null;
                if (this.channelTarget != null && this.wax.Skill == WaxSkill.Focus) this.wax.StopSkill();
                FocusBeam.Hide(this.beam);
                this.beam = null;
                this.channelTarget = null;
                this.progress = 0f;
                this.wax.SetChannelingLight(this, false);
            }
        }
    }
}
