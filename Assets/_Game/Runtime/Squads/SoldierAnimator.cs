using System.Collections;
using UnityEngine;

namespace GuardianOfDawn
{
    // Animates a soldier. The drawn frames play through a Unity Animator on the "Body" child, using the
    // squad's controller (built from its poses by Guardian Of Dawn > Art > Build Squad Animations):
    // Idle, Walk, Fire and Skill per facing, and the Death. This script feeds the Animator its
    // parameters (Facing, Moving, Fire, Skill, Die, Phase), mirrors the sprite for W, and adds the
    // motion the frames don't carry: the idle breathing, the skill pop, the hurt tint, the muzzle flash
    // and the death's rest and fade.
    //
    // A squad with no controller shows its still poses instead, with a code recoil and a tip-over death.
    //
    // A squad whose definition has a SoldierLook is drawn from that instead (SoldierAnimator.Look.cs).
    //
    // It moves only the "Body" child (the sprite), never the soldier itself, so targeting and
    // formation positions are untouched. The sprite pivot is at the feet.
    public partial class SoldierAnimator : MonoBehaviour
    {
        // World units per sprite pixel (sprites are 128 px per unit).
        private const float Px = 1f / 128f;

        private static readonly int FacingId = Animator.StringToHash("Facing");
        private static readonly int MovingId = Animator.StringToHash("Moving");
        private static readonly int FireId = Animator.StringToHash("Fire");
        private static readonly int SkillId = Animator.StringToHash("Skill");
        private static readonly int DieId = Animator.StringToHash("Die");
        private static readonly int PhaseId = Animator.StringToHash("Phase");
        private static readonly int WalkTag = Animator.StringToHash("Walk");
        private static readonly int FireTag = Animator.StringToHash("Fire");
        private static readonly int SkillTag = Animator.StringToHash("Skill");

        [Header("Idle")]
        [SerializeField] private float bobHeight = 1.5f * Px;
        [SerializeField] private float bobPeriod = 2f;

        [Header("Fire")]
        // How long a shot keeps the soldier facing its target (the Fire clip is as long).
        [SerializeField] private float fireHold = 0.35f;
        [SerializeField] private float flashTime = 0.06f;
        [SerializeField] private float flashScale = 0.4f;
        [SerializeField] private Color flashColor = new Color(1f, 0.85f, 0.45f);
        // Only without a controller: the still is pushed back.
        [SerializeField] private float recoilDistance = 3f * Px;
        [SerializeField] private float recoilTime = 0.09f;

        [Header("Hurt")]
        [SerializeField] private Color hurtTint = new Color(1f, 0.55f, 0.55f);
        [SerializeField] private float hurtTime = 0.1f;

        [Header("Rank up")]
        [SerializeField] private Color rankUpTint = new Color(1f, 0.86f, 0.4f);
        [SerializeField] private float rankUpTime = 0.5f;

        [Header("Skill")]
        [SerializeField] private float skillPop = 1.12f;
        [SerializeField] private float skillPopTime = 0.18f;

        [Header("Death")]
        // After the Death clip: how long the body lies still, then the fade.
        [SerializeField] private float deathLieTime = 0.4f;
        [SerializeField] private float deathFadeTime = 0.3f;
        // Only without a controller: the still tips over.
        [SerializeField] private float deathTipAngle = 80f;
        [SerializeField] private float deathTipTime = 0.35f;

        private SquadDefinition definition;
        private SpriteRenderer body;
        private SpriteRenderer flash;
        private Animator animator;
        private float deathClipLength;
        private float phase;
        private float fireUntil = -1f;
        private float skillStart = -1f;
        private float skillUntil = -1f;
        private float recoilStart = -1f;
        private Vector2 recoilDirection;
        private float flashUntil = -1f;
        private float hurtUntil = -1f;
        private float rankUpStart = -100f;
        private Vector2 velocity;

        public Facing Facing { get; private set; } = Facing.S;
        public SoldierPose Pose { get; private set; } = SoldierPose.Idle;
        public bool IsDying { get; private set; }
        // True while the Walk state plays.
        public bool Walking { get; private set; }
        // The Animator on the body, or null when the squad has no controller.
        public Animator Animator => this.animator;
        public float DeathDuration => Look != null ? SoldierLook.FallGone : this.animator != null
            ? this.deathClipLength + this.deathLieTime + this.deathFadeTime
            : this.deathTipTime + this.deathFadeTime;

