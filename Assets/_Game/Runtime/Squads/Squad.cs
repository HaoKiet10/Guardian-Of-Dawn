using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // A squad of soldiers (GDD 4.6). The squad prefab holds its soldiers as children (instances of the
    // Soldier prefab), so they show and can be moved in the editor; the squad takes them over on Start.
    // A squad with no soldier children (one put together in code) spawns MemberCount of them instead.
    //
    // The soldiers share the squad's health. A hit on any soldier takes it from the squad, and a
    // soldier falls for every share of it lost: with 3 soldiers, one at 2/3 health, one at 1/3 and the
    // last at 0. The soldier whose hit crossed the line falls first.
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
            public Vector3 position;
            public int sortingOrder;
        }
        private float hp;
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
        public float Hp => this.hp;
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
        public bool IsMaxRank => this.rank >= SquadDefinition.MaxRank;
        // Where the squad stands (or is walking to), or null (a squad placed by hand, as in tests).
        public SquadPost Post { get; private set; }
        // True while the squad walks to its post; its soldiers hold fire until they get there.
        public bool IsMoving { get; private set; }
        // Công binh: the damaged structure's plot it is walking to or working on, or null.
        public BuildPlot RepairTarget => this.job;
        // Công binh: true while it stands at that structure and works on it.
        public bool IsRepairing { get; private set; }
        // How far it is with cooling down an overheated structure, 0 to 1.
        public float CoolingProgress => this.definition.CoolSeconds <= 0f ? 1f : Mathf.Clamp01(this.workTime / this.definition.CoolSeconds);
        // Raised when it finished one; true if it was overheated, false if it was a ruin.
        public event System.Action<Structure, bool> Repaired;

        // Thợ săn: the wax it is stopping right now.
        private readonly List<Wax> blocked = new List<Wax>();
        // A stopped wax can be this much further off than the block radius before it gets loose.
        private const float BlockSlack = 0.3f;

        // How close to a structure Công binh stand to work on it.
        private const float WorkDistance = 0.95f;
        private BuildPlot job;
        private float workTime;
        private bool rebuilt;
        private readonly List<Vector2> way = new List<Vector2>();
        private int wayIndex;
        private bool headingHome;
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
            this.hp = MaxHp;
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
                    position = soldier.transform.localPosition,
                    sortingOrder = body != null ? body.sortingOrder : 0,
                });
            }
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

        // Stands the squad on `post` at once (null leaves it where it is, off any post), freeing the post it had.
        public void Station(SquadPost post)
        {
            Claim(post);
            StopMoving();
            if (post != null) this.transform.position = post.Position;
        }

        // Sends the squad walking to `post` (GDD 4.6, moving in the day). The post is taken now, so no other
        // squad heads there meanwhile.
        public void WalkTo(SquadPost post)
        {
            if (post == null) return;
            Claim(post);
            // Công binh plan their way there once they are done.
            this.headingHome = false;
            if (!this.IsRepairing) this.IsMoving = true;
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
                if (this.IsRepairing) EndWork();
                return;
            }
            if (this.definition.RebuildSeconds > 0f && this.run != null)
            {
                if (GoOnRepairs()) return;
            }
            else if (this.IsMoving)
            {
                if (StepTo(this.Post.Position)) StopMoving();
                return;
            }
            if (InDayFight && this.definition.WallRepairPerSecond > 0f) RepairWall();
        }

        // The day's fight is on and the squad belongs to a level.
        private bool InDayFight => this.run != null && this.run.Phase == LevelPhase.Day && !this.run.IsOver;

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

        // How many wax the squad can stop at once: fewer as its soldiers fall.
        public int BlockCapacity => this.definition != null ? this.definition.BlocksPerSoldier * this.members.Count : 0;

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
            while (this.blocked.Count > capacity) this.blocked.RemoveAt(this.blocked.Count - 1);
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
                if (!CanHold(this.blocked[i], BlockSlack)) this.blocked.RemoveAt(i);
            }
        }

        // A squad walking to another post lets everything go.
        private bool CanHold(Wax wax, float slack) =>
            !this.IsMoving && wax != null && wax.CanBeBlocked &&
            Vector2.Distance(this.transform.position, wax.transform.position) <= this.definition.BlockRadius + slack;

        // The soldier standing closest to `at`: the one a stopped wax strikes.
        public Soldier NearestSoldier(Vector2 at)
        {
            Soldier best = null;
            float bestDistance = float.PositiveInfinity;
            foreach (Soldier soldier in this.members)
            {
                if (soldier == null) continue;
                float distance = Vector2.Distance(at, soldier.transform.position);
                if (distance >= bestDistance) continue;
                best = soldier;
                bestDistance = distance;
            }
            return best;
        }

        // Công binh: mends the wall while it stands at its place beside it.
        private void RepairWall()
        {
            Wall wall = this.run.Wall;
            if (wall == null || wall.IsDestroyed || wall.Hp >= wall.MaxHp) return;
            float before = wall.Hp;
            wall.Heal(this.definition.WallRepairPerSecond * Time.deltaTime);
            if (this.definition.WallHpPerXp <= 0f) return;
            this.repairedTowardXp += wall.Hp - before;
            int earned = Mathf.FloorToInt(this.repairedTowardXp / this.definition.WallHpPerXp);
            if (earned <= 0) return;
            this.repairedTowardXp -= earned * this.definition.WallHpPerXp;
            AddXp(earned);
        }

        // Công binh: in the day it goes out to the nearest ruined or overheated structure, wherever it is, repairs
        // it for free and takes the next one, or walks back to its place at the wall. False: standing there with
        // nothing to repair.
        private bool GoOnRepairs()
        {
            if (this.IsRepairing)
            {
                Work();
                return true;
            }
            if (this.job != null && (!InDayFight || !NeedsRepair(this.job))) this.job = null;
            if (this.job == null && InDayFight)
            {
                this.job = NearestDamaged();
                if (this.job != null) SetOut(this.job.Occupant.transform.position, WorkDistance);
            }
            if (this.job == null && !this.headingHome)
            {
                if (Vector2.Distance(this.transform.position, this.Post.Position) < 0.01f) return false;
                SetOut(this.Post.Position, 0f);
                this.headingHome = true;
            }
            if (!FollowWay()) return true;

            StopMoving();
            this.headingHome = false;
            if (this.job == null) return false;
            this.IsRepairing = true;
            this.workTime = 0f;
            this.rebuilt = false;
            foreach (Soldier soldier in this.members) soldier.SetWorking(true, this.job.Occupant.transform.position);
            return true;
        }

        private static bool NeedsRepair(BuildPlot plot) =>
            plot != null && plot.Occupant != null &&
            (plot.Occupant.State == StructureState.Rubble || plot.Occupant.State == StructureState.Overheated);

        private BuildPlot NearestDamaged()
        {
            BuildPlot best = null;
            float bestDistance = float.PositiveInfinity;
            foreach (BuildPlot plot in this.run.Plots)
            {
                if (!NeedsRepair(plot) || TakenByOthers(plot)) continue;
                float distance = Vector2.Distance(this.transform.position, plot.Occupant.transform.position);
                if (distance >= bestDistance) continue;
                best = plot;
                bestDistance = distance;
            }
            return best;
        }

        private bool TakenByOthers(BuildPlot plot)
        {
            foreach (Squad squad in all)
            {
                if (squad != this && !squad.IsWiped && squad.job == plot) return true;
            }
            return false;
        }

        // Plans the way along the roads to `to`, stopping `distance` short of it.
        private void SetOut(Vector2 to, float distance)
        {
            this.headingHome = false;
            this.way.Clear();
            this.wayIndex = 0;
            this.IsMoving = true;
            Vector2 at = this.transform.position;
            if (distance > 0f && Vector2.Distance(at, to) <= distance) return;
            foreach (Vector2 point in this.run.Roads.Find(at, to))
            {
                if (distance > 0f && Vector2.Distance(point, to) < distance)
                {
                    // The step that comes close enough: go only as far as the edge.
                    Vector2 outside = at - to;
                    Vector2 step = point - at;
                    float a = step.sqrMagnitude, b = Vector2.Dot(outside, step), c = outside.sqrMagnitude - distance * distance;
                    float t = a > 0f ? (-b - Mathf.Sqrt(Mathf.Max(0f, b * b - a * c))) / a : 0f;
                    this.way.Add(at + step * Mathf.Clamp01(t));
                    return;
                }
                this.way.Add(point);
                at = point;
            }
        }

        // Walks one frame along the way; true at its end.
        private bool FollowWay()
        {
            Vector2 from = this.transform.position;
            Vector2 at = from;
            float left = this.definition.MoveSpeed * Time.deltaTime;
            while (left > 0f && this.wayIndex < this.way.Count)
            {
                Vector2 next = Vector2.MoveTowards(at, this.way[this.wayIndex], left);
                left -= Vector2.Distance(at, next);
                at = next;
                if (at != this.way[this.wayIndex]) break;
                this.wayIndex++;
            }
            this.transform.position = at;
            Vector2 velocity = Time.deltaTime > 0f ? (at - from) / Time.deltaTime : Vector2.zero;
            foreach (Soldier soldier in this.members) soldier.SetVelocity(velocity);
            return this.wayIndex >= this.way.Count;
        }

        // A ruin goes up again at tier 0; an overheated structure cools down and keeps its tier.
        private void Work()
        {
            Structure structure = this.job != null ? this.job.Occupant : null;
            if (structure == null)
            {
                EndWork();
                return;
            }
            if (structure.State == StructureState.Rubble)
            {
                // Also when light struck it again before it was done.
                structure.Rebuild();
                structure.StartConstruction(this.definition.RebuildSeconds);
                this.rebuilt = true;
                return;
            }
            if (structure.State == StructureState.Overheated)
            {
                this.workTime += Time.deltaTime;
                if (this.workTime < this.definition.CoolSeconds) return;
                structure.CoolDown();
                Finish(structure, true);
                return;
            }
            if (structure.IsBuilding) return;
            if (this.rebuilt) Finish(structure, false);
            // The night cooled it down before the squad did.
            else EndWork();
        }

        private void Finish(Structure structure, bool cooled)
        {
            EndWork();
            AddXp(this.definition.XpPerRebuild);
            Repaired?.Invoke(structure, cooled);
        }

        private void EndWork()
        {
            this.IsRepairing = false;
            this.job = null;
            foreach (Soldier soldier in this.members) soldier.SetWorking(false, Vector2.zero);
        }

        // At dusk a squad still walking is put on its post (GDD 4.6: posts are set at night).
        private void ReturnToPost()
        {
            // Công binh finish what they are doing and walk back.
            if (this.definition.RebuildSeconds > 0f) return;
            if (this.Post != null) Station(this.Post);
        }

        private void StopMoving()
        {
            if (!this.IsMoving) return;
            this.IsMoving = false;
            foreach (Soldier soldier in this.members) soldier.SetVelocity(Vector2.zero);
        }

        // Brings back a squad's experience from an earlier map (GDD 4.9: rank carries over), at full health.
        public void Restore(int savedXp)
        {
            if (this.definition == null) return;
            this.xp = Mathf.Max(0, savedXp);
            SetRank(this.definition.RankFor(this.xp));
            this.hp = MaxHp;
            HealthChanged?.Invoke(this);
        }

        // Full health and a new soldier for each one that fell; the rank stays (GDD 4.9). A wiped squad is past help.
        public void Heal()
        {
            if (this.definition == null || IsWiped) return;
            foreach (Place place in this.places)
            {
                if (this.members.Contains(place.soldier)) continue;
                Soldier soldier = NewSoldier();
                soldier.name = place.name;
                soldier.transform.localPosition = place.position;
                SpriteRenderer body = soldier.GetComponentInChildren<SpriteRenderer>();
                if (body != null) body.sortingOrder = place.sortingOrder;
                place.soldier = soldier;
                AddMember(soldier);
            }
            this.hp = MaxHp;
            this.membersAtDawn = this.members.Count;
            HealthChanged?.Invoke(this);
        }

        private void OnPhaseChanged(LevelPhase phase)
        {
            if (phase == LevelPhase.Day) BeginWave();
            else if (phase == LevelPhase.Night || phase == LevelPhase.Won)
            {
                EndWave();
                ReturnToPost();
            }
        }

        // ── rank ──

        public void AddXp(int amount)
        {
            if (amount <= 0 || IsWiped || this.definition == null) return;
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
            float oldMax = MaxHp;
            this.rank = newRank;
            // A rank up raises the health ceiling, and the squad gets that much health on top.
            if (this.hp > 0f) this.hp = Mathf.Clamp(this.hp + MaxHp - oldMax, 0f, MaxHp);
            RankChanged?.Invoke(this);
            HealthChanged?.Invoke(this);
        }

        // Takes `amount` from the squad's health. `hit` is the soldier that was struck: he flinches, and
        // if this hit costs the squad a soldier, he is the one who falls.
        public void TakeDamage(float amount, Soldier hit = null)
        {
            if (IsWiped || amount <= 0f || this.hp <= 0f) return;

            this.hp = Mathf.Max(0f, this.hp - amount);
            HealthChanged?.Invoke(this);
            if (hit != null && this.members.Contains(hit)) hit.ShowHurt();
            else hit = null;

            int standing = StandingFor(this.hp);
            for (int guard = this.members.Count; this.members.Count > standing && guard > 0; guard--)
            {
                Soldier falls = hit ?? this.members[this.members.Count - 1];
                hit = null;
                falls.Kill();
            }
        }

        // How many soldiers are still on their feet at `hp`: one per started share of the health.
        private int StandingFor(float hp)
        {
            if (hp <= 0f) return 0;
            // The small margin keeps exactly 2/3 of the health at 2 soldiers despite float rounding.
            return Mathf.Clamp(Mathf.CeilToInt(hp / MaxHp * this.startCount - 1e-4f), 1, this.startCount);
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
                this.xp = 0;
                SetRank(1);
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
