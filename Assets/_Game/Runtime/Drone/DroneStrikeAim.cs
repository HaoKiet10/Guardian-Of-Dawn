using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace GuardianOfDawn
{
    // Aiming the drone flight: with aiming on (the HUD tile or T) a red ground ellipse with a turning dashed rim
    // follows the cursor, and each wax the flight would take (the strongest few in it) is boxed in red corner
    // brackets with how many drones go to it over its head (MẠNH NHẤT on the strongest). A left click sends the
    // flight; with no wax in the ellipse the rim goes grey and a click does nothing. Right click, T or the tile
    // again cancels. Only one ability aims at a time.
    [RequireComponent(typeof(DroneStrike))]
    public class DroneStrikeAim : MonoBehaviour, IAbilityAim
    {
        private const int Dashes = 28, DashPoints = 3, MaxLocks = 8;

        [SerializeField] private Camera mapCamera;
        [SerializeField] private float spin = 24f;
        [SerializeField, Range(0f, 1f)] private float fillAlpha = 0.18f;
        [SerializeField, Min(0.005f)] private float rimWidth = 0.05f;
        [SerializeField] private Color tint = new Color32(0xe2, 0x41, 0x2f, 0xff);
        [SerializeField] private Color emptyTint = new Color32(0xb4, 0xad, 0xa0, 0xff);

        private DroneStrike drone;
        private Transform reticle;
        private Transform dashes;
        private SpriteRenderer fill;
        private readonly LineRenderer[] dashLines = new LineRenderer[Dashes];
        private readonly LineRenderer[][] brackets = new LineRenderer[MaxLocks][];
        private readonly TextMeshPro[] lockLabels = new TextMeshPro[MaxLocks];
        private Transform lockRoot;
        private TextMeshPro emptyLabel;
        private bool aiming;
        private Vector2 cursor;
        private Wax locked;
        private int lockedCount;
        private float lockedSince;

        public bool Aiming => this.aiming;
        public event Action<bool> AimingChanged;

        private void Awake()
        {
            this.drone = GetComponent<DroneStrike>();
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
            this.emptyLabel = AbilityFx.Label(this.reticle, "Không có quái trong vùng", 2.6f, this.emptyTint, SortOrder.HealthBar + 12);
            this.reticle.gameObject.SetActive(false);

            this.lockRoot = new GameObject("Lock").transform;
            this.lockRoot.SetParent(this.transform, false);
            for (int t = 0; t < MaxLocks; t++)
            {
                this.brackets[t] = new LineRenderer[4];
                for (int i = 0; i < 4; i++)
                {
                    LineRenderer b = new GameObject("Bracket").AddComponent<LineRenderer>();
                    b.transform.SetParent(this.lockRoot, false);
                    b.sharedMaterial = FxShapes.LineMaterial;
                    b.useWorldSpace = true;
                    b.positionCount = 3;
                    b.numCornerVertices = 2;
                    b.sortingOrder = SortOrder.HealthBar + 8;
                    this.brackets[t][i] = b;
                }
                this.lockLabels[t] = AbilityFx.Label(this.lockRoot, "", 2.2f, Color.white, SortOrder.HealthBar + 9);
            }
            this.lockRoot.gameObject.SetActive(false);
        }

        public void SetAiming(bool on)
        {
            if (on && !this.drone.IsReady) on = false;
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
            LevelRun run = this.drone.Run;
            bool blocked = run != null && (run.IsPaused || run.IsOver);
            if (this.aiming && (!this.drone.IsReady || !AbilityAiming.Owns(this))) SetAiming(false);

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
                else if (mouse.leftButton.wasPressedThisFrame && !OverUi() && this.drone.TargetsIn(this.cursor).Count > 0)
                {
                    Vector2 at = this.cursor;
                    SetAiming(false);
                    this.drone.Call(at);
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
                this.lockRoot.gameObject.SetActive(false);
                this.locked = null;
                return;
            }
            List<Wax> targets = this.drone.TargetsIn(this.cursor);
            Wax first = targets.Count > 0 ? targets[0] : null;
            if (first != this.locked || targets.Count != this.lockedCount)
            {
                this.locked = first;
                this.lockedCount = targets.Count;
                this.lockedSince = Time.time;
            }
            bool any = first != null;
            Color tint = any ? this.tint : this.emptyTint;

            float r = this.drone.Radius, squash = this.drone.Squash;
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
            // The label sits under the ellipse, kept at its own size whatever the reticle's scale.
            this.emptyLabel.gameObject.SetActive(!any);
            this.emptyLabel.transform.localPosition = new Vector3(0f, -1.25f, 0f);
            this.emptyLabel.transform.localScale = new Vector3(1f / (r * pulse), 1f / (r * squash * pulse), 1f);

            this.lockRoot.gameObject.SetActive(any);
            if (!any) return;
            // The brackets snap in from wide to each wax's size as the lock moves to it.
            float snap = Mathf.Clamp01((Time.time - this.lockedSince) / 0.18f);
            bool blink = snap >= 1f && Mathf.Repeat(Time.time, 0.5f) < 0.25f;
            for (int t = 0; t < MaxLocks; t++)
            {
                bool on = t < targets.Count;
                foreach (LineRenderer b in this.brackets[t]) b.enabled = on;
                this.lockLabels[t].gameObject.SetActive(on);
                if (on) DrawLock(t, targets[t], snap, this.drone.DronesFor(t, targets.Count), blink);
            }
        }

        private void DrawLock(int slot, Wax target, float snap, int drones, bool blink)
        {
            float head = AbilityFx.HeadHeight(target);
            Vector2 feet = target.transform.position;
            float halfW = Mathf.Lerp(0.75f, 0.38f, snap), bottom = feet.y - 0.08f - (1f - snap) * 0.2f, top = feet.y + head + 0.12f + (1f - snap) * 0.2f;
            float arm = 0.14f, width = slot == 0 ? 0.05f : 0.038f;
            Vector2[] corners = { new Vector2(feet.x - halfW, top), new Vector2(feet.x + halfW, top), new Vector2(feet.x + halfW, bottom), new Vector2(feet.x - halfW, bottom) };
            for (int i = 0; i < 4; i++)
            {
                Vector2 c = corners[i];
                float sx = i == 0 || i == 3 ? 1f : -1f, sy = i < 2 ? -1f : 1f;
                LineRenderer b = this.brackets[slot][i];
                b.SetPosition(0, new Vector3(c.x, c.y + sy * arm, 0f));
                b.SetPosition(1, new Vector3(c.x, c.y, 0f));
                b.SetPosition(2, new Vector3(c.x + sx * arm, c.y, 0f));
                AbilityFx.SetColor(b, this.tint, width);
            }
            TextMeshPro label = this.lockLabels[slot];
            label.text = (slot == 0 ? "MẠNH NHẤT · " : "") + drones + " DRONE";
            label.transform.position = new Vector3(feet.x, top + 0.2f, 0f);
            label.color = blink && slot == 0 ? new Color(1f, 0.8f, 0.76f) : this.tint;
        }
    }
}
