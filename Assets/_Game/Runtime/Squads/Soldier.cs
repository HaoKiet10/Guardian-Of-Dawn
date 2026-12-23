using UnityEngine;

namespace GuardianOfDawn
{
    // One member of a squad (the Soldier prefab: this root, and a "Body" child with the sprite). It
    // shoots the wax its squad is holding, else the one closest to the wall within range, like a small tower. It has no health of its own:
    // hits go to the squad, which decides when a soldier falls. The Squad spawns soldiers and calls
    // Init; nothing else should.
    public class Soldier : MonoBehaviour
    {
        private Squad squad;
        private SquadDefinition definition;
        private bool alive = true;
        private float cooldown;
        private SpriteRenderer spriteRenderer;
        private SoldierAnimator animator;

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
        public event System.Action<Soldier> Died;
        // Raised by every soldier's shot (sound hooks one handler here rather than one per soldier).
        public static event System.Action<Soldier> Shot;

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
            if (this.animator != null) this.animator.Init(this.definition, this.spriteRenderer);
            else this.spriteRenderer.sprite = this.definition.Sprite;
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

            this.cooldown -= Time.deltaTime;
            // Walking to another post: no shooting until the squad stands again.
            // Nor while Công binh have their hands full with a structure.
            if (this.squad != null && (this.squad.IsMoving || this.squad.IsRepairing)) return;
            if (this.cooldown > 0f) return;

            // The wax the squad is holding come first: that ends the fight and frees a soldier for the next one.
            Wax target = this.squad != null ? this.squad.HeldWax : null;
            if (target == null) target = TargetSelector.ClosestToWall(this.transform.position, this.definition.Range);
            if (target == null) return;

            Vector2 direction = ((Vector2)(target.transform.position - this.transform.position)).normalized;
            float damage = this.squad != null ? this.squad.Damage : this.definition.Damage;
            target.TakeHit(new Hit(damage, this.definition.DamageType, direction));
            if (this.definition.HealBlockSeconds > 0f && target.State != WaxState.Dead)
            {
                // Dung môi chống sáp (R11) makes the solvent last twice as long.
                float seconds = this.definition.HealBlockSeconds * (ResearchState.Active.Has(ResearchState.AntiWaxSolvent) ? 2f : 1f);
                target.AddEffect(new HealBlocked(seconds));
            }
            // The target is marked dead before it goes away, so a kill is known right here.
            if (target.State == WaxState.Dead && this.squad != null) this.squad.RegisterKill();
            if (this.animator != null) this.animator.PlayFire(direction);
            if (this.tracer) DrawTracer(target, direction);
            Shot?.Invoke(this);
            this.cooldown = this.definition.TBA;
        }

        // A hit on this soldier: the damage comes off the squad's shared health.
        private void DrawTracer(Wax target, Vector2 direction)
        {
            Color color = this.definition.HealBlockSeconds > 0f ? this.solventTracerColor : this.tracerColor;
            ShotTracer.Draw(Muzzle(target.transform.position), target.transform.position, color);
        }

        // Where this soldier's gun is when aiming at `target`.
        public Vector2 Muzzle(Vector2 target)
        {
            if (this.spriteRenderer == null) return this.transform.position;
            Bounds body = this.spriteRenderer.bounds;
            float side = Mathf.Sign(target.x - body.center.x);
            return new Vector2(body.center.x + side * body.extents.x * this.muzzleReach, body.min.y + body.size.y * this.muzzleHeight);
        }

        public void TakeDamage(float amount)
        {
            if (!IsAlive || amount <= 0f || this.squad == null) return;
            this.squad.TakeDamage(amount, this);
        }

        // The squad's walking velocity (zero when it stands): plays the walk and turns the soldier.
        public void SetVelocity(Vector2 velocity)
        {
            if (this.animator != null) this.animator.SetVelocity(velocity);
        }

        // Công binh at a structure: turned to it, in the working pose until it is done.
        public void SetWorking(bool working, Vector2 target)
        {
            if (this.animator == null) return;
            if (working) this.animator.Face(target - (Vector2)this.transform.position);
            this.animator.Working = working;
        }

        // Called by the Squad when a hit landed on this soldier.
        public void ShowHurt()
        {
            if (this.animator != null) this.animator.PlayHurt();
        }

        // Called by the Squad when its health drops past this soldier's share. Leaves the squad and the
        // registry at once; the body stays for the death animation (about a second: the Death clip, a
        // rest on the ground and the fade), then the SoldierAnimator destroys it.
        public void Kill()
        {
            if (!IsAlive) return;
            this.alive = false;
            Died?.Invoke(this);
            enabled = false; // stops shooting; OnDisable unregisters the soldier
            if (this.animator != null) this.animator.PlayDeath();
            else Destroy(this.gameObject);
        }

        [ContextMenu("Test: take 10 damage")]
        private void TestDamage() => TakeDamage(10f);
    }
}
