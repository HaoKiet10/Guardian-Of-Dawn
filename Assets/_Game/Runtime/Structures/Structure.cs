using GuardianOfDawn.Audio;
using UnityEngine;

namespace GuardianOfDawn
{
    public class Structure : MonoBehaviour
    {
        [SerializeField] private StructureDefinition definition;

        private StructureAction action;
        private float cooldown;
        private int tier;
        private StructureState state = StructureState.Active;
        private SpriteRenderer[] sprites;
        private Color[] originalColors;
        private float buildSeconds;
        private float buildTime;

        public StructureDefinition Definition => definition;
        public StructureState State => state;
        public bool IsActive => this.state == StructureState.Active && enabled && !this.IsBuilding;
        // Going up (built, rebuilt or upgraded): it does nothing until the work is done.
        public bool IsBuilding => this.buildTime < this.buildSeconds;
        public float BuildProgress => this.buildSeconds <= 0f ? 1f : Mathf.Clamp01(this.buildTime / this.buildSeconds);
        public event System.Action<Structure> Built;
        public event System.Action<Structure> Shattered;
        public event System.Action<Structure> Overheated;
        // Khiên cầu took a hit for it (a storm bolt, a beam or a wax's throw did nothing).
        public event System.Action<Structure> ShieldBlocked;
        // A storm bolt that left it standing but cracked (one more bolt destroys it).
        public event System.Action<Structure> Cracked;

        // Storm bolts it takes to destroy a structure; the ones before leave it cracked but working.
        public const int StormHitsToShatter = 2;
        // Storm bolts taken since it was built or rebuilt.
        public int StormHits { get; private set; }
        public bool IsCracked => this.StormHits > 0 && this.state != StructureState.Rubble;
        // Giáp phản quang: an overheated structure fires again after this many seconds.
        public const float OverheatSeconds = 5f;
        // Seconds until an overheated structure works again (0 when it isn't overheated).
        public float OverheatLeft => this.state == StructureState.Overheated ? Mathf.Max(0f, this.overheatLeft) : 0f;
        private float overheatLeft;
        // Khiên cầu (TowerShield): until then nothing hurts it.
        private float shieldUntil = float.NegativeInfinity;
        public bool IsShielded => this.state != StructureState.Rubble && Time.time < this.shieldUntil;
        public float ShieldLeft => IsShielded ? this.shieldUntil - Time.time : 0f;
        public void Shield(float seconds) => this.shieldUntil = Mathf.Max(this.shieldUntil, Time.time + seconds);

        // True (and the shield shows the hit) when the shield takes a blow meant for the structure.
        public bool BlockedByShield()
        {
            if (!IsShielded) return false;
            ShieldBlocked?.Invoke(this);
            return true;
        }
        // The plating turns only the first light hit of each day into an overheat; later hits that day land in full,
        // so a structure that has cooled down is not shielded again until the night.
        private bool platingSpent;
        public event System.Action<Structure> Upgraded;
        // Raised every time the structure fires. Target is null for auras that need none.
        public event System.Action<Structure, Wax> Acted;

        // Current tier (0 = just built). Actions read their stats from here, not from the definition,
        // so every number follows the tier.
        public int Tier => this.tier;
        public float Range => this.definition.RangeAt(this.tier) * this.rangeFactor * this.mapRangeScale;
        public float TBA => this.definition.TBAAt(this.tier) * this.tbaFactor;
        public float Damage => this.UnboostedDamage * this.BoostFactor * this.PowerFactor;
        // Without the supply crate's boost.
        public float UnboostedDamage => this.definition.DamageAt(this.tier) * this.damageFactor;

        // This tower's own changes, for this run only; the shared definition is never touched. Kept as factors,
        // so a changed tower still gets stronger when upgraded.
        private float rangeFactor = 1f;
        // The map's tower range scale (LevelDefinition.TowerRangeScale), set when it is built there.
        private float mapRangeScale = 1f;
        private float tbaFactor = 1f;
        private float damageFactor = 1f;

        // Set what the stat is right now, at the current tier. A tower with no damage of its own stays at none.
        public void SetRange(float value) => this.rangeFactor = Mathf.Max(0.1f, value) / (this.definition.RangeAt(this.tier) * this.mapRangeScale);
        public void SetMapRangeScale(float scale) => this.mapRangeScale = Mathf.Max(0.1f, scale);
        public void SetTBA(float value) => this.tbaFactor = Mathf.Max(0.01f, value) / this.definition.TBAAt(this.tier);
        public void SetDamage(float value)
        {
            float normal = this.definition.DamageAt(this.tier);
            if (normal > 0f) this.damageFactor = Mathf.Max(0f, value) / normal;
        }

