using System.Collections.Generic;

namespace GuardianOfDawn
{
    /// <summary>
    /// Decides which days have a solar storm (GDD 4.4, 4.11): a fixed chance per day, at most one storm a day,
    /// no storm in the <c>cooldownDays</c> after one, and none on blocked days (map 4: the bottleneck days 6 and 12,
    /// design/quick-specs/map-4-open-decisions-2026-11-29.md, Q4). A day is decided once, at the start of the night
    /// before it, and never changes afterwards. Blocked days do not count toward the cooldown.
    /// </summary>
    public class StormScheduler
    {
        private readonly float chance;
        private readonly HashSet<int> blockedDays;
        private readonly int cooldownDays;
        private readonly Dictionary<int, bool> decided = new Dictionary<int, bool>();
        private int lastStormDay = int.MinValue / 2;

        public StormScheduler(float chance, IEnumerable<int> blockedDays, int cooldownDays = 2)
        {
            this.chance = chance;
            this.blockedDays = new HashSet<int>(blockedDays ?? new int[0]);
            this.cooldownDays = cooldownDays;
        }

        /// <summary>The chance the player would see for this day (R05): 0 when blocked or cooling down.</summary>
        public float ChanceFor(int day)
        {
            if (this.blockedDays.Contains(day)) return 0f;
            if (day - this.lastStormDay <= this.cooldownDays) return 0f;
            return this.chance;
        }

        /// <summary>Decides the day if it is not decided yet, and returns whether it has a storm.</summary>
        public bool Decide(int day, System.Random random)
        {
            if (this.decided.TryGetValue(day, out bool storm)) return storm;

            float dayChance = ChanceFor(day);
            storm = dayChance > 0f && random.NextDouble() < dayChance;
            if (storm) this.lastStormDay = day;
            this.decided[day] = storm;
            return storm;
        }

        /// <summary>True if the day was decided and has a storm.</summary>
        public bool HasStorm(int day) => this.decided.TryGetValue(day, out bool storm) && storm;
    }
}
