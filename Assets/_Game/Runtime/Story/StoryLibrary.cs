using System;
using UnityEngine;

namespace GuardianOfDawn
{
    // Which story scene plays when (GDD 7.6): the opening when a new campaign starts, and one after each
    // campaign map is won (before its end screen; on the last map, before the ending). One asset at
    // Resources/StoryLibrary, so neither the menu nor the level scenes need a link to it.
    //
    // To add the scene of your map: make a StoryScene and add a line to "After Map" with the map's scene name.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Story Library", fileName = "StoryLibrary")]
    public class StoryLibrary : ScriptableObject
    {
        public const string ResourcePath = "StoryLibrary";

        [Serializable]
        public class MapStory
        {
            [Tooltip("The map's scene name, as in CampaignSave.Campaign (e.g. Outskirts).")]
            public string scene = "";
            public StoryScene story;
        }

        [SerializeField] private StoryScene opening;
        [SerializeField] private MapStory[] afterMap = new MapStory[0];

        private static StoryLibrary instance;

        public static StoryLibrary Instance => instance != null ? instance : (instance = Resources.Load<StoryLibrary>(ResourcePath));

        public StoryScene Opening => this.opening;

        // The scene played after `scene` is won, or null if it has none (yet).
        public StoryScene After(string scene)
        {
            foreach (MapStory entry in this.afterMap)
            {
                if (entry != null && entry.scene == scene) return entry.story;
            }
            return null;
        }

        public static StoryScene OpeningScene => Instance != null ? Instance.Opening : null;

        public static StoryScene AfterMap(string scene) => Instance != null ? Instance.After(scene) : null;
    }
}
