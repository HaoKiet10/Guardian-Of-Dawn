using UnityEngine;

namespace GuardianOfDawn
{
    // A spot on the road where a squad can stand (GDD 4.6). Placed by the level builder from the map's layout;
    // LevelRun moves each onto the nearest road as the map starts, and makes one where the player sends a squad to
    // a bare stretch of road. The posts a selected squad can move to show their marker (SquadCommand).
    public class SquadPost : MonoBehaviour
    {
        [SerializeField] private SquadPostKind kind;
        [SerializeField] private SpriteRenderer marker;
        // Right next to the wall: a Công binh standing here repairs it in the day. Set by the level builder.
        [SerializeField] private bool nearWall;
        private bool temporary;

        public SquadPostKind Kind => this.kind;
        // The Support posts are beside the wall on every map.
        public bool NearWall => this.nearWall || this.kind == SquadPostKind.Support;
        public Squad Occupant { get; private set; }
        public bool IsFree => this.Occupant == null;
        public Vector2 Position => this.transform.position;

        private void Awake()
        {
            ShowMarker(false);
        }

        public bool Accepts(Squad squad) => squad != null && squad.Definition != null;

        internal void MoveTo(Vector2 position, bool nearWall)
        {
            this.transform.position = position;
            this.nearWall |= nearWall;
        }

        // A post made for one squad's stay, gone when it leaves.
        internal static SquadPost ForOneStay(Vector2 position, bool nearWall)
        {
            var post = new GameObject("Road Spot").AddComponent<SquadPost>();
            post.temporary = true;
            post.MoveTo(position, nearWall);
            return post;
        }

        // Called by Squad.Station; use that to move a squad.
        internal void SetOccupant(Squad squad)
        {
            this.Occupant = squad;
            if (squad == null && this.temporary) Destroy(this.gameObject);
        }

        public void ShowMarker(bool on)
        {
            if (this.marker != null && this.marker.gameObject.activeSelf != on) this.marker.gameObject.SetActive(on);
        }
    }
}
