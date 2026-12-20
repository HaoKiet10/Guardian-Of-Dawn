using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace GuardianOfDawn
{
    // Aiming the supply drop: with aiming on (the HUD tile or Y) a green ground ellipse with a turning dashed
    // rim follows the cursor; every tower and squad inside gets a green ring at its feet and a green X where its
    // crate will land, and a line under the ellipse counts the crates. A left click calls the transport; with
    // no one inside the rim goes grey and a click does nothing. Right click, Y or the tile again cancels.
    [RequireComponent(typeof(SupplyDrop))]
    public class SupplyDropAim : MonoBehaviour, IAbilityAim
    {
        private const int Dashes = 28, DashPoints = 3, Pool = 16;

        [SerializeField] private Camera mapCamera;
        [SerializeField] private float spin = 20f;
        [SerializeField, Range(0f, 1f)] private float fillAlpha = 0.16f;
        [SerializeField, Min(0.005f)] private float rimWidth = 0.05f;
        [SerializeField] private Color emptyTint = new Color32(0xb4, 0xad, 0xa0, 0xff);

        private SupplyDrop drop;
        private Transform reticle;
        private Transform dashes;
        private SpriteRenderer fill;
        private readonly LineRenderer[] dashLines = new LineRenderer[Dashes];
        private readonly LineRenderer[] rings = new LineRenderer[Pool];
        private readonly LineRenderer[][] crosses = new LineRenderer[Pool][];
        private TextMeshPro countLabel;
        private bool aiming;
        private Vector2 cursor;

        public bool Aiming => this.aiming;
        public event Action<bool> AimingChanged;

        private void Awake()
        {
            this.drop = GetComponent<SupplyDrop>();
            Build();
        }

        private void OnDisable() => AbilityAiming.Release(this);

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

            for (int i = 0; i < Pool; i++)
            {
                this.rings[i] = AbilityFx.Ellipse(this.transform, "UnitRing", 40, SortOrder.GroundMarker + 7);
                this.crosses[i] = new[] { Stroke("CrossA"), Stroke("CrossB"), Stroke("CrossInkA"), Stroke("CrossInkB") };
                this.crosses[i][2].sortingOrder = this.crosses[i][0].sortingOrder - 1;
                this.crosses[i][3].sortingOrder = this.crosses[i][0].sortingOrder - 1;
            }
            this.countLabel = AbilityFx.Label(this.transform, "", 2.6f, SupplyDrop.BoostColor, SortOrder.HealthBar + 12);
            HidePool(0);
        }

        private LineRenderer Stroke(string name)
        {
            LineRenderer line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(this.transform, false);
            line.sharedMaterial = FxShapes.LineMaterial;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.numCapVertices = 2;
            line.sortingOrder = SortOrder.HealthBar + 4;
            return line;
        }

        public void SetAiming(bool on)
        {
            if (on && !this.drop.IsReady) on = false;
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
            LevelRun run = this.drop.Run;
            bool blocked = run != null && (run.IsPaused || run.IsOver);
            if (this.aiming && (!this.drop.IsReady || !AbilityAiming.Owns(this))) SetAiming(false);

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && !blocked && keyboard.yKey.wasPressedThisFrame) Toggle();

            List<SupplyDrop.Crate> plan = null;
            Mouse mouse = Mouse.current;
            if (this.aiming && !blocked && mouse != null && MapCamera != null)
            {
                this.cursor = MapCamera.ScreenToWorldPoint(mouse.position.ReadValue());
                plan = this.drop.Plan(this.cursor);
                if (mouse.rightButton.wasPressedThisFrame)
                {
                    SetAiming(false);
                }
                else if (mouse.leftButton.wasPressedThisFrame && !OverUi() && plan.Count > 0)
                {
                    Vector2 at = this.cursor;
                    SetAiming(false);
                    this.drop.Call(at);
                }
            }
            Draw(this.aiming ? plan ?? this.drop.Plan(this.cursor) : null);
        }

        private static bool OverUi() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        private void HidePool(int from)
        {
            for (int i = from; i < Pool; i++)
            {
                this.rings[i].enabled = false;
                foreach (LineRenderer l in this.crosses[i]) l.enabled = false;
            }
        }

        private void Draw(List<SupplyDrop.Crate> plan)
        {
            if (plan == null)
            {
                this.reticle.gameObject.SetActive(false);
                this.countLabel.gameObject.SetActive(false);
                HidePool(0);
                return;
            }
            bool any = plan.Count > 0;
            Color tint = any ? SupplyDrop.BoostColor : this.emptyTint;
            float r = this.drop.Radius, squash = this.drop.Squash;
            float pulse = 1f + 0.03f * Mathf.Sin(Time.time * 5f);
            this.reticle.gameObject.SetActive(true);
            this.reticle.position = this.cursor;
            this.reticle.localScale = new Vector3(r * pulse, r * squash * pulse, 1f);
            this.fill.transform.localScale = Vector3.one * 2.3f;
            Color f = tint;
            f.a *= any ? this.fillAlpha : this.fillAlpha * 0.5f;
            this.fill.color = f;
            this.dashes.localRotation = Quaternion.Euler(0f, 0f, -Time.time * this.spin);
            foreach (LineRenderer dash in this.dashLines)
            {
                dash.startColor = tint;
                dash.endColor = tint;
            }

            this.countLabel.gameObject.SetActive(true);
            this.countLabel.transform.position = this.cursor + new Vector2(0f, -r * squash - 0.22f);
            this.countLabel.color = tint;
            this.countLabel.text = any ? "Máy bay thả " + plan.Count + " thùng" : "Không có tháp hay lính trong vùng";

            int n = Mathf.Min(plan.Count, Pool);
            float bob = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
            for (int i = 0; i < n; i++)
            {
                SupplyDrop.Crate c = plan[i];
                LineRenderer ring = this.rings[i];
                ring.enabled = true;
                float rr = c.tower != null ? 0.48f : 0.36f;
                AbilityFx.SetEllipse(ring, c.UnitPosition, rr, rr * 0.5f);
                AbilityFx.SetColor(ring, new Color(tint.r, tint.g, tint.b, 0.55f + 0.35f * bob), 0.04f);
                // An X where the crate will land, inked so it reads on any ground.
                float s = 0.09f + 0.015f * bob;
                Vector2 p = c.land;
                SetStroke(this.crosses[i][0], p + new Vector2(-s, -s), p + new Vector2(s, s), tint, 0.045f);
                SetStroke(this.crosses[i][1], p + new Vector2(-s, s), p + new Vector2(s, -s), tint, 0.045f);
                Color ink = new Color32(0x2c, 0x22, 0x40, 0xff);
                SetStroke(this.crosses[i][2], p + new Vector2(-s, -s), p + new Vector2(s, s), ink, 0.09f);
                SetStroke(this.crosses[i][3], p + new Vector2(-s, s), p + new Vector2(s, -s), ink, 0.09f);
            }
            HidePool(n);
        }

        private static void SetStroke(LineRenderer line, Vector2 a, Vector2 b, Color color, float width)
        {
            line.enabled = true;
            line.SetPosition(0, a);
            line.SetPosition(1, b);
            AbilityFx.SetColor(line, color, width);
        }
    }
}
