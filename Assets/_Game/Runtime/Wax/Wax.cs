using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    public class Wax : MonoBehaviour
    {
        [SerializeField] private WaxDefinition definition;
        [SerializeField] private WaxPath path;
        [SerializeField] private float hp;
        [SerializeField] private float distanceTraveled = 0f;
        [SerializeField] private int nextWayPoint;
        [SerializeField] private WaxState state;

        private readonly List<StatusEffect> effects = new List<StatusEffect>();
        private readonly List<WaxTraitInstance> traits = new List<WaxTraitInstance>();
        private Vector2 moveDirection;
        private float holdTimeLeft;
        private Vector2 lurePoint;
        private float lureTimeLeft;
        private bool startPartway;
        // Set at the end of Start: from then on the wax stands on its path with its full hp. Before that (the
        // frame it is made in) it is registered but not set up, at 0 hp, so nothing may target or hit it.
        private bool started;
        private float healthScale = 1f;
        private float speedScale = 1f;
        // Sideways place on the road (units off the path's centre line, + = left of the walking direction), so a
        // group walks side by side instead of on top of each other. laneOffset is the offset applied right now:
        // it turns with the road at corners.
        private float lane;
        private bool hasLane;
        private Vector2 laneOffset;
        // Pushed back along the path (tesla tier 2); spent over a few frames so the shove is visible.
        private float knockbackLeft;
        private const float KnockbackSpeed = 7f;
        // Wax at the wall queue in rows this far apart, five to a row, so none hides behind another.
        private const float WallRowDepth = 0.4f;
        private const int WallRowSize = 5;
        // The squad standing in its way, and the time to its next blow at them.
        private Squad blocker;
        private float strikeIn;
        private const float StrikeSeconds = 1f;
        private const float TrampleReach = 0.8f;
        private readonly HashSet<object> channelSources = new HashSet<object>();

        // True while a trait focuses light (lens convergence, the Living Prism's beams). The prism's core opens then.
        public bool IsChannelingLight => this.channelSources.Count > 0;

        // Stopped on the road by a squad, and fighting it (not while it stands healing or focusing light).
        public bool IsFightingSquad => this.blocker != null && this.state == WaxState.Walking && this.holdTimeLeft <= 0f;
        public Squad Blocker => this.blocker;
        // A squad can stop anything still on the road but a boss. One being shoved back or drawn to a lure slips away.
        public bool CanBeBlocked => CanBeStopped && !this.definition.IsBoss && !this.PassesSquads;
        // A squad's Giữ vững wall of light stops bosses too.
        public bool CanBeStopped => this.state == WaxState.Walking && this.knockbackLeft <= 0f && this.lureTimeLeft <= 0f;

        public WaxDefinition Definition => definition;
        public WaxPath Path => path;
        public WaxState State => state;
        public float Hp => hp;
        public float MaxHp => definition.MaxHp * this.healthScale;
        public float DistanceTraveled => distanceTraveled;
        public int NextWayPoint => nextWayPoint;
        // Direction of the last step; zero while standing still. FrontShell uses it to tell front from back.
        public Vector2 MoveDirection => moveDirection;

        // The way the path's last leg runs into the wall: where a wax at the wall strikes. Zero for a path of one point.
        public Vector2 WallDirection
        {
            get
            {
                if (this.path == null || this.path.Count < 2) return Vector2.zero;
                Vector2 leg = this.path.GetPoint(this.path.Count - 1) - this.path.GetPoint(this.path.Count - 2);
                return leg.sqrMagnitude > 0.000001f ? leg.normalized : Vector2.zero;
            }
        }

        // How far it still has to walk to the end of its path.
        public float DistanceLeft
        {
            get
            {
                if (this.path == null || this.nextWayPoint >= this.path.Count) return 0f;
                Vector2 from = (Vector2)this.transform.position - this.laneOffset;
                float left = 0f;
                for (int i = this.nextWayPoint; i < this.path.Count; i++)
                {
                    left += Vector2.Distance(from, this.path.GetPoint(i));
                    from = this.path.GetPoint(i);
                }
                return left;
            }
        }

        // ---------- skills ----------

        // The skill it is showing now, how long ago that began, and when in it the blow lands (0 = a loop).
        public WaxSkill Skill => this.skillLeft > 0f ? this.skill : WaxSkill.None;
        public float SkillAge => this.skillAge;
        public float SkillWindUp => this.skillWindUp;
        public bool IsUsingSkill => this.skillLeft > 0f && !this.skillIsPassive;
        public event System.Action<Wax, WaxSkill> SkillShown;

        // Demo mode: hits cannot take it below what its skills still need, so each of them is seen before it dies.
        public bool ShowsEverySkill { get; set; }

        // A seed that has not opened yet: it lies still and does nothing, but can be shot.
        public bool IsDormant => this.dormantLeft > 0f;
        public bool IsLeaping => this.leapLeft > 0f;
        // 0 on the ground, 1 at the top of the leap.
        public float LeapHeight => this.leapLeft > 0f ? Mathf.Sin(Mathf.PI * this.leapLeft / this.leapTotal) : 0f;

        private readonly List<WaxTrait> extraTraits = new List<WaxTrait>();
        private WaxSkill skill;
        private bool skillIsPassive;
        private float skillAge;
        private float skillWindUp;
        private float skillLeft;
        private float dormantLeft;
        private float leapLeft;
        private float leapTotal;
        private float leapSpeed;

        // Abilities on top of the wax data's own. Call before the wax's first frame.
        public void AddTraits(IEnumerable<WaxTrait> more) => this.extraTraits.AddRange(more);

        // Plays the skill's animation: the blow lands after windUp seconds, then it recovers for `after`.
        // With no wind-up the animation loops for `after` seconds.
        public void ShowSkill(WaxSkill shown, float windUp, float after)
        {
            Show(shown, windUp, after, false);
        }

        // An ability that is always on, shown now and then: never cuts a skill short.
        public void ShowPassive(WaxSkill shown, float seconds)
        {
            if (this.IsUsingSkill) SkillShown?.Invoke(this, shown);
            else Show(shown, 0f, seconds, true);
        }

        private void Show(WaxSkill shown, float windUp, float after, bool passive)
        {
            this.skill = shown;
            this.skillIsPassive = passive;
            this.skillAge = 0f;
            this.skillWindUp = windUp;
            this.skillLeft = windUp + after;
            SkillShown?.Invoke(this, shown);
        }

        public void StopSkill() => this.skillLeft = 0f;

        public void Interrupt()
        {
            foreach (WaxTraitInstance trait in this.traits) trait.OnInterrupted();
        }

        public void LieDormant(float seconds) => this.dormantLeft = seconds;

        // Jumps this far along the path, over whatever would slow it.
        public void Leap(float distance, float seconds)
        {
            this.leapTotal = this.leapLeft = Mathf.Max(0.01f, seconds);
            this.leapSpeed = distance / this.leapTotal;
        }

        // The point `offset` further along the path (negative: back the way it came), kept within the path, with the
        // waypoint that comes after it and the distance walked by then: what InitPartway needs.
        public Vector2 PointAlong(float offset, out int next, out float travelled)
        {
            Vector2 at = (Vector2)this.transform.position - this.laneOffset;
            next = Mathf.Clamp(this.nextWayPoint, 1, Mathf.Max(1, this.path.Count - 1));
            travelled = this.distanceTraveled;
            float left = Mathf.Abs(offset);
            int step = offset < 0f ? -1 : 1;
            while (left > 0f && this.path.Count > 1)
            {
                Vector2 corner = this.path.GetPoint(step > 0 ? next : next - 1);
                float gap = Vector2.Distance(at, corner);
                float walked = Mathf.Min(left, gap);
                at = Vector2.MoveTowards(at, corner, walked);
                travelled += step * walked;
                left -= walked;
                if (left <= 0f || next + step < 1 || next + step >= this.path.Count) break;
                next += step;
            }
            travelled = Mathf.Max(0f, travelled);
            return at;
        }

        // A new wax made by this one's skill: a copy of its object turned into another kind.
        public Wax SpawnChild(WaxDefinition kind, WaxPath road, Vector2 position, int next, float travelled)
        {
            Wax child = Instantiate(this);
            WaxVisual visual = child.GetComponent<WaxVisual>();
            if (visual != null) visual.ClearCopied();
            child.InitPartway(kind, road, position, next, travelled);
            Release(child);
            return child;
        }

        public event System.Action<Wax> Died;
        // Raised for each wax this one bursts into, after the new one's Init and before its Start.
        public event System.Action<Wax> Released;

        public bool IsHealingBlocked
        {
            get
            {
                foreach (StatusEffect effect in this.effects)
                {
                    if (effect.BlocksHealing) return true;
                }
                return false;
            }
        }

        public float SpeedMultiplier
        {
            get
            {
                float multiplier = 1f;
                foreach (StatusEffect effect in this.effects)
                {
                    multiplier *= effect.SpeedMultiplier;
                }
                return multiplier;
            }
        }

        // Alive and set up on its path: something towers, squads and strikes may aim at.
        public bool IsTargetable => this.started && this.state != WaxState.Dead;

        public void Init(WaxDefinition definition, WaxPath path)
        {
            this.definition = definition;
            this.path = path;
        }

        // A level makes its wax tougher day by day without changing the shared wax data.
        // Call right after Init, before the wax's first frame.
        public void ScaleHealth(float scale)
        {
            this.healthScale = Mathf.Max(0.01f, scale);
        }

        // A level can make every wax walk slower or faster than its data says.
        public void ScaleSpeed(float scale)
        {
            this.speedScale = Mathf.Max(0.01f, scale);
        }

        // Walk this far to the side of the path's centre line (see lane).
        public void SetLane(float offset)
        {
            this.lane = offset;
            this.hasLane = true;
        }

        // Shoves the wax back toward where it came from along its path (never past the start).
        // Bosses don't budge; large wax move half as far.
        public void KnockBack(float distance)
        {
            if (this.state == WaxState.Dead || this.definition.IsBoss) return;
            // A wax with nowhere behind it to go (a one-point path) stays put.
            if (this.path == null || this.path.Count < 2) return;
            if (this.definition.IsLarge) distance *= 0.5f;
            this.knockbackLeft = Mathf.Max(this.knockbackLeft, distance);
        }

        // Starts the wax partway along its path instead of at the first point,
        // e.g. the Sáp vụn released where a Sáp bào tử died.
        public void InitPartway(WaxDefinition definition, WaxPath path, Vector2 position, int nextWayPoint, float distanceTraveled)
        {
            Init(definition, path);
            this.transform.position = position;
            this.nextWayPoint = nextWayPoint;
            this.distanceTraveled = distanceTraveled;
            this.startPartway = true;
        }

        // A trait made a new wax out of this one. Whoever set this wax up (the level) can now set up the new one.
        public void Release(Wax child)
        {
            Released?.Invoke(child);
        }

        private void Start()
        {
            if (this.definition == null)
            {
                Debug.LogError("Wax is missing definition", this);
                enabled = false;
                return;
            }
            else if (this.path == null)
            {
                Debug.LogError("Wax is missing path", this);
                enabled = false;
                return;
            }

            this.hp = this.MaxHp;
            if (!this.startPartway)
            {
                this.nextWayPoint = 1;
                this.distanceTraveled = 0f;
                this.transform.position = this.path.GetPoint(0);
            }
            this.state = this.nextWayPoint >= this.path.Count ? WaxState.AttackingTheWall : WaxState.Walking;

            foreach (WaxTrait trait in this.definition.Traits)
            {
                if (trait != null) this.traits.Add(trait.CreateInstance(this));
            }
            foreach (WaxTrait trait in this.extraTraits)
            {
                if (trait != null) this.traits.Add(trait.CreateInstance(this));
            }
            this.started = true;
        }

        private void Update()
        {
            if (this.state == WaxState.Dead) return;

            TickEffects(Time.deltaTime);
            if (this.state == WaxState.Dead) return;

            if (this.skillLeft > 0f)
            {
                this.skillLeft -= Time.deltaTime;
                this.skillAge += Time.deltaTime;
            }
            if (this.dormantLeft > 0f)
            {
                this.dormantLeft -= Time.deltaTime;
                return;
            }

            for (int i = 0; i < this.traits.Count; i++)
            {
                this.traits[i].OnUpdate(Time.deltaTime);
            }
            if (this.state == WaxState.Dead) return;

            switch (this.state)
            {
                case WaxState.Walking:
                    this.Walk();
                    break;
                case WaxState.AttackingTheWall:
                    this.AttackWall();
                    break;
            }
        }

        private void TickEffects(float deltaTime)
        {
            // Backwards, so expired effects can be removed while looping.
            for (int i = this.effects.Count - 1; i >= 0; i--)
            {
                this.effects[i].Tick(this, deltaTime);
                if (this.state == WaxState.Dead) return;
                if (this.effects[i].IsExpired) this.effects.RemoveAt(i);
            }
        }

        private void Walk()
        {
            bool leaping = this.leapLeft > 0f;
            Squad was = this.blocker;
            // A leaping boss goes over whoever stands in its way.
            this.blocker = leaping ? null : Squad.BlockerOf(this);
            // Half a beat before the first blow, so meeting a squad does not hurt it at once.
            if (this.blocker != was) this.strikeIn = StrikeSeconds * 0.5f;
            // A boss held up by a wall of light strikes that squad instead (StrikeSquad), not whoever is underfoot.
            if (this.definition.IsBoss && this.blocker == null && !leaping) Trample();

            if (!leaping && this.holdTimeLeft > 0f)
            {
                this.holdTimeLeft -= Time.deltaTime;
                this.moveDirection = Vector2.zero;
                return;
            }

            if (!leaping && this.knockbackLeft > 0f)
            {
                float back = Mathf.Min(this.knockbackLeft, KnockbackSpeed * Time.deltaTime);
                this.knockbackLeft -= back;
                StepBack(back);
                return;
            }

            if (this.blocker != null)
            {
                this.moveDirection = Vector2.zero;
                StrikeSquad();
                return;
            }

            float step = this.definition.Speed * this.speedScale * this.SpeedMultiplier * Time.deltaTime;
            if (leaping)
            {
                step = this.leapSpeed * Mathf.Min(Time.deltaTime, this.leapLeft);
                this.leapLeft -= Time.deltaTime;
            }
            Vector2 currentPosition = this.transform.position;

            if (!leaping && this.lureTimeLeft > 0f)
            {
                // Lured off the path: walk toward the lure. Not progress toward the wall, so distance is unchanged.
                this.lureTimeLeft -= Time.deltaTime;
                MoveTo(currentPosition, Vector2.MoveTowards(currentPosition, this.lurePoint, step));
                return;
            }

            // Walk the centre line, then stand off it by the lane.
            Vector2 onPath = currentPosition - this.laneOffset;
            Vector2 target = this.path.GetPoint(this.nextWayPoint);
            Vector2 nextOnPath = Vector2.MoveTowards(onPath, target, step);
            this.distanceTraveled += Vector2.Distance(onPath, nextOnPath);
            Vector2 along = target - onPath;
            if (along.sqrMagnitude > 0.000001f)
            {
                along.Normalize();
                Vector2 wanted = new Vector2(-along.y, along.x) * this.lane;
                this.laneOffset = Vector2.MoveTowards(this.laneOffset, wanted, step);
            }
            MoveTo(currentPosition, nextOnPath + this.laneOffset);

            bool lastLeg = this.nextWayPoint == this.path.Count - 1;
            if (lastLeg && Vector2.Distance(nextOnPath, target) <= WallStandOff())
            {
                ReachWall();
                return;
            }
            if (nextOnPath == target)
            {
                this.nextWayPoint++;
                if (nextWayPoint >= path.Count) ReachWall();
            }
        }

        // One blow a second, as strong as a second of clawing at the wall.
        private void StrikeSquad()
        {
            // Netted or frozen wax can't strike, as at the wall.
            if (this.SpeedMultiplier <= 0f) return;
            this.strikeIn -= Time.deltaTime;
            if (this.strikeIn > 0f) return;
            this.strikeIn += StrikeSeconds;
            Strike(this.blocker.FoeOf(this));
        }

        private void Strike(Soldier soldier)
        {
            if (soldier != null) soldier.TakeBlow(this.definition.WallDamagePerSecond * StrikeSeconds, this.transform.position);
        }

        // Nobody stops a boss: it walks through, striking the soldier closest in its way once a second.
        private void Trample()
        {
            if (this.SpeedMultiplier <= 0f) return;
            this.strikeIn -= Time.deltaTime;
            if (this.strikeIn > 0f) return;
            Soldier soldier = Squad.InTheWayOf(this.transform.position, TrampleReach);
            if (soldier == null) return;
            this.strikeIn = StrikeSeconds;
            Strike(soldier);
        }

        private void ReachWall()
        {
            this.blocker = null;
            this.nextWayPoint = this.path.Count;
            this.leapLeft = 0f;
            this.state = WaxState.AttackingTheWall;
            Debug.Log(this.definition.DisplayName + " has reached the wall");
        }

        // How far before the wall this wax stops: the first five stand at the wall, the next five a row behind...
        private float WallStandOff()
        {
            // Only wax a level spread into lanes queue; on their own they walk right up to the wall.
            if (!this.hasLane) return 0f;
            int waiting = 0;
            foreach (Wax other in WaxRegistry.Waxes)
            {
                if (other != this && other.path == this.path && other.state == WaxState.AttackingTheWall) waiting++;
            }
            return (waiting / WallRowSize) * WallRowDepth;
        }

        // Moves back along the path by distance; walking resumes from there.
        private void StepBack(float distance)
        {
            if (this.state == WaxState.AttackingTheWall)
            {
                this.state = WaxState.Walking;
                this.nextWayPoint = this.path.Count - 1;
            }
            Vector2 current = this.transform.position;
            Vector2 onPath = current - this.laneOffset;
            while (distance > 0f && this.nextWayPoint >= 1)
            {
                Vector2 previous = this.path.GetPoint(this.nextWayPoint - 1);
                float gap = Vector2.Distance(onPath, previous);
                if (gap >= distance)
                {
                    onPath = Vector2.MoveTowards(onPath, previous, distance);
                    this.distanceTraveled -= distance;
                    break;
                }
                onPath = previous;
                this.distanceTraveled -= gap;
                distance -= gap;
                if (this.nextWayPoint - 1 <= 0) break;
                this.nextWayPoint--;
            }
            this.distanceTraveled = Mathf.Max(0f, this.distanceTraveled);
            this.transform.position = onPath + this.laneOffset;
        }

        private void MoveTo(Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            this.moveDirection = delta.sqrMagnitude > 0f ? delta.normalized : Vector2.zero;
            this.transform.position = to;
        }

        private void AttackWall()
        {
            if (this.path.Wall == null || this.path.Wall.IsDestroyed) return;
            // Netted or frozen wax can't attack either.
            if (this.SpeedMultiplier <= 0f) return;

            this.path.Wall.TakeDamage(definition.WallDamagePerSecond * Time.deltaTime);
        }

        public void TakeHit(Hit hit)
        {
            if (this.state == WaxState.Dead || !this.started) return;

            for (int i = 0; i < this.traits.Count; i++)
            {
                hit = this.traits[i].ModifyHit(hit);
            }
            if (hit.amount <= 0f) return;

            float oldHp = this.hp;
            float floor = 0f;
            for (int i = 0; this.ShowsEverySkill && i < this.traits.Count; i++) floor = Mathf.Max(floor, this.traits[i].HpFloor);
            this.hp = Mathf.Max(Mathf.Min(oldHp, floor * this.MaxHp), this.hp - hit.amount);
            for (int i = 0; i < this.traits.Count; i++)
            {
                this.traits[i].OnHpChanged(oldHp, this.hp);
            }
            if (this.hp <= 0f && this.state != WaxState.Dead)
            {
                this.Die();
            }
        }

        // Marks this wax as focusing light for one source (a trait), or clears that source.
        public void SetChannelingLight(object source, bool channeling)
        {
            if (channeling) this.channelSources.Add(source);
            else this.channelSources.Remove(source);
        }

        // Returns false if the wax couldn't be healed (dead, or burning / covered in solvent).
        public bool Heal(float amount)
        {
            if (this.state == WaxState.Dead || this.IsHealingBlocked) return false;

            this.hp = Mathf.Min(this.MaxHp, this.hp + amount);
            return true;
        }

        public void AddEffect(StatusEffect effect)
        {
            if (this.BreaksFree && effect is Netted) return;
            if (this.state == WaxState.Dead) return;

            foreach (StatusEffect existing in this.effects)
            {
                if (existing.GetType() == effect.GetType())
                {
                    existing.Refresh(effect);
                    return;
                }
            }
            this.effects.Add(effect);
        }

        public bool HasEffect<T>() where T : StatusEffect
        {
            foreach (StatusEffect effect in this.effects)
            {
                if (effect is T) return true;
            }
            return false;
        }

        public bool HasTrait<T>() where T : WaxTrait
        {
            foreach (WaxTrait trait in this.definition.Traits)
            {
                if (trait is T) return true;
            }
            foreach (WaxTrait trait in this.extraTraits)
            {
                if (trait is T) return true;
            }
            return false;
        }

        // Stand still for a while (healing wax, convergence).
        public void HoldPosition(float seconds)
        {
            this.holdTimeLeft = Mathf.Max(this.holdTimeLeft, seconds);
        }

        // Nets and heat lures no longer hold this wax, nor does focusing light once it has struck.
        public bool BreaksFree { get; set; }

        // Demo mode: a leftover of the flood walks past the squads, or healers and a squad could fight for ever.
        public bool PassesSquads { get; set; }

        // Leave the path and walk toward a point for a while (heat lure). Afterwards it heads back to the path.
        public void LureTowards(Vector2 point, float seconds)
        {
            if (this.BreaksFree) return;
            this.lurePoint = point;
            this.lureTimeLeft = Mathf.Max(this.lureTimeLeft, seconds);
        }

        // Takes the wax off the map at once without killing it: no drops, and nothing bursts out of it.
        public void Remove()
        {
            if (this.state == WaxState.Dead) return;
            this.state = WaxState.Dead;
            foreach (WaxTraitInstance trait in this.traits) trait.OnRemoved();
            this.gameObject.SetActive(false);
            Destroy(this.gameObject);
        }

        private void Die()
        {
            this.state = WaxState.Dead;
            for (int i = 0; i < this.traits.Count; i++)
            {
                this.traits[i].OnDeath();
            }
            this.channelSources.Clear();
            Died?.Invoke(this);
            WaxRegistry.ReportDeath(this);
            Destroy(gameObject);
        }

        private void OnEnable()
        {
            WaxRegistry.Register(this);
        }

        private void OnDisable()
        {
            WaxRegistry.Unregister(this);
        }

        [ContextMenu("Test: hit for 10")]
        private void TestHit() => TakeHit(new Hit(10f, DamageType.Bullet, Vector2.right));

        [ContextMenu("Test: burn for 3 s")]
        private void TestBurn() => AddEffect(new Burning(5f, 3f));

        [ContextMenu("Test: net for 2 s")]
        private void TestNet() => AddEffect(new Netted(2f));
    }
}
