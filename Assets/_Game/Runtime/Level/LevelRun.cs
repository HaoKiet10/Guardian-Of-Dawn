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

        [SerializeField] private LevelDefinition definition;
        [SerializeField] private Wax waxPrefab;
        [SerializeField] private WaxPath[] routes = new WaxPath[0];
        [SerializeField] private Wall wall;
        [SerializeField] private BuildPlot[] plots = new BuildPlot[0];
        // Wax of one group follow each other this many seconds apart.
        [SerializeField, Min(0f)] private float groupSpacing = 0.25f;

        private readonly List<Spawn> pending = new List<Spawn>();
        private float dayClock;
        private float dropRemainder;
        private bool paused;
        private float speed = 1f;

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

        public event Action<LevelPhase> PhaseChanged;
        public event Action<int> WallLevelChanged;

        private void Awake()
        {
            this.Resources = this.definition.StartResources;
            ApplyTimeScale();
        }

        private void Start()
        {
            this.wall.Reinforce(this.definition.WallLevels[0].maxHp);
            this.wall.Destroyed += OnWallDestroyed;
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
                        route = entry.route >= 0 ? Mathf.Min(entry.route, this.routes.Length - 1) : group % this.routes.Length,
                    });
                }
            }
            this.pending.Sort((a, b) => a.time.CompareTo(b.time));
            this.dayClock = 0f;
            SetPhase(LevelPhase.Day);
        }

        private void EndDay()
        {
            this.Resources += this.definition.ClearBonus(this.Day);
            if (this.Day >= this.DayCount)
            {
                SetPhase(LevelPhase.Won);
                return;
            }
            this.Day++;
            SetPhase(LevelPhase.Night);
        }

        private void OnWaxDied(Wax wax)
        {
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
            SetPhase(LevelPhase.Lost);
        }

        private void SetPhase(LevelPhase phase)
        {
            this.Phase = phase;
            // Structures fight during the day only (GDD 3.2). At night a fortifier would otherwise
            // heal the wall for free and make repairs pointless.
            foreach (BuildPlot plot in this.plots)
            {
                if (plot.Occupant != null) plot.Occupant.enabled = phase == LevelPhase.Day;
            }
            if (this.IsOver)
            {
                this.speed = 1f;
                ApplyTimeScale();
            }
            PhaseChanged?.Invoke(phase);
        }

        // ---------- building (night only, GDD 4.5) ----------

        public bool CanAfford(int cost) => this.Resources >= cost;

        public bool Build(BuildPlot plot, LevelDefinition.BuildOption option)
        {
            int cost = option.prefab.Definition.BuildCost;
            if (!this.CanBuild || !plot.IsEmpty || !CanAfford(cost)) return false;

            this.Resources -= cost;
            Structure structure = Instantiate(option.prefab, plot.TowerPivot, Quaternion.identity);
            plot.Place(structure, option.label, cost);
            structure.enabled = this.Phase == LevelPhase.Day;
            return true;
        }

        public bool Upgrade(BuildPlot plot)
        {
            Structure structure = plot.Occupant;
            if (!this.CanBuild || structure == null || !structure.CanUpgrade) return false;
            int cost = structure.NextUpgradeCost;
            if (!CanAfford(cost)) return false;

            this.Resources -= cost;
            return structure.Upgrade();
        }

        public int SellValue(BuildPlot plot) => Mathf.RoundToInt(plot.BuildCost * this.definition.SellRefund);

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
