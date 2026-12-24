using UnityEngine;

namespace GuardianOfDawn
{
    // Trùm 3 – Cây Sáp Mẹ, "Gieo hạt" (GDD 5.3): drops seeds on the road behind it. A seed lies still and can be
    // shot; one left alone opens into a healing wax after a few seconds.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Wax Traits/Boss/Sow Seeds")]
    public class SowSeeds : ThresholdSkill
    {
        [SerializeField] private WaxDefinition hatchling;
        [SerializeField, Min(1)] private int min = 4;
        [SerializeField, Min(1)] private int max = 6;
        [SerializeField, Min(0.1f)] private float hatchSeconds = 5f;
        [SerializeField, Min(0.1f)] private float gap = 0.6f;

        protected override void Use(Wax wax)
        {
            if (this.hatchling == null) return;
            BossFx.Burst(wax.transform.position, new Color(1f, 0.5f, 0.75f, 0.9f), 1.8f);
            int count = Random.Range(this.min, Mathf.Max(this.min, this.max) + 1);
            for (int i = 0; i < count; i++)
            {
                Vector2 at = wax.PointAlong(-this.gap * (i + 1), out int nextWayPoint, out float travelled);
                Wax seed = wax.SpawnChild(this.hatchling, wax.Path, at + Random.insideUnitCircle * 0.25f, nextWayPoint, travelled);
                seed.LieDormant(this.hatchSeconds);
            }
        }
    }
}
