using UnityEngine.SceneManagement;

namespace GuardianOfDawn
{
    // The abilities the campaign hands out as it goes: one opens once a given map has been cleared. In a campaign
    // map (and the tutorial) a locked one shows on the HUD, greyed, saying which map opens it; anywhere else
    // (test scenes, scenes opened by hand) it is simply open.
    public static class AbilityUnlocks
    {
        // Hồi máu toàn quân: after map 3. Khiên cầu: after map 4.
        public const int MassHealAfterMap = 3;
        public const int TowerShieldAfterMap = 4;

        public static bool IsOpen(LevelRun run, int afterMap)
        {
            if (run != null && run.IsTutorial) return false;
            // A demo shows everything.
            if (run != null && run.IsDemo) return true;
            if (!CampaignSave.IsCampaignMap(SceneManager.GetActiveScene().name)) return true;
            return afterMap < 1 || afterMap > CampaignSave.Campaign.Length || CampaignSave.IsCleared(CampaignSave.Campaign[afterMap - 1]);
        }

        // The HUD's text for a locked ability, or null when it is open.
        public static string Locked(LevelRun run, int afterMap) =>
            IsOpen(run, afterMap) ? null : "Mở khóa sau khi qua map " + afterMap + ".";
    }
}
