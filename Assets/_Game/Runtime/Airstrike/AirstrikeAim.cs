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
    // Looks (design board "Hiệu ứng ngắm và thả bom"): a faint red circle with a thin dashed rim, the same style
    // as a tower's range circle, and a small centre dot. While held an outer ring shows round it, with a thick
    // arc on the side the plane will fly to. Faint under the cursor; on press it snaps in from a little bigger;
    // once called it keeps the arc and blinks until the last bomb lands. Sizes are in board pixels times `pixel`. Map clicks are ours while
    // aiming: PlotSelector checks IsAiming and leaves them alone.
    [RequireComponent(typeof(Airstrike))]
    public class AirstrikeAim : MonoBehaviour, IAbilityAim
    {
        // Board geometry, in board pixels.
        private const float Radius = 40f, DashWidth = 2.5f, RingGap = 10f, TrackWidth = 2f, ArcWidth = 6f, ArcSpan = 30f, DotSize = 7f;
        private const int Dashes = 24, DashPoints = 3, ArcPoints = 10, TrackPoints = 48;

        [SerializeField] private Camera mapCamera;
        [SerializeField, Min(0f)] private float minDrag = 0.35f;
        // World units per board pixel: 0.024 makes the circle about 1.9 units across.
        [SerializeField, Min(0.001f)] private float pixel = 0.024f;
        [SerializeField] private float spin = 30f;
        [SerializeField, Range(0f, 1f)] private float hoverAlpha = 0.8f;
        [SerializeField, Range(0f, 1f)] private float fillAlpha = 0.22f;
        [SerializeField, Range(0f, 1f)] private float rimAlpha = 1f;
        [SerializeField, Range(0f, 1f)] private float trackAlpha = 0.45f;
        [SerializeField, Range(0f, 1f)] private float arcAlpha = 1f;
        // Blinks after the call: on / off this many times a second.
        [SerializeField, Min(0.5f)] private float blinkRate = 4f;
        [SerializeField, Range(0f, 1f)] private float blinkLowAlpha = 0.25f;
        // Art bible §4: danger red.
        [SerializeField] private Color danger = new Color32(0xe2, 0x41, 0x2f, 0xff);

        private static AirstrikeAim current;
        private static Material material;
        private static Sprite disc;

        private Airstrike strike;
        private Transform reticle;
        private Transform dashes;
        private SpriteRenderer fill;
        private readonly LineRenderer[] dashLines = new LineRenderer[Dashes];
        private LineRenderer track;
        private LineRenderer arc;
        private SpriteRenderer centre;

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
            if (material == null) material = new Material(Shader.Find("Sprites/Default"));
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
            line.sharedMaterial = material;
            line.useWorldSpace = false;
            line.numCapVertices = 3;
            line.numCornerVertices = 3;
            line.sortingOrder = order;
            line.widthMultiplier = width;
            line.positionCount = points;
            return line;
        }

        private static SpriteRenderer Dot(string name, Transform parent, int order, float size)
        {
            SpriteRenderer renderer = Node(name, parent).gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = Disc;
            renderer.sortingOrder = order;
            renderer.transform.localScale = new Vector3(size, size, 1f);
            return renderer;
        }

        private void Build()
        {
            float u = this.pixel;
            int rim = SortOrder.Tracer - 13, top = SortOrder.Tracer - 12;
            this.reticle = Node("Reticle", this.transform);
            this.fill = Dot("Fill", this.reticle, SortOrder.GroundMarker + 6, 2f * Radius * u);

            // Short thin dashes round the circle, each half of its share.
            this.dashes = Node("Dashes", this.reticle);
            float share = 360f / Dashes;
            for (int i = 0; i < Dashes; i++)
            {
                LineRenderer dash = Line("Dash", this.dashes, rim, DashWidth * u, DashPoints);
                dash.numCapVertices = 0;
                for (int k = 0; k < DashPoints; k++)
                {
                    float a = (i * share + share * 0.5f * k / (DashPoints - 1)) * Mathf.Deg2Rad;
                    dash.SetPosition(k, new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * Radius * u);
                }
                this.dashLines[i] = dash;
            }

            // The outer layer: a faint ring a little outside, carrying the direction arc.
            this.track = Line("Track", this.reticle, rim, TrackWidth * u, TrackPoints);
            this.track.loop = true;
            this.arc = Line("Arc", this.reticle, top, ArcWidth * u, ArcPoints);
            this.centre = Dot("Centre", this.reticle, top, DotSize * u);
            this.reticle.gameObject.SetActive(false);
        }

        // Plain white disc, 1 unit across, centred. Tinted at draw time.
        private static Sprite Disc
        {
            get
            {
                if (disc != null) return disc;
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01((1f - r) * size / 2f) * 255f));
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                disc = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                disc.name = "Airstrike Disc";
                return disc;
            }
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
            float u = this.pixel;
            this.reticle.gameObject.SetActive(true);
            this.reticle.position = at;
            this.fill.color = Alpha(this.danger, this.fillAlpha * alpha);
            this.fill.transform.localScale = Vector3.one * 2f * Radius * u * scale;

            this.dashes.localRotation = Quaternion.Euler(0f, 0f, -Time.time * this.spin);
            this.dashes.localScale = new Vector3(scale, scale, 1f);
            foreach (LineRenderer dash in this.dashLines) Tint(dash, Alpha(this.danger, this.rimAlpha * alpha));

            bool outer = direction.HasValue;
            this.track.enabled = outer;
            this.arc.enabled = outer;
            if (outer)
            {
                float r = (Radius * scale + RingGap) * u;
                for (int k = 0; k < TrackPoints; k++)
                {
                    float a = k * Mathf.PI * 2f / TrackPoints;
                    this.track.SetPosition(k, new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * r);
                }
                Tint(this.track, Alpha(this.danger, this.trackAlpha * alpha));

                // A thick arc on the outer ring, centred on the flight direction.
                Vector2 way = direction.Value;
                float mid = Mathf.Atan2(way.y, way.x), span = ArcSpan * Mathf.Deg2Rad;
                for (int k = 0; k < ArcPoints; k++)
                {
                    float a = mid - span + 2f * span * k / (ArcPoints - 1);
                    this.arc.SetPosition(k, new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * r);
                }
                Tint(this.arc, Alpha(this.danger, this.arcAlpha * alpha));
            }
            this.centre.color = Alpha(this.danger, alpha);
        }
    }
}
