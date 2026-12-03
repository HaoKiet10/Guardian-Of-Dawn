using UnityEngine;

namespace GuardianOfDawn
{
    // One prebuilt foundation of a map (towerPlots in the map's layout.json). Holds at most one structure.
    // The transform sits on the slab; the structure stands at the pivot point.
    public class BuildPlot : MonoBehaviour
    {
        [SerializeField] private Vector2 towerPivot;
        // How much bigger than its prefab a structure stands here (the map's structureScale).
        [SerializeField, Min(0.1f)] private float structureScale = 1f;
        // Soft shadow on the ground under a standing structure, so it sits on the clearing instead of over it.
        [SerializeField] private SpriteRenderer footShadow;
        [SerializeField] private SpriteRenderer marker;
        // Optional soft fill under the marker that breathes; scenes built with the flag marker leave it empty.
        [SerializeField] private SpriteRenderer markerFill;

        public Structure Occupant { get; private set; }
        // What the player paid for the structure standing here, upgrades not counted.
        public int BuildCost { get; private set; }
        public string Label { get; private set; }
        public bool IsEmpty => this.Occupant == null;
        public Vector2 TowerPivot => this.towerPivot;
        public float StructureScale => this.structureScale;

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

        // The marker (a small flag on the foundation) invites a click on an empty foundation, so it only shows
        // while building is allowed. The flag sways a little in the wind, each plot slightly out of step.
        public void ShowMarker(bool show)
        {
            bool visible = show && this.IsEmpty;
            if (this.footShadow != null) this.footShadow.enabled = !this.IsEmpty;
            if (this.marker != null)
            {
                this.marker.enabled = visible;
                if (visible)
                {
                    Vector3 at = this.transform.position;
                    float angle = 2.5f * Mathf.Sin(Time.unscaledTime * 2.2f + at.x * 1.3f + at.y * 0.7f);
                    this.marker.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                }
            }
            if (this.markerFill == null) return;
            this.markerFill.enabled = visible;
            if (!visible) return;
            Color color = this.markerFill.color;
            color.a = 0.16f + 0.2f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f));
            this.markerFill.color = color;
        }
    }
}