        // Back to the definition's stats.
        public void ResetStats() => this.rangeFactor = this.tbaFactor = this.damageFactor = 1f;

        // Tiếp tế (SupplyDrop): a crate beside the tower raises its damage by a factor for a while.
        private float boostFactor = 1f;
        private float boostUntil = float.NegativeInfinity;
        public bool IsBoosted => Time.time < this.boostUntil;
        public float BoostLeft => Mathf.Max(0f, this.boostUntil - Time.time);
        public float BoostFactor => this.IsBoosted ? this.boostFactor : 1f;

        // Multiplies the damage by `factor` for `seconds`; a second boost keeps the stronger factor and the later end.
        public void Boost(float factor, float seconds)
        {
            this.boostFactor = this.IsBoosted ? Mathf.Max(this.boostFactor, factor) : factor;
            this.boostUntil = Mathf.Max(this.boostUntil, Time.time + seconds);
        }

        // Dựng khẩn cấp at rank 3: more damage until the structure is destroyed. Used again it does not add up.
        public float PowerFactor { get; private set; } = 1f;
        public bool IsPowered => this.PowerFactor > 1f;
        public void Empower(float factor) => this.PowerFactor = Mathf.Max(this.PowerFactor, factor);

        public bool CanUpgrade => this.IsActive && this.tier < this.definition.MaxTier;
        public int NextUpgradeCost => this.definition.UpgradeCostFrom(this.tier);

