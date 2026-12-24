using System;
using UnityEngine;

namespace GuardianOfDawn
{
    // What demo mode sets up on each campaign map: the tower on each plot, and how tough and how many the wax are.
    // Which wax come is read from the map's own days (DemoLevel). One asset at Resources/DemoLibrary, so neither
    // the menu nor the level scenes need a link to it.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Demo Library", fileName = "DemoLibrary")]
    public class DemoLibrary : ScriptableObject
    {
        public const string ResourcePath = "DemoLibrary";

        [Serializable]
        public class Tower
        {
            [Tooltip("Empty: the plot is left free, for the presenter to build on.")]
            public StructureDefinition structure;
            [Range(0, 2)] public int tier;
        }

        [Serializable]
        public class Boss
        {
            public WaxDefinition wax;
            [Min(1)] public int count = 1;
        }

        [Serializable]
        public class Map
        {
            [Tooltip("The map's scene name, as in CampaignSave.Campaign (e.g. Outskirts).")]
            public string scene = "";
            [Tooltip("One tower per plot, in the order of the level's plots.")]
            public Tower[] towers = new Tower[0];
            [Min(0)] public int resources = 5000;
            [Tooltip("Times the health of every wax, bosses too.")]
            [Min(0.01f)] public float health = 1f;
            [Tooltip("How many of each kind of wax come (a fifth of it for the large ones).")]
            [Min(1)] public int hordePerKind = 30;
            [Tooltip("The bosses, in the order they come.")]
            public Boss[] bosses = new Boss[0];
            [Tooltip("The day has a solar storm.")]
            public bool storm;
        }

        // Boss skills the campaign's wax data does not have yet, given to the bosses in demos only.
        [Serializable]
        public class BossSkills
        {
            public WaxDefinition boss;
            public WaxTrait[] traits = new WaxTrait[0];
        }

        [SerializeField] private Map[] maps = new Map[0];
        [SerializeField] private BossSkills[] bossSkills = new BossSkills[0];

        private static DemoLibrary instance;

        public static DemoLibrary Instance => instance != null ? instance : (instance = Resources.Load<DemoLibrary>(ResourcePath));

        public Map[] Maps => this.maps;

        public static WaxTrait[] SkillsOf(WaxDefinition wax)
        {
            BossSkills found = Instance != null ? Array.Find(Instance.bossSkills, b => b != null && b.boss == wax) : null;
            return found != null ? found.traits : new WaxTrait[0];
        }

        public static Map Find(string scene)
        {
            if (Instance == null || string.IsNullOrEmpty(scene)) return null;
            return Array.Find(Instance.maps, map => map != null && map.scene == scene);
        }
    }
}
