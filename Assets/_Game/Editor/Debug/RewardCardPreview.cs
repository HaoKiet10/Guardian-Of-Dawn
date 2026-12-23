using GuardianOfDawn.UI;
using UnityEditor;
using UnityEngine;

namespace GuardianOfDawn.Editor
{
    // In Play mode on a campaign map: opens the win's reward card (HudVictoryRewards) without playing the map
    // through, to look at the next map's new towers. The level itself is not won or saved.
    internal static class RewardCardPreview
    {
        private const string Item = "Guardian Of Dawn/Debug/Preview Reward Card";

        [MenuItem(Item)]
        private static void Open()
        {
            HudVictoryRewards card = Object.FindAnyObjectByType<HudVictoryRewards>(FindObjectsInactive.Include);
            if (card == null)
            {
                Debug.LogWarning("RewardCardPreview: no level HUD in this scene");
                return;
            }
            card.Show();
        }

        [MenuItem(Item, true)]
        private static bool CanOpen() => Application.isPlaying;
    }
}
