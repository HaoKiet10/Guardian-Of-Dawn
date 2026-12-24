using UnityEngine;

namespace GuardianOfDawn
{
    // What every player ability of the day's fight shares (Không kích, Drone kẹp điện, Thả tiếp tế): it is used in
    // the day only, costs resources per call (paid when it is called), runs one at a time, and can have an
    // optional cooldown on top (0 by default: the cost is the limit). The cooldown is cleared at each dawn, unless
    // the ability keeps it over the night (KeepsCooldownOverNight): then it only runs in the day and the rest of it
    // waits through the night.
    public abstract class PlayerAbility : MonoBehaviour
    {
        [SerializeField] protected LevelRun run;

        private float readyAt;
        // The cooldown held over the night (KeepsCooldownOverNight); negative while it is running.
        private float heldLeft = -1f;

        public LevelRun Run => this.run;
        // Resources one call costs.
        public abstract int Cost { get; }
        // Seconds after a call before the next one (0 = none).
        public abstract float Cooldown { get; }
        // The wait that applies on this map: a demo has none, so every ability can be shown again at once.
        public float Wait => this.run != null && this.run.IsDemo ? 0f : Cooldown;
        // Calls made on this map so far.
        public int Calls { get; private set; }
        // True while a call is still playing out (the plane is out, the drone holds on...).
        public abstract bool Busy { get; }
        // Why it can't be used on this map at all, or null when it can (e.g. no sun to focus).
        public virtual string Unavailable => null;
        // Why it has nothing to do right now (no one hurt, nothing built), or null. Unlike Unavailable it passes.
        public virtual string NotNow => null;
        // True: the cooldown is not cleared at dawn, and only counts down in the day.
        public virtual bool KeepsCooldownOverNight => false;

        public bool CanAfford => this.run == null || this.run.CanAfford(Cost);
        public float CooldownLeft => this.heldLeft >= 0f ? this.heldLeft : Mathf.Max(0f, this.readyAt - Time.time);
        // 0 = ready, 1 = just used.
        public float CooldownShare => Wait > 0f ? CooldownLeft / Wait : 0f;
        public bool IsDaytime => this.run == null || this.run.Phase == LevelPhase.Day;
        public bool IsReady => IsDaytime && !Busy && Unavailable == null && CooldownLeft <= 0f && CanAfford
            && NotNow == null && (this.run == null || !this.run.IsOver);

        protected virtual void OnEnable()
        {
            if (this.run == null) this.run = FindAnyObjectByType<LevelRun>();
            if (this.run != null) this.run.PhaseChanged += OnPhaseChanged;
        }

        protected virtual void OnDisable()
        {
            if (this.run != null) this.run.PhaseChanged -= OnPhaseChanged;
        }

        private void OnPhaseChanged(LevelPhase phase)
        {
            if (!KeepsCooldownOverNight)
            {
                if (phase == LevelPhase.Day) this.readyAt = 0f;
                return;
            }
            if (phase == LevelPhase.Day)
            {
                if (this.heldLeft >= 0f) this.readyAt = Time.time + this.heldLeft;
                this.heldLeft = -1f;
            }
            else if (this.heldLeft < 0f)
            {
                this.heldLeft = Mathf.Max(0f, this.readyAt - Time.time);
            }
        }

        // Pays for one call and starts the cooldown. False (and nothing paid) if it is not ready.
        protected bool Pay()
        {
            if (!IsReady) return false;
            if (this.run != null && !this.run.SpendOnAbility(Cost)) return false;
            this.readyAt = Time.time + Wait;
            Calls++;
            return true;
        }
    }

    // The aiming part of an ability, as the HUD tile sees it.
    public interface IAbilityAim
    {
        bool Aiming { get; }
        void Toggle();
    }

    // Only one ability aims at a time: the one aiming claims the map's clicks, which cancels any other, and
    // PlotSelector leaves map clicks alone while any is aiming.
    public static class AbilityAiming
    {
        private static Object owner;

        public static bool Any => owner != null;
        public static bool Owns(Object aim) => owner != null && owner == aim;
        public static void Claim(Object aim) => owner = aim;

        public static void Release(Object aim)
        {
            if (owner == aim) owner = null;
        }
    }
}
