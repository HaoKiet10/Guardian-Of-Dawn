using UnityEngine;

namespace GuardianOfDawn
{
    // A spot on the map where a squad can stand (GDD 4.6): on the wall for Lính trấn thủ, on the road for
    // Thợ săn, beside the wall and towers for Công binh. Placed by the level builder from the map's layout. At night the free posts a selected
    // squad can move to show their marker (SquadCommand).
    public class SquadPost : MonoBehaviour
    {
        [SerializeField] private SquadPostKind kind;
        [SerializeField] private SpriteRenderer marker;
        // Right next to the wall: a Công binh standing here repairs it in the day. Set by the level builder.
        [SerializeField] private bool nearWall;

        public SquadPostKind Kind => this.kind;
        public Squad Occupant { get; private set; }
        public bool IsFree => this.Occupant == null;
        public Vector2 Position => this.transform.position;
        public bool NearWall => this.nearWall;

        private void Awake()
        {
            ShowMarker(false);
        }

        public bool Accepts(Squad squad) => squad != null && squad.Definition != null && squad.Definition.PostKind == this.kind;

        // Called by Squad.Station; use that to move a squad.
        internal void SetOccupant(Squad squad) => this.Occupant = squad;

        public void ShowMarker(bool on)
        {
            if (this.marker != null && this.marker.gameObject.activeSelf != on) this.marker.gameObject.SetActive(on);
        }
    }
}
