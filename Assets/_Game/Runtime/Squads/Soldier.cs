using UnityEngine;

namespace GuardianOfDawn
{
    // One member of a squad (the Soldier prefab: this root, and a "Body" child with the sprite). He has his own
    // health. He strikes the wax he is holding on the road, else shoots: the squad's held wax first, then the one
    // closest to the wall within range. The Squad spawns soldiers and calls Init; nothing else should.
    public class Soldier : MonoBehaviour
    {
        private Squad squad;
        private SquadDefinition definition;
        private bool alive = true;
        private float hp;
        private float cooldown;
        private SpriteRenderer spriteRenderer;
        private SoldierAnimator animator;
        private MiniBar bar;

        // The blow being struck: at whom, and how long ago it began.
        private float busyUntil = float.NegativeInfinity;
        private Wax blowAt;
        private float blowAge;

        [Header("Shot line (like the Machine Gun's), so the player sees which wax is shot")]
        [SerializeField] private bool tracer = true;
        [SerializeField] private Color tracerColor = new Color(1f, 0.9f, 0.5f, 0.9f);
        // Squads whose shots stop healing (the Engineer's solvent) draw this colour instead.
        [SerializeField] private Color solventTracerColor = new Color(0.65f, 1f, 0.3f, 0.9f);
        // Where the gun is, as a share of the body sprite: height from its feet, and reach from its middle
        // toward the target.
        [SerializeField, Range(0f, 1f)] private float muzzleHeight = 0.5f;
        [SerializeField, Range(0f, 1f)] private float muzzleReach = 0.35f;

        public Squad Squad => this.squad;
        public bool IsAlive => this.alive;
        public float Hp => this.hp;
        // Off mending a tower (RepairCrew): he neither fights nor stops wax meanwhile.
        public bool IsAway { get; internal set; }
        public bool IsStriking => this.blowAt != null;
        public SoldierAnimator Animator => this.animator;
        public bool BarVisible => this.bar != null && this.bar.Visible;
        public event System.Action<Soldier> Died;
        // Raised by every soldier's shot (sound hooks one handler here rather than one per soldier).
        public static event System.Action<Soldier> Shot;
        // Raised when a blow at close quarters lands, with where it hit.
        public static event System.Action<Soldier, Vector2> Struck;
        // The shot just raised through Shot was a skill's (Kết liễu), not his own.
        public bool LastShotWasSkill { get; private set; }

        public void Init(Squad squad, SquadDefinition definition)
        {
            this.squad = squad;
            this.definition = definition;
        }

        private void Awake()
        {
            this.spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            this.animator = GetComponent<SoldierAnimator>();
        }

        private void Start()
        {
            if (this.definition == null)
            {
                Debug.LogError("Soldier was not created by a Squad (Init was not called)", this);
                enabled = false;
                return;
            }
            if (this.spriteRenderer == null) return;
            if (this.animator != null)
            {
                this.animator.Init(this.definition, this.spriteRenderer);
                ShowRank();
                if (this.squad != null) this.squad.RankChanged += OnRankChanged;
            }
            else this.spriteRenderer.sprite = this.definition.Sprite;
        }

        private void OnDestroy()
        {
            if (this.squad != null) this.squad.RankChanged -= OnRankChanged;
        }

        // A new rank shows at once, in the middle of the fight.
        private void OnRankChanged(Squad changed)
        {
            // A wiped squad drops to rank 1; its fallen keep the look they fell in.
            if (this.alive) ShowRank();
        }

        private void ShowRank()
        {
            if (this.animator != null && this.squad != null) this.animator.Wear(this.definition.LookAt(this.squad.Rank));
        }

        private void OnEnable()
        {
            SoldierRegistry.Register(this);
        }

        private void OnDisable()
        {
            SoldierRegistry.Unregister(this);
        }

        private void Update()
        {
            if (this.definition == null || !IsAlive) return;

            RefreshBar();
            this.cooldown -= Time.deltaTime;
            // Walking to another post or off on a job: no fighting until he stands in the row again.
            if (this.squad != null && (this.squad.IsMoving || this.IsAway))
            {
                this.blowAt = null;
                return;
            }
            if (this.blowAt != null) Strike();
            if (Time.time < this.busyUntil) return;

            Wax foe = this.squad != null ? this.squad.FoeFor(this) : null;
            bool close = foe != null && this.definition.StrikeSeconds > 0f && this.squad.CanStrike(foe);
            // The wax the squad is holding come first: that ends the fight and frees a soldier for the next one.
            Wax target = foe;
            if (target == null && this.squad != null) target = this.squad.HeldWax;
            if (target == null) target = TargetSelector.ClosestToWall(this.transform.position, this.definition.Range);
            if (target == null) return;

            Vector2 direction = ((Vector2)(target.transform.position - this.transform.position)).normalized;
            // Turned toward it, with the weapon ready, before anything lands.
            bool ready = this.animator == null || this.animator.Aim(direction, close);
            if (this.cooldown > 0f || !ready || this.blowAt != null) return;

            if (close)
            {
                this.blowAt = target;
                this.blowAge = 0f;
                if (this.animator != null) this.animator.PlayBlow(direction);
                this.cooldown = Mathf.Max(this.definition.TBA, this.definition.StrikeSeconds);
            }
            else
            {
                Shoot(target, direction);
                this.cooldown = this.definition.TBA;
            }
        }