        private void Awake()
        {
            this.action = GetComponent<StructureAction>();
            this.sprites = GetComponentsInChildren<SpriteRenderer>();
            this.originalColors = new Color[this.sprites.Length];
            for (int i = 0; i < this.sprites.Length; i++)
            {
                this.originalColors[i] = this.sprites[i].color;
            }

            if (this.definition == null)
            {
                Debug.LogError("Structure is missing definition", this);
                enabled = false;
                return;
            }
            if (this.action == null)
            {
                Debug.LogError("Structure has no StructureAction component", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            StructureRegistry.Register(this);
        }

        private void OnDisable()
        {
            StructureRegistry.Unregister(this);
        }

        // Puts the structure under construction for this long; it acts again once it is done.
        // A ruin going up again: until the work is done it is still a tower the squad has lost.
        public void StartRebuild(float seconds)
        {
            Rebuild();
            StartConstruction(seconds);
            this.rebuilding = true;
        }

        private bool rebuilding;
        public bool IsRebuilding => this.rebuilding && this.IsBuilding;

        public void StartConstruction(float seconds)
        {
            this.rebuilding = false;
            this.buildSeconds = Mathf.Max(0f, seconds);
            this.buildTime = 0f;
            AudioLibrary sounds = AudioLibrary.Instance;
            if (seconds > 0f && sounds != null) Sfx.PlayAt(sounds.BuildStart, this.transform.position, sounds.BuildVolume);
        }

        // Whatever work is going on is done now.
        public void FinishConstruction()
        {
            if (!this.IsBuilding) return;
            this.buildTime = this.buildSeconds;
            Built?.Invoke(this);
        }

        private void Update()
        {
            if (this.IsBuilding)
            {
                this.buildTime += Time.deltaTime;
                if (!this.IsBuilding)
                {
                    AudioLibrary sounds = AudioLibrary.Instance;
                    if (sounds != null) Sfx.PlayAt(sounds.BuildDone, this.transform.position, sounds.BuildVolume);
                    Built?.Invoke(this);
                }
                return;
            }
            if (this.state == StructureState.Overheated)
            {
                this.overheatLeft -= Time.deltaTime;
                if (this.overheatLeft <= 0f) CoolDown();
                return;
            }
            if (this.state != StructureState.Active) return;

            this.cooldown -= Time.deltaTime;
            if (this.cooldown > 0f) return;

            if (this.action.NeedsTarget)
            {
                Wax target = TargetSelector.ClosestToWall(this.transform.position, this.Range);
                if (target == null) return;
                this.action.Act(this, target);
                PlayAttackSound();
                Acted?.Invoke(this, target);
            }
            else
            {
                this.action.Act(this, null);
                // Auras pulse on a timer whether or not anything is near; they only sound when a wax is in range.
                if (TargetSelector.ClosestToWall(this.transform.position, this.Range) != null) PlayAttackSound();
                Acted?.Invoke(this, null);
            }
            this.cooldown = this.TBA;
        }

        // Destroyed by a solar storm or a lens wax's convergence: leaves rubble and stops working.
        public void Shatter()
        {
            if (this.state == StructureState.Rubble) return;

            this.state = StructureState.Rubble;
            this.StormHits = 0;
            this.platingSpent = false;
            this.PowerFactor = 1f;
            this.buildSeconds = 0f;
            // GDD 4.9: the upgrades belong to this structure, so a storm takes them too.
            this.tier = 0;
            SetColorMultiplier(0.3f);
            Debug.Log(this.definition.DisplayName + " was shattered", this);
            AudioLibrary sounds = AudioLibrary.Instance;
            if (sounds != null) Sfx.PlayAt(sounds.Destroyed, this.transform.position, sounds.DestroyedVolume);
            Shattered?.Invoke(this);
        }

        // Hit by a storm bolt, a lens wax's convergence or the Living Prism (GDD 4.4). With Giáp phản quang (R14)
        // an active structure only overheats; an overheated one, or any structure without plating, is destroyed.
        // Rubble ignores the hit.
        public void HitByLight(bool reflectivePlating)
        {
            if (this.state == StructureState.Rubble || BlockedByShield()) return;

            if (reflectivePlating && this.state == StructureState.Active && !this.platingSpent)
            {
                this.state = StructureState.Overheated;
                this.platingSpent = true;
                this.overheatLeft = OverheatSeconds;
                SetColor(new Color(1f, 0.55f, 0.35f));
                Overheated?.Invoke(this);
                return;
            }
            Shatter();
        }

        // Hit by a storm bolt from the sky. It takes StormHitsToShatter bolts to destroy a structure: the first
        // leaves it cracked (still working, half its health bar), the next one blows it up. Giáp phản quang (R14) first turns
        // a bolt into an overheat, so a plated structure takes one bolt more. A sun rod still burns out at once.
        public void HitByStorm(bool reflectivePlating)
        {
            if (this.state == StructureState.Rubble || BlockedByShield()) return;
            if (GetComponent<LightningRod>() != null || (reflectivePlating && this.state == StructureState.Active && !this.platingSpent))
            {
                HitByLight(reflectivePlating);
                return;
            }

            this.StormHits++;
            if (this.StormHits >= StormHitsToShatter)
            {
                Shatter();
                return;
            }
            // No darkening: the health bar under it and the smoke (StructureHealthBar) show the damage.
            AudioLibrary sounds = AudioLibrary.Instance;
            if (sounds != null) Sfx.PlayAt(sounds.Destroyed, this.transform.position, sounds.DestroyedVolume * 0.5f);
            Cracked?.Invoke(this);
        }

        // The night: overheated structures work again and the plating is ready for tomorrow's first hit.
        public void RestForNight()
        {
            CoolDown();
            this.platingSpent = false;
        }

        // An overheated structure works again (OverheatSeconds after the hit, or when repaired). Other states are left
        // alone.
        public void CoolDown()
        {
            if (this.state != StructureState.Overheated) return;

            this.state = StructureState.Active;
            this.cooldown = 0f;
            SetColorMultiplier(1f);
        }

        // Công binh closed the cracks a storm bolt left.
        public void MendCracks()
        {
            if (this.state != StructureState.Rubble) this.StormHits = 0;
        }

        public void Rebuild()
        {
            if (this.state == StructureState.Active) return;

            this.state = StructureState.Active;
            this.StormHits = 0;
            this.cooldown = 0f;
            SetColorMultiplier(1f);
        }

        // Resources and research checks come later with the economy; for now this only raises the tier.
        public bool Upgrade()
        {
            if (!CanUpgrade) return false;

            this.tier++;
            Upgraded?.Invoke(this);
            return true;
        }

        private void PlayAttackSound()
        {
            Sfx.PlayAt(this.definition.AttackSound, this.transform.position, this.definition.AttackVolume);
        }

        private void SetColorMultiplier(float brightness) => SetColor(new Color(brightness, brightness, brightness));

        private void SetColor(Color tint)
        {
            for (int i = 0; i < this.sprites.Length; i++)
            {
                Color c = this.originalColors[i];
                this.sprites[i].color = new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (this.definition == null) return;

            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(this.transform.position, this.Range);
        }

        [ContextMenu("Test: shatter")]
        private void TestShatter() => Shatter();

        [ContextMenu("Test: rebuild")]
        private void TestRebuild() => Rebuild();

        [ContextMenu("Test: upgrade")]
        private void TestUpgrade()
        {
            if (Upgrade()) Debug.Log($"{this.definition.DisplayName} is now tier {this.tier}", this);
            else Debug.Log($"{this.definition.DisplayName} can't upgrade (tier {this.tier} of {this.definition.MaxTier})", this);
        }
    }
}
