using UnityEngine;

namespace GuardianOfDawn
{
    // Which posts a type takes first (GDD 4.6): Lính trấn thủ by the wall, Thợ săn further up the road, Công binh by
    // the structures. Every post is on the road, and any squad may stand on any free one.
    public enum SquadPostKind
    {
        Road,
        Wall,
        Support,
    }

    // One type of soldier squad (GDD 4.6): Lính trấn thủ, Thợ săn, Công binh.
    // A squad is three soldiers standing close together, each with his own third of its health. Range, attack speed and damage are per soldier.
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

        // Health of the whole squad: each soldier has an equal part of it, his own.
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
        // The drawn bust on the HUD (Tools/ArtGen/gen_squad_portraits.py). Empty = the icon above.
        [SerializeField] private Sprite portrait;
        // The skill on the squad's prefab, and a scene of it at each rank, for the guide in the Collection.
        [SerializeField] private SquadSkill skill;
        [SerializeField] private Sprite[] skillPictures = new Sprite[0];

        [Header("Role (GDD 4.6)")]
        // Thợ săn: each hit stops the wax healing for this long (solvent-dipped rounds). 0 = no effect.
        [SerializeField, Min(0f)] private float healBlockSeconds;
        // How many wax each standing soldier stops on the road (they fight him instead of walking on). Wax past that number walk by, and bosses are never stopped. 0 = does not block.
        [SerializeField, Min(0)] private int blocksPerSoldier;
        // How close to the squad a wax has to come to be stopped.
        [SerializeField, Min(0.1f)] private float blockRadius = 0.6f;
        // Công binh: wall health repaired a second in the day, while it stands at its place beside the wall.
        [SerializeField, Min(0f)] private float wallRepairPerSecond;
        // Công binh: structure health one soldier mends a second at rank 1, and the share each rank adds. 0 = none.
        [SerializeField, Min(0f)] private float towerRepairPerSecond;
        // How far from the squad he looks for structures to mend. 0 = as far as he shoots.
        [SerializeField, Min(0f)] private float repairRange;
        [SerializeField, Min(0f)] private float towerRepairRankBonus = 0.3f;
        // From the start of a blow at a wax he holds until it lands. 0 = no blows: he shoots it instead.
        [SerializeField, Min(0f)] private float strikeSeconds;
        // How fast his bullets fly, in units a second. 0 = a shot hits at once.
        [SerializeField, Min(0f)] private float bulletSpeed;
        // Strikes with a shield, which pushes the air in front of it.
        [SerializeField] private bool shielded;
        // Công binh: how long it takes to put up a ruined structure within its range in the day, for free.
        // 0 = does not rebuild.
        [SerializeField, Min(0f)] private float rebuildSeconds;
        // The same for cooling down an overheated one.
        [SerializeField, Min(0f)] private float coolSeconds = 4f;

        [Header("Look")]
        // The drawn frames per rank (Guardian Of Dawn > Art > Build Soldier Looks). Without them the poses below play.
        [SerializeField] private SoldierLook[] looks = new SoldierLook[0];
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
        public float MaxHp => this.maxHp;
        public float Range => this.range;
        public float TBA => this.tba;
        public float Damage => this.damage;
        public DamageType DamageType => this.damageType;
        public float Spacing => this.spacing;
        public float RowDepth => this.rowDepth;
        public Sprite Sprite => this.sprite;
        public Sprite Portrait => this.portrait != null ? this.portrait : this.sprite;
        public SquadSkill Skill => this.skill;
        public Sprite SkillPicture(int rank) => rank >= 1 && rank <= this.skillPictures.Length ? this.skillPictures[rank - 1] : null;
        public SoldierPoses Poses => this.poses;
        public RuntimeAnimatorController Animator => this.animator;
        public Sprite MuzzleFlash => this.muzzleFlash;
        public float HealBlockSeconds => this.healBlockSeconds;
        public int BlocksPerSoldier => this.blocksPerSoldier;
        public float BlockRadius => this.blockRadius;
        public float StrikeSeconds => this.strikeSeconds;
        public float BulletSpeed => this.bulletSpeed;
        public bool IsShielded => this.shielded;
        public float RepairRange => this.repairRange > 0f ? this.repairRange : this.range;
        public float TowerRepairPerSecond => this.towerRepairPerSecond;
        public float TowerRepairAt(int rank) => this.towerRepairPerSecond * (1f + this.towerRepairRankBonus * (Mathf.Clamp(rank, 1, MaxRank) - 1));
        // The look of a rank, or null when none is drawn.
        public SoldierLook LookAt(int rank) =>
            this.looks == null || this.looks.Length == 0 ? null : this.looks[Mathf.Clamp(rank, 1, this.looks.Length) - 1];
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
