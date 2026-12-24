using UnityEngine;

namespace GuardianOfDawn
{
    // Draws a wax with its sprite sheets and effects instead of the plain placeholder square (GDD 7.8, 8.3):
    // walking with splashes underfoot, striking the wall, flinching and shedding wax when shot, the status
    // it suffers from, a health bar once it is hurt, and melting into a puddle when it dies.
    [DefaultExecutionOrder(100)]
    public class WaxVisual : MonoBehaviour
    {
        // Under fire a wax is hit many times a second; these keep the effects readable.
        private const float HitEffectGap = 0.14f;
        // A flinch plays at most this often (bosses less often), and only for a solid blow or by chance,
        // like the map prototype: a wax under steady fire would otherwise twitch without stop.
        private const float FlinchGap = 1.1f;
        private const float BossFlinchGap = 2.6f;
        private const float BigHit = 8f;
        private const float SmallHitFlinchChance = 0.6f;
        // How fast the remembered sideways speed follows the real one, and how much of it turns the wax round.
        private const float HeadingSharpness = 6f;
        private const float TurnThreshold = 0.3f;
        // Sheet rows: S (toward the camera, facing down-left), E (side, facing right), N (walking away, up-right).
        // Older sheets only draw S (E is its mirror and N a copy), so for them only S is used, mirrored when the
        // wax heads right. Directional sheets pick the row from the smoothed heading; the vertical part must pass
        // a high mark to turn toward or away from the camera and fall below a lower one to turn back, so the
        // zigzag paths do not swing the wax round every few steps.
        private const int RowS = 0;
        private const int RowE = 1;
        private const int RowN = 2;
        private const float VerticalSharpness = 3f;
        private const float FaceVerticalAbove = 0.6f;
        private const float FaceSideBelow = 0.35f;

        [SerializeField] private WaxArtLibrary library;
        [SerializeField] private SpriteRenderer art;
        [SerializeField] private SpriteRenderer placeholder;
        [SerializeField] private SpriteRenderer statusOver;
        [SerializeField] private SpriteRenderer statusGround;
        [SerializeField] private Transform healthBar;
        [SerializeField] private Transform healthFill;

        private Wax wax;
        private WaxArtLibrary.Entry entry;
        private bool facingRight;
        // Turned toward the wall since it last walked.
        private bool facingWall;
        private float walkClock;
        private float attackClock;
        private float flinchLeft;
        private float sinceHitEffect = 1f;
        private float sinceFlinch = 1f;
        private float lastHp;
        private int lastWalkFrame = -1;
        private int lastAttackFrame = -1;
        private float bodyHeight;
        private float sideways;
        private float upward;
        private int row = RowS;
        private float spawnLeft;
        private float idleClock;
        // Walk played by distance: world length of one walk cycle (0 = by clock), and where the wax was last frame.
        private float strideLength;
        private Vector3 lastPosition;
        private float moved;
        private GroundType ground;

        // How high above its feet the wax's head is (where its health bar sits), or 0 before its art is set up.
        public float BodyHeight => this.bodyHeight;

        private void Awake()
        {
            this.wax = GetComponent<Wax>();
        }

        // The level sets this right after spawning the wax, so its footsteps match the map.
        public void SetGround(GroundType value)
        {
            this.ground = value;
        }

        private void Start()
        {
            this.entry = this.library != null ? this.library.Find(this.wax.Definition) : null;
            bool hasArt = this.entry != null && this.entry.walk.Length > 0;
            this.art.enabled = hasArt;
            this.placeholder.enabled = !hasArt;
            this.statusOver.enabled = false;
            this.statusGround.enabled = false;
            this.healthBar.gameObject.SetActive(false);
            if (!hasArt)
            {
                this.entry = null;
                return;
            }

            // The sheets are drawn at their real size.
            this.transform.localScale = Vector3.one;
            this.artRest = this.art.transform.localPosition;
            Show(this.entry.walk, this.entry.walkColumns, 0);
            this.bodyHeight = this.art.sprite.bounds.max.y * 0.8f;
            this.strideLength = this.entry.walkStride * this.art.sprite.rect.width / this.art.sprite.pixelsPerUnit;
            this.lastPosition = this.transform.position;
            this.healthBar.localPosition = new Vector3(0f, this.bodyHeight, 0f);
            float scale = this.entry.effectScale;
            this.statusOver.transform.localScale = new Vector3(scale, scale, 1f);
            this.statusGround.transform.localScale = new Vector3(scale, scale, 1f);
            this.lastHp = this.wax.Hp;
            this.sideways = this.wax.MoveDirection.x;
            this.upward = this.wax.MoveDirection.y;
            this.facingRight = this.sideways > 0f;
            if (this.entry.directional) this.row = PickRow(RowE);
            if (this.entry.spawn.Length > 0) this.spawnLeft = this.entry.spawnColumns / this.entry.spawnFps;
            this.wax.Died += OnDied;
        }

