using UnityEngine;

namespace GuardianOfDawn
{
    // Lính trấn thủ – Giữ vững (GDD 4.6): the whole wall takes no damage for a few seconds, and
    // neither does the squad, which lets nothing past it meanwhile, not even a boss.
    // Time it for the boss reaching the wall or its charge. A wall of light rises round the squad (HoldVisual);
    // the shields it shows before the town wall are set per map in the level asset (LevelDefinition.WallShields),
    // and a map without any gets one at the wall's centre.
    public class HoldSkill : SquadSkill
    {
        [SerializeField, Min(0.1f)] private float seconds = 4f;
        [SerializeField, Min(0.1f)] private float boostedSeconds = 6f;
        // How far above the effect's centre its foot is drawn, as a share of its size (the stand at the
        // bottom of the panel art).
        [SerializeField] private float footHeight = 0.38f;

        public float Seconds => SecondsAt(IsBoosted ? SquadDefinition.MaxRank : 1);
        public float SecondsAt(int rank) => rank >= SquadDefinition.MaxRank ? this.boostedSeconds : this.seconds;
        protected override float PlaySeconds => Seconds;
        public float FootHeight => this.footHeight;
        public float EffectScale => this.effectScale;

        public override string GuideText =>
            "Dùng khi trùm sắp húc tường hoặc khi đội sắp vỡ. Tường thành và cả đội không mất máu, không con quái nào lọt qua, kể cả trùm.";
        public override string GuideTitle(SquadDefinition definition, int rank) => $"Giữ {SecondsAt(rank):0.#} giây";
        public override string GuideLine(SquadDefinition definition, int rank) =>
            rank >= 3 ? "Hai lớp tường, vòng mặt trời dưới chân." : rank == 2 ? "Tường cao hơn." : "Một lớp tường ánh sáng.";

        private Wall Wall => Squad.Run != null ? Squad.Run.Wall : FindAnyObjectByType<Wall>();

        protected override bool FindTarget()
        {
            Wall wall = Wall;
            return wall != null && !wall.IsDestroyed;
        }

        protected override bool Activate()
        {
            Wall wall = Wall;
            if (wall == null) return false;
            wall.HoldFor(Seconds);
            // The wax stand just outside the outermost row of panes.
            Squad.HoldFor(Seconds, HoldVisual.OuterRadius(Squad.Rank) + 0.2f);
            HoldVisual.Raise(Squad, Seconds);
            LevelDefinition.WallShield[] shields = Squad.Run != null && Squad.Run.Definition != null ? Squad.Run.Definition.WallShields : null;
            if (shields == null || shields.Length == 0)
            {
                PlayEffect(wall.transform.position, Seconds);
                return true;
            }
            foreach (LevelDefinition.WallShield shield in shields)
            {
                if (shield == null) continue;
                PlayEffect(Centre(shield, this.effectScale, this.footHeight), Seconds, shield.angle, shield.faceRight, shield.scale);
            }
            return true;
        }

        // Where the effect's centre goes so that the shield's stand is on `shield.position`.
        public static Vector2 Centre(LevelDefinition.WallShield shield, float effectScale, float footHeight)
        {
            Vector2 up = Quaternion.Euler(0f, 0f, shield.angle) * Vector2.up;
            return shield.position + up * footHeight * effectScale * shield.scale;
        }
    }
}
