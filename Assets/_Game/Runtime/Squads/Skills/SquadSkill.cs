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

        private float readyAt;

        protected Squad Squad { get; private set; }
        public string DisplayName => this.displayName;
        public float Cooldown => this.cooldown;
        // Rank 3: the stronger version of the skill.
        public bool IsBoosted => Squad != null && Squad.Rank >= SquadDefinition.MaxRank;
        public float CooldownLeft => Mathf.Max(0f, this.readyAt - Time.time);
        // 0 = ready, 1 = just used.
        public float CooldownShare => this.cooldown > 0f ? CooldownLeft / this.cooldown : 0f;
        // Skills are for the day's fight (GDD 3.2). A squad outside a level can always use it.
        public bool IsDaytime => Squad == null || Squad.Run == null || Squad.Run.Phase == LevelPhase.Day;
        public bool HasTarget => FindTarget();
        public bool IsReady => Squad != null && !Squad.IsWiped && IsDaytime && CooldownLeft <= 0f;
        public bool CanUse => IsReady && HasTarget;

        public event System.Action<SquadSkill> Used;

        protected virtual void Awake()
        {
            Squad = GetComponent<Squad>();
        }

        // Fires the skill if it can be used now; true if it was.
        public bool TryUse()
        {
            if (!CanUse || !Activate()) return false;
            this.readyAt = Time.time + this.cooldown;
            foreach (Soldier soldier in Squad.Members)
            {
                SoldierAnimator anim = soldier.GetComponent<SoldierAnimator>();
                if (anim != null) anim.PlaySkill(this.poseTime);
            }
            Used?.Invoke(this);
            return true;
        }

        // True when there is something for the skill to act on (the wall, a wax in range, a ruin).
        protected abstract bool FindTarget();

        // Does the skill; false if it could not.
        protected abstract bool Activate();

        protected void PlayEffect(Vector3 position, float seconds = 0f)
        {
            if (this.effectFrames == null || this.effectFrames.Length == 0) return;
            if (seconds <= 0f) OneShotSprite.Play(this.effectFrames, this.effectFps, position, false, SortOrder.Tracer, this.effectScale);
            else StartCoroutine(Loop(position, seconds));
        }

        // Replays the sheet until `seconds` are over (a lasting effect such as Hold).
        private IEnumerator Loop(Vector3 position, float seconds)
        {
            float cycle = this.effectFrames.Length / this.effectFps;
            for (float t = 0f; t < seconds; t += cycle)
            {
                OneShotSprite.Play(this.effectFrames, this.effectFps, position, false, SortOrder.Tracer, this.effectScale);
                yield return new WaitForSeconds(cycle);
            }
        }
    }
}