        private void LateUpdate()
        {
            if (this.entry == null) return;

            float delta = Time.deltaTime;
            Vector3 position = this.transform.position;
            this.moved = Vector2.Distance(position, this.lastPosition);
            this.lastPosition = position;
            this.sinceHitEffect += delta;
            this.sinceFlinch += delta;
            // A demo's boss is drawn in front of the crowd around it, or its skills would not be seen.
            int order = SortOrder.ForY(this.transform.position.y - (this.wax.ShowsEverySkill ? 1.2f : 0f));
            this.art.sortingOrder = order;

            float lost = this.lastHp - this.wax.Hp;
            if (lost > 0.001f) OnHit(order, lost);
            this.lastHp = this.wax.Hp;

            // A netted or frozen wax can neither walk nor strike, so its animation stops with it.
            float pace = Mathf.Min(1f, this.wax.SpeedMultiplier);
            this.art.transform.localPosition = this.artRest + new Vector3(0f, this.wax.LeapHeight * LeapRise, 0f);
            if (ShowSeed(order)) return;
            WaxArtLibrary.SkillClip clip = SkillClip();
            if (this.spawnLeft > 0f)
            {
                // Rising out of the ground: plays once, whatever the wax is doing meanwhile.
                this.spawnLeft -= delta;
                float played = this.entry.spawnColumns / this.entry.spawnFps - this.spawnLeft;
                Show(this.entry.spawn, this.entry.spawnColumns, Mathf.Clamp(Mathf.FloorToInt(played * this.entry.spawnFps), 0, this.entry.spawnColumns - 1));
            }
            else if (clip != null)
            {
                this.flinchLeft = 0f;
                if (this.wax.State == WaxState.AttackingTheWall && !this.facingWall) FaceWall();
                Show(clip.frames, clip.columns, SkillFrame(clip));
            }
            else if (this.wax.State != WaxState.AttackingTheWall && this.wax.SpeedMultiplier < 0.05f && this.entry.idle.Length > 0)
            {
                // Held in place (netted, frozen): stand and breathe instead of a frozen mid-step.
                this.idleClock += delta;
                Show(this.entry.idle, this.entry.idleColumns, Mathf.FloorToInt(this.idleClock * this.entry.idleFps));
            }
            else if (this.wax.State == WaxState.AttackingTheWall || this.wax.IsFightingSquad)
            {
                Attack(delta * pace, order);
            }
            else
            {
                Walk(delta * this.wax.SpeedMultiplier, order);
            }

            if (this.flinchLeft > 0f && this.entry.hit.Length > 0)
            {
                this.flinchLeft -= delta;
                float played = this.entry.hitColumns / this.entry.hitFps - this.flinchLeft;
                Show(this.entry.hit, this.entry.hitColumns, Mathf.Clamp(Mathf.FloorToInt(played * this.entry.hitFps), 0, this.entry.hitColumns - 1));
            }

            ShowStatus(order);

            float health = Mathf.Clamp01(this.wax.Hp / this.wax.MaxHp);
            bool hurt = health < 1f;
            if (this.healthBar.gameObject.activeSelf != hurt) this.healthBar.gameObject.SetActive(hurt);
            if (hurt) this.healthFill.localScale = new Vector3(health, 1f, 1f);
        }

        private const float LeapRise = 1.4f;
        private const string SeedName = "Seed";
        private Vector3 artRest;
        private SpriteRenderer seed;
        private WaxArtLibrary.SkillClip clip;
        private WaxSkill clipSkill;

        private WaxArtLibrary.SkillClip SkillClip()
        {
            WaxSkill skill = this.wax.Skill;
            if (skill != this.clipSkill)
            {
                this.clipSkill = skill;
                this.clip = skill != WaxSkill.None ? this.library.FindSkill(this.wax.Definition, skill) : null;
            }
            return this.clip;
        }

