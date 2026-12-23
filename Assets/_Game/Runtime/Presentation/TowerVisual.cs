using System;
using UnityEngine;

namespace GuardianOfDawn
{
    // Draws a structure with the tower art instead of the placeholder shape: the base of the current tier,
    // and for towers with a turning head, the head row that faces the wax it would shoot. Plays the art's
    // firing animations (the base's fire/discharge once per shot, the head's fire loop while shooting or
    // spraying) and, for towers that want it, a short tracer line from the barrel tip to the target.
    // Sheet layout is the one in Assets/Art/Towers/README.md: head rows are S, SE, E, NE, N.
    public class TowerVisual : MonoBehaviour
    {
        [Serializable]
        public class TierArt
        {
            public Sprite[] baseIdle = new Sprite[0];
            // Played once on every shot (mortar recoil, tesla discharge). Empty: the base stays idle.
            public Sprite[] baseFire = new Sprite[0];
            // Row after row, headColumns sprites in each. Empty for towers without a head.
            public Sprite[] headIdle = new Sprite[0];
            [Min(1)] public int headColumns = 2;
            // Same rows as headIdle, looped while the tower is firing. Empty: the idle head is kept.
            public Sprite[] headFire = new Sprite[0];
            [Min(1)] public int headFireColumns = 1;
            // Barrel tip of each head row (S, SE, E, NE, N) in the head's local units, measured from the
            // sheet by the level builder. West-facing rows mirror x. Empty: shots start at muzzleOffset.
            public Vector2[] headMuzzle = new Vector2[0];
            // Played once when the structure is destroyed (flash, blast, smoke), then its last frame, the
            // rubble, stays until the structure is rebuilt. Empty: the base just darkens.
            public Sprite[] baseDestroy = new Sprite[0];
            // Played over the construction that brings this tier up: tier 0 is the build (stakes, dust, the
            // tower rising), higher tiers the upgrade (scaffolding, then the new tier). Drawn with the head on.
            public Sprite[] baseBuild = new Sprite[0];
        }

        [SerializeField] private SpriteRenderer baseRenderer;
        [SerializeField] private SpriteRenderer headRenderer;
        [SerializeField] private TierArt[] tiers = new TierArt[0];
        [SerializeField, Min(0.1f)] private float framesPerSecond = 3f;
        // How long the base's fire animation lasts (mortar 0.5 s, tesla discharge 0.3 s).
        [SerializeField, Min(0.05f)] private float baseFireSeconds = 0.5f;
        [SerializeField, Min(1f)] private float headFireFps = 12f;
        // Ground depth is drawn at 72% in the tower art, so angles are stretched back before picking a row.
        [SerializeField, Range(0.1f, 1f)] private float groundSquash = 0.72f;
        [SerializeField] private bool drawTracer = true;
        [SerializeField] private Color tracerColor = new Color(1f, 0.85f, 0.4f, 1f);
        // Where shots start on towers without a head, in the tower's local units (Base pivot, before scaling).
        [SerializeField] private Vector2 muzzleOffset = new Vector2(0f, 0.3f);
        // After a shot the head keeps facing that target, and plays its fire loop, this long.
        [SerializeField, Min(0f)] private float holdAimSeconds = 0.4f;
        // 0: the head's fire sheet loops while firing (machine gun, flamethrower). Above 0: every shot plays
        // this many frames once, from the shot on; a row holding several such runs plays them in turn, one per
        // shot (the sniper nest's tier 2: the blue gunner's shot, then the red one's).
        [SerializeField, Min(0)] private int headFireShotFrames = 0;
        [SerializeField, Min(0.1f)] private float destroySeconds = 1f;
        // The destroy art is already drawn as rubble, so it is darkened less than Structure's 0.3.
        [SerializeField, Range(0f, 1f)] private float rubbleBrightness = 0.85f;

        private Structure structure;
        private ConeSpray spray;
        private int headRow = 2;
        private bool headFlip;
        private Wax lastTarget;
        private float lastShotTime = float.NegativeInfinity;
        private int shotCount;

        // Shots fired so far; a shot's own handlers that run before Structure.Acted see it before it counts.
        public int ShotCount => this.shotCount;
        // Shatter resets the tier to 0, so the tier it stood at is remembered for its collapse.
        private int standingTier;
        private TierArt fallenArt;
        private float shatteredTime;
        private BuildProgressBar bar;

