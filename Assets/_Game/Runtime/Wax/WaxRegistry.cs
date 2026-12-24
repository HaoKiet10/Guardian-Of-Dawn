using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    public static class WaxRegistry
    {
        private static readonly List<Wax> waxes = new List<Wax>();
        public static IReadOnlyList<Wax> Waxes => waxes;
        // Raised when one joins (in its OnEnable, so a new wax is announced before its Init/Start).
        // Lets listeners hook its events without scanning every frame.
        public static event System.Action<Wax> Registered;

        // Raised for every wax that is killed.
        public static event System.Action<Wax> Died;

        public static void ReportDeath(Wax wax) => Died?.Invoke(wax);

        // The boss on the map, or null. With several alive, the last to arrive.
        public static Wax Boss
        {
            get
            {
                for (int i = waxes.Count - 1; i >= 0; i--)
                {
                    Wax wax = waxes[i];
                    if (wax != null && wax.State != WaxState.Dead && wax.Definition != null && wax.Definition.IsBoss) return wax;
                }
                return null;
            }
        }

        public static void Register(Wax wax)
        {
            waxes.Add(wax);
            Registered?.Invoke(wax);
        }

        public static void Unregister(Wax wax)
        {
            waxes.Remove(wax);
        }
    }
}