        public void Init(SquadDefinition definition, SpriteRenderer body)
        {
            this.definition = definition;
            this.body = body;
            // Out of step with the rest of the squad, so they don't breathe or walk in unison.
            this.phase = Random.value * 10f;

            if (definition.Animator != null)
            {
                // The Soldier prefab's Body has an Animator; the squad brings the controller.
                this.animator = body.GetComponent<Animator>();
                if (this.animator == null) this.animator = body.gameObject.AddComponent<Animator>();
                this.animator.runtimeAnimatorController = definition.Animator;
                this.animator.SetFloat(PhaseId, Random.value);
                foreach (AnimationClip clip in definition.Animator.animationClips)
                    if (clip != null && clip.name.EndsWith("Death"))
                        this.deathClipLength = Mathf.Max(this.deathClipLength, clip.length);
            }

            if (definition.MuzzleFlash != null)
            {
                var go = new GameObject("Muzzle Flash");
                go.transform.SetParent(this.transform, false);
                this.flash = go.AddComponent<SpriteRenderer>();
                this.flash.sprite = definition.MuzzleFlash;
                this.flash.color = this.flashColor;
                this.flash.sortingOrder = body.sortingOrder + 1;
                this.flash.enabled = false;
            }
            Apply();
        }

        // S, E, N or W for a direction, using the camera's 3/4 squash so diagonals split evenly.
        public static Facing FacingFor(Vector2 direction)
        {
            if (direction.sqrMagnitude < 1e-6f) return Facing.S;
            int k = Mathf.RoundToInt(Mathf.Atan2(direction.y / 0.72f, direction.x) * Mathf.Rad2Deg / 90f);
            switch (k)
            {
                case 0: return Facing.E;
                case 1: return Facing.N;
                case -1: return Facing.S;
                default: return Facing.W;
            }
        }

        public void Face(Vector2 direction)
        {
            if (direction.sqrMagnitude > 1e-6f) Facing = FacingFor(direction);
        }

        // A shot toward `direction`: the Fire state (or the fire still with a recoil) and the muzzle flash.
        public void PlayFire(Vector2 direction)
        {
            if (IsDying) return;
            Face(direction);
            this.fireUntil = Time.time + this.fireHold;
            if (Look != null)
            {
                this.shotAge = 0f;
                if (Look.Effects != null) Look.Effects.Muzzle(Look, MuzzlePosition, direction.normalized);
                return;
            }
            this.recoilStart = Time.time;
            this.recoilDirection = direction.normalized;
            this.flashUntil = Time.time + this.flashTime;
            if (this.animator != null && Time.time >= this.skillUntil)
            {
                this.animator.SetFloat(FacingId, Row(Facing));
                this.animator.SetTrigger(FireId);
            }
        }

        // A gold glow that fades out, when the squad gains a rank.
        public void PlayRankUp()
        {
            if (!IsDying) this.rankUpStart = Time.time;
        }

        public void PlayHurt()
        {
            if (!IsDying) this.hurtUntil = Time.time + this.hurtTime;
        }

        // Holds the skill pose for `duration` seconds, with a short pop as it starts.
        public void PlaySkill(float duration)
        {
            if (IsDying) return;
            this.skillStart = Time.time;
            this.skillUntil = Time.time + Mathf.Max(duration, this.skillPopTime);
        }

        // World velocity of the squad; zero when standing. Plays the walk and turns the soldier.
        public void SetVelocity(Vector2 velocity)
        {
            this.velocity = velocity;
            if (velocity.sqrMagnitude > 1e-4f && Time.time > this.fireUntil) Face(velocity);
        }

        // Plays the Death (or tips the still over), lets the body rest, fades it out, then destroys
        // the soldier's GameObject.
        public void PlayDeath()
        {
            if (IsDying) return;
            IsDying = true;
            // Killed before its first frame (Init not run yet): nothing to animate.
            if (this.body == null)
            {
                Destroy(this.gameObject);
                return;
            }
            StartCoroutine(Look != null ? DieDrawn() : this.animator != null ? DieAnimated() : Die());
        }

        private void Update()
        {
            if (this.body == null || IsDying) return;
            if (Look != null) ApplyLook(Time.deltaTime);
            else Apply();
        }

        // 0 = S, 1 = E, 2 = N; W uses the E row, mirrored.
        private static int Row(Facing facing) => facing == Facing.W ? 1 : (int)facing;

