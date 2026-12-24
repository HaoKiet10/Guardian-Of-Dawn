using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace GuardianOfDawn
{
    // Bosses that bring more wax at health marks (GDD 5.3): Sáp Nguyên Thủy sheds Sáp vụn ("Bong tróc"), Hổ Sáp
    // Đầu Đàn calls cubs in from every road ("Gọi bầy"), Khối Sáp Vạn Người pours out every kind ("Vạn người").
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Wax Traits/Boss/Summon Brood")]
    public class SummonBrood : ThresholdSkill
    {
        [Serializable]
        public class Group
        {
            public WaxDefinition wax;
            [Min(1)] public int min = 1;
            [Min(1)] public int max = 1;
        }

        [SerializeField] private Group[] groups = new Group[0];
        [SerializeField, Min(0f)] private float spread = 0.9f;
        // They walk in from the start of every road instead of coming out of the boss.
        [SerializeField] private bool fromEveryRoad;
        [SerializeField] private Color color = new Color(1f, 0.7f, 0.2f, 0.9f);

        protected override void Use(Wax wax)
        {
            BossFx.Burst(wax.transform.position, this.color, 2.6f);
            WaxPath[] roads = this.fromEveryRoad ? Object.FindObjectsByType<WaxPath>() : new[] { wax.Path };
            int next = 0;
            foreach (Group group in this.groups)
            {
                if (group.wax == null) continue;
                int count = Random.Range(group.min, Mathf.Max(group.min, group.max) + 1);
                for (int i = 0; i < count; i++)
                {
                    if (this.fromEveryRoad)
                    {
                        WaxPath road = roads[next++ % roads.Length];
                        wax.SpawnChild(group.wax, road, road.GetPoint(0) + Random.insideUnitCircle * 0.3f, 1, 0f);
                    }
                    else
                    {
                        Vector2 at = (Vector2)wax.transform.position + Random.insideUnitCircle * this.spread;
                        wax.SpawnChild(group.wax, wax.Path, at, wax.NextWayPoint, wax.DistanceTraveled);
                    }
                }
            }
        }
    }
}
