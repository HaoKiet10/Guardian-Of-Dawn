using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace GuardianOfDawn
{
    // Aiming the airstrike, pattern C ("kéo chọn hướng"): with aiming on (the HUD button or R), press on the
    // map where the bombs should fall, drag toward the way the plane should fly, let go to call it. A drag
    // shorter than minDrag flies west to east. Right click, R or the button again cancels.
    //
    // Looks: the same style as the lightning storm's aim, in danger red: a ground ellipse with a soft fill that
    // fades at its edge and a turning dashed rim, breathing a little. While held an outer ring shows round it,
    // with a thick arc on the side the plane will fly to. Faint under the cursor; on press it snaps in from a
    // little bigger; once called it keeps the arc and blinks until the last bomb lands. The reticle is built on
    // a unit circle and scaled to `radius` x `radius * squash`. Map clicks are ours while aiming: PlotSelector
    // checks IsAiming and leaves them alone.
    [RequireComponent(typeof(Airstrike))]
    public class AirstrikeAim : MonoBehaviour, IAbilityAim
    {
        // Shape, on the unit circle before scaling. Dash count and length match DroneStrikeAim and SupplyDropAim.
        private const float RingGap = 0.25f, ArcSpan = 30f;
        private const int Dashes = 28, DashPoints = 3, ArcPoints = 10, TrackPoints = 48;

        [SerializeField] private Camera mapCamera;
        [SerializeField, Min(0f)] private float minDrag = 0.35f;
        // Ground radius of the circle in world units, and how flat it lies (the storm's ground squash).
        [SerializeField, Min(0.1f)] private float radius = 0.96f;
        [SerializeField, Range(0.3f, 1f)] private float squash = 0.6f;
        [SerializeField] private float spin = 24f;
        [SerializeField, Min(0.005f)] private float rimWidth = 0.05f;
        [SerializeField, Min(0.005f)] private float trackWidth = 0.04f;
        [SerializeField, Min(0.005f)] private float arcWidth = 0.12f;
        [SerializeField, Range(0f, 1f)] private float hoverAlpha = 0.8f;
        [SerializeField, Range(0f, 1f)] private float fillAlpha = 0.16f;
        [SerializeField, Range(0f, 1f)] private float rimAlpha = 0.95f;
        [SerializeField, Range(0f, 1f)] private float trackAlpha = 0.45f;
        [SerializeField, Range(0f, 1f)] private float arcAlpha = 1f;
        // Blinks after the call: on / off this many times a second.
        [SerializeField, Min(0.5f)] private float blinkRate = 4f;
        [SerializeField, Range(0f, 1f)] private float blinkLowAlpha = 0.25f;
        // Art bible §4: danger red.
        [SerializeField] private Color danger = new Color32(0xe2, 0x41, 0x2f, 0xff);

        private static AirstrikeAim current;

        private Airstrike strike;
        private Transform reticle;
        private Transform dashes;
        private SpriteRenderer fill;
        private readonly LineRenderer[] dashLines = new LineRenderer[Dashes];
        private LineRenderer track;
        private LineRenderer arc;

        private bool aiming;
        private bool holding;
        private float heldAt;
        private Vector2 anchor;
        private Vector2 cursor;
        private int landed;
        private float calledAt;

        // True while the player is aiming the airstrike: map clicks belong to it.
        public static bool IsAiming => current != null && current.aiming;
        public bool Aiming => this.aiming;
        public bool Holding => this.holding;
        public event Action<bool> AimingChanged;

        private void Awake()
        {
            this.strike = GetComponent<Airstrike>();
            Build();
        }

        private void OnEnable()
        {
            current = this;
            this.strike.Launched += OnLaunched;
            this.strike.BombLanded += OnBombLanded;
        }

        private void OnDisable()
        {
            if (current == this) current = null;
            AbilityAiming.Release(this);
            this.strike.Launched -= OnLaunched;
            this.strike.BombLanded -= OnBombLanded;
        }

        private void OnLaunched(Airstrike _, Vector2 target, Vector2 direction)
        {
            this.landed = 0;
            this.calledAt = Time.time;
        }

        private void OnBombLanded(Airstrike _, Vector2 point) => this.landed++;

        // ---- building ----

        private static Transform Node(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        private static LineRenderer Line(string name, Transform parent, int order, float width, int points)
        {
            LineRenderer line = Node(name, parent).gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = FxShapes.LineMaterial;
            line.useWorldSpace = false;
            line.sortingOrder = order;
            line.widthMultiplier = width;
            line.positionCount = points;
            return line;
        }

        // Built like DroneStrikeAim: everything on the unit circle under a reticle scaled into a ground ellipse.
        private void Build()
        {
            int rim = SortOrder.Tracer - 13, top = SortOrder.Tracer - 12;
            this.reticle = Node("Reticle", this.transform);

            // SoftDot is 1 unit across and fades at its edge: a little larger than the rim.
            this.fill = Node("Fill", this.reticle).gameObject.AddComponent<SpriteRenderer>();
            this.fill.sprite = FxShapes.SoftDot;
            this.fill.sortingOrder = SortOrder.GroundMarker + 6;
            this.fill.transform.localScale = Vector3.one * 2.3f;

            this.dashes = Node("Dashes", this.reticle);
            float share = 360f / Dashes;
            for (int i = 0; i < Dashes; i++)
            {
                LineRenderer dash = Line("Dash", this.dashes, rim, this.rimWidth, DashPoints);
                for (int k = 0; k < DashPoints; k++)
                {
                    float a = (i * share + share * 0.55f * k / (DashPoints - 1)) * Mathf.Deg2Rad;
                    dash.SetPosition(k, new Vector3(Mathf.Cos(a), Mathf.Sin(a)));
                }
                this.dashLines[i] = dash;
            }

            // The outer layer: a faint ring a little outside, carrying the direction arc.
            this.track = Line("Track", this.reticle, rim, this.trackWidth, TrackPoints);
            this.track.loop = true;
            for (int k = 0; k < TrackPoints; k++)
            {
                float a = k * Mathf.PI * 2f / TrackPoints;
                this.track.SetPosition(k, new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * (1f + RingGap));
            }
            this.arc = Line("Arc", this.reticle, top, this.arcWidth, ArcPoints);
            this.arc.numCapVertices = 3;
            this.arc.numCornerVertices = 3;
            this.reticle.gameObject.SetActive(false);
        }

        // ---- input ----

        public void SetAiming(bool on)
        {
            if (on && !this.strike.IsReady) on = false;
            this.holding = false;
            if (this.aiming == on) return;
            this.aiming = on;
            if (on) AbilityAiming.Claim(this);
            else AbilityAiming.Release(this);
            AimingChanged?.Invoke(on);
        }

        public void Toggle() => SetAiming(!this.aiming);

        private Camera MapCamera => this.mapCamera != null ? this.mapCamera : (this.mapCamera = Camera.main);

        private void Update()
        {
            LevelRun run = this.strike.Run;
            bool blocked = run != null && (run.IsPaused || run.IsOver);
            if (this.aiming && (!this.strike.IsReady || (run != null && run.IsOver) || !AbilityAiming.Owns(this))) SetAiming(false);

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && !blocked && keyboard.rKey.wasPressedThisFrame) Toggle();

            Mouse mouse = Mouse.current;
            if (this.aiming && !blocked && mouse != null && MapCamera != null)
            {
                this.cursor = MapCamera.ScreenToWorldPoint(mouse.position.ReadValue());
                if (mouse.rightButton.wasPressedThisFrame)
                {
                    SetAiming(false);
                }
                else if (mouse.leftButton.wasPressedThisFrame && !OverUi())
                {
                    this.holding = true;
                    this.heldAt = Time.time;
                    this.anchor = this.cursor;
                }
                else if (this.holding && mouse.leftButton.wasReleasedThisFrame)
                {
                    Vector2 target = this.anchor;
                    Vector2 direction = DragDirection();
                    SetAiming(false);
                    this.strike.Call(target, direction);
                }
            }
            Draw();
        }

        private static bool OverUi() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        private Vector2 DragDirection()
        {
            Vector2 drag = this.cursor - this.anchor;
            return drag.magnitude < this.minDrag ? Vector2.right : drag.normalized;
        }

        // ---- drawing ----

        // Overshoots a little past 1 before settling: the snap of a lock.
        private static float BackOut(float t)
        {
            t = Mathf.Clamp01(t) - 1f;
            const float c = 1.7f;
            return 1f + (c + 1f) * t * t * t + c * t * t;
        }

        private void Draw()
        {
            if (this.strike.InFlight && this.landed < this.strike.BombCount)
            {
                // Called: keeps the arc and blinks until the last bomb is down.
                bool on = Mathf.FloorToInt((Time.time - this.calledAt) * this.blinkRate * 2f) % 2 == 0;
                Reticle(this.strike.StrikeTarget, on ? 1f : this.blinkLowAlpha, 1f, this.strike.StrikeDirection);
            }
            else if (this.aiming && this.holding)
            {
                float snap = 1.3f - 0.3f * BackOut((Time.time - this.heldAt) / 0.22f);
                Reticle(this.anchor, 1f, snap, DragDirection());
            }
            else if (this.aiming)
            {
                Reticle(this.cursor, this.hoverAlpha, 1f, null);
            }
            else
            {
                this.reticle.gameObject.SetActive(false);
            }
        }

        private static Color Alpha(Color color, float alpha)
        {
            color.a *= alpha;
            return color;
        }

        private static void Tint(LineRenderer line, Color color)
        {
            line.startColor = color;
            line.endColor = color;
        }

        private void Reticle(Vector2 at, float alpha, float scale, Vector2? direction)
        {
            float pulse = 1f + 0.03f * Mathf.Sin(Time.time * 5f);
            float r = this.radius * scale * pulse;
            this.reticle.gameObject.SetActive(true);
            this.reticle.position = at;
            this.reticle.localScale = new Vector3(r, r * this.squash, 1f);
            this.fill.color = Alpha(this.danger, this.fillAlpha * alpha);

            this.dashes.localRotation = Quaternion.Euler(0f, 0f, -Time.time * this.spin);
            foreach (LineRenderer dash in this.dashLines) Tint(dash, Alpha(this.danger, this.rimAlpha * alpha));

            bool outer = direction.HasValue;
            this.track.enabled = outer;
            this.arc.enabled = outer;
            if (outer)
            {
                Tint(this.track, Alpha(this.danger, this.trackAlpha * alpha));

                // A thick arc on the outer ring, centred on the flight direction. The ring is squashed, so the
                // angle is taken before squashing to land the arc where the plane will really fly.
                Vector2 way = direction.Value;
                float mid = Mathf.Atan2(way.y / this.squash, way.x), span = ArcSpan * Mathf.Deg2Rad;
                for (int k = 0; k < ArcPoints; k++)
                {
                    float a = mid - span + 2f * span * k / (ArcPoints - 1);
                    this.arc.SetPosition(k, new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * (1f + RingGap));
                }
                Tint(this.arc, Alpha(this.danger, this.arcAlpha * alpha));
            }
        }
    }
}
