using UnityEngine;

namespace GuardianOfDawn
{
    // The campaign's level data in play order (the same order as CampaignSave.Campaign), loaded from Resources so
    // a map can read the next one's: the win screen introduces the towers the next map adds (HudVictoryRewards)
    // with that map's own names, hints and pictures.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Campaign Levels", fileName = "CampaignLevels")]
    public class CampaignLevels : ScriptableObject
    {
        public const string ResourcePath = "CampaignLevels";

        [SerializeField] private LevelDefinition[] levels = new LevelDefinition[0];

        private static CampaignLevels loaded;

        public LevelDefinition[] Levels => this.levels;

        public static CampaignLevels Load() => loaded != null ? loaded : loaded = Resources.Load<CampaignLevels>(ResourcePath);

        // The level data of a campaign scene, or null outside the campaign.
        public LevelDefinition For(string scene)
        {
            int i = System.Array.IndexOf(CampaignSave.Campaign, scene);
            return i >= 0 && i < this.levels.Length ? this.levels[i] : null;
        }

        // The build option of `structure` on that level, or null.
        public static LevelDefinition.BuildOption OptionFor(LevelDefinition level, string structure)
        {
            if (level == null) return null;
            foreach (LevelDefinition.BuildOption option in level.BuildOptions)
            {
                if (option != null && option.prefab != null && option.prefab.Definition != null && option.prefab.Definition.name == structure) return option;
            }
            return null;
        }
    }
}
