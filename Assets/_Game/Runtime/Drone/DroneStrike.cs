using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GuardianOfDawn
{
    // Drone kẹp điện (T), replacing the lightning storm. In the day the player picks an area (DroneStrikeAim);
    // the `targetCount` strongest wax in it (largest max health, then most health left) are locked and a flight
    // of `droneCount` strike drones flies in from the bottom of the screen, dealt out over them strongest first
    // (4 drones on 3 wax: the strongest gets two). Each drone grips its wax with its claws and runs current into
    // it: every second it takes a share of the wax's max health (bosses half that share), and while held the
    // wax walks slowed. After `latchSeconds` the drone's charge goes off and hurts the wax round it. If its wax
    // dies first the drone jumps to the strongest wax near it and keeps the time it has left; with none near,
    // it blows up there. Each call costs Cost resources; one flight at a time.
    //
    // Design canvas: "Drone" boards (16 headings, Bám kẹp, Nổ xanh) and the playable board.
    // A level gets one at load (Bootstrap) with its aim, visual and sounds, so no scene needs a rebuild.
    public class DroneStrike : PlayerAbility
    {
        public enum Phase { Idle, Flying, Latched }

        // One drone of the flight.
        public class Unit
        {
            public int index;
            public Phase state;
            public Wax target;
            // The point on the ground under the drone.
            public Vector2 position;
            public Vector2 velocity;
            public float speed;
            // Seconds spent holding on so far (kept across a jump to a new target).
            public float latchElapsed;
            public float tickClock;
        }

        [SerializeField, Min(0)] private int cost = 70;
        [SerializeField, Min(0f)] private float cooldown = 0f;
        [Header("Flight")]
        [SerializeField, Range(1, 8)] private int droneCount = 4;
        [SerializeField, Range(1, 8)] private int targetCount = 3;
        [SerializeField, Min(0.5f)] private float flySpeed = 5.5f;
        // Where they come in from, in screen space (0..1, below 0 = under the bottom edge), spread across x.
        [SerializeField] private Vector2 launchViewport = new Vector2(0.5f, -0.12f);
        [SerializeField, Range(0f, 0.5f)] private float launchSpread = 0.12f;
        [Header("Lock zone")]
        [SerializeField, Min(0.2f)] private float radius = 1.6f;
        [SerializeField, Range(0.3f, 1f)] private float squash = 0.62f;
        [Header("Latch")]
        [SerializeField, Min(0.5f)] private float latchSeconds = 5f;
        [SerializeField, Min(0.1f)] private float tickSeconds = 1f;
        // Share of the wax's max health each tick of one drone takes (0.04 = 4%), and the least a tick does.
        [SerializeField, Range(0f, 0.5f)] private float percentPerTick = 0.04f;
        [SerializeField, Range(0f, 1f)] private float bossShare = 0.5f;
        [SerializeField, Min(0f)] private float minTickDamage = 6f;
        [SerializeField, Range(0f, 1f)] private float slowMultiplier = 0.55f;
        // How far a drone whose target died looks for the next one.
        [SerializeField, Min(0f)] private float retargetRange = 2.2f;
        [Header("Blast at the end (each drone)")]
        [SerializeField, Min(0.1f)] private float blastRadius = 0.7f;
        [SerializeField, Min(0f)] private float blastDamage = 40f;

        private readonly List<Wax> hits = new List<Wax>();
        private readonly List<Unit> drones = new List<Unit>();

        public static DroneStrike Current { get; private set; }

        public override int Cost => this.cost;
        public override float Cooldown => this.cooldown;
        public override bool Busy => Active;
        public int DroneCount => this.droneCount;
        public int TargetCount => this.targetCount;
        public float Radius => this.radius;
        public float Squash => this.squash;
        public float LatchSeconds => this.latchSeconds;
        public float BlastRadius => this.blastRadius;
        public IReadOnlyList<Unit> Drones => this.drones;
        public bool Active
        {
            get
            {
                foreach (Unit d in this.drones) if (d.state != Phase.Idle) return true;
                return false;
            }
        }

        // Percent of max health one tick of one drone takes from this wax.
        public float PercentFor(Wax wax) => this.percentPerTick * (wax != null && wax.Definition.IsBoss ? this.bossShare : 1f) * 100f;
        public float LatchShareLeft(Unit drone) => 1f - Mathf.Clamp01(drone.latchElapsed / this.latchSeconds);

        public event Action<DroneStrike, Unit> Launched;
        public event Action<DroneStrike, Unit> Latched;
        // the drone, the wax, the damage dealt, the percent of its max health that was
        public event Action<DroneStrike, Unit, Wax, float, float> Zapped;
        public event Action<DroneStrike, Unit> Retargeted;
        public event Action<DroneStrike, Unit, Vector2> Exploded;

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

        // The wax the flight would lock in the zone round `center`, strongest first (at most targetCount).
        public List<Wax> TargetsIn(Vector2 center)
        {
            var found = new List<Wax>();
            foreach (Wax wax in WaxRegistry.Waxes)
            {
                if (AbilityFx.IsAlive(wax) && AbilityFx.InZone(center, wax.transform.position, this.radius, this.squash)) found.Add(wax);
            }
            found.Sort((a, b) => Stronger(a, b) ? -1 : Stronger(b, a) ? 1 : 0);
            if (found.Count > this.targetCount) found.RemoveRange(this.targetCount, found.Count - this.targetCount);
            return found;
        }

        // How many drones of the flight go to the i-th of `targets` wax (dealt out strongest first).
        public int DronesFor(int i, int targets) => targets <= 0 ? 0 : this.droneCount / targets + (i < this.droneCount % targets ? 1 : 0);

        private static bool Stronger(Wax a, Wax b) =>
            b == null || a.MaxHp > b.MaxHp + 0.01f || (Mathf.Abs(a.MaxHp - b.MaxHp) <= 0.01f && a.Hp > b.Hp);

        private Wax StrongestNear(Vector2 point)
        {
            Wax best = null;
            foreach (Wax wax in WaxRegistry.Waxes)
            {
                if (!AbilityFx.IsAlive(wax) || Vector2.Distance(point, wax.transform.position) > this.retargetRange) continue;
                if (Stronger(wax, best)) best = wax;
            }
            return best;
        }

        // Sends the flight at the strongest wax in the zone round `center`. False if none is there or it is not ready.
        public bool Call(Vector2 center)
        {
            List<Wax> targets = TargetsIn(center);
            if (targets.Count == 0 || !Pay()) return false;
            this.drones.Clear();
            for (int i = 0; i < this.droneCount; i++)
            {
                // Drone i goes to target i mod n: the strongest gets the extra ones.
                Wax target = targets[i % targets.Count];
                float across = this.droneCount > 1 ? (i / (float)(this.droneCount - 1) - 0.5f) * 2f : 0f;
                var drone = new Unit
                {
                    index = i,
                    state = Phase.Flying,
                    target = target,
                    position = LaunchPoint(target.transform.position, across),
                    speed = this.flySpeed * (1f - 0.05f * (i % 3)),
                };
                this.drones.Add(drone);
            }
            foreach (Unit drone in this.drones) Launched?.Invoke(this, drone);
            return true;
        }

        private Vector2 LaunchPoint(Vector2 target, float across)
        {
            Camera camera = Camera.main;
            if (camera == null) return target + new Vector2(-3f + across, -3f);
            Vector3 p = camera.ViewportToWorldPoint(new Vector3(this.launchViewport.x + across * this.launchSpread, this.launchViewport.y, Mathf.Abs(camera.transform.position.z)));
            return new Vector2(p.x, p.y);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            foreach (Unit drone in this.drones)
            {
                if (drone.state != Phase.Idle) Step(drone, dt);
            }
        }

        private void Step(Unit drone, float dt)
        {
            if (!AbilityFx.IsAlive(drone.target))
            {
                Wax next = StrongestNear(drone.position);
                if (next == null)
                {
                    Explode(drone);
                    return;
                }
                drone.target = next;
                drone.state = Phase.Flying;
                Retargeted?.Invoke(this, drone);
            }

            Vector2 goal = drone.target.transform.position;
            if (drone.state == Phase.Flying)
            {
                Vector2 step = Vector2.MoveTowards(drone.position, goal, drone.speed * dt);
                drone.velocity = (step - drone.position) / dt;
                drone.position = step;
                if ((goal - drone.position).sqrMagnitude <= 0.0025f)
                {
                    drone.state = Phase.Latched;
                    Latched?.Invoke(this, drone);
                }
                return;
            }

            // Holding on: ride along, keep it slowed, a jolt every tick.
            drone.velocity = (goal - drone.position) / dt;
            drone.position = goal;
            drone.target.AddEffect(new Slowed(this.slowMultiplier, 0.25f));
            drone.latchElapsed += dt;
            drone.tickClock += dt;
            if (drone.tickClock >= this.tickSeconds)
            {
                drone.tickClock -= this.tickSeconds;
                Wax wax = drone.target;
                float percent = PercentFor(wax);
                float damage = Mathf.Max(this.minTickDamage, percent / 100f * wax.MaxHp);
                wax.TakeHit(new Hit(damage, DamageType.Electric, Vector2.down));
                Zapped?.Invoke(this, drone, wax, damage, percent);
            }
            if (drone.latchElapsed >= this.latchSeconds) Explode(drone);
        }

        private void Explode(Unit drone)
        {
            Vector2 point = drone.position;
            TargetSelector.InRange(point, this.blastRadius, this.hits);
            foreach (Wax wax in this.hits)
            {
                if (wax == null) continue;
                Vector2 away = (Vector2)wax.transform.position - point;
                wax.TakeHit(new Hit(this.blastDamage, DamageType.Electric, away.sqrMagnitude > 1e-6f ? away.normalized : Vector2.down));
            }
            drone.state = Phase.Idle;
            drone.target = null;
            drone.velocity = Vector2.zero;
            Exploded?.Invoke(this, drone, point);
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
            if (level == null || FindAnyObjectByType<DroneStrike>() != null) return;
            var go = new GameObject("DroneStrike");
            go.SetActive(false);
            DroneStrike drone = go.AddComponent<DroneStrike>();
            drone.run = level;
            go.AddComponent<DroneStrikeAim>();
            go.AddComponent<DroneStrikeVisual>();
            go.AddComponent<DroneStrikeAudio>();
            go.SetActive(true);

            UI.LevelHud hud = FindAnyObjectByType<UI.LevelHud>();
            if (hud != null && hud.GetComponentInChildren<UI.HudDroneStrike>(true) == null)
            {
                var part = new GameObject("DroneStrike", typeof(RectTransform));
                part.transform.SetParent(hud.transform, false);
                part.AddComponent<UI.HudDroneStrike>();
            }
        }
    }
}
