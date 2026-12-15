using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    public static class WaxRegistry
    {
        private static readonly List<Wax> waxes = new List<Wax>();
        public static IReadOnlyList<Wax> Waxes => waxes;
        // Raised when one joins (in its OnEnable, so a new wax is announced before its Init/Start).
        // Lets listeners such as the AudioDirector hook its events without scanning every frame.
        public static event System.Action<Wax> Registered;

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