        // The tower as it stands at `tier`, for effects drawn over it: the base, and the head on it or null.
        public Sprite Picture(int tier, out Sprite head)
        {
            head = null;
            if (this.tiers.Length == 0) return this.baseRenderer != null ? this.baseRenderer.sprite : null;
            TierArt art = this.tiers[Mathf.Clamp(tier, 0, this.tiers.Length - 1)];
            if (art.headIdle.Length > 0) head = art.headIdle[Mathf.Min(this.headRow * art.headColumns, art.headIdle.Length - 1)];
            return art.baseIdle.Length > 0 ? art.baseIdle[0] : null;
        }

        public SpriteRenderer Base => this.baseRenderer;
        public SpriteRenderer Head => this.headRenderer;

        // Dựng khẩn cấp: the tower falls into its place from above, squashes and settles.
        public const float FallSeconds = 0.12f;
        private const float SettleSeconds = 0.5f;
        private float droppedAt = float.NegativeInfinity;
        private bool dropping;
        private Vector3 baseHome, baseScale, headHome, headScale;

        public void DropIn()
        {
            if (this.baseRenderer == null) return;
            if (!this.dropping)
            {
                this.baseHome = this.baseRenderer.transform.localPosition;
                this.baseScale = this.baseRenderer.transform.localScale;
                if (this.headRenderer != null)
                {
                    this.headHome = this.headRenderer.transform.localPosition;
                    this.headScale = this.headRenderer.transform.localScale;
                }
            }
            this.dropping = true;
            this.droppedAt = Time.time;
        }

        private void MoveDrop()
        {
            if (!this.dropping) return;
            float t = Time.time - this.droppedAt, fall = Mathf.Clamp01(t / FallSeconds), settle = t - FallSeconds;
            float squash = settle > 0f ? Mathf.Exp(-settle * 9f) * Mathf.Cos(settle * 26f) : 0f;
            float lift = 1.6f * (1f - fall * fall * fall);
            if (settle >= SettleSeconds)
            {
                this.dropping = false;
                squash = lift = 0f;
            }
            var stretch = new Vector3(1f + 0.16f * squash, 1f - 0.2f * squash, 1f);
            this.baseRenderer.transform.localPosition = this.baseHome + Vector3.up * lift;
            this.baseRenderer.transform.localScale = Vector3.Scale(this.baseScale, stretch);
            if (this.headRenderer == null || this.headRenderer.transform.IsChildOf(this.baseRenderer.transform)) return;
            this.headRenderer.transform.localPosition = new Vector3(this.headHome.x, this.headHome.y * stretch.y + lift, this.headHome.z);
            this.headRenderer.transform.localScale = Vector3.Scale(this.headScale, stretch);
        }

        private TierArt Art => this.tiers.Length > 0 ? this.tiers[Mathf.Min(this.structure.Tier, this.tiers.Length - 1)] : null;

        private void Awake()
        {
            this.structure = GetComponent<Structure>();
            this.spray = GetComponent<ConeSpray>();
        }

        private void OnEnable()
        {
            if (this.structure == null) return;
            this.structure.Acted += OnActed;
            this.structure.Shattered += OnShattered;
            this.structure.Built += OnBuilt;
        }

        private void OnDisable()
        {
            if (this.structure == null) return;
            this.structure.Acted -= OnActed;
            this.structure.Shattered -= OnShattered;
            this.structure.Built -= OnBuilt;
            BuildProgressBar.Hide(this.bar);
            this.bar = null;
        }

        // While it goes up: the build or upgrade animation follows the work, a bar shows how far it is, and
        // dust puffs off the site. False: draw it as usual.
        private bool DrawConstruction(TierArt art)
        {
            if (!this.structure.IsBuilding || this.structure.State != StructureState.Active) return false;

            float progress = this.structure.BuildProgress;
            if (this.bar == null)
            {
                this.bar = BuildProgressBar.Show(this.transform.position + Vector3.up * TopOfArt(art));
                Dust(6, 0.5f);
            }
            this.bar.Set(progress);

            Sprite[] frames = art.baseBuild.Length > 0 ? art.baseBuild : art.baseIdle;
            if (frames.Length > 0)
            {
                int frame = Mathf.Min(Mathf.FloorToInt(progress * frames.Length), frames.Length - 1);
                this.baseRenderer.sprite = frames[frame];
            }
            this.baseRenderer.sortingOrder = SortOrder.ForY(this.transform.position.y);
            // The build sheets are drawn with the head on.
            if (this.headRenderer != null) this.headRenderer.enabled = art.baseBuild.Length == 0 && art.headIdle.Length > 0;
            if (UnityEngine.Random.value < Time.deltaTime * 6f) Dust(1, 0.35f);
            return true;
        }

