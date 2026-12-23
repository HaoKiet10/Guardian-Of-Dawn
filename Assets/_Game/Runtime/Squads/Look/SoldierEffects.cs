using UnityEngine;

namespace GuardianOfDawn
{
    // The drawn effects of the soldiers' fight, and the moments that use them. The frames are cut by
    // Guardian Of Dawn > Art > Build Soldier Looks. Presentation only.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Soldier Effects")]
    public class SoldierEffects : ScriptableObject
    {
        // Air pushed by the shield, sparks of a wax blow on it.
        [SerializeField] private Sprite[] push = new Sprite[0];
        [SerializeField] private Sprite[] block = new Sprite[0];
        // The blow that kills a soldier, the dust where he lands, a piece of his health bar, the light he leaves.
        [SerializeField] private Sprite[] slain = new Sprite[0];
        [SerializeField] private Sprite[] dust = new Sprite[0];
        [SerializeField] private Sprite[] shard = new Sprite[0];
        [SerializeField] private Sprite[] soul = new Sprite[0];
        // Công binh at work, and the tower whole again.
        [SerializeField] private Sprite[] torch = new Sprite[0];
        [SerializeField] private Sprite[] spark = new Sprite[0];
        [SerializeField] private Sprite[] plus = new Sprite[0];
        [SerializeField] private Sprite[] mended = new Sprite[0];
        // A spent case, and the bullet (tinted by the look).
        [SerializeField] private Sprite[] shell = new Sprite[0];
        [SerializeField] private Sprite bullet;
        // The flag waving where a squad was sent; its pivot is the foot of the pole.
        [SerializeField] private Sprite[] flag = new Sprite[0];

        // Draws a sprite as one flat light: the plan of a tower and the outline of a strengthened one.
        [SerializeField] private Shader spriteLight;

        public Shader SpriteLight => this.spriteLight;
        public Sprite Bullet => this.bullet;
        public Sprite[] Flag => this.flag;

        public void Hit(SoldierLook look, Vector2 at, Vector2 direction, float scale) =>
            Play(look.HitFrames, 0.3f, at, direction, scale);

        public void Push(Vector2 at, Vector2 direction) => Play(this.push, 0.18f, at, direction);

        public void Block(Vector2 at, Vector2 direction) => Play(this.block, 0.18f, at, direction);

        public void Muzzle(SoldierLook look, Vector2 at, Vector2 direction)
        {
            Play(look.MuzzleFrames, 0.11f, at, direction);
            FxParticle.Spawn(new FxParticle.Spec
            {
                frames = this.shell, fps = 1f, position = at - direction * 0.24f,
                velocity = new Vector2(direction.x >= 0f ? -0.6f : 0.6f, 1.4f), gravity = Vector2.down * 7f, lifetime = 0.5f,
                startScale = 1f, endScale = 1f, color = Color.white, fadeOutFrom = 0.8f, spin = 900f, order = SortOrder.Tracer,
            });
            for (int i = 0; i < 3; i++)
            {
                Puff(this.dust, at + direction * (0.07f * i), direction * (0.5f - i * 0.12f) + Vector2.up * 0.22f, 0.45f, 0.55f - i * 0.1f, 0.04f + i * 0.02f);
            }
        }

        public void Slain(Vector2 feet, float headHeight)
        {
            Play(this.slain, 0.42f, feet + Vector2.up * 0.3f, Vector2.right);
            for (int i = 0; i < 4; i++)
            {
                FxParticle.Spawn(new FxParticle.Spec
                {
                    frames = this.shard, fps = 1f, position = feet + new Vector2(-0.15f + i * 0.1f, headHeight),
                    velocity = new Vector2((i - 1.5f) * 0.55f, 1.1f + Random.value * 0.7f), gravity = Vector2.down * 5f,
                    lifetime = 0.7f, startScale = 1f, endScale = 1f, color = Color.white, fadeOutFrom = 0.6f,
                    spin = (i - 1.5f) * 340f, order = SortOrder.HealthBar + 5,
                });
            }
        }

        public void Thud(Vector2 at)
        {
            for (int i = 0; i < 9; i++)
            {
                float angle = i * Mathf.PI * 2f / 9f, speed = 0.75f + Random.value * 0.4f;
                var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.4f);
                Puff(this.dust, at + way * 0.16f, way * speed + Vector2.up * 0.1f, 0.5f, 0.7f + Random.value * 0.4f, 0f, SortOrder.ForY(at.y) - 1);
            }
        }

        public void Rise(Vector2 at)
        {
            for (int i = 0; i < 12; i++)
            {
                Puff(this.soul, at + new Vector2((Random.value - 0.5f) * 0.55f, Random.value * 0.16f),
                     Vector2.up * (0.5f + Random.value * 0.45f), 1.3f, 0.7f + Random.value * 0.6f, i * 0.07f);
            }
        }

        public void Weld(Vector2 at)
        {
            Play(this.torch, 0.1f, at, Vector2.right);
            for (int i = 0; i < 3; i++)
            {
                FxParticle.Spawn(new FxParticle.Spec
                {
                    frames = this.spark, fps = 1f, position = at,
                    velocity = new Vector2((Random.value - 0.5f) * 2.2f, 0.7f + Random.value * 1.2f), gravity = Vector2.down * 7f,
                    lifetime = 0.4f, startScale = 1f, endScale = 0.3f, color = Color.white, alignToVelocity = true, order = SortOrder.Tracer,
                });
            }
        }

        public void Mending(Vector2 tower) =>
            Puff(this.plus, tower + new Vector2((Random.value - 0.5f) * 0.5f, 0.7f), Vector2.up * 0.55f, 0.9f, 1f, 0f);

        public void Mended(Vector2 tower)
        {
            Play(this.mended, 0.7f, tower + Vector2.up * 0.25f, Vector2.right, 1.4f);
            for (int i = 0; i < 5; i++) Puff(this.plus, tower + new Vector2((i - 2) * 0.2f, 0.4f + i % 2 * 0.2f), Vector2.up * 0.7f, 0.9f, 1f, i * 0.05f);
        }

        // A tower dropped into its place.
        public void Landed(Vector2 at)
        {
            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.PI * 2f / 16f, speed = 1.3f + Random.value * 0.8f;
                var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.45f);
                Puff(this.dust, at + way * 0.35f, way * speed + Vector2.up * 0.15f, 0.55f, 1f + Random.value * 0.6f, 0f);
            }
            for (int i = 0; i < 6; i++) Puff(this.plus, at + new Vector2((i - 2.5f) * 0.24f, 0.4f + i % 2 * 0.25f), Vector2.up * 0.7f, 0.9f, 1.2f, 0.1f + i * 0.04f);
        }

        // One sheet, once, turned to `direction`.
        private static void Play(Sprite[] frames, float seconds, Vector2 at, Vector2 direction, float scale = 1f)
        {
            if (frames.Length == 0) return;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            OneShotSprite.Play(frames, frames.Length / seconds, at, false, SortOrder.Tracer, scale, angle);
        }

        private static void Puff(Sprite[] frames, Vector2 at, Vector2 velocity, float seconds, float scale, float delay, int order = SortOrder.Tracer)
        {
            if (frames.Length == 0) return;
            FxParticle.Spawn(new FxParticle.Spec
            {
                // A hair slower than the life, so the last frame never wraps round to the first.
                frames = frames, fps = (frames.Length - 0.05f) / seconds, position = at, velocity = velocity, lifetime = seconds, delay = delay,
                startScale = scale, endScale = scale, color = Color.white, fadeOutFrom = 0.8f, order = order,
            });
        }
    }
}
