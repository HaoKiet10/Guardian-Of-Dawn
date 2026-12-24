using System;
using UnityEngine;

namespace GuardianOfDawn
{
    // Everything that makes one map a level: its days of wax, the structures it allows,
    // the starting resources and the wall's upgrade steps. All numbers are starting values for balancing.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Level Definition")]
    public class LevelDefinition : ScriptableObject
    {
        [Serializable]
        public class WaveEntry
        {
            public WaxDefinition wax;
            [Min(1)] public int count = 5;
            // Wax in one group spawn close together.
            [Min(1)] public int groupSize = 1;
            // Index into the level's routes. -1 spreads the groups over every route in turn.
            public int route;
            [Min(0f)] public float startDelay;
            [Min(0.1f)] public float interval = 1.5f;
            // The wave of the day it belongs to (0 = the first). Only for the HUD's "ĐỢT x / y": when a wave comes
            // is its entries' startDelay, so leave a pause before the next wave's entries.
            [Min(0)] public int wave;
        }

        [Serializable]
        public class Day
        {
            // Shown on the dawn banner, e.g. the boss name. Leave empty for a normal day.
            public string title = "";
            // Shown the night before, so the player knows which sides to defend.
            public string forecast = "";
            // Multiplies the health of every wax spawned on this day.
            [Min(0.01f)] public float healthScale = 1f;
            public WaveEntry[] entries = new WaveEntry[0];
        }

        [Serializable]
        public class BuildOption
        {
            public string label = "Structure";
            public Structure prefab;
            // What it does and when to build it, shown when the pointer is on its build button.
            [TextArea(2, 5)] public string description = "";
            // Research node that unlocks it (GDD 4.9), e.g. "R22". Empty: always available.
            public string research = "";
        }

        [Serializable]
        public class Footpath
        {
            public Vector2[] points = new Vector2[0];
        }

        // Where a squad can stand (GDD 4.6). The level builder puts a SquadPost on each; drag them in the Scene
        // view with this asset, the Level or the Squad Posts selected (SquadSpotHandles).
        [Serializable]
        public class SquadSpot
        {
            public SquadPostKind kind = SquadPostKind.Road;
            // Where the squad's feet stand, in map units (origin bottom-left). The squad is about 1.3 wide and
            // 1 tall above this point.
            public Vector2 position;
        }

        // Where the Warden's Hold (Giữ vững) puts up a shield on this map, set by hand: usually one on each road
        // into the wall. Drag them in the Scene view with this asset or the Level selected (WallShieldHandles).
        [Serializable]
        public class WallShield
        {
            // Where the shield's stand touches the ground, in map units.
            public Vector2 position;
            // The panel art faces left; tick for wax arriving from the left (it is mirrored).
            public bool faceRight;
            // Degrees, counter-clockwise. The art is drawn upright, so keep it small.
            [Range(-90f, 90f)] public float angle;
            // Times the skill's effect size.
            [Min(0.1f)] public float scale = 1f;
        }

        [Serializable]
        public class WallLevel
        {
            public string label = "Wall";
            [Min(1f)] public float maxHp = 100f;
            // Cost to reach this level from the one before. Unused on level 0.
            [Min(0)] public int cost;
        }

        [SerializeField] private string displayName = "Level";
        // The map folder under Assets/Art/Maps that holds the layout and the art layers of this level.
        // Only the editor scene builder reads it.
        [SerializeField] private string mapFolder = "";
        [SerializeField] private GroundType ground = GroundType.Dust;
        [SerializeField, Min(0)] private int startResources = 200;
        // Paid at the end of every cleared day: base plus perDay for each day survived so far.
        [SerializeField, Min(0)] private int dayClearBonus = 20;
        [SerializeField, Min(0)] private int dayClearBonusPerDay = 5;
        [SerializeField, Min(0f)] private float repairCostPerHp = 0.5f;
        [SerializeField, Range(0f, 1f)] private float sellRefund = 0.5f;
        [SerializeField] private Day[] days = new Day[0];
        [SerializeField] private BuildOption[] buildOptions = new BuildOption[0];
        [SerializeField] private WallLevel[] wallLevels = new WallLevel[0];

        [Header("Solar storm (GDD 4.4, 4.11). Chance 0 = no storms on this map")]
        [SerializeField, Range(0f, 1f)] private float stormChance = 0f;
        // Days that never have a storm, e.g. the bottleneck days (map 4: 6 and 12).
        [SerializeField] private int[] stormFreeDays = new int[0];
        [SerializeField, Min(0)] private int stormCooldownDays = 2;
        // Seconds into the day before targets are marked, then the warning before the bolts fall (GDD 4.4: 10 s).
        [SerializeField, Min(0f)] private float stormDelaySeconds = 12f;
        [SerializeField, Min(0.1f)] private float stormWarningSeconds = 10f;

