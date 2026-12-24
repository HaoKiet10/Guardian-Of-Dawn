using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // A squad of soldiers (GDD 4.6). The squad prefab holds its soldiers as children (instances of the
    // Soldier prefab), so they show and can be moved in the editor; the squad takes them over on Start.
    // A squad with no soldier children (one put together in code) spawns MemberCount of them instead.
    //
    // Every soldier has his own health, an equal share of the squad's: a hit costs only the one it lands on,
    // and he falls when his own runs out. The squad's health is what its soldiers have left together.
    //
    // On a map the squad stands and walks on the road only (RoadLine): its soldiers line up across it, and each
    // walks there on his own feet. A squad placed without a level keeps its simple row and walks straight.
    //
    // Rank (GDD 4.9): the squad earns XP by its role (SquadDefinition) and climbs to rank 2 and 3,
    // each adding a little health and damage. A wiped squad loses its rank.
    public class Squad : MonoBehaviour
    {
        [SerializeField] private SquadDefinition definition;
        // Only for a squad without soldier children: what it spawns. Root with Soldier and SoldierAnimator,
        // and a "Body" child holding the SpriteRenderer and Animator. Empty = the same object built in code.
        [SerializeField] private Soldier soldierPrefab;
        // Tells the squad when a wave starts and ends. Empty = the one in the scene, if any.
        [SerializeField] private LevelRun run;

        private readonly List<Soldier> members = new List<Soldier>();
        private int startCount;
        // Where each soldier stands in the squad, so a replacement takes a fallen one's place.
        private readonly List<Place> places = new List<Place>();

        private class Place
        {
            public Soldier soldier;
            public string name;
            public int sortingOrder;
            // Where he is on the road: distance along the line and lane; and how long he waits before setting off.
            public float at;
            public float lane;
            public float wait;
        }

        // The road the squad is on (null without a level): its own place there, and where it is going.
        private RoadLine road;
        private float roadAt;
        private float roadGoal;
        // -1 when the line runs against the way the row was formed, so nobody has to change sides.
        private float side = 1f;
        // Lanes close to a file while walking far, and how fast a soldier changes lane.
        private const float FileWidth = 0.55f;
        private const float LaneSpeed = 0.5f;
        private const float SetOffGap = 0.22f;
        // A post further than this from every road is not on one.
        private const float RoadReach = 0.75f;

        private RepairCrew crew;
        // Giữ vững: until then nobody here can be hurt, and nothing gets past.
        private float holdUntil = float.NegativeInfinity;
        public bool IsHolding => Time.time < this.holdUntil;
        public void HoldFor(float seconds) => this.holdUntil = Mathf.Max(this.holdUntil, Time.time + seconds);

        // Giữ vững: how far out its wall of light stops the wax, along the road and (times WallSquash) up the
        // screen. The wax already inside are thrown back out of it.
        public const float WallSquash = 0.62f;
        private float wallReach;
        public void HoldFor(float seconds, float reach)
        {
            HoldFor(seconds);
            this.wallReach = reach;
            foreach (Wax wax in WaxRegistry.Waxes)
            {
                if (!wax.IsTargetable || wax.State != WaxState.Walking || wax.Definition.IsBoss || !BeforeTheWall(wax, 0f, out float distance)) continue;
                wax.KnockBack((reach - distance) * (wax.Definition.IsLarge ? 2f : 1f));
            }
        }

        // On the side the wax come from, and no further from the squad than its wall of light.
        private bool BeforeTheWall(Wax wax, float slack, out float distance)
        {
            Vector2 way = wax.transform.position - this.transform.position;
            distance = new Vector2(way.x, way.y / WallSquash).magnitude;
            return distance <= this.wallReach + slack && Vector2.Dot(way, WaxSide) > 0f;
        }
        // A blow that did nothing because the squad is holding, and where it came from.
        public event System.Action<Vector2> Shielded;
        internal void OnShielded(Vector2 from) => Shielded?.Invoke(from);
        private int xp;
        private int rank = 1;
        private int membersAtDawn;

        private static readonly List<Squad> all = new List<Squad>();
        // Every squad in the scene, in the order they appeared (the HUD gives each one a card).
        public static IReadOnlyList<Squad> All => all;

        public SquadDefinition Definition => this.definition;
        // The level this squad fights in, or null (a squad placed on its own, as in tests).
        public LevelRun Run => this.run;
        public IReadOnlyList<Soldier> Members => this.members;
        public int AliveCount => this.members.Count;
        // How many soldiers the squad started the level with.
        public int StartCount => this.startCount;
        public bool IsWiped => this.startCount > 0 && this.members.Count == 0;
        public float Hp
        {
            get
            {
                float total = 0f;
                bool full = this.members.Count == this.startCount;
                foreach (Soldier soldier in this.members)
                {
                    total += soldier.Hp;
                    full &= soldier.Hp >= this.MaxHpEach;
                }
                return full ? this.MaxHp : total;
            }
        }
        // One soldier's own health when he is unhurt.
        public float MaxHpEach => this.MaxHp / Mathf.Max(1, this.startCount);
        // 0..1: the health of the soldier in place `index` of the row, 0 once he fell.
        public float HealthShare(int index)
        {
            if (index < 0 || index >= this.places.Count) return 0f;
            Soldier soldier = this.places[index].soldier;
            return soldier != null && soldier.IsAlive ? Mathf.Clamp01(soldier.Hp / this.MaxHpEach) : 0f;
        }
        public float MaxHp => this.definition != null ? this.definition.MaxHpAt(this.rank) : 0f;
        // Damage of one soldier's shot at the squad's rank.
        public float Damage => (this.definition != null ? this.definition.DamageAt(this.rank) : 0f) * (this.IsBoosted ? this.boostFactor : 1f);

        // Tiếp tế (SupplyDrop): a crate dropped to the squad raises its damage by a factor for a while.
        private float boostFactor = 1f;
        private float boostUntil = float.NegativeInfinity;
        public bool IsBoosted => Time.time < this.boostUntil;
        public float BoostLeft => Mathf.Max(0f, this.boostUntil - Time.time);

        // Multiplies the damage by `factor` for `seconds`; a second boost keeps the stronger factor and the later end.
        public void Boost(float factor, float seconds)
        {
            this.boostFactor = this.IsBoosted ? Mathf.Max(this.boostFactor, factor) : factor;
            this.boostUntil = Mathf.Max(this.boostUntil, Time.time + seconds);
        }
        public int Xp => this.xp;
        public int Rank => this.rank;
        // The rank was opened in the menu's workshop (campaign maps): the squad starts at it and earns no XP.
        public bool RankFixed { get; private set; }
        public bool IsMaxRank => this.rank >= SquadDefinition.MaxRank;
        // Where the squad stands (or is walking to), or null (a squad placed by hand, as in tests).
        public SquadPost Post { get; private set; }
        // True while the squad walks to its post; its soldiers hold fire until they get there.
        public bool IsMoving { get; private set; }
        // Công binh: the plot it is rebuilding in the day, or null.
        public BuildPlot Rebuilding => this.crew != null ? this.crew.Rebuilding : null;
        public RepairCrew Crew => this.crew;

        // The wax it is stopping right now, the longest held first, and the soldier fighting each.
        private readonly List<Wax> blocked = new List<Wax>();
        private readonly Dictionary<Wax, Soldier> foes = new Dictionary<Wax, Soldier>();
        // A stopped wax can be this much further off than the block radius before it gets loose.
        private const float BlockSlack = 0.3f;

        // Wall health repaired toward the next XP point.
        private float repairedTowardXp;

        // Raised when the squad gains or loses a rank.
        public event System.Action<Squad> RankChanged;
        // Raised when the squad's health changes (a hit, or a rank up raising it).
        public event System.Action<Squad> HealthChanged;

        // Raised when the last soldier dies (GDD 4.9: the squad loses its rank).
        public event System.Action<Squad> Wiped;
        // Raised when its object goes away, also when someone deletes it in the Hierarchy.
        public event System.Action<Squad> Removed;

        // Awake, not Start: the soldiers' Start reads the definition Init gives them, and every Awake
        // runs before any Start.
        private void Awake()
        {
            if (this.definition == null)
            {
                Debug.LogError("Squad is missing definition", this);
                enabled = false;
                return;
            }
            GatherMembers();
            if (this.members.Count == 0) SpawnMembers();
            this.startCount = this.members.Count;
            foreach (Soldier soldier in this.members)
            {
                SpriteRenderer body = soldier.GetComponentInChildren<SpriteRenderer>(true);
                this.places.Add(new Place
                {
                    soldier = soldier,
                    name = soldier.name,
                    sortingOrder = body != null ? body.sortingOrder : 0,
                });
                soldier.Fill();
            }
            if (this.definition.TowerRepairPerSecond > 0f || this.definition.RebuildSeconds > 0f) this.crew = this.gameObject.AddComponent<RepairCrew>();
            SoldierLook look = this.definition.LookAt(1);
            if (look != null && look.Effects != null && look.Effects.Flag.Length > 0) this.gameObject.AddComponent<SquadFlag>();
            this.membersAtDawn = this.members.Count;
        }

        private void Start()
        {
            if (this.definition == null) return;
            if (this.run == null) this.run = FindAnyObjectByType<LevelRun>();
            if (this.run != null) this.run.PhaseChanged += OnPhaseChanged;
        }

        private void OnEnable()
        {
            if (!all.Contains(this)) all.Add(this);
        }

        private void OnDisable()
        {
            all.Remove(this);
        }

        private void OnDestroy()
        {
            if (this.run != null) this.run.PhaseChanged -= OnPhaseChanged;
            if (this.Post != null && this.Post.Occupant == this) this.Post.SetOccupant(null);
            Removed?.Invoke(this);
        }

        // The level this squad fights in, told before it is stationed.
        internal void Enter(LevelRun level)
        {
            if (this.run == null) this.run = level;
        }

        // Stands the squad on `post` at once (null leaves it where it is, off any post), freeing the post it had.
        public void Station(SquadPost post)
        {
            Claim(post);
            StopMoving();
            if (this.crew != null) this.crew.Recall();
            if (post == null) return;
            this.transform.position = post.Position;
            TakeRoad(FullRoad());
            this.side = 1f;
            for (int i = 0; i < this.places.Count; i++)
            {
                Place place = this.places[i];
                Vector2 slot = Slot(i, false);
                place.at = this.roadAt + slot.x;
                place.lane = slot.y;
                place.wait = 0f;
                if (!Stands(place)) continue;
                if (this.road != null) place.soldier.transform.position = this.road.At(place.at, place.lane);
                else place.soldier.transform.localPosition = FormationOffset(i, this.places.Count, this.definition);
                place.soldier.SetVelocity(Vector2.zero);
            }
        }

        // Sends the squad walking to `post` along the roads (GDD 4.6). The post is taken now,
        // so no other squad heads there meanwhile. False, and nothing changes, when no road leads there.
        public bool WalkTo(SquadPost post)
        {
            if (post == null) return false;
            RoadLine way = this.road != null ? this.run.Roads.Journey(this.transform.position, post.Position) : null;
            if (this.road != null && way == null) return false;
            Claim(post);
            if (this.crew != null) this.crew.Recall();
            this.IsMoving = true;
            if (way == null) return true;
            TakeRoad(way);
            this.roadGoal = way.Project(post.Position, out _);
            // The ones in front set off first.
            bool forward = this.roadGoal >= this.roadAt;
            var order = new List<Place>(this.places);
            order.Sort((a, b) => forward ? b.at.CompareTo(a.at) : a.at.CompareTo(b.at));
            for (int i = 0; i < order.Count; i++) order[i].wait = i * SetOffGap;
            return true;
        }

        // ── on the road ──

        private RoadLine FullRoad()
        {
            if (this.run == null || this.run.Roads == null) return null;
            RoadLine line = this.run.Roads.Nearest(this.transform.position, out _, out float offRoad);
            return offRoad <= RoadReach ? line : null;
        }

        // Counts everyone's place along `line` from now on, without moving anybody.
        private void TakeRoad(RoadLine line)
        {
            this.road = line;
            if (line == null) return;
            this.roadAt = this.roadGoal = line.Project(this.transform.position, out _);
            float along = 0f;
            for (int i = 0; i < this.places.Count; i++)
            {
                Place place = this.places[i];
                if (!Stands(place)) continue;
                FindPlace(place);
                along += place.lane * Slot(i, false).y * this.side;
            }
            this.side = along < 0f ? -1f : 1f;
        }

        private void FindPlace(Place place)
        {
            if (this.road == null) return;
            Vector2 at = place.soldier.transform.position;
            place.at = this.road.Project(at, out _);
            place.lane = this.road.LaneOf(at, place.at);
        }

        // In the row and at his post: alive, and not off mending a tower.
        private bool Stands(Place place) => place.soldier != null && place.soldier.IsAlive && !place.soldier.IsAway;

        // A soldier's place from the squad's: along the road, and lane.
        private Vector2 Slot(int index, bool walking)
        {
            Vector2 offset = FormationOffset(index, this.places.Count, this.definition);
            return new Vector2(offset.y, offset.x * this.side * (walking ? FileWidth : 1f));
        }

        // Every soldier walks one frame toward his place in the row; true once all are there.
        private bool StepRow(float delta)
        {
            bool settled = true;
            for (int i = 0; i < this.places.Count; i++)
            {
                Place place = this.places[i];
                if (!Stands(place)) continue;
                Vector2 before = this.road.At(place.at, place.lane);
                if (place.wait > 0f)
                {
                    place.wait -= delta;
                    settled = false;
                    place.soldier.transform.position = before;
                    continue;
                }
                float left = this.roadGoal + Slot(i, false).x - place.at;
                float lane = Slot(i, Mathf.Abs(left) > 0.5f).y;
                place.at = Mathf.MoveTowards(place.at, place.at + left, this.definition.MoveSpeed * delta);
                place.lane = Mathf.MoveTowards(place.lane, lane, LaneSpeed * delta);
                Vector2 now = this.road.At(place.at, place.lane);
                place.soldier.transform.position = now;
                place.soldier.SetVelocity(delta > 0f ? (now - before) / delta : Vector2.zero);
                if (Mathf.Abs(this.roadGoal + Slot(i, false).x - place.at) > 0.005f || Mathf.Abs(Slot(i, false).y - place.lane) > 0.005f) settled = false;
            }
            return settled;
        }

        // Off to a job (RepairCrew walks him from here), and back in the row from wherever he stands.
        internal void Release(Soldier soldier) => soldier.IsAway = true;

        internal void TakeBack(Soldier soldier)
        {
            if (soldier == null || !soldier.IsAway) return;
            soldier.IsAway = false;
            soldier.SetVelocity(Vector2.zero);
            Place place = this.places.Find(p => p.soldier == soldier);
            if (place != null) FindPlace(place);
        }

        internal RoadLine Road => this.road;

        // Which way the wax come from: back up the road, or away from the wall for a squad without one.
        public Vector2 WaxSide
        {
            get
            {
                if (this.road != null) return -this.road.DirectionAt(this.roadAt);
                Wall wall = this.run != null ? this.run.Wall : null;
                Vector2 away = wall != null ? (Vector2)(this.transform.position - wall.transform.position) : Vector2.zero;
                return away.sqrMagnitude > 0.01f ? away.normalized : Vector2.left;
            }
        }
        // Soldiers standing in the row right now.
        public int PresentCount
        {
            get
            {
                int count = 0;
                foreach (Soldier soldier in this.members) if (!soldier.IsAway) count++;
                return count;
            }
        }

        private void Claim(SquadPost post)
        {
            if (this.Post != null && this.Post.Occupant == this) this.Post.SetOccupant(null);
            this.Post = post;
            if (post != null) post.SetOccupant(this);
        }

        private void Update()
        {
            if (this.definition == null || this.Post == null) return;
            if (IsWiped)
            {
                StopMoving();
                return;
            }
            if (this.IsMoving)
            {
                if (this.road == null)
                {
                    if (StepTo(this.Post.Position)) StopMoving();
                    return;
                }
                this.roadAt = Mathf.MoveTowards(this.roadAt, this.roadGoal, this.definition.MoveSpeed * Time.deltaTime);
                this.transform.position = this.road.PointAt(this.roadAt);
                if (!StepRow(Time.deltaTime) || this.roadAt != this.roadGoal) return;
                StopMoving();
                this.transform.position = this.Post.Position;
                TakeRoad(FullRoad());
                return;
            }
            if (this.road != null)
            {
                StepRow(Time.deltaTime);
                // The roads run to the wall, so the wax come from behind their direction.
                Vector2 upRoad = -this.road.DirectionAt(this.roadAt);
                foreach (Soldier soldier in this.members) if (soldier.Animator != null) soldier.Animator.Watch(upRoad);
            }
            if (InDayFight && this.definition.WallRepairPerSecond > 0f) RepairWall();
        }

        // The day's fight is on and the squad belongs to a level.
        internal bool InDayFight => this.run != null && this.run.Phase == LevelPhase.Day && !this.run.IsOver;

        // Walks one frame toward `to`; true once there.
        private bool StepTo(Vector2 to)
        {
            Vector2 at = this.transform.position;
            Vector2 next = Vector2.MoveTowards(at, to, this.definition.MoveSpeed * Time.deltaTime);
            this.transform.position = next;
            Vector2 velocity = Time.deltaTime > 0f ? (next - at) / Time.deltaTime : Vector2.zero;
            foreach (Soldier soldier in this.members) soldier.SetVelocity(velocity);
            return (to - next).sqrMagnitude < 1e-6f;
        }

        // ── role (GDD 4.6) ──

        // How many wax the squad can stop at once: fewer as its soldiers fall or leave for a job. Giữ vững: all.
        public int BlockCapacity
        {
            get
            {
                if (this.definition == null || this.definition.BlocksPerSoldier <= 0 || this.PresentCount == 0) return 0;
                return this.IsHolding ? int.MaxValue : this.definition.BlocksPerSoldier * this.PresentCount;
            }
        }

        public bool IsBlocking
        {
            get
            {
                DropLost();
                return this.blocked.Count > 0;
            }
        }

        // The wax it has held the longest, or null.
        public Wax HeldWax => IsBlocking ? this.blocked[0] : null;

        // The squad stopping `wax`, or null when its way is free.
        public static Squad BlockerOf(Wax wax)
        {
            foreach (Squad squad in all)
            {
                if (squad.Blocks(wax)) return squad;
            }
            return null;
        }

        // Stops `wax` if it is close enough and a soldier is free for it; one already stopped stays stopped.
        private bool Blocks(Wax wax)
        {
            int capacity = BlockCapacity;
            if (capacity <= 0) return false;
            if (!CanHold(wax, this.blocked.Contains(wax) ? BlockSlack : 0f)) return false;
            DropLost();
            // The first ones stopped are the last to get loose when a soldier falls.
            while (this.blocked.Count > capacity) LetGo(this.blocked.Count - 1);
            if (this.blocked.Contains(wax)) return true;
            if (this.blocked.Count >= capacity) return false;
            this.blocked.Add(wax);
            return true;
        }

        // Forgets the wax that died or got away.
        private void DropLost()
        {
            for (int i = this.blocked.Count - 1; i >= 0; i--)
            {
                if (!CanHold(this.blocked[i], BlockSlack)) LetGo(i);
            }
        }

        private void LetGo(int index)
        {
            Wax wax = this.blocked[index];
            this.blocked.RemoveAt(index);
            // A destroyed wax is still a key here.
            if (!ReferenceEquals(wax, null)) this.foes.Remove(wax);
        }

        // The soldier `wax` fights: the one it met, until he falls or leaves; then the closest with a hand free.
        public Soldier FoeOf(Wax wax)
        {
            if (this.foes.TryGetValue(wax, out Soldier foe) && foe != null && foe.IsAlive && !foe.IsAway) return foe;
            Soldier best = null;
            float bestScore = float.PositiveInfinity;
            foreach (Soldier soldier in this.members)
            {
                if (soldier.IsAway) continue;
                int busy = 0;
                foreach (KeyValuePair<Wax, Soldier> pair in this.foes) if (pair.Value == soldier && pair.Key != wax) busy++;
                float score = Vector2.Distance(wax.transform.position, soldier.transform.position)
                              + 100f * Mathf.Max(0, busy + 1 - this.definition.BlocksPerSoldier);
                if (score >= bestScore) continue;
                best = soldier;
                bestScore = score;
            }
            if (best != null) this.foes[wax] = best;
            return best;
        }

        // The wax `soldier` is fighting, the longest held first, or null.
        public Wax FoeFor(Soldier soldier)
        {
            DropLost();
            foreach (Wax wax in this.blocked) if (FoeOf(wax) == soldier) return wax;
            return null;
        }

        public bool Holds(Wax wax) => wax != null && this.blocked.Contains(wax) && CanHold(wax, BlockSlack);

        // The soldier in the way of a wax nobody can stop (a boss), within `reach`, or null.
        public static Soldier InTheWayOf(Vector2 at, float reach)
        {
            Soldier best = null;
            foreach (Squad squad in all)
            {
                Soldier near = squad.IsMoving ? null : squad.NearestSoldier(at);
                if (near == null) continue;
                float distance = Vector2.Distance(at, near.transform.position);
                if (distance > reach) continue;
                best = near;
                reach = distance;
            }
            return best;
        }

        // A squad walking to another post lets everything go. Its Giữ vững wall of light stops bosses too.
        private bool CanHold(Wax wax, float slack) =>
            wax != null && (wax.CanBeBlocked && !this.IsMoving && InArmsReach(wax, slack)
                            || this.IsHolding && wax.CanBeStopped && BeforeTheWall(wax, slack, out _));

        private bool InArmsReach(Wax wax, float slack) =>
            Vector2.Distance(this.transform.position, wax.transform.position) <= this.definition.BlockRadius + slack;

        // Close enough for a blow; the ones his wall of light keeps away he has to shoot.
        internal bool CanStrike(Wax wax) => InArmsReach(wax, BlockSlack);

        // The soldier in the row standing closest to `at`.
        public Soldier NearestSoldier(Vector2 at)
        {
            Soldier best = null;
            float bestDistance = float.PositiveInfinity;
            foreach (Soldier soldier in this.members)
            {
                if (soldier == null || soldier.IsAway) continue;
                float distance = Vector2.Distance(at, soldier.transform.position);
                if (distance >= bestDistance) continue;
                best = soldier;
                bestDistance = distance;
            }
            return best;
        }

        // Công binh: mends the wall while it stands at a post next to it.
        private void RepairWall()
        {
            Wall wall = this.run.Wall;
            if (!this.Post.NearWall || wall == null || wall.IsDestroyed || wall.Hp >= wall.MaxHp) return;
            float before = wall.Hp;
            wall.Heal(this.definition.WallRepairPerSecond * Time.deltaTime);
            if (this.definition.WallHpPerXp <= 0f) return;
            this.repairedTowardXp += wall.Hp - before;
            int earned = Mathf.FloorToInt(this.repairedTowardXp / this.definition.WallHpPerXp);
            if (earned <= 0) return;
            this.repairedTowardXp -= earned * this.definition.WallHpPerXp;
            AddXp(earned);
        }

        private void StopMoving()
        {
            if (!this.IsMoving) return;
            this.IsMoving = false;
            foreach (Soldier soldier in this.members) soldier.SetVelocity(Vector2.zero);
        }

        // Sets the rank bought in the workshop (TowerWorkshop), at full health; from then on no XP is earned.
        public void FixRank(int newRank)
        {
            if (this.definition == null) return;
            newRank = Mathf.Clamp(newRank, 1, SquadDefinition.MaxRank);
            this.RankFixed = true;
            this.xp = Mathf.Max(0, this.definition.XpFor(newRank));
            SetRank(newRank);
            foreach (Soldier soldier in this.members) soldier.Fill();
            HealthChanged?.Invoke(this);
        }

        // Brings back a squad's experience from an earlier map (GDD 4.9: rank carries over), at full health.
        public void Restore(int savedXp)
        {
            if (this.definition == null || this.RankFixed) return;
            this.xp = Mathf.Max(0, savedXp);
            SetRank(this.definition.RankFor(this.xp));
            foreach (Soldier soldier in this.members) soldier.Fill();
            HealthChanged?.Invoke(this);
        }

        // Full health and a new soldier for each one that fell; the rank stays (GDD 4.9). A wiped squad is past help.
        public void Heal()
        {
            if (this.definition == null || IsWiped) return;
            for (int i = 0; i < this.places.Count; i++)
            {
                Place place = this.places[i];
                if (this.members.Contains(place.soldier)) continue;
                Soldier soldier = NewSoldier();
                soldier.name = place.name;
                Vector2 slot = Slot(i, false);
                place.at = this.roadAt + slot.x;
                place.lane = slot.y;
                if (this.road != null) soldier.transform.position = this.road.At(place.at, place.lane);
                else soldier.transform.localPosition = FormationOffset(i, this.places.Count, this.definition);
                SpriteRenderer body = soldier.GetComponentInChildren<SpriteRenderer>();
                if (body != null) body.sortingOrder = place.sortingOrder;
                place.soldier = soldier;
                AddMember(soldier);
            }
            foreach (Soldier soldier in this.members) soldier.Fill();
            this.membersAtDawn = this.members.Count;
            HealthChanged?.Invoke(this);
        }

        private void OnPhaseChanged(LevelPhase phase)
        {
            if (phase == LevelPhase.Day) BeginWave();
            else if (phase == LevelPhase.Night || phase == LevelPhase.Won) EndWave();
        }

        // ── rank ──

        public void AddXp(int amount)
        {
            if (amount <= 0 || IsWiped || this.definition == null || this.RankFixed) return;
            this.xp += amount;
            int earned = this.definition.RankFor(this.xp);
            if (earned > this.rank) SetRank(earned);
        }

        // A soldier of this squad killed a wax.
        public void RegisterKill() => AddXp(this.definition != null ? this.definition.XpPerKill : 0);

        // The day's wax are coming: remember who stands, to tell a flawless wave.
        public void BeginWave() => this.membersAtDawn = this.members.Count;

        // The wave is over. A squad with someone still standing earns its survival XP.
        public void EndWave()
        {
            if (IsWiped || this.definition == null) return;
            int amount = this.definition.XpPerWave;
            if (this.members.Count >= this.membersAtDawn) amount += this.definition.XpFlawlessWave;
            AddXp(amount);
            this.membersAtDawn = this.members.Count;
        }

        private void SetRank(int newRank)
        {
            if (newRank == this.rank) return;
            float oldMax = MaxHpEach;
            this.rank = newRank;
            // A rank up raises everyone's health ceiling, and each one standing gets that much health on top.
            foreach (Soldier soldier in this.members) soldier.Raise(MaxHpEach - oldMax);
            RankChanged?.Invoke(this);
            HealthChanged?.Invoke(this);
        }

        // Takes `amount` from `hit`, the soldier that was struck, and from nobody else. Without one the blow is the
        // squad's: it goes through the row from the last soldier, each losing all he has before the next is hurt.
        public void TakeDamage(float amount, Soldier hit = null)
        {
            if (IsWiped || amount <= 0f || IsHolding) return;
            if (hit != null)
            {
                if (this.members.Contains(hit)) hit.Lose(amount);
            }
            else
            {
                while (amount > 0f && this.members.Count > 0)
                {
                    Soldier last = this.members[this.members.Count - 1];
                    float share = Mathf.Min(amount, last.Hp);
                    amount -= share;
                    last.Lose(share);
                    if (last.IsAlive) break;
                }
            }
            HealthChanged?.Invoke(this);
        }

        // The soldiers placed in the prefab or scene, in hierarchy order.
        private void GatherMembers()
        {
            foreach (Soldier soldier in GetComponentsInChildren<Soldier>(true))
            {
                AddMember(soldier);
            }
        }

        private void SpawnMembers()
        {
            int count = this.definition.MemberCount;
            for (int i = 0; i < count; i++)
            {
                Soldier soldier = NewSoldier();
                soldier.name = $"{this.definition.DisplayName} {i + 1}";
                soldier.transform.localPosition = FormationOffset(i, count, this.definition);
                // Soldiers standing lower in the row draw in front.
                SpriteRenderer body = soldier.GetComponentInChildren<SpriteRenderer>();
                if (body != null) body.sortingOrder = i % 2;

                AddMember(soldier);
            }
        }

        private Soldier NewSoldier() =>
            this.soldierPrefab != null ? Instantiate(this.soldierPrefab, this.transform, false) : BuildSoldier();

        private void AddMember(Soldier soldier)
        {
            soldier.Init(this, this.definition);
            soldier.Died += OnSoldierDied;
            this.members.Add(soldier);
        }

        // The same object as the Soldier prefab, for a squad placed without one.
        private Soldier BuildSoldier()
        {
            var go = new GameObject("Soldier");
            go.transform.SetParent(this.transform, false);
            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            body.AddComponent<SpriteRenderer>();
            body.AddComponent<Animator>();
            go.AddComponent<SoldierAnimator>(); // before Soldier, which looks it up in Awake
            return go.AddComponent<Soldier>();
        }

        // Soldiers stand in a small row, centred on the squad.
        public static Vector2 FormationOffset(int index, int count, SquadDefinition definition)
        {
            float x = (index - (count - 1) * 0.5f) * definition.Spacing;
            float y = (index % 2 == 0) ? 0f : -definition.RowDepth;
            return new Vector2(x, y);
        }

        private void OnSoldierDied(Soldier soldier)
        {
            soldier.Died -= OnSoldierDied;
            this.members.Remove(soldier);
            if (this.members.Count == 0)
            {
                Debug.Log(this.definition.DisplayName + " squad was wiped out", this);
                // A workshop rank is the squad type's, not this squad's: it is kept.
                if (!this.RankFixed)
                {
                    this.xp = 0;
                    SetRank(1);
                }
                Wiped?.Invoke(this);
            }
        }

        [ContextMenu("Test: add 10 XP")]
        private void TestXp() => AddXp(10);

        private void OnDrawGizmosSelected()
        {
            if (this.definition == null) return;

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(this.transform.position, this.definition.Range);
        }
    }
}
