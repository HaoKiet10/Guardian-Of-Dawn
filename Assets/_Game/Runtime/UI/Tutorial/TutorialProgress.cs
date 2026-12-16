using UnityEngine;

namespace GuardianOfDawn.UI
{
    // Whether the tutorial level has been finished or skipped (GDD 5.2, 9.5). One PlayerPrefs flag, kept apart
    // from the campaign save so starting a new campaign does not force the lessons on a player who knows them.
    // Until it is set, map 1 loads its guided version (LevelDefinition.TutorialLevel, chosen by LevelRun);
    // ResetTutorial() ("Xem hướng dẫn" in the main menu) makes the next load of map 1 the tutorial again.
    public static class TutorialProgress
    {
        // ".Level": the tutorial became its own level; the flag of the old overlay on the real map is not reused,
        // so players who saw that one still get the guided level once.
        public const string Key = "GuardianOfDawn.TutorialDone.Level";

        public static bool IsDone => PlayerPrefs.GetInt(Key, 0) == 1;

        public static void MarkDone()
        {
            PlayerPrefs.SetInt(Key, 1);
            PlayerPrefs.Save();
        }

        public static void ResetTutorial()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }
}
