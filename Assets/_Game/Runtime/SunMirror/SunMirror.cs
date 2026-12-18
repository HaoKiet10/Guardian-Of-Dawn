using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GuardianOfDawn
{
    // Gương hội tụ, ported from the map prototype (Docs/Final Project/Guardian of Dawn - Map Prototype.html,
    // AB[3], sunBeamUpdate() / updateLava()): the mirrors bend the sun into one huge beam. The player drags a
    // path on the map (SunMirrorAim), or clicks for a level one through the point; the light gathers on it for
    // `charge` seconds, then the beam lands at the path's start and sweeps to its end, easing in and out,
    // burning every wax it passes over
    // and setting it alight. Behind it the ground melts into pools that keep burning wax that walks through
    // while they are hot, then cool to scorch marks. The very thing that ended the world, turned against it.
    //
    // A level gets one at load (Bootstrap) with its aim, its visual and its HUD tile.
    public class SunMirror : PlayerAbility
    {
        public class Pool
        {
            public Vector2 position;
            public float radius;
            public float age;
            public float life;
            public float seed;
        }

        [SerializeField, Min(0)] private int cost = 90;
        [SerializeField, Min(0f)] private float cooldown = 0f;
        [Header("Beam")]
        [SerializeField, Min(0f)] private float charge = 0.6f;
        // Whole call, charge included.
        [SerializeField, Min(0.5f)] private float duration = 3.4f;
        // A click sweeps from this far left of the point to this far right; a dragged path is at most twice
        // this long and at least minLength.
        [SerializeField, Min(0.2f)] private float halfLength = 2.1f;
        [SerializeField, Min(0.1f)] private float minLength = 1.2f;
        // Ground radius of the hot spot under the beam; the ellipse is `squash` as tall.
        [SerializeField, Min(0.05f)] private float beamRadius = 0.42f;
        [SerializeField, Range(0.3f, 1f)] private float squash = 0.7f;
        [SerializeField, Min(0f)] private float beamDamagePerSecond = 60f;
        [SerializeField, Min(0f)] private float burnDamagePerSecond = 4f;
        [SerializeField, Min(0f)] private float burnSeconds = 3f;
        [Header("Molten ground")]
        [SerializeField, Min(0.005f)] private float poolEvery = 0.045f;
        [SerializeField] private Vector2 poolRadius = new Vector2(0.1f, 0.15f);
        [SerializeField] private Vector2 poolLife = new Vector2(5.5f, 7.5f);
        // Pools burn while hot: their heat runs out over this many seconds.
        [SerializeField, Min(0.1f)] private float poolHotSeconds = 2.8f;
        [SerializeField, Min(0f)] private float poolDamagePerSecond = 6f;

        private readonly List<Pool> pools = new List<Pool>();
        private readonly List<Wax> scratch = new List<Wax>();

        public static SunMirror Current { get; private set; }

        public override int Cost => this.cost;
        public override float Cooldown => this.cooldown;
        public override bool Busy => Active;

        public float Charge => this.charge;
        public float Duration => this.duration;
        public float HalfLength => this.halfLength;
        public float MinLength => this.minLength;
        public float MaxLength => this.halfLength * 2f;
        public float BeamRadius => this.beamRadius;
        public float Squash => this.squash;
        public float PoolHotSeconds => this.poolHotSeconds;
        public IReadOnlyList<Pool> Pools => this.pools;

        // From the call until the beam goes out.
        public bool Active { get; private set; }
        // The beam is down (after the charge).
        public bool Lit { get; private set; }
        public Vector2 Center => (Start + End) * 0.5f;
        // Where the sweep starts and ends.
        public Vector2 Start { get; private set; }
        public Vector2 End { get; private set; }
        public float Elapsed { get; private set; }
        // Where the beam meets the ground now.
        public Vector2 BeamPoint { get; private set; }

        public event Action<SunMirror, Vector2> Started;
        public event Action<SunMirror, Vector2> Landed;
        public event Action<SunMirror, Pool> PoolDropped;
        public event Action<SunMirror> Finished;

        protected override void OnEnable()
        {
            Current = this;
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            if (Current == this) Current = null;
            base.OnDisable();
        }

        // Focuses the sun on a level path through `center`. False if it is not ready.
        public bool Call(Vector2 center) =>
            Call(center - new Vector2(this.halfLength, 0f), center + new Vector2(this.halfLength, 0f));

        // Focuses the sun on the path from `start` to `end` (kept between MinLength and MaxLength long,
        // measured from `start`). False if it is not ready.
        public bool Call(Vector2 start, Vector2 end)
        {
            end = ClampPath(start, end);
            if (!Pay()) return false;
            Start = start;
            End = end;
            BeamPoint = start;
            StartCoroutine(Focus(start, end));
            return true;
        }

        // `end` moved along its way from `start` so the path is between MinLength and MaxLength long.
        public Vector2 ClampPath(Vector2 start, Vector2 end)
        {
            Vector2 way = end - start;
            float length = way.magnitude;
            Vector2 dir = length > 1e-4f ? way / length : Vector2.right;
            return start + dir * Mathf.Clamp(length, this.minLength, MaxLength);
        }

        private IEnumerator Focus(Vector2 start, Vector2 end)
        {
            Active = true;
            Lit = false;
            Elapsed = 0f;
            Vector2 dir = (end - start).normalized, side = new Vector2(-dir.y, dir.x);
            Started?.Invoke(this, Center);
            float drop = 0f;
            while (Elapsed < this.duration)
            {
                Elapsed += Time.deltaTime;
                float t = Elapsed - this.charge;
                if (t >= 0f)
                {
                    float p = Mathf.Clamp01(t / Mathf.Max(0.01f, this.duration - this.charge));
                    float ease = p < 0.5f ? 2f * p * p : 1f - Mathf.Pow(-2f * p + 2f, 2f) / 2f;
                    BeamPoint = Vector2.Lerp(start, end, ease) + side * (Mathf.Sin(p * Mathf.PI * 2f) * 0.08f);
                    if (!Lit)
                    {
                        Lit = true;
                        Landed?.Invoke(this, BeamPoint);
                    }
                    Burn(BeamPoint);
                    drop -= Time.deltaTime;
                    while (drop <= 0f)
                    {
                        drop += this.poolEvery;
                        DropPool(BeamPoint);
                    }
                }
                yield return null;
            }
            Active = false;
            Lit = false;
            Finished?.Invoke(this);
        }

        private void Burn(Vector2 at)
        {
            float damage = this.beamDamagePerSecond * Time.deltaTime;
            Collect(at, this.beamRadius, this.squash);
            foreach (Wax wax in this.scratch)
            {
                if (wax == null) continue;
                Vector2 away = (Vector2)wax.transform.position - at;
                wax.TakeHit(new Hit(damage, DamageType.Fire, away.sqrMagnitude > 1e-6f ? away.normalized : Vector2.up));
                if (this.burnSeconds > 0f) wax.AddEffect(new Burning(this.burnDamagePerSecond, this.burnSeconds));
            }
        }

        private void DropPool(Vector2 at)
        {
            var pool = new Pool
            {
                position = at + new Vector2(UnityEngine.Random.Range(-0.05f, 0.05f), UnityEngine.Random.Range(-0.03f, 0.03f)),
                radius = UnityEngine.Random.Range(this.poolRadius.x, this.poolRadius.y),
                life = UnityEngine.Random.Range(this.poolLife.x, this.poolLife.y),
                seed = UnityEngine.Random.Range(0f, 9f),
            };
            this.pools.Add(pool);
            PoolDropped?.Invoke(this, pool);
        }

        // Pools age and burn whatever wax stands in them while they are hot.
        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = this.pools.Count - 1; i >= 0; i--)
            {
                Pool pool = this.pools[i];
                pool.age += dt;
                if (pool.age >= pool.life)
                {
                    this.pools.RemoveAt(i);
                    continue;
                }
                float hot = 1f - pool.age / this.poolHotSeconds;
                if (hot <= 0.3f || this.poolDamagePerSecond <= 0f) continue;
                Collect(pool.position, pool.radius, 0.6f);
                foreach (Wax wax in this.scratch)
                {
                    if (wax == null) continue;
                    wax.TakeHit(new Hit(this.poolDamagePerSecond * hot * dt, DamageType.Fire, Vector2.up));
                    if (this.burnSeconds > 0f) wax.AddEffect(new Burning(this.burnDamagePerSecond, 1f));
                }
            }
        }

        // Every living wax whose feet are inside the ground ellipse round `at`. Copied first: a hit can kill.
        private void Collect(Vector2 at, float radius, float flat)
        {
            this.scratch.Clear();
            foreach (Wax wax in WaxRegistry.Waxes)
            {
                if (wax == null || wax.State == WaxState.Dead) continue;
                Vector2 d = (Vector2)wax.transform.position - at;
                d.y /= flat;
                if (d.sqrMagnitude <= radius * radius) this.scratch.Add(wax);
            }
        }

        // ---- one per level, added when a scene with a LevelRun loads ----

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            AddToLevel();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AddToLevel();

        private static void AddToLevel()
        {
            LevelRun level = FindAnyObjectByType<LevelRun>();
            if (level == null || FindAnyObjectByType<SunMirror>() != null) return;
            var go = new GameObject("SunMirror");
            go.SetActive(false);
            SunMirror mirror = go.AddComponent<SunMirror>();
            mirror.run = level;
            go.AddComponent<SunMirrorAim>();
            go.AddComponent<SunMirrorVisual>();
            go.SetActive(true);

            UI.LevelHud hud = FindAnyObjectByType<UI.LevelHud>();
            if (hud != null && hud.GetComponentInChildren<UI.HudSunMirror>(true) == null)
            {
                var part = new GameObject("SunMirror", typeof(RectTransform));
                part.transform.SetParent(hud.transform, false);
                part.AddComponent<UI.HudSunMirror>();
            }
        }
    }
}
