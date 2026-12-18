using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace GuardianOfDawn
{
    // Aiming the lightning storm: with aiming on (the HUD button or T), the storm's footprint follows the
    // cursor as a pale blue ellipse with a turning dashed rim; a left click calls the storm there. Right click,
    // T or the button again cancels. Aiming the airstrike cancels this and the other way round, so a map click
    // only ever belongs to one of them. PlotSelector checks IsAiming and leaves map clicks alone.
    [RequireComponent(typeof(LightningStorm))]
    public class LightningStormAim : MonoBehaviour
    {
        private const int Dashes = 28, DashPoints = 3;

        [SerializeField] private Camera mapCamera;
        [SerializeField] private float spin = 24f;
        [SerializeField, Range(0f, 1f)] private float fillAlpha = 0.16f;
        [SerializeField, Range(0f, 1f)] private float rimAlpha = 0.95f;
        [SerializeField, Min(0.005f)] private float rimWidth = 0.05f;
        // The prototype's storm blue (190, 225, 255).
        [SerializeField] private Color tint = new Color32(0xbe, 0xe1, 0xff, 0xff);

        private static LightningStormAim current;

        private LightningStorm storm;
        private Transform reticle;
        private Transform dashes;
        private SpriteRenderer fill;
        private readonly LineRenderer[] dashLines = new LineRenderer[Dashes];
        private bool aiming;
        private Vector2 cursor;

        public static bool IsAiming => current != null && current.aiming;
        public bool Aiming => this.aiming;
        public event Action<bool> AimingChanged;

        private void Awake()
        {
            this.storm = GetComponent<LightningStorm>();
            Build();
        }

        private void OnEnable() => current = this;

        private void OnDisable()
        {
            if (current == this) current = null;
        }

        private void Build()
        {
            this.reticle = new GameObject("Reticle").transform;
            this.reticle.SetParent(this.transform, false);

            this.fill = new GameObject("Fill").AddComponent<SpriteRenderer>();
            this.fill.transform.SetParent(this.reticle, false);
            this.fill.sprite = FxShapes.SoftDot;
            this.fill.sortingOrder = SortOrder.GroundMarker + 6;

            this.dashes = new GameObject("Dashes").transform;
            this.dashes.SetParent(this.reticle, false);
            float share = 360f / Dashes;
            for (int i = 0; i < Dashes; i++)
            {
                LineRenderer dash = new GameObject("Dash").AddComponent<LineRenderer>();
                dash.transform.SetParent(this.dashes, false);
                dash.sharedMaterial = FxShapes.LineMaterial;
                dash.useWorldSpace = false;
                dash.widthMultiplier = this.rimWidth;
                dash.positionCount = DashPoints;
                dash.sortingOrder = SortOrder.Tracer - 13;
                for (int k = 0; k < DashPoints; k++)
                {
                    float a = (i * share + share * 0.55f * k / (DashPoints - 1)) * Mathf.Deg2Rad;
                    dash.SetPosition(k, new Vector3(Mathf.Cos(a), Mathf.Sin(a)));
                }
                this.dashLines[i] = dash;
            }
            this.reticle.gameObject.SetActive(false);
        }

        public void SetAiming(bool on)
        {
            if (on && !this.storm.IsReady) on = false;
            if (this.aiming == on) return;
            this.aiming = on;
            // Only one ability aims at a time.
            if (on && AirstrikeAim.IsAiming && Airstrike.Current != null)
            {
                AirstrikeAim other = Airstrike.Current.GetComponent<AirstrikeAim>();
                if (other != null) other.SetAiming(false);
            }
            AimingChanged?.Invoke(on);
        }

        public void Toggle() => SetAiming(!this.aiming);

        private Camera MapCamera => this.mapCamera != null ? this.mapCamera : (this.mapCamera = Camera.main);

        private void Update()
        {
            LevelRun run = this.storm.Run;
            bool blocked = run != null && (run.IsPaused || run.IsOver);
            if (this.aiming && (!this.storm.IsReady || AirstrikeAim.IsAiming)) SetAiming(false);

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && !blocked && keyboard.tKey.wasPressedThisFrame) Toggle();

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
                    this.storm.Call(at);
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
            float r = this.storm.Radius, squash = this.storm.Squash;
            float pulse = 1f + 0.03f * Mathf.Sin(Time.time * 5f);
            this.reticle.gameObject.SetActive(true);
            this.reticle.position = this.cursor;
            this.reticle.localScale = new Vector3(r * pulse, r * squash * pulse, 1f);
            // SoftDot is 1 unit across and fades at its edge: a little larger than the rim.
            this.fill.transform.localScale = Vector3.one * 2.3f;
            Color f = this.tint;
            f.a *= this.fillAlpha;
            this.fill.color = f;
            this.dashes.localRotation = Quaternion.Euler(0f, 0f, -Time.time * this.spin);
            Color rim = this.tint;
            rim.a *= this.rimAlpha;
            foreach (LineRenderer dash in this.dashLines)
            {
                dash.startColor = rim;
                dash.endColor = rim;
            }
        }
    }
}