        // The blow lands when the weapon reaches the wax, not when it starts; a wax gone by then takes nothing.
        private void Strike()
        {
            this.blowAge += Time.deltaTime;
            if (this.blowAge < this.definition.StrikeSeconds) return;
            Wax wax = this.blowAt;
            this.blowAt = null;
            if (this.squad == null || !this.squad.Holds(wax)) return;
            Vector2 way = wax.transform.position - this.transform.position;
            Vector2 at = (Vector2)this.transform.position + way * 0.72f + Vector2.up * 0.27f;
            Land(wax, way.normalized, this.squad.Damage);
            if (this.animator != null) this.animator.ShowHit(at, way.normalized, wax.State == WaxState.Dead);
            Struck?.Invoke(this, at);
        }

        private void Shoot(Wax target, Vector2 direction)
        {
            float damage = this.squad != null ? this.squad.Damage : this.definition.Damage;
            if (this.animator != null) this.animator.PlayFire(direction);
            LastShotWasSkill = false;
            Shot?.Invoke(this);
            if (this.definition.BulletSpeed > 0f && this.animator != null && this.animator.Look != null)
            {
                Vector2 from = this.animator.MuzzlePosition;
                SoldierBullet.Fire(this.animator.Look, from, target, this.definition.BulletSpeed, way => Land(target, way, damage));
                return;
            }
            if (this.tracer) DrawTracer(target, direction);
            Land(target, direction, damage);
        }

        // Leaves his own targets alone this long: a skill tells him where to shoot.
        internal void Occupy(float seconds) => this.busyUntil = Time.time + seconds;

        // One shot of a skill, landing at once; the skill draws its flight.
        internal void SkillShot(Wax target, float damage)
        {
            Vector2 direction = ((Vector2)(target.transform.position - this.transform.position)).normalized;
            if (this.animator != null) this.animator.PlayFire(direction);
            LastShotWasSkill = true;
            Shot?.Invoke(this);
            target.Interrupt();
            Land(target, direction, damage);
        }

        private void Land(Wax target, Vector2 direction, float damage)
        {
            if (target == null || target.State == WaxState.Dead) return;
            target.TakeHit(new Hit(damage, this.definition.DamageType, direction, true));
            if (this.definition.HealBlockSeconds > 0f && target.State != WaxState.Dead)
            {
                // Dung môi chống sáp (R11) makes the solvent last twice as long.
                float seconds = this.definition.HealBlockSeconds * (ResearchState.Active.Has(ResearchState.AntiWaxSolvent) ? 2f : 1f);
                target.AddEffect(new HealBlocked(seconds));
            }
            // The target is marked dead before it goes away, so a kill is known right here.
            if (target.State == WaxState.Dead && this.squad != null) this.squad.RegisterKill();
        }

        private void DrawTracer(Wax target, Vector2 direction)
        {
            Color color = this.definition.HealBlockSeconds > 0f ? this.solventTracerColor : this.tracerColor;
            ShotTracer.Draw(Muzzle(target.transform.position), target.transform.position, color);
        }

        // Where this soldier's gun is when aiming at `target`.
        public Vector2 Muzzle(Vector2 target)
        {
            if (this.spriteRenderer == null) return this.transform.position;
            if (this.animator != null && this.animator.Look != null) return this.animator.MuzzlePosition;
            Bounds body = this.spriteRenderer.bounds;
            float side = Mathf.Sign(target.x - body.center.x);
            return new Vector2(body.center.x + side * body.extents.x * this.muzzleReach, body.min.y + body.size.y * this.muzzleHeight);
        }

        // ── health ──

        // A hit on this soldier: only he loses health.
        public void TakeDamage(float amount)
        {
            if (!IsAlive || amount <= 0f || this.squad == null) return;
            this.squad.TakeDamage(amount, this);
        }

        // A wax's blow, coming from `from`: the damage, and sparks on his guard.
        public void TakeBlow(float amount, Vector2 from)
        {
            if (this.animator != null) this.animator.ShowGuard(from);
            if (this.squad != null && this.squad.IsHolding) this.squad.OnShielded(from);
            TakeDamage(amount);
        }

        // Called by the Squad.
        internal void Fill() => this.hp = this.squad.MaxHpEach;

        internal void Raise(float amount) => this.hp = Mathf.Clamp(this.hp + amount, 0f, this.squad.MaxHpEach);

        internal void Lose(float amount)
        {
            if (!IsAlive) return;
            this.hp = Mathf.Max(0f, this.hp - amount);
            if (this.animator != null) this.animator.PlayHurt();
            // The margin forgives float rounding on the last blow.
            if (this.hp <= 1e-3f) Kill();
        }

        // Over his head, while he is hurt.
        private void RefreshBar()
        {
            float share = Mathf.Clamp01(this.hp / this.squad.MaxHpEach);
            if (this.bar == null)
            {
                if (share >= 1f) return;
                this.bar = MiniBar.Over(this.transform, 0.32f, 0.045f);
            }
            float height = this.animator != null ? this.animator.HeadHeight : 0.62f;
            this.bar.Set(share, share < 1f, height + 0.08f, MiniBar.HealthColor(share));
        }

        // The squad's walking velocity (zero when it stands): plays the walk and turns the soldier.
        public void SetVelocity(Vector2 velocity)
        {
            if (this.animator != null) this.animator.SetVelocity(velocity);
        }

        // Leaves the squad and the registry at once; the body stays for the death animation, then the
        // SoldierAnimator destroys it.
        public void Kill()
        {
            if (!IsAlive) return;
            this.alive = false;
            this.hp = 0f;
            if (this.bar != null) this.bar.Set(0f, false, 0f, Color.clear);
            Died?.Invoke(this);
            enabled = false; // stops shooting; OnDisable unregisters the soldier
            if (this.animator != null) this.animator.PlayDeath();
            else Destroy(this.gameObject);
        }

        [ContextMenu("Test: take 10 damage")]
        private void TestDamage() => TakeDamage(10f);
    }
}
