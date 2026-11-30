using UnityEngine;

namespace GuardianOfDawn
{
    // One prebuilt foundation of a map (towerPlots in the map's layout.json). Holds at most one structure.
    // The transform sits on the slab; the structure stands at the pivot point.
    public class BuildPlot : MonoBehaviour
    {
        [SerializeField] private Vector2 towerPivot;
        [SerializeField] private SpriteRenderer marker;
        // A soft fill inside the marker that breathes, so empty foundations catch the eye at night.
        [SerializeField] private SpriteRenderer markerFill;

        public Structure Occupant { get; private set; }
        // What the player paid for the structure standing here, upgrades not counted.
        public int BuildCost { get; private set; }
        public string Label { get; private set; }
        public bool IsEmpty => this.Occupant == null;
        public Vector2 TowerPivot => this.towerPivot;

        public void Place(Structure structure, string label, int buildCost)
        {
            this.Occupant = structure;
            this.Label = label;
            this.BuildCost = buildCost;
        }

        public void Clear()
        {
            if (this.Occupant != null) Destroy(this.Occupant.gameObject);
            this.Occupant = null;
            this.BuildCost = 0;
        }

        // The marker invites a click on an empty foundation, so it only shows while building is allowed.
        public void ShowMarker(bool show)
        {
            bool visible = show && this.IsEmpty;
            if (this.marker != null) this.marker.enabled = visible;
            if (this.markerFill == null) return;
            this.markerFill.enabled = visible;
            if (!visible) return;
            Color color = this.markerFill.color;
            color.a = 0.16f + 0.2f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f));
            this.markerFill.color = color;
        }
    }
}