        private int SkillFrame(WaxArtLibrary.SkillClip shown)
        {
            float windUp = this.wax.SkillWindUp, age = this.wax.SkillAge;
            if (windUp <= 0f) return Mathf.FloorToInt(age * shown.fps) % shown.columns;
            if (age < windUp) return Mathf.Min(shown.impactFrame, Mathf.FloorToInt(age / windUp * shown.impactFrame));
            return Mathf.Min(shown.columns - 1, shown.impactFrame + Mathf.FloorToInt((age - windUp) * shown.fps));
        }

        // A seed that has not opened (Cây Sáp Mẹ's "Gieo hạt"): a blinking pod instead of the wax.
        private bool ShowSeed(int order)
        {
            bool dormant = this.wax.IsDormant;
            if (dormant && this.seed == null)
            {
                var go = new GameObject(SeedName);
                go.transform.SetParent(this.transform, false);
                go.transform.localPosition = new Vector3(0f, 0.15f, 0f);
                this.seed = go.AddComponent<SpriteRenderer>();
                this.seed.sprite = FxShapes.SoftDot;
                this.art.enabled = false;
            }
            if (!dormant && this.seed != null)
            {
                Destroy(this.seed.gameObject);
                this.seed = null;
                this.art.enabled = true;
                BossFx.Burst(this.transform.position, new Color(0.5f, 1f, 0.5f, 0.9f), 0.9f);
                if (this.entry.spawn.Length > 0) this.spawnLeft = this.entry.spawnColumns / this.entry.spawnFps;
            }
            if (!dormant) return false;
            float blink = 0.5f + 0.5f * Mathf.Sin(Time.time * 9f);
            this.seed.sortingOrder = order;
            this.seed.color = Color.Lerp(new Color(0.75f, 0.25f, 0.2f, 1f), new Color(1f, 0.75f, 0.85f, 1f), blink);
            this.seed.transform.localScale = new Vector3(0.7f, 0.85f, 1f) * (1f + 0.12f * blink);
            return true;
        }

        // This object is a copy of another wax's (Wax.SpawnChild): drop what that one had made for itself.
        public void ClearCopied()
        {
            for (int i = this.transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = this.transform.GetChild(i).gameObject;
                if (child.name == BadgeName || child.name == SeedName) Destroy(child);
            }
            this.art.transform.localPosition = Vector3.zero;
        }

        private void Walk(float delta, int order)
        {
            this.facingWall = false;
            Vector2 direction = this.wax.MoveDirection;
            if (direction.sqrMagnitude > 0.01f)
            {
                // Turn round only once the wax has clearly been going the other way for a moment,
                // so a short up-and-down stretch of path does not flip it.
                this.sideways = Mathf.Lerp(this.sideways, direction.x, 1f - Mathf.Exp(-HeadingSharpness * Time.deltaTime));
                if (Mathf.Abs(this.sideways) > TurnThreshold) this.facingRight = this.sideways > 0f;
                this.upward = Mathf.Lerp(this.upward, direction.y, 1f - Mathf.Exp(-VerticalSharpness * Time.deltaTime));
                if (this.entry.directional) this.row = PickRow(this.row);
                // With a stride the feet keep pace with the ground actually covered, so a slow wax
                // takes slow steps instead of paddling on the spot; otherwise the walk runs by clock.
                this.walkClock += this.strideLength > 0f
                    ? this.moved / this.strideLength * this.entry.walkColumns / this.entry.walkFps
                    : delta;
            }

            int frame = Mathf.FloorToInt(this.walkClock * this.entry.walkFps) % this.entry.walkColumns;
            Show(this.entry.walk, this.entry.walkColumns, frame);

            // A foot lands at the start and the middle of the walk cycle.
            if (frame != this.lastWalkFrame && (frame == 0 || frame == this.entry.walkColumns / 2))
            {
                WaxArtLibrary.Effect step = this.library.Step(this.ground);
                OneShotSprite.Play(step.frames, step.fps, this.transform.position, false, order - 1, this.entry.effectScale * 0.8f);
            }
            this.lastWalkFrame = frame;
        }

