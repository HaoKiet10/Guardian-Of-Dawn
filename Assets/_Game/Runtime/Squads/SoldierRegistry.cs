using System.Collections.Generic;

namespace GuardianOfDawn
{
    // Every living soldier in the scene, so wax can find the ones blocking their path.
    public static class SoldierRegistry
    {
        private static readonly List<Soldier> soldiers = new List<Soldier>();
        public static IReadOnlyList<Soldier> Soldiers => soldiers;
        // Raised when one joins (in its OnEnable, so a new soldier is announced before its Init/Start).
        // Lets listeners such as the AudioDirector hook its events without scanning every frame.
        public static event System.Action<Soldier> Registered;

        public static void Register(Soldier soldier)
        {
            soldiers.Add(soldier);
            Registered?.Invoke(soldier);
        }

        public static void Unregister(Soldier soldier)
        {
            soldiers.Remove(soldier);
        }
    }
}
