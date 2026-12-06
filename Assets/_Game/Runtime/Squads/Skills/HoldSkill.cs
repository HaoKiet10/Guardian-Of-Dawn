using UnityEngine;

namespace GuardianOfDawn
{
    // Lính trấn thủ – Giữ vững (GDD 4.6): the whole wall takes no damage for a few seconds.
    // Time it for the boss reaching the wall or its charge.
    public class HoldSkill : SquadSkill
    {
        [SerializeField, Min(0.1f)] private float seconds = 4f;
        [SerializeField, Min(0.1f)] private float boostedSeconds = 6f;

        public float Seconds => IsBoosted ? this.boostedSeconds : this.seconds;

        private Wall Wall => Squad.Run != null ? Squad.Run.Wall : FindAnyObjectByType<Wall>();

        protected override bool FindTarget()
        {
            Wall wall = Wall;
            return wall != null && !wall.IsDestroyed;
        }

        protected override bool Activate()
        {
            Wall wall = Wall;
            if (wall == null) return false;
            wall.HoldFor(Seconds);
            PlayEffect(wall.transform.position, Seconds);
            return true;
        }
    }
}
