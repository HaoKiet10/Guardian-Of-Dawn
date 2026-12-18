using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GuardianOfDawn
{
    // Bão sét, ported from the map prototype (Docs/Final Project/Guardian of Dawn - Map Prototype.html, AB[0]):
    // in the day the player picks a point on the map (LightningStormAim) and the sky over it goes dark; for
    // `duration` seconds small bolts rain down at random spots inside the storm, each hurting the wax round it
    // and arcing on to a couple of wax nearby, and it ends with one big bolt at the centre that hits harder
    // and chains further. Each call costs Cost resources, like the airstrike; one storm at a time.
    //
    // A level gets one at load (Bootstrap) with its aim and its visual, so no scene or prefab needs a rebuild.
    public class LightningStorm : MonoBehaviour
    {
        [SerializeField] private LevelRun run;
        // Resources each call costs, paid when it is called.
        [SerializeField, Min(0)] private int cost = 60;
        // Optional wait after a call before the next one (0 = none: the cost is the limit).
        [SerializeField, Min(0f)] private float cooldown = 0f;
        [Header("Storm")]
        // The storm's ground radius; strikes land in the ellipse this wide and `squash` as tall.
        [SerializeField, Min(0.2f)] private float radius = 1.6f;
        [SerializeField, Range(0.3f, 1f)] private float squash = 0.6f;
        [SerializeField, Min(0.5f)] private float duration = 2.8f;
        // Time before the first strike, while the clouds gather.
        [SerializeField, Min(0f)] private float windUp = 0.4f;
        [SerializeField] private Vector2 strikeInterval = new Vector2(0.1f, 0.22f);
        [Header("Small bolts")]
        [SerializeField, Min(0.05f)] private float smallRadius = 0.35f;
        [SerializeField, Min(0f)] private float smallDamage = 14f;
        [SerializeField, Range(0, 8)] private int smallChains = 2;
        [Header("Final bolt")]
        [SerializeField, Min(0.05f)] private float bigRadius = 0.75f;
        [SerializeField, Min(0f)] private float bigDamage = 50f;
        [SerializeField, Range(0, 12)] private int bigChains = 6;
        [Header("Chain")]
        [SerializeField, Min(0.1f)] private float chainRange = 1.1f;
        [SerializeField, Min(0f)] private float chainDamage = 8f;

        private readonly List<Wax> hits = new List<Wax>();
        private readonly List<Wax> struck = new List<Wax>();
        private readonly List<Vector2> chainFrom = new List<Vector2>();
        private float readyAt;

        public static LightningStorm Current { get; private set; }

        public LevelRun Run => this.run;
        public float Cooldown => this.cooldown;
        public int Cost => this.cost;
        // True when the level has the resources for one call (always without a level).
        public bool CanAfford => this.run == null || this.run.CanAfford(this.cost);
        public float CooldownLeft => Mathf.Max(0f, this.readyAt - Time.time);
        public float CooldownShare => this.cooldown > 0f ? CooldownLeft / this.cooldown : 0f;
        public float Radius => this.radius;
        public float Squash => this.squash;
        public float Duration => this.duration;

        // A storm is raging: from the call until the final bolt.
        public bool Active { get; private set; }
        public Vector2 Center { get; private set; }
        // Seconds since the storm was called.
        public float Elapsed { get; private set; }

        public bool IsDaytime => this.run == null || this.run.Phase == LevelPhase.Day;
        public bool IsReady => IsDaytime && !Active && CooldownLeft <= 0f && CanAfford && (this.run == null || !this.run.IsOver);

        public event Action<LightningStorm, Vector2> Started;
        // point, strike radius, big (the final bolt), the chain: pairs of points (from, to) of every arc.
        public event Action<LightningStorm, Vector2, float, bool, IReadOnlyList<Vector2>> Struck;
        public event Action<LightningStorm> Finished;

        private void OnEnable()
        {
            Current = this;
            if (this.run == null) this.run = FindAnyObjectByType<LevelRun>();
            if (this.run != null) this.run.PhaseChanged += OnPhaseChanged;
        }

        private void OnDisable()
        {
            if (Current == this) Current = null;
            if (this.run != null) this.run.PhaseChanged -= OnPhaseChanged;
        }

        private void OnPhaseChanged(LevelPhase phase)
        {
            if (phase == LevelPhase.Day) this.readyAt = 0f;
        }

        // Calls the storm over `center`. False if it is not ready.
        public bool Call(Vector2 center)
        {
            if (!IsReady) return false;
            if (this.run != null && !this.run.SpendOnAbility(this.cost)) return false;
            this.readyAt = Time.time + this.cooldown;
            Center = center;
            StartCoroutine(Rage(center));
            return true;
        }

        private IEnumerator Rage(Vector2 center)
        {
            Active = true;
            Elapsed = 0f;
            Started?.Invoke(this, center);
            // The last 0.35 s is kept clear for the big bolt, as in the prototype.
            float finalAt = this.duration - 0.35f;
            float next = this.windUp;
            while (Elapsed < finalAt)
            {
                Elapsed += Time.deltaTime;
                if (Elapsed >= next && Elapsed < finalAt)
                {
                    next = Elapsed + UnityEngine.Random.Range(this.strikeInterval.x, this.strikeInterval.y);
                    Vector2 spot = UnityEngine.Random.insideUnitCircle * this.radius;
                    Strike(center + new Vector2(spot.x, spot.y * this.squash), false);
                }
                yield return null;
            }
            Strike(center, true);
            while (Elapsed < this.duration)
            {
                Elapsed += Time.deltaTime;
                yield return null;
            }
            Active = false;
            Finished?.Invoke(this);
        }

        private void Strike(Vector2 point, bool big)
        {
            float r = big ? this.bigRadius : this.smallRadius;
            float damage = big ? this.bigDamage : this.smallDamage;
            int chains = big ? this.bigChains : this.smallChains;

            this.struck.Clear();
            this.chainFrom.Clear();
            TargetSelector.InRange(point, r, this.hits);
            foreach (Wax wax in this.hits)
            {
                if (wax == null) continue;
                this.struck.Add(wax);
                Vector2 away = (Vector2)wax.transform.position - point;
                wax.TakeHit(new Hit(damage, DamageType.Electric, away.sqrMagnitude > 1e-6f ? away.normalized : Vector2.down));
            }

            // Arcs jump from each wax the bolt hit (or the strike point if it hit none) to wax close by.
            var arcs = new List<Vector2>();
            if (this.struck.Count == 0) this.chainFrom.Add(point);
            foreach (Wax wax in this.struck) if (wax != null) this.chainFrom.Add(wax.transform.position);
            int jumped = 0;
            foreach (Vector2 from in this.chainFrom)
            {
                if (jumped >= chains) break;
                TargetSelector.InRange(from, this.chainRange, this.hits);
                foreach (Wax wax in this.hits)
                {
                    if (jumped >= chains) break;
                    if (wax == null || this.struck.Contains(wax)) continue;
                    this.struck.Add(wax);
                    jumped++;
                    Vector2 to = wax.transform.position;
                    arcs.Add(from);
                    arcs.Add(to);
                    wax.TakeHit(new Hit(this.chainDamage, DamageType.Electric, (to - from).normalized));
                }
            }
            Struck?.Invoke(this, point, r, big, arcs);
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
            if (level == null || FindAnyObjectByType<LightningStorm>() != null) return;
            var go = new GameObject("LightningStorm");
            go.SetActive(false);
            LightningStorm storm = go.AddComponent<LightningStorm>();
            storm.run = level;
            go.AddComponent<LightningStormAim>();
            go.AddComponent<LightningStormVisual>();
            go.SetActive(true);

            UI.LevelHud hud = FindAnyObjectByType<UI.LevelHud>();
            if (hud != null && hud.GetComponentInChildren<UI.HudLightningStorm>(true) == null)
            {
                var part = new GameObject("LightningStorm", typeof(RectTransform));
                part.transform.SetParent(hud.transform, false);
                part.AddComponent<UI.HudLightningStorm>();
            }
        }
    }
}
