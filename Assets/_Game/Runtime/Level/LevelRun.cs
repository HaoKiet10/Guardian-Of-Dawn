using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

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

        [Header("Squads (GDD 4.6): trained at night, standing on posts, carried to the next map")]
        // One prefab per squad type the player can train here.
        [SerializeField] private Squad[] squadPrefabs = new Squad[0];
        [SerializeField] private SquadPost[] squadPosts = new SquadPost[0];
        [SerializeField, Min(0)] private int maxSquads = 3;
        // Healing a squad at night costs this share of its training price when it is nearly wiped out, and less the
        // less it is hurt (GDD 4.9).
        [SerializeField, Range(0f, 1f)] private float squadHealShare = 0.5f;
        // Loads the squads saved by the last won map, and saves them when this one is won. Off in every map:
        // squads do not carry over, each map starts with none (the level builder leaves it off).
        [SerializeField] private bool useRoster;

        private readonly List<Spawn> pending = new List<Spawn>();
        private int[] spawnedOnRoute = new int[0];
        private readonly int[] samples = new int[6]; // index = sample tier 1..5
        private float dayClock;
        private bool paused;
        private float speed = 1f;
        private System.Random random;
        private StormScheduler stormSchedule;
        private bool researchedTonight;
        private readonly List<Squad> squads = new List<Squad>();
        private bool definitionResolved;
        // The demo of this map while demo mode is on, otherwise null.
        private DemoLibrary.Map demo;
        // A demo's roads are packed: wax follow close and walk seven abreast.
        private static readonly float[] DemoLanes = { 0f, 0.5f, -0.5f, 0.17f, -0.34f, 0.34f, -0.17f };
        private const float DemoSpeedScale = 1f;
        private const float DemoGroupSpacing = 0.05f;
        // A tower lost in the day stands again after this long, leaving time to show Công binh's skill.
        private const float DemoRebuildSeconds = 20f;
        private const float DemoSquadSeconds = 10f;
        private float demoSquadLost;
        // Enough to research whatever the map still offers.
        private const int DemoSamples = 20;
        private readonly Dictionary<SquadDefinition, SquadPost> demoPosts = new Dictionary<SquadDefinition, SquadPost>();
        private const float WallGunInterval = 0.5f, WallGunShare = 0.08f, WallGunBossShare = 0.02f;
        private float wallGunClock;
        private float[] demoRubble = new float[0];
        private const float DemoHoldSeconds = 20f, DemoSquadHoldSeconds = 45f;
        private const float DemoIntroHealth = 3f;
        private float lastSpawnAt;

        // The level being played. On a map with a tutorial (LevelDefinition.TutorialLevel) that the player has not
        // finished yet, the guided version takes the map's place: same scene and art, its own days and numbers.
        // Decided once, the first time anything asks (a HUD part's Awake can come before this one's).
        public LevelDefinition Definition
        {
            get
            {
                ResolveDefinition();
                return this.definition;
            }
        }
        // The guided first play of a map: TutorialDirector walks it, and a win neither clears the campaign map
        // nor saves squads; the end screen leads on to the real map instead.
        public bool IsTutorial => this.Definition != null && this.Definition.IsGuided;
        // Demo mode: the towers and squads stand from the start, the days are DemoLevel's, and nothing is saved.
        public bool IsDemo => this.Definition != null && this.demo != null;
        public Wall Wall => this.wall;
        public IReadOnlyList<BuildPlot> Plots => this.plots;
        public LevelPhase Phase { get; private set; } = LevelPhase.Night;
        // 1-based. During the night it is the day about to start.
        public int Day { get; private set; } = 1;
        public int DayCount => this.Definition.Days.Length;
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

        // In a campaign map (not the tutorial, not a test or sandbox scene) a tower is upgraded only up to the
        // level opened with linh kiện in the menu (TowerWorkshop); elsewhere every level is open.
        public bool UpgradesNeedWorkshop { get; private set; }
        // Linh kiện this run paid when it ended (0 while it runs, and outside the campaign).
        public int PartsEarned { get; private set; }
        // The day's waves (WaveEntry.wave): how many, and how many have started so far.
        public int WaveCount { get; private set; } = 1;
        public int CurrentWave { get; private set; }
        private float[] waveStarts = new float[0];
        // Health the wall got back at the end of the last day held (0 when it was already full).
        public int LastWallHeal { get; private set; }
        private TowerWorkshop.State workshop;

        // The structure's next tier is open to this run (TowerWorkshop).
        public bool IsUpgradeOpen(Structure structure) =>
            structure != null && (!this.UpgradesNeedWorkshop || this.workshop.IsOpen(structure.Definition.name, structure.Tier + 1));

        public SolarStorm Storm => this.storm;
        // Research finished in this run: the starting research plus nodes bought at night.
        public ResearchState Research { get; private set; } = new ResearchState();
        // True if the current day (or, at night, the coming day) has a solar storm.
        public bool StormToday => this.stormSchedule != null && this.stormSchedule.HasStorm(this.Day);
        public bool CanResearchTonight => this.Phase == LevelPhase.Night && !this.researchedTonight;
        public bool IsBossDay => this.Day == this.DayCount;

        public IReadOnlyList<Squad> SquadPrefabs => this.squadPrefabs;
        public IReadOnlyList<SquadPost> SquadPosts => this.squadPosts;
        // The wax routes, in the order the days' spawns name them.
        public IReadOnlyList<WaxPath> Routes => this.routes;
        // The same routes as roads the squads stand and walk on.
        public RoadNet Roads { get; private set; }
        // The player's squads on this map, in the order they joined.
        public IReadOnlyList<Squad> Squads => this.squads;
        public int MaxSquads => this.maxSquads;

        public event Action<LevelPhase> PhaseChanged;
        // A wave of the day has started (1 = the first); only on days split into waves.
        public event Action<int> WaveStarted;
        public event Action<Squad> SquadJoined;
        // A wax of the day walked in (not the ones another wax bursts into).
        public event Action<Wax> WaxSpawned;
        public event Action<int> WallLevelChanged;

        private void Awake()
        {
            ResolveDefinition();
            PutPostsOnRoads();
            this.Resources = this.Definition.StartResources;
            this.random = this.seed != 0 ? new System.Random(this.seed) : new System.Random();
            this.Research = new ResearchState(this.Definition.StartingResearch);
            ResearchState.Active = this.Research;
            this.stormSchedule = new StormScheduler(this.Definition.StormChance, this.Definition.StormFreeDays, this.Definition.StormCooldownDays);
            ApplyTimeScale();
        }

        private void Start()
        {
            this.wall.Reinforce(this.Definition.WallLevels[0].maxHp);
            this.wall.StructureRepairAllowed = false;
            this.wall.Destroyed += OnWallDestroyed;
            // The first night: day 1's storm is decided now, like every later day's (GDD 4.11).
            this.stormSchedule.Decide(this.Day, this.random);
            if (this.IsDemo)
            {
                this.wall.Invincible = true;
                SetUpDemo();
                return;
            }
            if (this.useRoster) BringSquads();
            if (!this.IsTutorial) this.gameObject.AddComponent<TowerSiege>().Begin(this);
            // The campaign has begun (or this map is being retried): the menu now offers "Tiếp tục" back to it.
            // The active scene, not this object's: tests load a map scene additively next to their own.
            // The tutorial is left out, so replaying it from the menu never moves "Tiếp tục" off the campaign.
            if (!this.IsTutorial) CampaignSave.RecordStarted(SceneManager.GetActiveScene().name);
            this.UpgradesNeedWorkshop = !this.IsTutorial && CampaignSave.IsCampaignMap(SceneManager.GetActiveScene().name);
            if (this.UpgradesNeedWorkshop) this.workshop = TowerWorkshop.Load();
            // The fight speed the player last picked in a campaign map carries over (nights and maps alike).
            if (this.UpgradesNeedWorkshop) this.speed = PlayerPrefs.GetFloat(SpeedKey, 1f) > 1f ? 2f : 1f;
            ApplyTimeScale();
        }

        // Squads fight on the road: every post goes to the nearest road, in the layout's order, a squad's length apart.
        private void PutPostsOnRoads()
        {
            this.Roads = new RoadNet(this.routes, this.definition.Footpaths);
            if (this.Roads.Lines.Count == 0) return;
            var taken = new List<Vector2>();
            foreach (SquadPost post in this.squadPosts)
            {
                if (post == null) continue;
                RoadLine road = this.Roads.Nearest(post.Position, out float wanted, out _);
                Vector2 spot = SpotNear(road, wanted, taken, out float distance);
                post.MoveTo(spot, ByTheWall(road, distance));
                taken.Add(spot);
            }
        }

        private const float SquadLength = 1f, ByTheWallReach = 1.5f;

        // Not in the mouth of the road, nor where the wax crowd at the wall.
        private static float KeepOffEnds(RoadLine road, float distance) =>
            road.Length <= SquadLength * 2f ? road.Length * 0.5f : Mathf.Clamp(distance, SquadLength, road.Length - SquadLength);

        private static bool ByTheWall(RoadLine road, float distance) => road.Length - distance <= ByTheWallReach;

        // The free place on `road` closest to `wanted`, up or down the road.
        private static Vector2 SpotNear(RoadLine road, float wanted, List<Vector2> taken, out float distance)
        {
            for (float off = 0f; off <= road.Length; off += 0.1f)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    distance = KeepOffEnds(road, wanted + off * sign);
                    Vector2 spot = road.PointAt(distance);
                    if (!taken.Exists(other => Vector2.Distance(other, spot) < SquadLength)) return spot;
                }
            }
            distance = KeepOffEnds(road, wanted);
            return road.PointAt(distance);
        }
        // The fight speed (×1 or ×2) picked last, kept between nights and between campaign maps.
        public const string SpeedKey = "GuardianOfDawn.GameSpeed";

        private void ResolveDefinition()
        {
            if (this.definitionResolved || this.definition == null) return;
            this.definitionResolved = true;
            this.demo = DemoMode.For(this.gameObject.scene.name);
            if (this.demo != null)
            {
                this.definition = DemoLevel.Create(this.definition, this.demo, this.squadPrefabs, this.routes.Length);
                return;
            }
            LevelDefinition tutorial = this.definition.TutorialLevel;
            if (tutorial != null && tutorial != this.definition && (DemoMode.IsTutorial || !UI.TutorialProgress.IsDone)) this.definition = tutorial;
        }

        private void OnDestroy()
        {
            // Never leave the next scene paused or sped up.
            Time.timeScale = 1f;
            // The demo level is a copy made for this run.
            if (this.demo != null) Destroy(this.definition);
        }

        private void Update()
        {
            if (this.Phase != LevelPhase.Day) return;

            this.dayClock += Time.deltaTime;
            while (this.CurrentWave < this.WaveCount && this.waveStarts[this.CurrentWave] <= this.dayClock)
            {
                this.CurrentWave++;
                WaveStarted?.Invoke(this.CurrentWave);
                // A demo's storm comes with the flood, not while the wax are being introduced.
                if (this.IsDemo && this.CurrentWave == this.WaveCount) BeginStorm();
            }
            while (this.pending.Count > 0 && this.pending[0].time <= this.dayClock)
            {
                Spawn spawn = this.pending[0];
                this.pending.RemoveAt(0);
                // At the head of its route from the first frame, not at the map's corner where a tower could reach it.
                WaxPath route = this.routes[spawn.route];
                Vector3 at = route != null && route.Count > 0 ? (Vector3)route.GetPoint(0) : Vector3.zero;
                Wax wax = Instantiate(this.waxPrefab, at, Quaternion.identity);
                wax.Init(spawn.wax, route);
                SetUpWax(wax, spawn.route);
                // Alone against every tower, it has to live long enough to be looked at.
                if (this.IsIntroducing && !spawn.wax.IsBoss) wax.ScaleHealth(this.Definition.Days[this.Day - 1].healthScale * DemoIntroHealth);
                if (this.IsDemo && spawn.wax.IsBoss)
                {
                    wax.AddTraits(DemoLibrary.SkillsOf(spawn.wax));
                    wax.ShowsEverySkill = true;
                }
                WaxSpawned?.Invoke(wax);
            }

            if (this.IsDemo)
            {
                FreeHeldWax();
                RaiseLostTowers();
                BringBackLostSquads();
                FireWallGuns();
            }

            if (this.pending.Count == 0 && WaxRegistry.Waxes.Count == 0)
            {
                EndDay();
            }
        }

        // How many waves the day has, and when each starts (its earliest entry). A wave with no entry starts
        // with the one before it.
        private void FindWaves(LevelDefinition.WaveEntry[] entries)
        {
            int count = 1;
            foreach (LevelDefinition.WaveEntry entry in entries)
            {
                if (entry.wax != null && entry.count > 0) count = Mathf.Max(count, entry.wave + 1);
            }
            this.waveStarts = new float[count];
            for (int w = 0; w < count; w++) this.waveStarts[w] = float.PositiveInfinity;
            foreach (LevelDefinition.WaveEntry entry in entries)
            {
                if (entry.wax == null || entry.count <= 0) continue;
                this.waveStarts[entry.wave] = Mathf.Min(this.waveStarts[entry.wave], entry.startDelay);
            }
            for (int w = 0; w < count; w++)
            {
                if (float.IsPositiveInfinity(this.waveStarts[w])) this.waveStarts[w] = w > 0 ? this.waveStarts[w - 1] : 0f;
            }
            this.WaveCount = count;
            this.CurrentWave = 0;
        }

        // Fits a new wax to this map and day. Also used for the wax it bursts into, which stay on its route.
        private void SetUpWax(Wax wax, int route)
        {
            wax.ScaleHealth(this.Definition.Days[this.Day - 1].healthScale);
            wax.ScaleSpeed(this.IsDemo ? DemoSpeedScale : this.waxSpeedScale);
            // Per route, so wax that follow each other on one road take the lanes in turn.
            float[] lanes = this.IsDemo ? DemoLanes : Lanes;
            wax.SetLane(lanes[this.spawnedOnRoute[route]++ % lanes.Length]);
            WaxVisual visual = wax.GetComponent<WaxVisual>();
            if (visual != null) visual.SetGround(this.Definition.Ground);
            wax.Died += OnWaxDied;
            wax.Released += child => SetUpWax(child, route);
        }

        // The "Đón bình minh" button.
        public void BeginDay()
        {
            if (this.Phase != LevelPhase.Night) return;

            this.justTrained.Clear();
            this.pending.Clear();
            foreach (LevelDefinition.WaveEntry entry in this.Definition.Days[this.Day - 1].entries)
            {
                if (entry.wax == null) continue;
                int groupSize = Mathf.Max(1, entry.groupSize);
                for (int i = 0; i < entry.count; i++)
                {
                    int group = i / groupSize;
                    this.pending.Add(new Spawn
                    {
                        time = entry.startDelay + group * entry.interval + (i % groupSize) * (this.IsDemo ? DemoGroupSpacing : this.groupSpacing),
                        wax = entry.wax,
                        route = RouteOf(entry, group, this.routes.Length),
                    });
                }
            }
            this.pending.Sort((a, b) => a.time.CompareTo(b.time));
            FindWaves(this.Definition.Days[this.Day - 1].entries);
            this.spawnedOnRoute = new int[this.routes.Length];
            this.dayClock = 0f;
            this.lastSpawnAt = 0f;
            SetPhase(LevelPhase.Day);
            if (!this.IsDemo) BeginStorm();
        }

        private void BeginStorm()
        {
            if (this.storm != null && this.StormToday)
            {
                this.storm.Begin(this.Definition.StormDelaySeconds, this.Definition.StormWarningSeconds, this.random);
            }
        }

        // Demo only: the day's first part, where the kinds of wax walk in one after the other, is still going.
        public bool IsIntroducing => this.IsDemo && this.Phase == LevelPhase.Day && this.CurrentWave < this.WaveCount;

        // Demo only: ends the introductions and lets the flood come now.
        public void FloodNow()
        {
            if (!this.IsIntroducing) return;
            float flood = this.waveStarts[this.WaveCount - 1];
            this.pending.RemoveAll(spawn => spawn.time < flood);
            this.dayClock = flood;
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
            this.Resources += this.Definition.ClearBonus(this.Day);
            if (this.Day >= this.DayCount)
            {
                // The tutorial is practice: the real map still has to be won, and the tutorial saves no squads.
                // A demo saves nothing either.
                if (!this.IsTutorial && !this.IsDemo)
                {
                    // The squads that made it go on to the next map (GDD 4.9).
                    if (this.useRoster) SquadRoster.Save(this.squads);
                    // The checkpoint: the map stays cleared and the next one opens. Losing writes nothing, so a lost
                    // map is simply played again with the squads saved when the previous one was won.
                    CampaignSave.RecordCleared(SceneManager.GetActiveScene().name);
                }
                // A demo pays into its own workshop (TowerWorkshop.Load).
                if (this.UpgradesNeedWorkshop || this.IsDemo) this.PartsEarned = TowerWorkshop.Earn(true);
                SetPhase(LevelPhase.Won);
                return;
            }
            this.Day++;
            this.researchedTonight = false;
            // The day is held: the wall mends a share of its maximum, up to full (shown on the night banner).
            float before = this.wall.Hp;
            this.wall.Heal(this.wall.MaxHp * this.wallHealPerDay);
            this.LastWallHeal = Mathf.RoundToInt(this.wall.Hp - before);
            // Overheated structures work again and the plating is ready again (GDD 4.4), and tomorrow's storm is
            // decided now (GDD 4.11).
            foreach (BuildPlot plot in this.plots)
            {
                if (plot.Occupant != null) plot.Occupant.RestForNight();
            }
            this.stormSchedule.Decide(this.Day, this.random);
            DismissWipedSquads();
            SetPhase(LevelPhase.Night);
        }

        // ---------- demo mode ----------

        // Puts up the demo's towers and squads for free.
        private void SetUpDemo()
        {
            for (int i = 0; i < this.demo.towers.Length && i < this.plots.Length; i++)
            {
                BuildPlot plot = this.plots[i];
                DemoLibrary.Tower tower = this.demo.towers[i];
                if (tower.structure == null) continue;
                LevelDefinition.BuildOption option = Array.Find(this.Definition.BuildOptions, o => o.prefab != null && o.prefab.Definition == tower.structure);
                if (option == null)
                {
                    Debug.LogWarning("LevelRun: this map does not offer the demo's tower for plot " + (i + 1), this);
                    continue;
                }
                PlaceStructure(plot, option);
                MakeWhole(plot.Occupant, tower.tier);
            }
            BringDemoSquads();
            for (int tier = 1; tier < this.samples.Length; tier++) this.samples[tier] = DemoSamples;
        }

        // Every type that is not on the map, at its highest rank.
        private void BringDemoSquads()
        {
            foreach (Squad prefab in this.squadPrefabs)
            {
                if (prefab == null || !this.HasSquadRoom || this.squads.Exists(s => s.Definition == prefab.Definition)) continue;
                SquadPost post = DemoPostFor(prefab.Definition);
                if (post == null) continue;
                this.demoPosts[prefab.Definition] = post;
                Join(prefab, post).Restore(prefab.Definition.XpFor(SquadDefinition.MaxRank));
            }
        }

        // Spread over the map, so each squad is seen at work: the wall's own squad at the wall, every other one on
        // the free post farthest from the squads already standing. One that comes back goes to its old post.
        private SquadPost DemoPostFor(SquadDefinition type)
        {
            if (this.demoPosts.TryGetValue(type, out SquadPost old) && old != null && old.IsFree) return old;
            SquadPost best = FreePostFor(type);
            if (type.PostKind == SquadPostKind.Wall) return best;
            float farthest = 0f;
            foreach (SquadPost post in this.squadPosts)
            {
                if (post == null || !post.IsFree) continue;
                float nearest = float.PositiveInfinity;
                foreach (Squad squad in this.squads)
                {
                    if (squad != null && squad.Post != null) nearest = Mathf.Min(nearest, Vector2.Distance(squad.Post.Position, post.Position));
                }
                if (float.IsPositiveInfinity(nearest) || nearest <= farthest) continue;
                farthest = nearest;
                best = post;
            }
            return best;
        }

        // Công binh may have put it back up in the day at tier 0, or still be at it.
        private static void MakeWhole(Structure tower, int tier)
        {
            tower.Rebuild();
            if (tower.IsBuilding) tower.StartConstruction(0f);
            while (tower.Tier < tier && tower.Upgrade()) { }
            tower.MendCracks();
            if (StructureHealth.ShareOf(tower) < 1f) StructureHealth.Of(tower).Heal(float.MaxValue);
        }

        // The guns on the wall (GDD 5.3). A demo's wall cannot fall, so wax at a stretch of it that no tower reaches
        // would stand there for ever: these wear them down, the bosses slowly.
        private void FireWallGuns()
        {
            this.wallGunClock += Time.deltaTime;
            if (this.wallGunClock < WallGunInterval) return;
            this.wallGunClock = 0f;
            foreach (Wax wax in new List<Wax>(WaxRegistry.Waxes))
            {
                if (wax.State != WaxState.AttackingTheWall) continue;
                Vector2 at = wax.transform.position, toWall = wax.WallDirection;
                float share = wax.Definition.IsBoss ? WallGunBossShare : WallGunShare;
                if (UnityEngine.Random.value < 0.3f || wax.Definition.IsBoss) ShotTracer.Draw(at + toWall * 1.2f + Vector2.up * 1.1f, at + Vector2.up * 0.3f, new Color(1f, 0.85f, 0.4f, 1f));
                // Straight from above the shell: nothing the wax carries turns it.
                wax.TakeHit(new Hit(wax.MaxHp * share, DamageType.Piercing, -toWall));
            }
        }

        // The horde overruns a squad now and then; it comes back in the day, so its skill can still be shown.
        private void BringBackLostSquads()
        {
            if (!this.squads.Exists(s => s == null || s.IsWiped))
            {
                this.demoSquadLost = 0f;
                return;
            }
            this.demoSquadLost += Time.deltaTime;
            if (this.demoSquadLost < DemoSquadSeconds) return;
            this.demoSquadLost = 0f;
            DismissWipedSquads();
            BringDemoSquads();
        }

        // So many bosses break towers faster than Công binh rebuilds them, and with none left the day would not end.
        private void RaiseLostTowers()
        {
            if (this.demoRubble.Length != this.plots.Length) this.demoRubble = new float[this.plots.Length];
            for (int i = 0; i < this.plots.Length && i < this.demo.towers.Length; i++)
            {
                Structure tower = this.plots[i].Occupant;
                if (tower == null || tower.State != StructureState.Rubble)
                {
                    this.demoRubble[i] = 0f;
                    continue;
                }
                this.demoRubble[i] += Time.deltaTime;
                if (this.demoRubble[i] >= DemoRebuildSeconds && tower.Definition == this.demo.towers[i].structure) MakeWhole(tower, this.demo.towers[i].tier);
            }
        }

        // A net launcher nets its target again before the last net ends, so a lone wax out of every other tower's
        // reach would stand there for good and the day never end (a heat decoy can hold one the same way). Some
        // seconds after the last wax has come, nets and decoys let go of those still out.
        private void FreeHeldWax()
        {
            if (this.pending.Count > 0)
            {
                this.lastSpawnAt = this.dayClock;
                return;
            }
            if (this.dayClock < this.lastSpawnAt + DemoHoldSeconds) return;
            bool late = this.dayClock >= this.lastSpawnAt + DemoSquadHoldSeconds;
            foreach (Wax wax in WaxRegistry.Waxes)
            {
                wax.BreaksFree = true;
                wax.PassesSquads = late;
            }
        }

        // Demo only: wins at once, as if every wax were dead (or, at night, had come and died).
        public void WinNow()
        {
            if (!this.IsDemo || this.IsOver) return;
            ClearWax();
            EndDay();
        }

        // Demo only, by day: a tower falls to rubble, so Công binh's skill can be shown on maps where no light
        // destroys towers. The nearest one the squad would not start rebuilding by itself.
        public void BreakTower()
        {
            if (!this.IsDemo || this.Phase != LevelPhase.Day) return;
            Squad engineer = this.squads.Find(s => s != null && !s.IsWiped && s.Definition.RebuildSeconds > 0f);
            Vector2 from = engineer != null ? (Vector2)engineer.transform.position : Vector2.zero;
            float reach = engineer != null ? engineer.Definition.RepairRange : 0f;
            Structure pick = null;
            float best = float.MaxValue;
            foreach (BuildPlot plot in this.plots)
            {
                if (plot.IsEmpty || !plot.Occupant.IsActive) continue;
                float distance = Vector2.Distance(from, plot.Occupant.transform.position);
                // With every tower within their reach, the farthest walk.
                if (distance <= reach) distance = 1000f - distance;
                if (distance >= best) continue;
                best = distance;
                pick = plot.Occupant;
            }
            if (pick != null) pick.Shatter();
        }

        // Demo only.
        public void AddResources(int amount)
        {
            if (this.IsDemo && !this.IsOver) this.Resources += Mathf.Max(0, amount);
        }

        // Takes the wax off the map without killing them: no drops, and nothing bursts out of them.
        private void ClearWax()
        {
            this.pending.Clear();
            foreach (Wax wax in new List<Wax>(WaxRegistry.Waxes))
            {
                if (wax != null) wax.Remove();
            }
        }

        private void OnWaxDied(Wax wax)
        {
            int sampleTier = wax.Definition.SampleTier;
            if (sampleTier >= 1 && sampleTier <= 5) this.samples[sampleTier]++;
            this.Kills++;
            // Every kill pays exactly its wax's bounty, the same on every map (WaxDefinition.ResourceDrop).
            this.Resources += wax.Definition.ResourceDrop;
        }

        private void OnWallDestroyed(Wall destroyed)
        {
            if (this.IsOver) return;
            this.pending.Clear();
            if (this.storm != null) this.storm.Stop();
            // Losing a campaign map still pays its fixed share of linh kiện.
            if (this.UpgradesNeedWorkshop) this.PartsEarned = TowerWorkshop.Earn(false);
            SetPhase(LevelPhase.Lost);
        }

        private void SetPhase(LevelPhase phase)
        {
            this.Phase = phase;
            // Structures fight during the day only (GDD 3.2). At night a fortifier would otherwise
            // heal the wall for free and make repairs pointless. The structures themselves stay enabled,
            // so they can still be upgraded and sold at night.
            this.wall.StructureRepairAllowed = phase == LevelPhase.Day;
            // The picked speed only runs the day's fight: nights and the end screens run at ×1, and the next
            // day goes back to the speed picked, without asking again.
            ApplyTimeScale();
            PhaseChanged?.Invoke(phase);
        }

        // ---------- building (night only, GDD 4.5) ----------

        public bool CanAfford(int cost) => this.Resources >= cost;

        // Pays for a player ability (airstrike, lightning storm) in the day's fight. False if it can't be afforded.
        public bool SpendOnAbility(int cost)
        {
            if (cost <= 0) return true;
            if (this.IsOver || !CanAfford(cost)) return false;
            this.Resources -= cost;
            return true;
        }

        // How long a new (or rebuilt) structure, and an upgrade, take to go up before they work.
        [SerializeField, Min(0f)] private float buildSeconds = 1.2f;
        [SerializeField, Min(0f)] private float upgradeSeconds = 1f;
        // Every day held, the wall gets back this share of its maximum health, never past the maximum.
        [SerializeField, Range(0f, 1f)] private float wallHealPerDay = 0.1f;

        // False until the research the option needs is done (GDD 4.9: structures unlocked by research).
        public bool IsUnlocked(LevelDefinition.BuildOption option) => option != null && this.Research.Has(option.research);

        public bool Build(BuildPlot plot, LevelDefinition.BuildOption option)
        {
            int cost = option.prefab.Definition.BuildCost;
            if (!this.CanBuild || !IsUnlocked(option) || !plot.IsEmpty || !CanAfford(cost)) return false;

            this.Resources -= cost;
            PlaceStructure(plot, option).StartConstruction(this.buildSeconds);
            return true;
        }

        private Structure PlaceStructure(BuildPlot plot, LevelDefinition.BuildOption option)
        {
            Structure structure = Instantiate(option.prefab, plot.TowerPivot, Quaternion.identity);
            // Some maps paint bigger clearings; the structure grows to fill them (muzzles follow the transform).
            structure.transform.localScale *= plot.StructureScale;
            structure.SetMapRangeScale(this.Definition.TowerRangeScale);
            // The bar under it: how many storm bolts it can still take.
            if (structure.GetComponent<StructureHealthBar>() == null) structure.gameObject.AddComponent<StructureHealthBar>();
            plot.Place(structure, option.label, option.prefab.Definition.BuildCost);
            return structure;
        }

        public bool Upgrade(BuildPlot plot)
        {
            Structure structure = plot.Occupant;
            if (!this.CanBuild || structure == null || !structure.CanUpgrade) return false;
            // No level past what the workshop has opened for this tower.
            if (!this.IsUpgradeOpen(structure)) return false;
            int cost = structure.NextUpgradeCost;
            if (!CanAfford(cost)) return false;

            this.Resources -= cost;
            if (!structure.Upgrade()) return false;
            structure.StartConstruction(this.upgradeSeconds);
            return true;
        }

        // Rubble is cleared for free and gives nothing back (GDD 4.5).
        public int SellValue(BuildPlot plot) =>
            plot.Occupant != null && plot.Occupant.State == StructureState.Rubble ? 0 : Mathf.RoundToInt(plot.BuildCost * this.Definition.SellRefund);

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

        // ---------- squads (night only, GDD 4.6) ----------

        public bool HasSquadRoom => this.squads.Count < this.maxSquads;

        // There is one squad of each type at most.
        public Squad SquadOf(SquadDefinition type)
        {
            foreach (Squad squad in this.squads)
            {
                if (squad != null && squad.Definition == type) return squad;
            }
            return null;
        }

        public bool HasSquadOf(SquadDefinition type) => SquadOf(type) != null;

        // A squad type can be trained once its research is done (GDD 4.6: no squads at the campaign's start).
        public bool IsUnlocked(SquadDefinition type) => type != null && this.Research.Has(type.Research);

        // This map has squad posts and at least one type is researched.
        public bool HasSquads
        {
            get
            {
                if (this.squadPosts.Length == 0) return false;
                foreach (Squad prefab in this.squadPrefabs)
                {
                    if (prefab != null && IsUnlocked(prefab.Definition)) return true;
                }
                return false;
            }
        }

        // The free post a new squad of `type` takes: the first of its own kind in the layout's order, else any.
        public SquadPost FreePostFor(SquadDefinition type)
        {
            if (type == null) return null;
            SquadPost any = null;
            foreach (SquadPost post in this.squadPosts)
            {
                if (post == null || !post.IsFree) continue;
                if (post.Kind == type.PostKind) return post;
                if (any == null) any = post;
            }
            return any;
        }

        public bool CanTrain(Squad prefab) =>
            prefab != null && IsUnlocked(prefab.Definition) && this.CanBuild && this.HasSquadRoom && CanAfford(prefab.Definition.TrainCost)
            && !HasSquadOf(prefab.Definition) && FreePostFor(prefab.Definition) != null;

        // Trains a new squad at rank 1 (GDD 4.5) and stands it on a free post.
        public Squad Train(Squad prefab)
        {
            if (!CanTrain(prefab)) return null;
            this.Resources -= prefab.Definition.TrainCost;
            Squad squad = Join(prefab, FreePostFor(prefab.Definition));
            this.justTrained.Add(squad);
            return squad;
        }

        // The squads bought this night: until the day begins a purchase can be taken back for all it cost.
        private readonly HashSet<Squad> justTrained = new HashSet<Squad>();

        public bool CanUndoTrain(Squad squad) => squad != null && this.CanBuild && this.justTrained.Contains(squad) && this.squads.Contains(squad);

        // Takes back a squad bought by mistake: it leaves, its post is free again and the price comes back.
        public bool UndoTrain(Squad squad)
        {
            if (!CanUndoTrain(squad)) return false;
            this.justTrained.Remove(squad);
            this.Resources += squad.Definition.TrainCost;
            Dismiss(squad);
            return true;
        }

        private void Dismiss(Squad squad)
        {
            this.squads.Remove(squad);
            squad.RankChanged -= GuardWall;
            this.wall.SetGuard(squad, 0f);
            squad.Station(null);
            Destroy(squad.gameObject);
        }

        // What it costs to heal `squad` fully and replace its fallen soldiers; 0 when it is unhurt or gone.
        public int HealCost(Squad squad)
        {
            if (squad == null || squad.IsWiped || squad.MaxHp <= 0f) return 0;
            float lost = 1f - Mathf.Clamp01(squad.Hp / squad.MaxHp);
            return lost < 1e-4f ? 0 : Mathf.Max(1, Mathf.CeilToInt(squad.Definition.TrainCost * this.squadHealShare * lost - 1e-3f));
        }

        // Heals `squad` and replaces its fallen soldiers, at night (GDD 4.5). It keeps its rank.
        public bool HealSquad(Squad squad)
        {
            int cost = HealCost(squad);
            if (!this.CanBuild || cost <= 0 || !CanAfford(cost) || !this.squads.Contains(squad)) return false;

            this.Resources -= cost;
            squad.Heal();
            return true;
        }

        // Whether `squad` can be sent somewhere else now: any time, day or night.
        public bool CanMoveSquad(Squad squad) =>
            squad != null && !squad.IsWiped && this.squads.Contains(squad) && (this.Phase == LevelPhase.Night || this.Phase == LevelPhase.Day);

        // Sends a squad walking along the road to another free post, day or night.
        public bool MoveSquad(Squad squad, SquadPost post)
        {
            if (!CanMoveSquad(squad) || post == null || !post.IsFree || !post.Accepts(squad)) return false;
            return squad.WalkTo(post);
        }

        // Sends a squad to the place on a road at `point`, off the marked posts. False when no road is that close,
        // or another squad stands (or is heading) there.
        public bool MoveSquadTo(Squad squad, Vector2 point, float reach)
        {
            if (!CanMoveSquad(squad)) return false;
            RoadLine road = this.Roads.Nearest(point, out float distance, out float offRoad);
            if (road == null || offRoad > reach) return false;
            distance = KeepOffEnds(road, distance);
            Vector2 spot = road.PointAt(distance);
            foreach (Squad other in this.squads)
            {
                if (other != null && other != squad && other.Post != null && Vector2.Distance(other.Post.Position, spot) < SquadLength) return false;
            }
            SquadPost post = SquadPost.ForOneStay(spot, ByTheWall(road, distance));
            if (MoveSquad(squad, post)) return true;
            Destroy(post.gameObject);
            return false;
        }

        private Squad Join(Squad prefab, SquadPost post)
        {
            Squad squad = Instantiate(prefab, post != null ? (Vector3)post.Position : Vector3.zero, Quaternion.identity);
            squad.name = prefab.Definition.DisplayName;
            squad.Enter(this);
            squad.Station(post);
            // Campaign maps: the rank comes from the menu's workshop, not from experience.
            if (UpgradesNeedWorkshop && this.workshop != null) squad.FixRank(this.workshop.SquadRankOf(prefab.Definition.name));
            this.squads.Add(squad);
            GuardWall(squad);
            squad.RankChanged += GuardWall;
            squad.Removed += Forget;
            SquadJoined?.Invoke(squad);
            return squad;
        }

        // Wax never strike the squads on the wall, only the wall under them, so their health counts as the wall's:
        // all of it, growing with their rank.
        private void GuardWall(Squad squad)
        {
            if (squad.Definition.PostKind == SquadPostKind.Wall) this.wall.SetGuard(squad, squad.IsWiped ? 0f : squad.MaxHp);
        }

        // The squads saved when the last map was won, standing on free posts. An older save can hold several of a
        // type: the one with the most XP comes along. A type with no prefab here,
        // or with no free post left, stays behind (and is gone from the roster once this map is won).
        private void BringSquads()
        {
            List<SquadRoster.Entry> saved = SquadRoster.Load();
            foreach (SquadRoster.Entry entry in saved)
            {
                if (!this.HasSquadRoom) break;
                Squad prefab = System.Array.Find(this.squadPrefabs, p => p != null && p.Definition != null && p.Definition.name == entry.type);
                if (prefab != null && (!IsUnlocked(prefab.Definition) || HasSquadOf(prefab.Definition))) continue;
                SquadPost post = prefab != null ? FreePostFor(prefab.Definition) : null;
                if (post == null)
                {
                    Debug.LogWarning("LevelRun: no place for the saved " + entry.type + " squad on this map", this);
                    continue;
                }
                int xp = entry.xp;
                foreach (SquadRoster.Entry other in saved)
                {
                    if (other.type == entry.type) xp = Mathf.Max(xp, other.xp);
                }
                Join(prefab, post).Restore(xp);
            }
        }

        // A squad deleted from outside (by hand in the Hierarchy) no longer counts, nor lends the wall its health.
        private void Forget(Squad squad)
        {
            if (this.squads.Remove(squad) && this.wall != null) this.wall.SetGuard(squad, 0f);
        }

        // A squad that lost every soldier leaves at dusk, freeing its post and its place (GDD 4.9: its rank is lost).
        private void DismissWipedSquads()
        {
            for (int i = this.squads.Count - 1; i >= 0; i--)
            {
                Squad squad = this.squads[i];
                if (squad != null && !squad.IsWiped) continue;
                if (squad != null) Dismiss(squad);
                else this.squads.RemoveAt(i);
            }
        }

        // ---------- wall ----------

        public int RepairCost => Mathf.CeilToInt((this.wall.MaxHp - this.wall.Hp) * this.Definition.RepairCostPerHp);
        public bool CanUpgradeWall => this.WallLevel < this.Definition.WallLevels.Length - 1;
        public int WallUpgradeCost => this.CanUpgradeWall ? this.Definition.WallLevels[this.WallLevel + 1].cost : 0;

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
            this.wall.Reinforce(this.Definition.WallLevels[this.WallLevel].maxHp);
            WallLevelChanged?.Invoke(this.WallLevel);
            return true;
        }

        // ---------- time ----------

        public void SetPaused(bool pause)
        {
            this.paused = pause;
            ApplyTimeScale();
        }

        // The speed picked for the day's fight; kept for the next days (and maps, in the campaign).
        public void SetSpeed(float newSpeed)
        {
            this.speed = newSpeed;
            if (this.UpgradesNeedWorkshop)
            {
                PlayerPrefs.SetFloat(SpeedKey, newSpeed);
                PlayerPrefs.Save();
            }
            ApplyTimeScale();
        }

        private void ApplyTimeScale()
        {
            Time.timeScale = this.paused ? 0f : this.Phase == LevelPhase.Day ? this.speed : 1f;
        }
    }
}
