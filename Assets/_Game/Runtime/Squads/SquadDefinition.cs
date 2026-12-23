using UnityEngine;

namespace GuardianOfDawn
{
    // Where a squad of a type stands (GDD 4.6): Lính trấn thủ on the wall, Thợ săn along the roads,
    // Công binh beside the structures and the wall.
    public enum SquadPostKind
    {
        Road,
        Wall,
        Support,
    }

    // One type of soldier squad (GDD 4.6): Lính trấn thủ, Thợ săn, Công binh.
    // A squad is three soldiers standing close together. They share the squad's health: one soldier
    // falls for every third of it lost. Range, attack speed and damage are per soldier.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Squad Definition")]
    public class SquadDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Squad";
        // The research node that unlocks this type (GDD 4.6: Lính trấn thủ R03, Thợ săn R04, Công binh R08).
        // Empty = always available.
        [SerializeField] private string research = "";
        [SerializeField, Min(1)] private int trainCost = 60;
        [SerializeField, Min(1)] private int memberCount = 3;
        [SerializeField] private SquadPostKind postKind = SquadPostKind.Road;
        // Walking speed when sent to another post in the day, in units a second.
        [SerializeField, Min(0.1f)] private float moveSpeed = 1.6f;

        // Health of the whole squad, shared by its soldiers. A squad on the wall lends all of it to the wall.
        [SerializeField, Min(1f)] private float maxHp = 90f;
        [SerializeField, Min(0.1f)] private float range = 3f;
        //tba = time between attack
        [SerializeField, Min(0.01f)] private float tba = 0.8f;
        [SerializeField, Min(0f)] private float damage = 3f;
        [SerializeField] private DamageType damageType = DamageType.Bullet;

        // Formation: sideways distance between soldiers, and how far below the row every second soldier
        // stands (the middle one of three), so the squad reads as a group, not a line.
        [SerializeField, Min(0.1f)] private float spacing = 0.35f;
        [SerializeField, Min(0f)] private float rowDepth = 0.25f;
        // Icon and fallback look (idle, facing the camera).
        [SerializeField] private Sprite sprite;

        [Header("Role (GDD 4.6)")]
        // Thợ săn: each hit stops the wax healing for this long (solvent-dipped rounds). 0 = no effect.
        [SerializeField, Min(0f)] private float healBlockSeconds;
        // Thợ săn: how many wax each standing soldier stops on the road (they fight the squad instead of walking
        // on). Wax past that number walk by, and bosses are never stopped. 0 = does not block.
        [SerializeField, Min(0)] private int blocksPerSoldier;
        // How close to the squad a wax has to come to be stopped.
        [SerializeField, Min(0.1f)] private float blockRadius = 0.6f;
        // Công binh: wall health repaired a second in the day, while it stands at its place beside the wall.
        [SerializeField, Min(0f)] private float wallRepairPerSecond;
        // Công binh: how long it takes to put up a ruined structure in the day. It walks there from the wall,
        // however far, does it for free and comes back. 0 = does not go out to repair.
        [SerializeField, Min(0f)] private float rebuildSeconds;
        // The same for cooling down an overheated one.
        [SerializeField, Min(0f)] private float coolSeconds = 4f;

        [Header("Look")]
        [SerializeField] private SoldierPoses poses = new SoldierPoses();
        // Plays the poses as clips (built from them by Guardian Of Dawn > Art > Build Squad Animations).
        // Empty = SoldierAnimator shows the stills.
        [SerializeField] private RuntimeAnimatorController animator;
        [SerializeField] private Sprite muzzleFlash;
        // Gun tip in the fire pose, from the soldier's feet in world units, for S, E and N (W mirrors E).
        // Taken from the drawings: the S drawings aim to the right, the N drawings up and to the left.
        [SerializeField] private Vector2[] muzzleOffsets =
            { new Vector2(0.2f, 0.2f), new Vector2(0.22f, 0.27f), new Vector2(-0.16f, 0.35f) };