        private void Attack(float delta, int order)
        {
            if (this.wax.IsFightingSquad) FaceSquad();
            else if (!this.facingWall) FaceWall();
            if (this.entry.attack.Length == 0)
            {
                Show(this.entry.walk, this.entry.walkColumns, 0);
                return;
            }

            this.attackClock += delta;
            // One swing, then a short pause with the arm back, so the blows read one by one.
            int cycle = this.entry.attackColumns + 3;
            int frame = Mathf.FloorToInt(this.attackClock * this.entry.attackFps) % cycle;
            Show(this.entry.attack, this.entry.attackColumns, Mathf.Min(frame, this.entry.attackColumns - 1));

            if (frame != this.lastAttackFrame && frame == this.entry.attackImpactFrame)
            {
                Vector2 facing = this.facingRight ? Vector2.right : Vector2.left;
                float scale = this.entry.effectScale;
                Vector3 body = this.transform.position + new Vector3(0f, this.bodyHeight * 0.45f, 0f);
                WaxArtLibrary.Effect swing = this.entry.clawAttack ? this.library.attackSlash : this.library.attackSwipe;
                // The swing sheets are drawn striking east, so they are mirrored for a wax facing left.
                OneShotSprite.Play(swing.frames, swing.fps, body + (Vector3)(facing * 0.35f * scale), !this.facingRight, order + 2, scale);
                WaxArtLibrary.Effect impact = this.library.attackImpact;
                OneShotSprite.Play(impact.frames, impact.fps, body + (Vector3)(facing * 0.75f * scale), false, order + 3, scale);
            }
            this.lastAttackFrame = frame;
        }

        private void OnHit(int order, float damage)
        {
            if (this.sinceHitEffect >= HitEffectGap)
            {
                this.sinceHitEffect = 0f;
                float scale = this.entry.effectScale;
                Vector3 point = this.transform.position + new Vector3(Random.Range(-0.12f, 0.12f) * scale, this.bodyHeight * Random.Range(0.35f, 0.6f), 0f);
                WaxArtLibrary.Effect splash = this.library.hitSplash;
                OneShotSprite.Play(splash.frames, splash.fps, point, false, order + 2, scale * 0.8f);
                WaxArtLibrary.Effect flash = this.library.hitFlash;
                OneShotSprite.Play(flash.frames, flash.fps, point, false, order + 3, scale);
            }
            float gap = this.entry.effectScale >= 1.5f ? BossFlinchGap : FlinchGap;
            bool solid = damage >= BigHit || Random.value < SmallHitFlinchChance;
            if (this.sinceFlinch >= gap && solid && this.wax.State == WaxState.Walking)
            {
                this.sinceFlinch = 0f;
                this.flinchLeft = this.entry.hitColumns / this.entry.hitFps;
            }
        }

        // A badge over the head for every status (GDD 8.5: never colour alone). Burning and slowed show only
        // their badge, so the body and the path under it stay clear; being frozen, netted or dissolving also
        // changes the body, so those keep one loop over it (the worst wins).
        private void ShowStatus(int order)
        {
            WaxArtLibrary.Effect over = null;
            if (this.wax.HasEffect<Frozen>()) over = this.library.frozen;
            else if (this.wax.HasEffect<Netted>()) over = this.library.netted;
            else if (this.wax.HasEffect<Solvent>()) over = this.library.solvent;
            Loop(this.statusOver, over, order + 1);
            Loop(this.statusGround, null, order - 1);

            // Chilled wax turn frosty blue, so a slowed group reads at a glance (the badge says why).
            Color tint = this.wax.HasEffect<Frozen>() ? new Color(0.7f, 0.85f, 1f)
                : this.wax.HasEffect<Slowed>() ? new Color(0.72f, 0.88f, 1f) : Color.white;
            if (this.art.color != tint) this.art.color = tint;

            int shown = 0;
            if (this.wax.HasEffect<Burning>()) Badge(shown++, BadgeBurning);
            if (this.wax.HasEffect<Frozen>()) Badge(shown++, BadgeFrozen);
            if (this.wax.HasEffect<Solvent>()) Badge(shown++, BadgeSolvent);
            if (this.wax.HasEffect<Netted>()) Badge(shown++, BadgeNetted);
            if (this.wax.HasEffect<Slowed>()) Badge(shown++, BadgeSlowed);
            // No badge sheet in the library: nothing was made, nothing to place.
            shown = Mathf.Min(shown, this.badges.Count);
            for (int i = 0; i < this.badges.Count; i++)
            {
                bool visible = i < shown;
                if (this.badges[i].enabled != visible) this.badges[i].enabled = visible;
            }
            // Centre the row over the head.
            for (int i = 0; i < shown; i++)
            {
                float x = (i - (shown - 1) * 0.5f) * BadgeSpacing;
                this.badges[i].transform.localPosition = new Vector3(x, this.bodyHeight + BadgeLift, 0f);
            }
        }

