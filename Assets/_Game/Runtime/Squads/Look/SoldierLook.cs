using UnityEngine;

namespace GuardianOfDawn
{
    // The drawn frames of one soldier type at one rank, and how they play. The sheets come from
    // Tools/ArtGen/gen_soldier_lowpoly.py and are cut by Guardian Of Dawn > Art > Build Soldier Looks.
    // Rows run S, SE, E, NE, N, NW, W, SW (the shot: the same with the headings between); nothing is mirrored.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Soldier Look")]
    public class SoldierLook : ScriptableObject
    {
        public const int WalkFrames = 8, FightFrames = 13, ShotFrames = 7, TurnFrames = 16, FallFrames = 7, WorkFrames = 8;
        public const int GuardFrame = 3;

        // A blow, in seconds: wind up, lunge, contact, a held moment, recover.
        public const float BlowHit = 0.23f, BlowHold = 0.06f, BlowSeconds = 0.62f;
        // The shot's kick, from the moment it is fired.
        public const float RecoilSeconds = 0.3f;
        // Struck down: on the ground, then still, then gone.
        public const float FallLands = 0.36f, FallFades = 1.5f, FallGone = 2.3f;

        [SerializeField] private Sprite[] walk = new Sprite[0];
        [SerializeField] private Sprite[] fight = new Sprite[0];
        [SerializeField] private Sprite[] shoot = new Sprite[0];
        [SerializeField] private Sprite[] turn = new Sprite[0];
        [SerializeField] private Sprite[] fall = new Sprite[0];
        // Công binh only: the wrench and the welding arm.
        [SerializeField] private Sprite[] work = new Sprite[0];
        // The clash of his blow and the flame at his barrel, in his own colours, drawn pointing right.
        [SerializeField] private Sprite[] hit = new Sprite[0];
        [SerializeField] private Sprite[] muzzleFlame = new Sprite[0];
        [SerializeField] private SoldierEffects effects;
        // Road covered by one full stride, in world units: the feet keep to it, so they don't slide.
        [SerializeField, Min(0.05f)] private float stride = 0.446f;
        // Where things happen on the model, in world units: forward, left, up.
        [SerializeField] private Vector3 muzzle = new Vector3(0.32f, -0.05f, 0.43f);
        [SerializeField] private Vector3 weld = new Vector3(0.24f, -0.1f, 0.25f);
        [SerializeField, Min(0.1f)] private float headHeight = 0.74f;
        [SerializeField] private Color shotColor = new Color32(0xff, 0xe0, 0x8a, 0xff);

        private static readonly float[] BlowEnds = { 0.06f, 0.13f, 0.19f, 0.225f, 0.3f, 0.36f, 0.42f, 0.5f, 0.62f };
        private static readonly float[] FallEnds = { 0.09f, 0.19f, 0.28f, 0.36f, 0.45f, 0.53f };

        public bool HasWork => this.work.Length >= 8 * WorkFrames;
        public bool IsComplete => this.walk.Length >= 8 * WalkFrames && this.fight.Length >= 8 * FightFrames
                                  && this.shoot.Length >= 16 * ShotFrames && this.turn.Length >= TurnFrames && this.fall.Length >= 8 * FallFrames;
        public SoldierEffects Effects => this.effects;
        public Sprite[] HitFrames => this.hit;
        public Sprite[] MuzzleFrames => this.muzzleFlame;
        public float Stride => this.stride;
        public float HeadHeight => this.headHeight;
        public Color ShotColor => this.shotColor;

        // `heading` is in sheet degrees: 0 = S, 90 = E, 180 = N, 270 = W.
        public Sprite Walk(float heading, float strides) =>
            this.walk[Row(heading, 8) * WalkFrames + Mathf.FloorToInt(Mathf.Repeat(strides, 1f) * WalkFrames) % WalkFrames];

        // On his feet; `guard` 0..1 brings the weapon up. Half headings only exist with the weapon up.
        public Sprite Stand(float heading, float guard)
        {
            int half = Row(heading, 16);
            return half % 2 == 1 ? this.turn[half] : this.fight[half / 2 * FightFrames + Mathf.RoundToInt(Mathf.Clamp01(guard) * GuardFrame)];
        }

        public Sprite Blow(float heading, float seconds)
        {
            int frame = GuardFrame;
            for (int i = 0; i < BlowEnds.Length; i++)
            {
                if (seconds >= BlowEnds[i]) continue;
                frame = GuardFrame + 1 + i;
                break;
            }
            return this.fight[Row(heading, 8) * FightFrames + frame];
        }

        // `raise` 0..1 brings the gun to the shoulder; `sinceShot` runs from the moment it fired.
        public Sprite Shot(float heading, float raise, float sinceShot)
        {
            int frame = raise < 0.5f ? 0 : raise < 1f ? 1
                : sinceShot < 0f || sinceShot >= RecoilSeconds ? 2 : sinceShot < 0.06f ? 3 : sinceShot < 0.12f ? 4 : sinceShot < 0.2f ? 5 : 6;
            return this.shoot[Row(heading, 16) * ShotFrames + frame];
        }

        public Sprite Fall(float heading, float seconds)
        {
            int frame = 0;
            while (frame < FallEnds.Length && seconds >= FallEnds[frame]) frame++;
            return this.fall[Row(heading, 8) * FallFrames + frame];
        }

        public Sprite Work(float heading, float turns) =>
            this.work[Row(heading, 8) * WorkFrames + Mathf.FloorToInt(Mathf.Repeat(turns, 1f) * WorkFrames) % WorkFrames];

        // Where the barrel's tip / the weld is, from his feet, when he looks along `heading`.
        public Vector2 MuzzleAt(float heading) => OnScreen(this.muzzle, heading);
        public Vector2 WeldAt(float heading) => OnScreen(this.weld, heading);

        // The camera looks down at 28 degrees: ground depth shows at 0.47 of its length, height at 0.88.
        private const float GroundSquash = 0.469f, HeightSquash = 0.883f;

        private static Vector2 OnScreen(Vector3 point, float heading)
        {
            float angle = (heading - 90f) * Mathf.Deg2Rad, c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            return new Vector2(point.x * c - point.y * s, (point.x * s + point.y * c) * GroundSquash + point.z * HeightSquash);
        }

        public static float HeadingOf(Vector2 direction) =>
            Mathf.Repeat(Mathf.Atan2(direction.y / GroundSquash, direction.x) * Mathf.Rad2Deg + 90f, 360f);

        private static int Row(float heading, int rows) => Mathf.RoundToInt(Mathf.Repeat(heading, 360f) / 360f * rows) % rows;
    }
}
