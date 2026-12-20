using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GuardianOfDawn
{
    // Tiếp tế (Y), replacing the sun mirror. In the day the player picks an area (SupplyDropAim); the Cá Voi
    // transport crosses the map west to east over it and, as it passes each tower and squad in the area, drops
    // one crate on a green parachute beside it. When a crate lands, that unit deals `boostPercent` more damage
    // for `boostSeconds`. Towers that deal no damage (supports) and wiped squads get no crate; an area with no
    // one in it can't be called (nothing is paid). Each call costs Cost resources; one drop at a time, until
    // the last boost has run out.
    //
    // Design canvas: the "Thùng tiếp tế" boards (Rơi, Chạm đất, Máy bay thả) and the playable board.
    // A level gets one at load (Bootstrap) with its aim, visual and sounds, so no scene needs a rebuild.
    public class SupplyDrop : PlayerAbility
    {
        public static readonly Color BoostColor = new Color32(0x8f, 0xf0, 0x7a, 0xff);

        // One crate: who it is for, where it lands, and how far along it is.
        public class Crate
        {
            public Structure tower;
            public Squad squad;
            public Vector2 land;
            public bool dropped;
            public bool landed;
            public float droppedAt;
            public float landedAt;

            public Component Unit => this.tower != null ? (Component)this.tower : this.squad;
            public Vector2 UnitPosition => this.Unit != null ? (Vector2)this.Unit.transform.position : this.land;
        }

        [SerializeField, Min(0)] private int cost = 60;
        [SerializeField, Min(0f)] private float cooldown = 0f;
        [Header("Zone")]
        [SerializeField, Min(0.2f)] private float radius = 2.8f;
        [SerializeField, Range(0.3f, 1f)] private float squash = 0.62f;
        [Header("Boost")]
        [SerializeField, Range(0f, 300f)] private float boostPercent = 30f;
        [SerializeField, Min(0.5f)] private float boostSeconds = 8f;
        [Header("Flight (the airstrike's speed, so its flyby sound lines up)")]
        [SerializeField, Min(0.5f)] private float planeSpeed = 7f;
        [SerializeField, Min(1f)] private float approachDistance = 11f;
        [SerializeField, Min(0.05f)] private float fallSeconds = 0.8f;
        // Where a crate lands beside its unit (right of it and a little in front).
        [SerializeField] private Vector2 towerOffset = new Vector2(0.5f, -0.16f);
        [SerializeField] private Vector2 squadOffset = new Vector2(0.38f, -0.12f);

        private readonly List<Crate> crates = new List<Crate>();

        public static SupplyDrop Current { get; private set; }

        public override int Cost => this.cost;
        public override float Cooldown => this.cooldown;
        public override bool Busy => Active;
        public float Radius => this.radius;
        public float Squash => this.squash;
        public float BoostPercent => this.boostPercent;
        public float BoostSeconds => this.boostSeconds;
        public float FallSeconds => this.fallSeconds;

        // From the call until the last boost runs out.
        public bool Active { get; private set; }
        public bool PlaneOut { get; private set; }
        // The plane's point on the ground (it flies along y = PlaneY, eastward).
        public float PlaneX { get; private set; }
        public float PlaneY { get; private set; }
        public IReadOnlyList<Crate> Crates => this.crates;

        public event Action<SupplyDrop> Launched;
        public event Action<SupplyDrop, Crate> CrateDropped;
        public event Action<SupplyDrop, Crate> CrateLanded;
        public event Action<SupplyDrop> Finished;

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

        // Who would get a crate if the drop were called over `center`, with where each crate would land.
        public List<Crate> Plan(Vector2 center)
        {
            var plan = new List<Crate>();
            foreach (Structure tower in StructureRegistry.Structures)
            {
                if (tower == null || !tower.IsActive || tower.Definition.DamageAt(tower.Tier) <= 0f) continue;
                Vector2 at = tower.transform.position;
                if (AbilityFx.InZone(center, at, this.radius, this.squash)) plan.Add(new Crate { tower = tower, land = at + this.towerOffset });
            }
            foreach (Squad squad in Squad.All)
            {
                if (squad == null || squad.IsWiped || !squad.isActiveAndEnabled) continue;
                Vector2 at = squad.transform.position;
                if (AbilityFx.InZone(center, at, this.radius, this.squash)) plan.Add(new Crate { squad = squad, land = at + this.squadOffset });
            }
            return plan;
        }

        // Calls the transport over `center`. False if no one is in the area or it is not ready.
        public bool Call(Vector2 center)
        {
            List<Crate> plan = Plan(center);
            if (plan.Count == 0 || !Pay()) return false;
            plan.Sort((a, b) => a.land.x.CompareTo(b.land.x));
            this.crates.Clear();
            this.crates.AddRange(plan);
            PlaneY = center.y;
            PlaneX = plan[0].land.x - this.approachDistance;
            PlaneOut = true;
            Active = true;
            Launched?.Invoke(this);
            return true;
        }

        // Where the plane leaves the map: past the last crate by the approach distance.
        public float ExitX => this.crates.Count > 0 ? this.crates[this.crates.Count - 1].land.x + this.approachDistance : PlaneX;

        private void Update()
        {
            if (!Active) return;
            float now = Time.time;
            if (PlaneOut)
            {
                PlaneX += this.planeSpeed * Time.deltaTime;
                foreach (Crate crate in this.crates)
                {
                    if (crate.dropped || PlaneX < crate.land.x) continue;
                    crate.dropped = true;
                    crate.droppedAt = now;
                    CrateDropped?.Invoke(this, crate);
                }
                if (PlaneX >= ExitX) PlaneOut = false;
            }
            bool done = !PlaneOut;
            foreach (Crate crate in this.crates)
            {
                if (crate.dropped && !crate.landed && now - crate.droppedAt >= this.fallSeconds) Land(crate, now);
                if (!crate.landed || now - crate.landedAt < this.boostSeconds) done = false;
            }
            if (done)
            {
                Active = false;
                Finished?.Invoke(this);
            }
        }

        private void Land(Crate crate, float now)
        {
            crate.landed = true;
            crate.landedAt = now;
            float factor = 1f + this.boostPercent / 100f;
            if (crate.tower != null) crate.tower.Boost(factor, this.boostSeconds);
            if (crate.squad != null) crate.squad.Boost(factor, this.boostSeconds);
            CrateLanded?.Invoke(this, crate);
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
            if (level == null || FindAnyObjectByType<SupplyDrop>() != null) return;
            var go = new GameObject("SupplyDrop");
            go.SetActive(false);
            SupplyDrop drop = go.AddComponent<SupplyDrop>();
            drop.run = level;
            go.AddComponent<SupplyDropAim>();
            go.AddComponent<SupplyDropVisual>();
            go.AddComponent<SupplyDropAudio>();
            go.SetActive(true);

            UI.LevelHud hud = FindAnyObjectByType<UI.LevelHud>();
            if (hud != null && hud.GetComponentInChildren<UI.HudSupplyDrop>(true) == null)
            {
                var part = new GameObject("SupplyDrop", typeof(RectTransform));
                part.transform.SetParent(hud.transform, false);
                part.AddComponent<UI.HudSupplyDrop>();
            }
        }
    }
}
