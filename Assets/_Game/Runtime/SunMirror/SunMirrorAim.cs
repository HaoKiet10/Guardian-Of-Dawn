using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace GuardianOfDawn
{
    // Aiming the sun mirror: with aiming on (the HUD button or Y), the strip the beam will sweep follows the
    // cursor as a long warm-gold ellipse with a turning dashed rim, and an arrow along its middle shows the
    // beam's way (left to right). A left click focuses the sun there. Right click, Y or the button again
    // cancels. Aiming claims the map's clicks (AbilityAiming), which cancels any other ability's aim.
    [RequireComponent(typeof(SunMirror))]
    public class SunMirrorAim : MonoBehaviour, IAbilityAim
    {
        private const int Dashes = 40, DashPoints = 3;

        [SerializeField] private Camera mapCamera;
        [SerializeField] private float spin = 14f;
        [SerializeField, Range(0f, 1f)] private float fillAlpha = 0.16f;
        [SerializeField, Range(0f, 1f)] private float rimAlpha = 0.95f;
        [SerializeField, Min(0.005f)] private float rimWidth = 0.05f;
        // The prototype's sun gold (255, 220, 140).
        [SerializeField] private Color tint = new Color32(0xff, 0xdc, 0x8c, 0xff);

        private SunMirror mirror;
        private Transform reticle;
        private Transform ring;
        private Transform dashes;
        private SpriteRenderer fill;
        private readonly LineRenderer[] dashLines = new LineRenderer[Dashes];
        private LineRenderer arrow;
        private LineRenderer head;
        private bool aiming;
        private Vector2 cursor;

        public bool Aiming => this.aiming;
        public event Action<bool> AimingChanged;

        private void Awake()
        {
            this.mirror = GetComponent<SunMirror>();
            Build();
        }

        private void OnDisable() => AbilityAiming.Release(this);

        private LineRenderer Line(string name, Transform parent, float width, int points, int order)
        {
            LineRenderer line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.sharedMaterial = FxShapes.LineMaterial;
            line.useWorldSpace = false;
            line.widthMultiplier = width;
            line.positionCount = points;
            line.numCapVertices = 2;
            line.sortingOrder = order;
            return line;
        }

        private void Build()
        {
            this.reticle = new GameObject("Reticle").transform;
            this.reticle.SetParent(this.transform, false);

            // The ellipse is a unit circle squashed by its parent's scale.
            this.ring = new GameObject("Ring").transform;
            this.ring.SetParent(this.reticle, false);
            this.fill = new GameObject("Fill").AddComponent<SpriteRenderer>();
            this.fill.transform.SetParent(this.ring, false);
            this.fill.sprite = FxShapes.SoftDot;
            this.fill.sortingOrder = SortOrder.GroundMarker + 6;
            this.fill.transform.localScale = Vector3.one * 2.3f;

            this.dashes = new GameObject("Dashes").transform;
            this.dashes.SetParent(this.ring, false);
            float share = 360f / Dashes;
            for (int i = 0; i < Dashes; i++)
            {
                LineRenderer dash = Line("Dash", this.dashes, this.rimWidth, DashPoints, SortOrder.Tracer - 13);
                dash.numCapVertices = 0;
                for (int k = 0; k < DashPoints; k++)
                {
                    float a = (i * share + share * 0.55f * k / (DashPoints - 1)) * Mathf.Deg2Rad;
                    dash.SetPosition(k, new Vector3(Mathf.Cos(a), Mathf.Sin(a)));
                }
                this.dashLines[i] = dash;
            }

            // The way the beam sweeps: a line along the strip with an arrow head at its right end.
            this.arrow = Line("Arrow", this.reticle, 0.035f, 2, SortOrder.Tracer - 12);
            this.head = Line("Head", this.reticle, 0.045f, 3, SortOrder.Tracer - 12);
            this.reticle.gameObject.SetActive(false);
        }

        public void SetAiming(bool on)
        {
            if (on && !this.mirror.IsReady) on = false;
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
                    Vector2 at = this.cursor;
                    SetAiming(false);
                    this.mirror.Call(at);
                }
            }
            Draw();
        }

        private static bool OverUi() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        private void Draw()
        {
            if (!this.aiming)
            {
                this.reticle.gameObject.SetActive(false);
                return;
            }
            float half = this.mirror.HalfLength, r = this.mirror.BeamRadius;
            float pulse = 1f + 0.03f * Mathf.Sin(Time.time * 5f);
            this.reticle.gameObject.SetActive(true);
            this.reticle.position = this.cursor;
            this.ring.localScale = new Vector3((half + r) * pulse, r * this.mirror.Squash * 1.5f * pulse, 1f);

            Color f = this.tint;
            f.a *= this.fillAlpha;
            this.fill.color = f;
            // The dashes crawl round the rim instead of turning it, so the long ellipse keeps its shape.
            float crawl = Time.time * this.spin * Mathf.Deg2Rad;
            float share = Mathf.PI * 2f / Dashes;
            for (int i = 0; i < Dashes; i++)
            {
                for (int k = 0; k < DashPoints; k++)
                {
                    float a = crawl + i * share + share * 0.55f * k / (DashPoints - 1);
                    this.dashLines[i].SetPosition(k, new Vector3(Mathf.Cos(a), Mathf.Sin(a)));
                }
            }
            Color rim = this.tint;
            rim.a *= this.rimAlpha;
            foreach (LineRenderer dash in this.dashLines) Tint(dash, rim);

            Vector3 from = new Vector3(-half, 0f), to = new Vector3(half, 0f);
            this.arrow.SetPosition(0, from);
            this.arrow.SetPosition(1, to);
            this.head.SetPosition(0, to + new Vector3(-0.16f, 0.1f));
            this.head.SetPosition(1, to);
            this.head.SetPosition(2, to + new Vector3(-0.16f, -0.1f));
            Color line = this.tint;
            line.a *= 0.7f;
            Tint(this.arrow, line);
            Tint(this.head, rim);
        }

        private static void Tint(LineRenderer line, Color color)
        {
            line.startColor = color;
            line.endColor = color;
        }
    }
}
