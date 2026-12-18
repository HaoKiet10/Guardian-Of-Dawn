using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace GuardianOfDawn
{
    // Mouse selection of foundations (GDD 9.3): left click selects the foundation under the cursor,
    // right click or a click on empty ground clears it. Draws a ring on the selected foundation and
    // the range of the structure standing on it.
    public class PlotSelector : MonoBehaviour
    {
        private const int RangeSegments = 64;

        [SerializeField] private LevelRun run;
        [SerializeField] private Camera mapCamera;
        [SerializeField] private SpriteRenderer ring;
        [SerializeField] private LineRenderer rangeLine;
        [SerializeField, Min(0.1f)] private float pickRadius = 0.6f;
        // Squads get first look at map clicks (selecting or moving a squad). Optional.
        [SerializeField] private SquadCommand squads;

        public BuildPlot Selected { get; private set; }
        public event Action<BuildPlot> SelectionChanged;

        private void Start()
        {
            this.rangeLine.positionCount = RangeSegments;
            this.rangeLine.loop = true;
            Refresh();
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || this.run.IsPaused || this.run.IsOver) return;
            // While the airstrike or the lightning storm is being aimed, map clicks pick where it falls.
            if (AirstrikeAim.IsAiming || LightningStormAim.IsAiming)
            {
                Refresh();
                return;
            }

            if (mouse.rightButton.wasPressedThisFrame)
            {
                Select(null);
                if (this.squads != null) this.squads.Select(null);
            }
            else if (mouse.leftButton.wasPressedThisFrame && !EventSystem.current.IsPointerOverGameObject())
            {
                Vector2 point = this.mapCamera.ScreenToWorldPoint(mouse.position.ReadValue());
                if (this.squads == null || !this.squads.HandleClick(point)) Select(PlotAt(point));
            }
            Refresh();
        }

        public void Select(BuildPlot plot)
        {
            if (this.Selected == plot) return;
            bool wasShowing = this.Selected != null;
            this.Selected = plot;
            if (plot != null && this.squads != null) this.squads.Select(null);
            // Moving the ring to another foundation plays its pop-in again (enabling it does so by itself).
            if (plot != null && wasShowing && this.ring.TryGetComponent(out SelectionRingFx fx)) fx.Restart();
            SelectionChanged?.Invoke(plot);
        }

        private BuildPlot PlotAt(Vector2 point)
        {
            BuildPlot best = null;
            float bestDistance = this.pickRadius;
            foreach (BuildPlot plot in this.run.Plots)
            {
                // A structure is taller than its foundation, so a click on its body counts too.
                float distance = Mathf.Min(
                    Vector2.Distance(point, plot.transform.position),
                    plot.IsEmpty ? float.MaxValue : Vector2.Distance(point, plot.TowerPivot + new Vector2(0f, 0.25f)));
                if (distance <= bestDistance)
                {
                    best = plot;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private void Refresh()
        {
            bool hasSelection = this.Selected != null;
            // The ring has animated children (arcs, ripple, light), so the whole object is shown or hidden.
            if (this.ring.gameObject.activeSelf != hasSelection) this.ring.gameObject.SetActive(hasSelection);
            Structure structure = hasSelection ? this.Selected.Occupant : null;
            this.rangeLine.enabled = structure != null && structure.GetComponent<WallFortify>() == null;
            if (!hasSelection) return;

            this.ring.transform.position = this.Selected.transform.position;
            if (!this.rangeLine.enabled) return;

            Vector2 center = this.Selected.TowerPivot;
            float range = structure.Range;
            for (int i = 0; i < RangeSegments; i++)
            {
                float angle = i * Mathf.PI * 2f / RangeSegments;
                this.rangeLine.SetPosition(i, center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * range);
            }
        }
    }
}
