using UnityEngine;

namespace GuardianOfDawn
{
    // Demo mode, for presenting the game: a campaign map opens with its towers and squads already standing, and
    // one day shows everything the map has (DemoLevel). It lives only while the game runs and is never saved;
    // while it is on, LevelRun leaves the campaign save and the saved squads alone.
    public static class DemoMode
    {
        // The switch on the campaign map screen: a card picked now opens that map's demo. Remembered on the way
        // back to the menu, so the next map can be shown straight away.
        public static bool Armed { get; set; }

        // The map being loaded or played is a demo. The menu sets it for every map it opens.
        public static bool IsOn { get; private set; }

        // The map being loaded or played is the tutorial, shown as part of the demo: it leads on to map 1's demo.
        public static bool IsTutorial { get; private set; }

        // Nothing earned or bought now may reach the player's saves (the menu while armed, and a demo's maps).
        public static bool NoSaves => Armed || IsOn;

        public static void Begin()
        {
            IsOn = true;
            IsTutorial = false;
        }

        public static void BeginTutorial()
        {
            IsOn = true;
            IsTutorial = true;
        }

        public static void End() => IsOn = IsTutorial = false;

        // The demo of this scene, or null when demo mode is off or the scene has none.
        public static DemoLibrary.Map For(string scene) => IsOn && !IsTutorial ? DemoLibrary.Find(scene) : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Armed = false;
            End();
        }
    }
}