        [Header("Towers")]
        // Every tower built here reaches this many times its usual range. Map 4 is painted bigger, which puts its
        // plots further from the paths: without it no tower reached the wax at the castle's drawbridge.
        [SerializeField, Min(0.1f)] private float towerRangeScale = 1f;

        [Header("Research (GDD 4.9): finished before this map, and buyable here with samples")]
        [SerializeField] private string[] startingResearch = new string[0];
        [SerializeField] private ResearchNode[] researchNodes = new ResearchNode[0];

        [Header("Squads (GDD 4.6): where they stand, taken in this order by new squads. None = no squads here")]
        // Support is the engineers' place at the wall: they walk out from it to repair and come back.
        // Drag them in the Scene view.
        [SerializeField] private SquadSpot[] squadSpots = new SquadSpot[0];
        // Extra roads squads may walk along, where the wax routes alone don't join up. Nobody is posted on one.
        [SerializeField] private Footpath[] footpaths = new Footpath[0];
        // The Warden's shields. None = one at the wall's centre.
        [SerializeField] private WallShield[] wallShields = new WallShield[0];

        [Header("Music (GDD 10.2)")]
        // Loops for the whole map; bossMusic takes over while a boss is alive. Empty = silence / no change.
        [SerializeField] private AudioClip music;
        // Drums on top of music, exactly as long as it (Tools/Audio/compose_battle_layers.py): by day, and
        // while the wall is nearly down. Replace them together with music.
        [SerializeField] private AudioClip dayDrums;
        [SerializeField] private AudioClip lowWallDrums;
        [SerializeField] private AudioClip bossMusic;

        [Header("Reward")]
        // Cure ingredient earned by finishing the map (GDD 5.3), shown on the win screen.
        [SerializeField] private string reward = "";

        [Header("Tutorial (GDD 5.2, 9.5)")]
        // The guided version of this map (same map folder, its own days and numbers), played in this level's
        // place until the player finishes or skips it (TutorialProgress). Empty: this map has no tutorial.
        [SerializeField] private LevelDefinition tutorialLevel;
        // Tick on the guided version itself: TutorialDirector walks the player through it, and winning it opens
        // the real map instead of clearing the campaign map.
        [SerializeField] private bool guided;
        // Shown on the tutorial's last panel and win screen: how the real map differs, e.g. "8 ngày, ...".
        [SerializeField, TextArea(1, 3)] private string realMapPreview = "";

        public string DisplayName => this.displayName;
        public string MapFolder => this.mapFolder;
        public GroundType Ground => this.ground;
        public int StartResources => this.startResources;
        public float RepairCostPerHp => this.repairCostPerHp;
        public float SellRefund => this.sellRefund;
        public Day[] Days => this.days;
        public BuildOption[] BuildOptions => this.buildOptions;
        public WallLevel[] WallLevels => this.wallLevels;
        public float StormChance => this.stormChance;
        public int[] StormFreeDays => this.stormFreeDays;
        public int StormCooldownDays => this.stormCooldownDays;
        public float StormDelaySeconds => this.stormDelaySeconds;
        public float StormWarningSeconds => this.stormWarningSeconds;
        public float TowerRangeScale => this.towerRangeScale;
        public string[] StartingResearch => this.startingResearch;
        public ResearchNode[] ResearchNodes => this.researchNodes;
        public string Reward => this.reward;
        public SquadSpot[] SquadSpots => this.squadSpots;
        public Footpath[] Footpaths => this.footpaths;
        public WallShield[] WallShields => this.wallShields;
        public LevelDefinition TutorialLevel => this.tutorialLevel;
        public bool IsGuided => this.guided;
        public string RealMapPreview => this.realMapPreview;
        public AudioClip Music => this.music;
        public AudioClip DayDrums => this.dayDrums;
        public AudioClip LowWallDrums => this.lowWallDrums;
        public AudioClip BossMusic => this.bossMusic;

        // A copy of this level for demo mode (DemoLevel): same map, towers, wall and music, with its own days.
        // `stormDay` is the one day with a solar storm, for certain; 0 = none. The caller destroys the copy.
        public LevelDefinition CopyForDemo(Day[] demoDays, int resources, string[] research, int stormDay)
        {
            LevelDefinition copy = Instantiate(this);
            copy.name = this.name;
            copy.days = demoDays;
            copy.startResources = resources;
            copy.startingResearch = research;
            copy.tutorialLevel = null;
            copy.guided = false;
            copy.stormChance = stormDay > 0 ? 1f : 0f;
            copy.stormCooldownDays = 0;
            var stormFree = new System.Collections.Generic.List<int>();
            for (int day = 1; day <= demoDays.Length; day++)
            {
                if (day != stormDay) stormFree.Add(day);
            }
            copy.stormFreeDays = stormFree.ToArray();
            return copy;
        }

        public int ClearBonus(int day) => this.dayClearBonus + this.dayClearBonusPerDay * day;
    }
}
