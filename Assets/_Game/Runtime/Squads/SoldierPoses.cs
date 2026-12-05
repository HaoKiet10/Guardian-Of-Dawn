using UnityEngine;

namespace GuardianOfDawn
{
    public enum SoldierPose { Idle, Fire, Skill }

    // Which way a soldier looks. The sprite sheets hold S, E and N; W is the E sprite flipped.
    public enum Facing { S, E, N, W }

    // The drawn frames of one soldier type. Stills have one sprite per direction (index 0 = S, 1 = E,
    // 2 = N), cut by Tools/ArtGen/build_squads_from_poses.py. The walk is a loop of frames per direction
    // (Tools/ArtGen/build_squad_walk_from_video.py); the shot and the death are short rows of frames
    // (Tools/ArtGen/build_squad_death.py).
    //
    // These frames are the source of the squad's Animation Clips: Guardian Of Dawn > Art > Build Squad
    // Animations turns them into clips and an Animator Controller. At runtime only the stills are read
    // here, for a squad that has no controller.
    [System.Serializable]
    public class SoldierPoses
    {
        [SerializeField] private Sprite[] idle = new Sprite[3];
        [SerializeField] private Sprite[] fire = new Sprite[3];
        [SerializeField] private Sprite[] skill = new Sprite[3];

        [Header("Walk loops (empty = the idle still)")]
        [SerializeField] private Sprite[] walkS = new Sprite[0];
        [SerializeField] private Sprite[] walkE = new Sprite[0];
        [SerializeField] private Sprite[] walkN = new Sprite[0];

        [Header("Fire frames, one shot per direction: kick, recover, aim (empty = the fire still)")]
        [SerializeField] private Sprite[] fireS = new Sprite[0];
        [SerializeField] private Sprite[] fireE = new Sprite[0];
        [SerializeField] private Sprite[] fireN = new Sprite[0];

        [Header("Death (side view facing E; empty = the idle still tips over)")]
        [SerializeField] private Sprite[] death = new Sprite[0];

        // The still for a pose and facing, and whether to flip it. A missing pose falls back to idle.
        public Sprite Get(SoldierPose pose, Facing facing, out bool flipX)
        {
            flipX = facing == Facing.W;
            int row = facing == Facing.W ? 1 : (int)facing;
            Sprite found = Pick(Row(pose), row);
            return found != null ? found : Pick(this.idle, row);
        }

        public bool HasAny => Pick(this.idle, 0) != null;

        private Sprite[] Row(SoldierPose pose)
        {
            switch (pose)
            {
                case SoldierPose.Fire: return this.fire;
                case SoldierPose.Skill: return this.skill;
                default: return this.idle;
            }
        }

        private static Sprite Pick(Sprite[] sprites, int row) =>
            sprites != null && row < sprites.Length ? sprites[row] : null;
    }
}