        private void Apply()
        {
            float t = Time.time;
            bool skilling = t < this.skillUntil;
            bool moving = this.velocity.sqrMagnitude > 1e-4f;

            if (this.animator != null)
            {
                this.animator.SetFloat(FacingId, Row(Facing));
                this.animator.SetBool(MovingId, moving);
                this.animator.SetBool(SkillId, skilling);
                AnimatorStateInfo state = this.animator.GetCurrentAnimatorStateInfo(0);
                Walking = state.tagHash == WalkTag;
                Pose = state.tagHash == SkillTag ? SoldierPose.Skill : state.tagHash == FireTag ? SoldierPose.Fire : SoldierPose.Idle;
            }
            else
            {
                Walking = false;
                Pose = skilling ? SoldierPose.Skill : t < this.fireUntil ? SoldierPose.Fire : SoldierPose.Idle;
                this.body.sprite = this.definition.Poses.HasAny
                    ? this.definition.Poses.Get(Pose, Facing, out _)
                    : this.definition.Sprite;
            }
            this.body.flipX = Facing == Facing.W;

            // The idle still breathes; the walk and shot frames carry their own motion.
            Vector2 offset = Vector2.zero;
            if (Pose == SoldierPose.Idle && !Walking)
                offset.y = (Mathf.Sin((t + this.phase) * Mathf.PI * 2f / this.bobPeriod) * 0.5f + 0.5f) * this.bobHeight;
            if (this.animator == null && this.recoilStart >= 0f && t - this.recoilStart < this.recoilTime)
            {
                float k = 1f - Ease.OutCubic((t - this.recoilStart) / this.recoilTime);
                offset -= this.recoilDirection * this.recoilDistance * k;
            }
            this.body.transform.localPosition = offset;

            float pop = 1f;
            if (skilling && t - this.skillStart < this.skillPopTime)
            {
                float k = (t - this.skillStart) / this.skillPopTime;
                pop = 1f + (this.skillPop - 1f) * Mathf.Sin(Ease.OutCubic(k) * Mathf.PI);
            }
            this.body.transform.localScale = new Vector3(pop, pop, 1f);

            float glow = 1f - Mathf.Clamp01((t - this.rankUpStart) / this.rankUpTime);
            this.body.color = t < this.hurtUntil ? this.hurtTint : Color.Lerp(Color.white, this.rankUpTint, glow);

            if (this.flash != null)
            {
                this.flash.enabled = t < this.flashUntil;
                if (this.flash.enabled) PlaceFlash();
            }
        }

        private void PlaceFlash()
        {
            // The flash sits on the barrel of the steady aim, which the Fire clip shows while it is lit.
            this.flash.transform.localPosition = this.definition.MuzzleOffset(Facing) + (Vector2)this.body.transform.localPosition;
            this.flash.transform.localScale = Vector3.one * this.flashScale;
            this.flash.sortingOrder = Facing == Facing.N ? this.body.sortingOrder - 1 : this.body.sortingOrder + 1;
        }

        // The Death clip is drawn facing E: flipped for W; S and N pick a side.
        private IEnumerator DieAnimated()
        {
            if (this.flash != null) this.flash.enabled = false;
            this.animator.SetBool(MovingId, false);
            this.animator.SetBool(SkillId, false);
            this.animator.SetTrigger(DieId);
            Transform tr = this.body.transform;
            tr.localPosition = Vector3.zero;
            tr.localRotation = Quaternion.identity;
            tr.localScale = Vector3.one;
            this.body.flipX = Facing == Facing.W || ((Facing == Facing.S || Facing == Facing.N) && Random.value < 0.5f);

            float fadeFrom = this.deathClipLength + this.deathLieTime;
            float total = DeathDuration;
            for (float time = 0f; time < total; time += Time.deltaTime)
            {
                // The hurt tint of the killing blow fades over the first frame or two.
                Color c = Color.Lerp(this.hurtTint, Color.white, Mathf.Clamp01(time / 0.15f));
                c.a = 1f - Mathf.Clamp01((time - fadeFrom) / this.deathFadeTime);
                this.body.color = c;
                yield return null;
            }
            Destroy(this.gameObject);
        }

        private IEnumerator Die()
        {
            if (this.flash != null) this.flash.enabled = false;
            Transform tr = this.body.transform;
            // Fall away from the way he faces; S and N pick a side.
            float side = Facing == Facing.E ? 1f : Facing == Facing.W ? -1f : (Random.value < 0.5f ? 1f : -1f);

            // The fade starts while he is still falling: the contact shadow is drawn into the
            // sprite, so it tips with him, and fading early keeps the tilted shadow faint.
            float total = DeathDuration;
            float fadeFrom = this.deathTipTime * 0.4f;
            for (float time = 0f; time < total; time += Time.deltaTime)
            {
                float tip = Ease.OutCubic(time / this.deathTipTime);
                tr.localRotation = Quaternion.Euler(0f, 0f, side * this.deathTipAngle * tip);
                float alpha = 1f - Mathf.Clamp01((time - fadeFrom) / (total - fadeFrom));
                // The hurt tint of the killing blow fades out during the fall.
                Color c = Color.Lerp(this.hurtTint, Color.white, Mathf.Clamp01(time / this.deathTipTime));
                c.a = alpha;
                this.body.color = c;
                yield return null;
            }
            Destroy(this.gameObject);
        }
    }
}