        private const int BadgeBurning = 0;
        private const int BadgeFrozen = 1;
        private const int BadgeSolvent = 2;
        private const int BadgeNetted = 3;
        private const int BadgeSlowed = 4;
        private const float BadgeSpacing = 0.3f;
        private const float BadgeLift = 0.1f;
        private const float BadgeScale = 0.85f;
        private const string BadgeName = "Status Badge";
        private readonly System.Collections.Generic.List<SpriteRenderer> badges = new System.Collections.Generic.List<SpriteRenderer>();

        private void Badge(int slot, int icon)
        {
            if (this.library.statusIcons == null || icon >= this.library.statusIcons.Length) return;
            while (this.badges.Count <= slot)
            {
                var go = new GameObject(BadgeName);
                go.transform.SetParent(this.transform, false);
                go.transform.localScale = new Vector3(BadgeScale, BadgeScale, 1f);
                var badge = go.AddComponent<SpriteRenderer>();
                badge.sortingOrder = SortOrder.HealthBar + 2;
                this.badges.Add(badge);
            }
            this.badges[slot].sprite = this.library.statusIcons[icon];
        }

        private static void Loop(SpriteRenderer target, WaxArtLibrary.Effect effect, int order)
        {
            bool show = effect != null && effect.frames.Length > 0;
            target.enabled = show;
            if (!show) return;
            target.sprite = effect.frames[Mathf.FloorToInt(Time.time * effect.fps) % effect.frames.Length];
            target.sortingOrder = order;
        }

        // The walking heading is smoothed and only updates on the move, so a wax that stops right after a bend, or
        // a row back from the wall behind the others, can arrive still facing the way it came. It turns at once to
        // face along the path's last leg, the way it strikes the wall.
        private void FaceWall()
        {
            this.facingWall = true;
            Face(this.wax.WallDirection);
        }

        // Turns to the squad that stopped it.
        private void FaceSquad()
        {
            this.facingWall = false;
            Face(((Vector2)(this.wax.Blocker.transform.position - this.wax.transform.position)).normalized);
        }

        private void Face(Vector2 direction)
        {
            if (direction == Vector2.zero) return;
            this.sideways = direction.x;
            this.upward = direction.y;
            if (Mathf.Abs(direction.x) > 0.05f) this.facingRight = direction.x > 0f;
            if (this.entry.directional)
            {
                this.row = Mathf.Abs(direction.y) > FaceVerticalAbove ? (direction.y > 0f ? RowN : RowS) : RowE;
            }
        }

        // Keeps the current row unless the smoothed heading clearly calls for another.
        private int PickRow(int current)
        {
            float vertical = Mathf.Abs(this.upward);
            if (current == RowE ? vertical > FaceVerticalAbove : vertical > FaceSideBelow)
            {
                return this.upward > 0f ? RowN : RowS;
            }
            return RowE;
        }

        private void Show(Sprite[] sheet, int columns, int frame)
        {
            int shown = this.entry.directional ? this.row : RowS;
            this.art.sprite = sheet[shown * columns + frame % columns];
            this.art.flipX = Mirrored(shown);
        }

        // S is drawn facing left, E and N facing right; W is E mirrored.
        private bool Mirrored(int shownRow) => shownRow == RowS ? this.facingRight : !this.facingRight;

        private void OnDied(Wax dead)
        {
            int order = this.art.sortingOrder;
            float scale = this.entry.effectScale;
            Vector3 position = this.transform.position;

            WaxArtLibrary.Effect melt = this.library.deathMelt;
            OneShotSprite.Play(melt.frames, melt.fps, position, false, order - 1, scale);
            WaxArtLibrary.Effect drop = this.library.dropResource;
            OneShotSprite.Play(drop.frames, drop.fps, position + new Vector3(0f, this.bodyHeight * 0.5f, 0f), false, order + 4);

            if (this.entry.die.Length == 0) return;
            int shown = this.entry.directional ? this.row : RowS;
            var frames = new Sprite[this.entry.dieColumns];
            System.Array.Copy(this.entry.die, shown * this.entry.dieColumns, frames, 0, frames.Length);
            OneShotSprite.Play(frames, this.entry.dieFps, position, Mirrored(shown), order);
        }
    }
}