        [Header("Rank (GDD 4.9)")]
        // Total XP the squad needs for rank 2 and for rank 3.
        [SerializeField] private int[] rankXp = { 10, 30 };
        // Each rank above the first adds this share of the base health, and of the base damage.
        [SerializeField, Range(0f, 1f)] private float rankHpBonus = 0.15f;
        [SerializeField, Range(0f, 1f)] private float rankDamageBonus = 0.15f;
        // How the squad earns XP, by its role: the Hunter per kill, the Warden per wave it lives through
        // (plus a bonus when nobody fell), the Engineer per repair: wall health mended and structures rebuilt.
        [SerializeField, Min(0)] private int xpPerKill;
        [SerializeField, Min(0)] private int xpPerWave;
        [SerializeField, Min(0)] private int xpFlawlessWave;
        // Công binh: 1 XP for every this much wall health repaired (0 = none), and XP per structure rebuilt.
        [SerializeField, Min(0f)] private float wallHpPerXp;
        [SerializeField, Min(0)] private int xpPerRebuild;

        public const int MaxRank = 3;

        public string DisplayName => this.displayName;
        public string Research => this.research;
        public int TrainCost => this.trainCost;
        public int MemberCount => this.memberCount;
        public SquadPostKind PostKind => this.postKind;
        public float MoveSpeed => this.moveSpeed;
        // GDD 4.6: Lính trấn thủ hold their place on the wall in the day; the others can be moved any time.
        public bool MovesInDay => this.postKind != SquadPostKind.Wall;
        public float MaxHp => this.maxHp;
        public float Range => this.range;
        public float TBA => this.tba;
        public float Damage => this.damage;
        public DamageType DamageType => this.damageType;
        public float Spacing => this.spacing;
        public float RowDepth => this.rowDepth;
        public Sprite Sprite => this.sprite;
        public SoldierPoses Poses => this.poses;
        public RuntimeAnimatorController Animator => this.animator;
        public Sprite MuzzleFlash => this.muzzleFlash;
        public float HealBlockSeconds => this.healBlockSeconds;
        public int BlocksPerSoldier => this.blocksPerSoldier;
        public float BlockRadius => this.blockRadius;
        public float WallRepairPerSecond => this.wallRepairPerSecond;
        public float RebuildSeconds => this.rebuildSeconds;
        public float CoolSeconds => this.coolSeconds;
        public float WallHpPerXp => this.wallHpPerXp;
        public int XpPerRebuild => this.xpPerRebuild;
        public int XpPerKill => this.xpPerKill;
        public int XpPerWave => this.xpPerWave;
        public int XpFlawlessWave => this.xpFlawlessWave;

        // The rank (1..3) a squad with `xp` has earned.
        public int RankFor(int xp)
        {
            int rank = 1;
            for (int i = 0; this.rankXp != null && i < this.rankXp.Length && rank < MaxRank; i++)
            {
                if (xp < this.rankXp[i]) break;
                rank++;
            }
            return rank;
        }

        // Total XP for `rank`, or -1 past the top rank.
        public int XpFor(int rank)
        {
            if (rank <= 1) return 0;
            int i = rank - 2;
            return this.rankXp != null && i < this.rankXp.Length && rank <= MaxRank ? this.rankXp[i] : -1;
        }

        public float MaxHpAt(int rank) => this.maxHp * (1f + this.rankHpBonus * (Mathf.Clamp(rank, 1, MaxRank) - 1));
        public float DamageAt(int rank) => this.damage * (1f + this.rankDamageBonus * (Mathf.Clamp(rank, 1, MaxRank) - 1));

        public Vector2 MuzzleOffset(Facing facing)
        {
            int row = facing == Facing.W ? 1 : (int)facing;
            Vector2 tip = this.muzzleOffsets != null && row < this.muzzleOffsets.Length ? this.muzzleOffsets[row] : Vector2.up * 0.2f;
            if (facing == Facing.W) tip.x = -tip.x;
            return tip;
        }
    }
}
