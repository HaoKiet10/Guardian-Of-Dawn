using System.Collections;
using UnityEngine;

namespace GuardianOfDawn
{
    // A squad's active skill (GDD 4.6): the player fires it from the squad's HUD card during the day, once
    // its cooldown is over. Each squad type has one (Hold, Execute, Emergency Build); rank 3 makes it
    // stronger (GDD 4.9). Sits next to the Squad on the squad prefab.
    [RequireComponent(typeof(Squad))]
    public abstract class SquadSkill : MonoBehaviour
    {
        [SerializeField] private string displayName = "Skill";
        [SerializeField, Min(0f)] private float cooldown = 30f;
        // How long the soldiers hold their skill pose.
        [SerializeField, Min(0f)] private float poseTime = 0.8f;
        // The skill's effect sheet, played where the skill lands.
        [SerializeField] protected Sprite[] effectFrames = new Sprite[0];
        [SerializeField, Min(1f)] protected float effectFps = 10f;
        [SerializeField, Min(0.1f)] protected float effectScale = 1f;
        [Header("Beam from each soldier to where the skill lands (width 0 = none)")]
        [SerializeField] protected Color beamColor = Color.white;
        [SerializeField, Min(0f)] protected float beamWidth = 0f;
        [SerializeField, Min(0.01f)] protected float beamSeconds = 0.35f;
        // Shown on the squad card in the day while the skill is ready but has nothing to act on.
        [SerializeField] private string noTargetHint = "";

        private float readyAt;

        protected Squad Squad { get; private set; }
        public string DisplayName => this.displayName;
        public float Cooldown => this.cooldown;
        // The wait that applies on this map: in a demo only until the last use has played out, to show it again soon.
        public float Wait => Squad != null && Squad.Run != null && Squad.Run.IsDemo ? Mathf.Min(this.cooldown, PlaySeconds) : this.cooldown;
        // How long one use plays.
        protected virtual float PlaySeconds => this.poseTime;
        // Rank 3: the stronger version of the skill.
        public bool IsBoosted => Squad != null && Squad.Rank >= SquadDefinition.MaxRank;
        public float CooldownLeft => Mathf.Max(0f, this.readyAt - Time.time);
        // 0 = ready, 1 = just used.
        public float CooldownShare => Wait > 0f ? CooldownLeft / Wait : 0f;
        // Skills are for the day's fight (GDD 3.2). A squad outside a level can always use it.
        public bool IsDaytime => Squad == null || Squad.Run == null || Squad.Run.Phase == LevelPhase.Day;
        public bool HasTarget => FindTarget();
        public bool IsReady => Squad != null && !Squad.IsWiped && IsDaytime && CooldownLeft <= 0f;
        public bool CanUse => IsReady && HasTarget;
        // Why a ready skill can't be used right now, or "" if it can (or isn't ready).
        public string Blocker => IsReady && !HasTarget ? NoTargetHint : "";
        protected virtual string NoTargetHint => this.noTargetHint;

        public event System.Action<SquadSkill> Used;
        // Any squad's skill being used (sound hooks one handler here rather than one per squad).
        public static event System.Action<SquadSkill> AnyUsed;

        // The guide in the Collection: when to use it, and what it does at a rank. The numbers come from the
        // skill's own settings and the squad's definition, so the guide is never out of date.
        public abstract string GuideText { get; }
        public abstract string GuideTitle(SquadDefinition definition, int rank);
        public abstract string GuideLine(SquadDefinition definition, int rank);

        protected virtual void Awake()
        {
            Squad = GetComponent<Squad>();
        }

        // Fires the skill if it can be used now; true if it was.
        public bool TryUse()
        {
            if (!CanUse || !Activate()) return false;
            this.readyAt = Time.time + Wait;
            foreach (Soldier soldier in Squad.Members)
            {
                SoldierAnimator anim = soldier.GetComponent<SoldierAnimator>();
                if (anim != null) anim.PlaySkill(this.poseTime);
            }
            Used?.Invoke(this);
            AnyUsed?.Invoke(this);
            return true;
        }

        // True when there is something for the skill to act on (the wall, a wax in range, a ruin).
        protected abstract bool FindTarget();

        // Does the skill; false if it could not.
        protected abstract bool Activate();

        // A line from every standing soldier to `target` (the hunters' shot, the engineers' rebuild).
        protected void PlayBeams(Vector3 target)
        {
            if (this.beamWidth <= 0f) return;
            foreach (Soldier soldier in Squad.Members)
            {
                if (soldier == null || !soldier.IsAlive) continue;
                ShotTracer.Draw(soldier.Muzzle(target), target, this.beamColor, this.beamWidth, this.beamSeconds);
            }
        }

        // Plays the effect sheet at `position`, turned by `angle` degrees and mirrored if `flipX`; with
        // `seconds`, replays it until they are over (a lasting effect such as Hold).
        protected void PlayEffect(Vector3 position, float seconds = 0f, float angle = 0f, bool flipX = false, float sizeTimes = 1f)
        {
            if (this.effectFrames == null || this.effectFrames.Length == 0) return;
            float scale = this.effectScale * sizeTimes;
            if (seconds <= 0f) OneShotSprite.Play(this.effectFrames, this.effectFps, position, flipX, SortOrder.Tracer, scale, angle);
            else StartCoroutine(Loop(position, seconds, angle, flipX, scale));
        }

        private IEnumerator Loop(Vector3 position, float seconds, float angle, bool flipX, float scale)
        {
            float cycle = this.effectFrames.Length / this.effectFps;
            for (float t = 0f; t < seconds; t += cycle)
            {
                OneShotSprite.Play(this.effectFrames, this.effectFps, position, flipX, SortOrder.Tracer, scale, angle);
                yield return new WaitForSeconds(cycle);
            }
        }
    }
}
