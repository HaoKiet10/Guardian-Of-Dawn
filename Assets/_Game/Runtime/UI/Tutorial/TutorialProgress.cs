using UnityEngine;

namespace GuardianOfDawn.UI
{
    // Whether the first-map tutorial has been seen (GDD 5.2, 9.5). One PlayerPrefs flag, kept apart from the
    // campaign save so starting a new campaign does not force the lessons on a player who knows them.
    // A "Xem hướng dẫn" toggle in the main menu only needs ResetTutorial(): the next time map 1 loads, it runs.
    public static class TutorialProgress
    {
        public const string Key = "GuardianOfDawn.TutorialDone";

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