        private void OnBuilt(Structure built)
        {
            BuildProgressBar.Hide(this.bar);
            this.bar = null;
            // Done: a ring of dust and a flash of light round the new tower.
            Vector2 ground = this.transform.position;
            FxRing.Spawn(new FxRing.Spec
            {
                center = ground, startRadius = 0.25f, endRadius = 1.1f, duration = 0.45f, width = 0.1f,
                color = new Color(1f, 0.9f, 0.55f, 0.9f), ripples = 8, rippleSize = 0.05f, order = SortOrder.Tracer - 2,
            });
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = ground + Vector2.up * 0.5f, lifetime = 0.35f, startScale = 0.6f,
                endScale = 1.8f, color = new Color(1f, 0.97f, 0.8f, 0.7f), fadeOutFrom = 0.2f, order = SortOrder.Tracer - 1,
            });
            Dust(8, 0.6f);
        }

        private void Dust(int count, float spread)
        {
            Vector2 ground = this.transform.position;
            for (int i = 0; i < count; i++)
            {
                Vector2 offset = new Vector2(UnityEngine.Random.Range(-spread, spread), UnityEngine.Random.Range(-0.1f, 0.25f));
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = ground + offset,
                    velocity = new Vector2(offset.x * 0.8f, UnityEngine.Random.Range(0.3f, 0.7f)), drag = 1.5f,
                    lifetime = UnityEngine.Random.Range(0.6f, 0.9f), startScale = 0.25f, endScale = 0.6f,
                    color = new Color(0.86f, 0.8f, 0.68f, 0.6f), fadeIn = 0.1f, fadeOutFrom = 0.3f, order = SortOrder.Tracer - 3,
                });
            }
        }

        // Height of the top of the idle art above the pivot, in world units.
        private float TopOfArt(TierArt art)
        {
            Sprite idle = art.baseIdle.Length > 0 ? art.baseIdle[0] : this.baseRenderer.sprite;
            if (idle == null) return 1.2f;
            return idle.bounds.max.y * this.baseRenderer.transform.lossyScale.y + 0.15f;
        }

        private void OnShattered(Structure shattered)
        {
            if (this.tiers.Length == 0) return;
            this.fallenArt = this.tiers[Mathf.Min(this.standingTier, this.tiers.Length - 1)];
            this.shatteredTime = Time.time;
        }

        // Plays the collapse and holds the rubble while the structure is rubble. False: draw it as usual.
        private bool DrawRubble()
        {
            if (this.structure.State != StructureState.Rubble || this.fallenArt == null || this.fallenArt.baseDestroy.Length == 0)
            {
                return false;
            }
            Sprite[] frames = this.fallenArt.baseDestroy;
            int frame = Mathf.FloorToInt((Time.time - this.shatteredTime) / this.destroySeconds * frames.Length);
            this.baseRenderer.sprite = frames[Mathf.Clamp(frame, 0, frames.Length - 1)];
            Color c = this.baseRenderer.color;
            float b = this.rubbleBrightness;
            this.baseRenderer.color = new Color(b, b, b, c.a);
            this.baseRenderer.sortingOrder = SortOrder.ForY(this.transform.position.y);
            if (this.headRenderer != null) this.headRenderer.enabled = false;
            return true;
        }

        private void LateUpdate()
        {
            MoveDrop();
            TierArt art = this.Art;
            if (art == null) return;
            if (DrawRubble()) return;
            if (DrawConstruction(art)) return;
            if (this.structure.State != StructureState.Rubble) this.standingTier = this.structure.Tier;

            float sinceShot = Time.time - this.lastShotTime;
            int frame = Mathf.FloorToInt(Time.time * this.framesPerSecond);
            if (art.baseFire.Length > 0 && sinceShot < this.baseFireSeconds && this.structure.IsActive)
            {
                int fireFrame = Mathf.FloorToInt(sinceShot / this.baseFireSeconds * art.baseFire.Length);
                this.baseRenderer.sprite = art.baseFire[Mathf.Clamp(fireFrame, 0, art.baseFire.Length - 1)];
            }
            else if (art.baseIdle.Length > 0)
            {
                this.baseRenderer.sprite = art.baseIdle[frame % art.baseIdle.Length];
            }
            int order = SortOrder.ForY(this.transform.position.y);
            this.baseRenderer.sortingOrder = order;

            if (this.headRenderer == null) return;

            bool hasHead = art.headIdle.Length > 0;
            this.headRenderer.enabled = hasHead;
            if (!hasHead) return;

            bool firing = false;
            if (this.structure.IsActive)
            {
                bool holding = this.lastTarget != null && this.lastTarget.isActiveAndEnabled && sinceShot < this.holdAimSeconds;
                bool spraying = this.spray != null && this.spray.IsSpraying;
                if (spraying)
                {
                    Aim(this.spray.Aim);
                }
                else
                {
                    Wax target = holding ? this.lastTarget : TargetSelector.ClosestToWall(this.transform.position, this.structure.Range);
                    if (target != null) Aim(target.transform.position - this.transform.position);
                }
                firing = spraying || sinceShot < this.holdAimSeconds;
                if (!spraying && this.headFireShotFrames > 0) firing = sinceShot < this.headFireShotFrames / this.headFireFps;
            }

            if (firing && art.headFire.Length > 0 && this.headFireShotFrames > 0 && art.headFireColumns >= this.headFireShotFrames)
            {
                int runs = art.headFireColumns / this.headFireShotFrames;
                int run = (this.shotCount - 1 + runs) % runs;
                int fireFrame = run * this.headFireShotFrames + Mathf.Min(Mathf.FloorToInt(sinceShot * this.headFireFps), this.headFireShotFrames - 1);
                int index = this.headRow * art.headFireColumns + fireFrame;
                this.headRenderer.sprite = art.headFire[Mathf.Min(index, art.headFire.Length - 1)];
            }
            else if (firing && art.headFire.Length > 0)
            {
                int fireFrame = Mathf.FloorToInt(Time.time * this.headFireFps) % art.headFireColumns;
                int index = this.headRow * art.headFireColumns + fireFrame;
                this.headRenderer.sprite = art.headFire[Mathf.Min(index, art.headFire.Length - 1)];
            }
            else
            {
                int index = this.headRow * art.headColumns + frame % art.headColumns;
                this.headRenderer.sprite = art.headIdle[Mathf.Min(index, art.headIdle.Length - 1)];
            }
            this.headRenderer.flipX = this.headFlip;
            this.headRenderer.sortingOrder = order + 1;
        }

        // Rows: 0 = S (toward the camera), 1 = SE, 2 = E, 3 = NE, 4 = N. West-facing rows are the east ones flipped.
        private void Aim(Vector2 direction)
        {
            float angle = Mathf.Atan2(direction.y / this.groundSquash, direction.x) * Mathf.Rad2Deg;
            int step = Mathf.RoundToInt(angle / 45f);
            if (step > 4) step -= 8;
            if (step <= -4) step += 8;

            this.headFlip = Mathf.Abs(step) > 2;
            if (this.headFlip) step = step > 0 ? 4 - step : -4 - step;
            this.headRow = step + 2;
        }

        private void OnActed(Structure acted, Wax target)
        {
            this.lastShotTime = Time.time;
            this.shotCount++;
            if (target == null) return;
            this.lastTarget = target;
            if (!this.drawTracer) return;
            // A tower boosted by a supply crate shoots green, a little thicker.
            if (this.structure.IsBoosted) ShotTracer.Draw(MuzzleToward(target.transform.position), target.transform.position, SupplyDrop.BoostColor, 0.09f, 0.1f);
            else ShotTracer.Draw(MuzzleToward(target.transform.position), target.transform.position, this.tracerColor);
        }

        // The barrel tip as drawn now (current head row), or the fixed muzzle of a tower without a head.
        public Vector2 Muzzle()
        {
            TierArt art = this.Art;
            bool hasHead = this.headRenderer != null && art != null && art.headIdle.Length > 0;
            if (!hasHead || art.headMuzzle.Length <= this.headRow)
            {
                return this.transform.TransformPoint(this.muzzleOffset);
            }
            Vector2 tip = art.headMuzzle[this.headRow];
            if (this.headFlip) tip.x = -tip.x;
            return this.headRenderer.transform.TransformPoint(tip);
        }

        // A point of the head art, in pixels from the head cell's centre (y up) as drawn on the current row: the
        // row's west-facing mirror flips it. For heads with several barrels (the sniper nest's two gunners).
        public Vector2 HeadPoint(Vector2 pixels)
        {
            if (this.headRenderer == null) return this.transform.TransformPoint(this.muzzleOffset);
            if (this.headFlip) pixels.x = -pixels.x;
            return this.headRenderer.transform.TransformPoint(pixels / 128f);
        }

        // The current head row (0 = S … 4 = N) and whether it is drawn mirrored (facing west).
        public int HeadRow => this.headRow;
        public bool HeadFlipped => this.headFlip;

        // Turns the head row to face the point first, so the tip is on the barrel that points there.
        public Vector2 MuzzleToward(Vector2 point)
        {
            if (this.headRenderer != null) Aim(point - (Vector2)this.transform.position);
            return Muzzle();
        }
    }
}
