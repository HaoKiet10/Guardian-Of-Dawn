using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace GuardianOfDawn
{
    // Aiming the sun mirror, like the airstrike ("kéo chọn hướng"): with aiming on (the HUD button or Y), press
    // on the map where the beam should start, drag to where it should end, let go. A plain click (a drag
    // shorter than minDrag) sweeps a level path left to right through the point. Right click, Y, the tile or
    // its HUỶ button cancel. Aiming claims the map's clicks (AbilityAiming), which cancels any other aim.
    //
    // The path the beam will take is drawn on the ground and follows the mouse: a faint band as wide as the
    // beam's hot spot, a pulsing ring where it starts, an arrow head where it ends, and chevrons marching from
    // start to end so the way it sweeps reads at a glance. Hovering shows the click path round the cursor; a
    // held drag shows the dragged one, kept within the beam's shortest and longest path.
    [RequireComponent(typeof(SunMirror))]
    public class SunMirrorAim : MonoBehaviour, IAbilityAim
    {
        private const int Chevrons = 24, RingPoints = 40;

        [SerializeField] private Camera mapCamera;
        [SerializeField, Min(0f)] private float minDrag = 0.3f;
        [SerializeField, Min(0.05f)] private float chevronSpacing = 0.32f;
        [SerializeField, Min(0f)] private float chevronSpeed = 1.4f;
        [SerializeField, Range(0f, 1f)] private float hoverAlpha = 0.75f;
        // The prototype's sun gold (255, 220, 140).
        [SerializeField] private Color tint = new Color32(0xff, 0xdc, 0x8c, 0xff);

        private SunMirror mirror;
        private Transform root;
        private LineRenderer band;
        private LineRenderer startRing;
        private SpriteRenderer startDot;
        private LineRenderer endRing;
        private LineRenderer head;
        private readonly LineRenderer[] chevrons = new LineRenderer[Chevrons];
        private bool aiming;
        private bool holding;
        private Vector2 anchor;
        private Vector2 cursor;

        public bool Aiming => this.aiming;
        public bool Holding => this.holding;
        public event Action<bool> AimingChanged;

        private void Awake()
        {
            this.mirror = GetComponent<SunMirror>();
            Build();
        }

        private void OnDisable() => AbilityAiming.Release(this);

        private LineRenderer Line(string name, float width, int points, int order, bool loop = false)
        {
            LineRenderer line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(this.root, false);
            line.sharedMaterial = FxShapes.LineMaterial;
            line.useWorldSpace = true;
            line.widthMultiplier = width;
            line.positionCount = points;
            line.loop = loop;
            line.numCapVertices = 3;
            line.numCornerVertices = 2;
            line.sortingOrder = order;
            return line;
        }

        private void Build()
        {
            this.root = new GameObject("Path Preview").transform;
            this.root.SetParent(this.transform, false);
            this.band = Line("Band", 1f, 2, SortOrder.GroundMarker + 6);
            this.band.numCapVertices = 10;
            for (int i = 0; i < Chevrons; i++) this.chevrons[i] = Line("Chevron", 0.04f, 3, SortOrder.Tracer - 12);
            this.startRing = Line("Start", 0.045f, RingPoints, SortOrder.Tracer - 12, true);
            this.startDot = new GameObject("StartDot").AddComponent<SpriteRenderer>();
            this.startDot.transform.SetParent(this.root, false);
            this.startDot.sprite = FxShapes.SoftDot;
            this.startDot.sortingOrder = SortOrder.Tracer - 13;
            this.endRing = Line("EndRing", 0.03f, RingPoints, SortOrder.Tracer - 12, true);
            this.head = Line("Head", 0.07f, 3, SortOrder.Tracer - 11);
            this.root.gameObject.SetActive(false);
        }

        public void SetAiming(bool on)
        {
            if (on && !this.mirror.IsReady) on = false;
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
            LevelRun run = this.mirror.Run;
            bool blocked = run != null && (run.IsPaused || run.IsOver);
            if (this.aiming && (!this.mirror.IsReady || !AbilityAiming.Owns(this))) SetAiming(false);

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && !blocked && keyboard.yKey.wasPressedThisFrame) Toggle();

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
                    this.anchor = this.cursor;
                }
                else if (this.holding && mouse.leftButton.wasReleasedThisFrame)
                {
                    Path(out Vector2 start, out Vector2 end);
                    SetAiming(false);
                    this.mirror.Call(start, end);
                }
            }
            Draw();
        }

        private static bool OverUi() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        // The path a release now would sweep.
        private void Path(out Vector2 start, out Vector2 end)
        {
            float half = this.mirror.HalfLength;
            if (this.holding && Vector2.Distance(this.cursor, this.anchor) >= this.minDrag)
            {
                start = this.anchor;
                end = this.mirror.ClampPath(this.anchor, this.cursor);
                return;
            }
            Vector2 at = this.holding ? this.anchor : this.cursor;
            start = at - new Vector2(half, 0f);
            end = at + new Vector2(half, 0f);
        }

        private void Draw()
        {
            if (!this.aiming)
            {
                this.root.gameObject.SetActive(false);
                return;
            }
            this.root.gameObject.SetActive(true);
            Path(out Vector2 start, out Vector2 end);
            float alpha = this.holding ? 1f : this.hoverAlpha;
            float t = Time.unscaledTime;
            Vector2 way = end - start;
            float length = way.magnitude;
            Vector2 dir = length > 1e-4f ? way / length : Vector2.right, side = new Vector2(-dir.y, dir.x);
            float squash = this.mirror.Squash;

            // The band: as wide on the ground as the hot spot.
            this.band.SetPosition(0, start);
            this.band.SetPosition(1, end);
            this.band.widthMultiplier = this.mirror.BeamRadius * 2f * Mathf.Lerp(squash, 1f, Mathf.Abs(dir.y));
            Tint(this.band, this.tint, 0.16f * alpha);

            // Chevrons marching from start to end, fading in and out at the ends.
            float offset = (t * this.chevronSpeed) % this.chevronSpacing;
            for (int i = 0; i < Chevrons; i++)
            {
                LineRenderer c = this.chevrons[i];
                float d = offset + i * this.chevronSpacing;
                c.enabled = d < length - 0.12f;
                if (!c.enabled) continue;
                float edge = Mathf.Clamp01(Mathf.Min(d, length - d) / 0.35f);
                Vector2 tip = start + dir * d;
                c.SetPosition(0, tip - dir * 0.09f + side * 0.08f);
                c.SetPosition(1, tip);
                c.SetPosition(2, tip - dir * 0.09f - side * 0.08f);
                Tint(c, this.tint, 0.9f * alpha * edge);
            }

            // Start: a ring that pulses outward round a glowing dot.
            float pulse = (t * 1.6f) % 1f;
            Ring(this.startRing, start, 0.12f + 0.1f * pulse, squash);
            Tint(this.startRing, this.tint, alpha * (1f - pulse));
            this.startDot.transform.position = start;
            this.startDot.transform.localScale = new Vector3(0.26f, 0.26f * squash, 1f);
            Color dot = this.tint;
            dot.a = alpha * (0.7f + 0.3f * Mathf.Sin(t * 8f));
            this.startDot.color = dot;

            // End: an arrow head and a still ring.
            Ring(this.endRing, end, 0.16f, squash);
            Tint(this.endRing, this.tint, 0.6f * alpha);
            this.head.SetPosition(0, end - dir * 0.2f + side * 0.15f);
            this.head.SetPosition(1, end);
            this.head.SetPosition(2, end - dir * 0.2f - side * 0.15f);
            Tint(this.head, this.tint, alpha);
        }

        private static void Ring(LineRenderer line, Vector2 center, float radius, float squash)
        {
            for (int i = 0; i < RingPoints; i++)
            {
                float a = i * Mathf.PI * 2f / RingPoints;
                line.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * radius, center.y + Mathf.Sin(a) * radius * squash, 0f));
            }
        }

        private static void Tint(LineRenderer line, Color color, float alpha)
        {
            color.a *= alpha;
            line.startColor = color;
            line.endColor = color;
        }
    }
}
