using System;
using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    public enum LevelPhase
    {
        Night,
        Day,
        Won,
        Lost,
    }

    // Runs one map from the first night to the last day (GDD 3.1, 3.2). The one owner of the level's state:
    // the phase, the day, the resources and the wall level. Night is for building; "dawn" starts the day's
    // wax; a day ends when every wax is dead; the level is won after the last day and lost when the wall falls.
    public class LevelRun : MonoBehaviour
    {
        private struct Spawn
        {
            public float time;
            public WaxDefinition wax;
            public int route;
        }

        // Sideways places on the road, in turn (units off the centre line): a group walks five abreast.
        private static readonly float[] Lanes = { 0f, 0.24f, -0.24f, 0.12f, -0.12f };

        [SerializeField] private LevelDefinition definition;
        [SerializeField] private Wax waxPrefab;
        [SerializeField] private WaxPath[] routes = new WaxPath[0];
        [SerializeField] private Wall wall;
        [SerializeField] private BuildPlot[] plots = new BuildPlot[0];
        // Wax of one group follow each other this many seconds apart.
        [SerializeField, Min(0f)] private float groupSpacing = 0.55f;
        // Every wax walks at this share of its data speed (playtest: the data speeds felt too fast).
        [SerializeField, Range(0.1f, 2f)] private float waxSpeedScale = 0.7f;
        // Runs the day's storm when the level has storms (LevelDefinition.StormChance > 0). Optional.
        [SerializeField] private SolarStorm storm;
        // Storm rolls. 0 = a new seed every run, so storms fall on other days each play (GDD 4.11).
        [SerializeField] private int seed;
        // Rebuilding rubble costs this share of what was paid; Xưởng dã chiến (R17) lowers it (GDD 4.4, 4.9).
        [SerializeField, Range(0f, 1f)] private float rebuildShare = 0.5f;
        [SerializeField, Range(0f, 1f)] private float fieldWorkshopRebuildShare = 0.25f;

        private readonly List<Spawn> pending = new List<Spawn>();
        private int[] spawnedOnRoute = new int[0];
        private readonly int[] samples = new int[6]; // index = sample tier 1..5
        private float dayClock;
        private float dropRemainder;
        private bool paused;
        private float speed = 1f;
        private System.Random random;
        private StormScheduler stormSchedule;
        private bool researchedTonight;

        public LevelDefinition Definition => this.definition;
        public Wall Wall => this.wall;
        public IReadOnlyList<BuildPlot> Plots => this.plots;
        public LevelPhase Phase { get; private set; } = LevelPhase.Night;
        // 1-based. During the night it is the day about to start.
        public int Day { get; private set; } = 1;
        public int DayCount => this.definition.Days.Length;
        public int Resources { get; private set; }
        public int WallLevel { get; private set; }
        public int Kills { get; private set; }
        public bool IsPaused => this.paused;
        public float Speed => this.speed;
        public bool CanBuild => this.Phase == LevelPhase.Night;
        public bool HasStructures
        {
            get
            {
                foreach (BuildPlot plot in this.plots)
                {
                    if (!plot.IsEmpty) return true;
                }
                return false;
            }
        }
        public bool IsOver => this.Phase == LevelPhase.Won || this.Phase == LevelPhase.Lost;

        public SolarStorm Storm => this.storm;
        // Research finished in this run: the starting research plus nodes bought at night.
        public ResearchState Research { get; private set; } = new ResearchState();
        // True if the current day (or, at night, the coming day) has a solar storm.
        public bool StormToday => this.stormSchedule != null && this.stormSchedule.HasStorm(this.Day);
        public bool CanResearchTonight => this.Phase == LevelPhase.Night && !this.researchedTonight;
        public bool IsBossDay => this.Day == this.DayCount;

        public event Action<LevelPhase> PhaseChanged;
        public event Action<int> WallLevelChanged;

        private void Awake()
        {
            this.Resources = this.definition.StartResources;
            this.random = this.seed != 0 ? new System.Random(this.seed) : new System.Random();
            this.Research = new ResearchState(this.definition.StartingResearch);
            ResearchState.Active = this.Research;
            this.stormSchedule = new StormScheduler(this.definition.StormChance, this.definition.StormFreeDays, this.definition.StormCooldownDays);
            ApplyTimeScale();
        }

        private void Start()
        {
            this.wall.Reinforce(this.definition.WallLevels[0].maxHp);
            this.wall.StructureRepairAllowed = false;
            this.wall.Destroyed += OnWallDestroyed;
            // The first night: day 1's storm is decided now, like every later day's (GDD 4.11).
            this.stormSchedule.Decide(this.Day, this.random);
        }

        private void OnDestroy()
        {
            // Never leave the next scene paused or sped up.
            Time.timeScale = 1f;
        }

        private void Update()
        {
            if (this.Phase != LevelPhase.Day) return;

            this.dayClock += Time.deltaTime;
            while (this.pending.Count > 0 && this.pending[0].time <= this.dayClock)
            {
                Spawn spawn = this.pending[0];
                this.pending.RemoveAt(0);
                Wax wax = Instantiate(this.waxPrefab);
                wax.Init(spawn.wax, this.routes[spawn.route]);
                wax.ScaleHealth(this.definition.Days[this.Day - 1].healthScale);
                wax.ScaleSpeed(this.waxSpeedScale);
                // Per route, so wax that follow each other on one road take the lanes in turn.
                wax.SetLane(Lanes[this.spawnedOnRoute[spawn.route]++ % Lanes.Length]);
                WaxVisual visual = wax.GetComponent<WaxVisual>();
                if (visual != null) visual.SetGround(this.definition.Ground);
                wax.Died += OnWaxDied;
            }

            if (this.pending.Count == 0 && WaxRegistry.Waxes.Count == 0)
            {
                EndDay();
            }
        }

        // The "Đón bình minh" button.
        public void BeginDay()
        {
            if (this.Phase != LevelPhase.Night) return;

            this.pending.Clear();
            foreach (LevelDefinition.WaveEntry entry in this.definition.Days[this.Day - 1].entries)
            {
                if (entry.wax == null) continue;
                int groupSize = Mathf.Max(1, entry.groupSize);
                for (int i = 0; i < entry.count; i++)
                {
                    int group = i / groupSize;
                    this.pending.Add(new Spawn
                    {
                        time = entry.startDelay + group * entry.interval + (i % groupSize) * this.groupSpacing,
                        wax = entry.wax,
                        route = RouteOf(entry, group, this.routes.Length),
                    });
                }
            }
            this.pending.Sort((a, b) => a.time.CompareTo(b.time));
            this.spawnedOnRoute = new int[this.routes.Length];
            this.dayClock = 0f;
            SetPhase(LevelPhase.Day);
            if (this.storm != null && this.StormToday)
            {
                this.storm.Begin(this.definition.StormDelaySeconds, this.definition.StormWarningSeconds, this.random);
            }
        }

        // The route a group of an entry walks: its own route, or every route in turn when the entry says -1.
        // The night forecast (RouteForecast) uses the same rule, so it shows where the wax will really come from.
        public static int RouteOf(LevelDefinition.WaveEntry entry, int group, int routeCount)
        {
            if (routeCount <= 0) return 0;
            return entry.route >= 0 ? Mathf.Min(entry.route, routeCount - 1) : group % routeCount;
        }

        // How many wax of each kind come down each route on that day, in entry order.
        public static List<(WaxDefinition wax, int count)>[] RouteCounts(LevelDefinition.Day day, int routeCount)
        {
            var counts = new List<(WaxDefinition wax, int count)>[Mathf.Max(0, routeCount)];
            for (int r = 0; r < counts.Length; r++) counts[r] = new List<(WaxDefinition wax, int count)>();
            if (day == null || counts.Length == 0) return counts;

            foreach (LevelDefinition.WaveEntry entry in day.entries)
            {
                if (entry.wax == null) continue;
                int groupSize = Mathf.Max(1, entry.groupSize);
                for (int i = 0; i < entry.count; i++)
                {
                    List<(WaxDefinition wax, int count)> list = counts[RouteOf(entry, i / groupSize, routeCount)];
                    int at = list.FindIndex(item => item.wax == entry.wax);
                    if (at < 0) list.Add((entry.wax, 1));
                    else list[at] = (entry.wax, list[at].count + 1);
                }
            }
            return counts;
        }

        private void EndDay()
        {
            if (this.storm != null) this.storm.Stop();
            this.Resources += this.definition.ClearBonus(this.Day);
            if (this.Day >= this.DayCount)
            {
                SetPhase(LevelPhase.Won);
                return;
            }
            this.Day++;
            this.researchedTonight = false;
            // Overheated structures work again at night (GDD 4.4), and tomorrow's storm is decided now (GDD 4.11).
            foreach (BuildPlot plot in this.plots)
            {
                if (plot.Occupant != null) plot.Occupant.CoolDown();
            }
            this.stormSchedule.Decide(this.Day, this.random);
            SetPhase(LevelPhase.Night);
        }

        private void OnWaxDied(Wax wax)
        {
            int sampleTier = wax.Definition.SampleTier;
            if (sampleTier >= 1 && sampleTier <= 5) this.samples[sampleTier]++;
            this.Kills++;
            // Scaled drops are rarely whole numbers, so the fraction carries over to the next kill.
            this.dropRemainder += wax.Definition.ResourceDrop * this.definition.DropScale;
            int whole = Mathf.FloorToInt(this.dropRemainder);
            this.dropRemainder -= whole;
            this.Resources += whole;
        }

        private void OnWallDestroyed(Wall destroyed)
        {
            if (this.IsOver) return;
            this.pending.Clear();
            if (this.storm != null) this.storm.Stop();
            SetPhase(LevelPhase.Lost);
        }

        private void SetPhase(LevelPhase phase)
        {
            this.Phase = phase;
            // Structures fight during the day only (GDD 3.2). At night a fortifier would otherwise
            // heal the wall for free and make repairs pointless. The structures themselves stay enabled,
            // so they can still be upgraded and sold at night.
            this.wall.StructureRepairAllowed = phase == LevelPhase.Day;
            if (this.IsOver)
            {
                this.speed = 1f;
                ApplyTimeScale();
            }
            PhaseChanged?.Invoke(phase);
        }

        // ---------- building (night only, GDD 4.5) ----------

        public bool CanAfford(int cost) => this.Resources >= cost;

        // How long a new (or rebuilt) structure, and an upgrade, take to go up before they work.
        [SerializeField, Min(0f)] private float buildSeconds = 1.2f;
        [SerializeField, Min(0f)] private float upgradeSeconds = 1f;

        public bool Build(BuildPlot plot, LevelDefinition.BuildOption option)
        {
            int cost = option.prefab.Definition.BuildCost;
            if (!this.CanBuild || !plot.IsEmpty || !CanAfford(cost)) return false;

            this.Resources -= cost;
            Structure structure = Instantiate(option.prefab, plot.TowerPivot, Quaternion.identity);
            // Some maps paint bigger clearings; the structure grows to fill them (muzzles follow the transform).
            structure.transform.localScale *= plot.StructureScale;
            plot.Place(structure, option.label, cost);
            structure.StartConstruction(this.buildSeconds);
            return true;
        }

        public bool Upgrade(BuildPlot plot)
        {
            Structure structure = plot.Occupant;
            if (!this.CanBuild || structure == null || !structure.CanUpgrade) return false;
            int cost = structure.NextUpgradeCost;
            if (!CanAfford(cost)) return false;

            this.Resources -= cost;
            if (!structure.Upgrade()) return false;
            structure.StartConstruction(this.upgradeSeconds);
            return true;
        }

        // Rubble is cleared for free and gives nothing back (GDD 4.5).
        public int SellValue(BuildPlot plot) =>
            plot.Occupant != null && plot.Occupant.State == StructureState.Rubble ? 0 : Mathf.RoundToInt(plot.BuildCost * this.definition.SellRefund);

        public int RebuildCost(BuildPlot plot)
        {
            float share = this.Research.Has(ResearchState.FieldWorkshop) ? this.fieldWorkshopRebuildShare : this.rebuildShare;
            return Mathf.CeilToInt(plot.BuildCost * share);
        }

        // Puts destroyed rubble back up at tier 0 for part of its price (GDD 4.4).
        public bool Rebuild(BuildPlot plot)
        {
            Structure structure = plot.Occupant;
            if (!this.CanBuild || structure == null || structure.State != StructureState.Rubble) return false;
            int cost = RebuildCost(plot);
            if (!CanAfford(cost)) return false;

            this.Resources -= cost;
            structure.Rebuild();
            structure.StartConstruction(this.buildSeconds);
            return true;
        }

        // ---------- research (night only, one node a night, GDD 3.4, 4.9) ----------

        public int Samples(int tier) => tier >= 1 && tier <= 5 ? this.samples[tier] : 0;

        public bool CanResearch(ResearchNode node)
        {
            if (node == null || !this.CanResearchTonight || this.Research.Has(node.Id)) return false;
            foreach (string required in node.Requires)
            {
                if (!this.Research.Has(required)) return false;
            }
            return Samples(node.SampleTier) >= node.SampleCost;
        }

        public bool TryResearch(ResearchNode node)
        {
            if (!CanResearch(node)) return false;

            this.samples[node.SampleTier] -= node.SampleCost;
            this.Research.Complete(node.Id);
            this.researchedTonight = true;
            return true;
        }

        public bool Sell(BuildPlot plot)
        {
            if (!this.CanBuild || plot.IsEmpty) return false;

            this.Resources += SellValue(plot);
            plot.Clear();
            return true;
        }

        // ---------- wall ----------

        public int RepairCost => Mathf.CeilToInt((this.wall.MaxHp - this.wall.Hp) * this.definition.RepairCostPerHp);
        public bool CanUpgradeWall => this.WallLevel < this.definition.WallLevels.Length - 1;
        public int WallUpgradeCost => this.CanUpgradeWall ? this.definition.WallLevels[this.WallLevel + 1].cost : 0;

        public bool RepairWall()
        {
            int cost = this.RepairCost;
            if (!this.CanBuild || cost <= 0 || !CanAfford(cost)) return false;

            this.Resources -= cost;
            this.wall.Heal(this.wall.MaxHp);
            return true;
        }

        public bool UpgradeWall()
        {
            if (!this.CanBuild || !this.CanUpgradeWall || !CanAfford(this.WallUpgradeCost)) return false;

            this.Resources -= this.WallUpgradeCost;
            this.WallLevel++;
            this.wall.Reinforce(this.definition.WallLevels[this.WallLevel].maxHp);
            WallLevelChanged?.Invoke(this.WallLevel);
            return true;
        }

        // ---------- time ----------

        public void SetPaused(bool pause)
        {
            this.paused = pause;
            ApplyTimeScale();
        }

        public void SetSpeed(float newSpeed)
        {
            this.speed = newSpeed;
            ApplyTimeScale();
        }

        private void ApplyTimeScale()
        {
            Time.timeScale = this.paused ? 0f : this.speed;
        }
    }
}
