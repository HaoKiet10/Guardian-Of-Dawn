using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GuardianOfDawn
{
    // Không kích (task T45; art: design/assets/specs/airstrike-assets.md). In the day the player calls a heavy
    // bomber (Cá Voi): press on the map where the bombs should fall, drag to pick the way the plane flies, let
    // go (AirstrikeAim). The plane crosses the map along that line and drops a strip of bombs centred on the
    // press point; each bomb lands FallSeconds after it is dropped and hurts every wax within BombRadius. It
    // reaches places no tower covers, such as wax beating on the gate. Each call costs Cost resources,
    // paid when it is called; one plane at a time (plus an optional Cooldown).
    //
    // A level gets one at load (Bootstrap) with its aim and its visual, so neither the level scenes nor the
    // Level HUD prefab need to be rebuilt; one placed in a scene by hand is used as it is.
    public class Airstrike : MonoBehaviour
    {
        [SerializeField] private LevelRun run;
        // Resources each call costs, paid when it is called.
        [SerializeField, Min(0)] private int cost = 80;
        // Optional wait after a call before the next one (0 = none: the cost is the limit).
        [SerializeField, Min(0f)] private float cooldown = 0f;
        [Header("Bomb strip (Cá Voi: 4 heavy bombs)")]
        [SerializeField, Range(1, 9)] private int bombCount = 4;
        [SerializeField, Min(0.05f)] private float bombSpacing = 0.6f;
        [SerializeField, Min(0.1f)] private float bombRadius = 0.6f;
        [SerializeField, Min(0f)] private float bombDamage = 80f;
        [SerializeField, Min(0f)] private float fallSeconds = 0.55f;
        // How far each blast shoves the wax it hits back along its path (bosses don't budge, large wax half).
        [SerializeField, Min(0f)] private float knockback = 0.3f;
        [Header("Flight")]
        [SerializeField, Min(0.5f)] private float planeSpeed = 7f;
        // How far before the first drop the plane comes in, and after the last it leaves: off the map.
        [SerializeField, Min(1f)] private float approachDistance = 11f;

        private readonly List<Wax> hits = new List<Wax>();
        private float readyAt;
        private int falling;

        public static Airstrike Current { get; private set; }

        public LevelRun Run => this.run;
        public float Cooldown => this.cooldown;
        public int Cost => this.cost;
        // True when the level has the resources for one call (always without a level).
        public bool CanAfford => this.run == null || this.run.CanAfford(this.cost);
        public float CooldownLeft => Mathf.Max(0f, this.readyAt - Time.time);
        // 0 = ready, 1 = just used.
        public float CooldownShare => this.cooldown > 0f ? CooldownLeft / this.cooldown : 0f;
        public int BombCount => this.bombCount;
        public float BombSpacing => this.bombSpacing;
        public float BombRadius => this.bombRadius;
        public float BombDamage => this.bombDamage;
        public float FallSeconds => this.fallSeconds;
        public float PlaneSpeed => this.planeSpeed;
        public float ApproachDistance => this.approachDistance;
        // Length of the bombed strip along the flight line, edge to edge.
        public float StripLength => (this.bombCount - 1) * this.bombSpacing + 2f * this.bombRadius;

        // A plane is out: from the call until its last bomb has landed.
        public bool InFlight { get; private set; }
        // The press point and the flight direction of the plane that is out.
        public Vector2 StrikeTarget { get; private set; }
        public Vector2 StrikeDirection { get; private set; } = Vector2.right;
        // How far along the flight line the plane is, measured from StrikeTarget (negative = still coming).
        public float PlaneProgress { get; private set; }

        // The day's fight only (GDD 3.2), like the squads' skills. Without a level it can always be used.
        public bool IsDaytime => this.run == null || this.run.Phase == LevelPhase.Day;
        public bool IsReady => IsDaytime && !InFlight && CooldownLeft <= 0f && CanAfford && (this.run == null || !this.run.IsOver);

        // target, direction
        public event Action<Airstrike, Vector2, Vector2> Launched;
        public event Action<Airstrike, Vector2> BombDropped;
        public event Action<Airstrike, Vector2> BombLanded;
        public event Action<Airstrike> Finished;

        // Where bomb `index` falls, as a distance from the press point along the flight line.
        public float Offset(int index) => (index - (this.bombCount - 1) * 0.5f) * this.bombSpacing;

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

        // Every day starts with the plane ready.
        private void OnPhaseChanged(LevelPhase phase)
        {
            if (phase == LevelPhase.Day) this.readyAt = 0f;
        }

        // Sends the plane over `target`, flying along `direction`. False if it is not ready.
        public bool Call(Vector2 target, Vector2 direction)
        {
            if (!IsReady) return false;
            if (this.run != null && !this.run.SpendOnAbility(this.cost)) return false;
            if (direction.sqrMagnitude < 1e-6f) direction = Vector2.right;
            direction.Normalize();
            this.readyAt = Time.time + this.cooldown;
            StrikeTarget = target;
            StrikeDirection = direction;
            StartCoroutine(Fly(target, direction));
            return true;
        }

        private IEnumerator Fly(Vector2 target, Vector2 direction)
        {
            InFlight = true;
            PlaneProgress = -this.approachDistance;
            Launched?.Invoke(this, target, direction);
            int next = 0;
            while (PlaneProgress < this.approachDistance || this.falling > 0 || next < this.bombCount)
            {
                PlaneProgress += this.planeSpeed * Time.deltaTime;
                while (next < this.bombCount && Offset(next) <= PlaneProgress)
                {
                    Vector2 point = target + direction * Offset(next);
                    next++;
                    BombDropped?.Invoke(this, point);
                    StartCoroutine(Fall(point, direction));
                }
                yield return null;
            }
            InFlight = false;
            Finished?.Invoke(this);
        }

        private IEnumerator Fall(Vector2 point, Vector2 direction)
        {
            this.falling++;
            if (this.fallSeconds > 0f) yield return new WaitForSeconds(this.fallSeconds);
            Land(point, direction);
            this.falling--;
        }

        private void Land(Vector2 point, Vector2 direction)
        {
            TargetSelector.InRange(point, this.bombRadius, this.hits);
            foreach (Wax wax in this.hits)
            {
                if (wax == null) continue;
                Vector2 away = (Vector2)wax.transform.position - point;
                wax.TakeHit(new Hit(this.bombDamage, DamageType.Explosive, away.sqrMagnitude > 1e-6f ? away.normalized : direction));
                if (this.knockback > 0f && wax != null) wax.KnockBack(this.knockback);
            }
            BombLanded?.Invoke(this, point);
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
            if (level == null || FindAnyObjectByType<Airstrike>() != null) return;
            var go = new GameObject("Airstrike");
            go.SetActive(false);
            Airstrike strike = go.AddComponent<Airstrike>();
            strike.run = level;
            go.AddComponent<AirstrikeAim>();
            go.AddComponent<AirstrikeVisual>();
            go.SetActive(true);

            UI.LevelHud hud = FindAnyObjectByType<UI.LevelHud>();
            if (hud != null && hud.GetComponentInChildren<UI.HudAirstrike>(true) == null)
            {
                var part = new GameObject("Airstrike", typeof(RectTransform));
                part.transform.SetParent(hud.transform, false);
                part.AddComponent<UI.HudAirstrike>();
            }
        }
    }
}
