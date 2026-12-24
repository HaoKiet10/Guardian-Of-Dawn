using GuardianOfDawn.UI;
using UnityEditor;
using UnityEngine;

namespace GuardianOfDawn.Editor
{
    // In Play mode on a campaign map: shows the cure item the map gives when won (CureItemScreen), without
    // playing the map through. The level itself is not won or saved.
    internal static class CureItemPreview
    {
        private const string Item = "Guardian Of Dawn/Debug/Preview Cure Item";

        [MenuItem(Item)]
        private static void Open()
        {
            LevelHud hud = Object.FindAnyObjectByType<LevelHud>();
            if (hud == null)
            {
                Debug.LogWarning("CureItemPreview: no level HUD in this scene");
                return;
            }
            hud.ShowCureItem(null);
        }

        [MenuItem(Item, true)]
        private static bool CanOpen() => Application.isPlaying;
    }
}
