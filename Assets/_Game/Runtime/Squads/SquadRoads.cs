using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // The roads a squad walks along when it crosses the map (Công binh going out to a tower): the wax routes and
    // the level's extra footpaths, joined where they meet. Leaving the road costs more than staying on it, so a
    // squad takes the bridge instead of walking over the gorge, and leaves the road only for the last steps.
    public class SquadRoads
    {
        private const float NodeSpacing = 0.4f;
        private const float JoinDistance = 0.5f;
        // How much longer a step off the road counts than one along it.
        private const float OffRoadCost = 3f;

        private readonly List<Vector2> nodes = new List<Vector2>();
        private readonly List<List<int>> links = new List<List<int>>();

        public SquadRoads(IEnumerable<IReadOnlyList<Vector2>> roads)
        {
            var roadOf = new List<int>();
            int road = 0;
            foreach (IReadOnlyList<Vector2> points in roads)
            {
                AddRoad(points);
                while (roadOf.Count < this.nodes.Count) roadOf.Add(road);
                road++;
            }
            for (int i = 0; i < this.nodes.Count; i++)
            {
                for (int j = i + 1; j < this.nodes.Count; j++)
                {
                    if (roadOf[i] != roadOf[j] && Vector2.Distance(this.nodes[i], this.nodes[j]) <= JoinDistance) Link(i, j);
                }
            }
        }

        private void AddRoad(IReadOnlyList<Vector2> points)
        {
            for (int p = 0; p < points.Count; p++)
            {
                if (p == 0)
                {
                    AddNode(points[0], false);
                    continue;
                }
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(points[p - 1], points[p]) / NodeSpacing));
                for (int s = 1; s <= steps; s++) AddNode(Vector2.Lerp(points[p - 1], points[p], (float)s / steps), true);
            }
        }

        private void AddNode(Vector2 point, bool afterPrevious)
        {
            this.nodes.Add(point);
            this.links.Add(new List<int>());
            if (afterPrevious) Link(this.nodes.Count - 2, this.nodes.Count - 1);
        }

        private void Link(int a, int b)
        {
            this.links[a].Add(b);
            this.links[b].Add(a);
        }

        // The points to walk through from `from` to `to`, ending on `to`.
        public List<Vector2> Find(Vector2 from, Vector2 to)
        {
            int count = this.nodes.Count;
            var cost = new float[count];
            var previous = new int[count];
            var done = new bool[count];
            for (int i = 0; i < count; i++)
            {
                cost[i] = Vector2.Distance(from, this.nodes[i]) * OffRoadCost;
                previous[i] = -1;
            }

            float best = Vector2.Distance(from, to) * OffRoadCost;
            int last = -1;
            for (int step = 0; step < count; step++)
            {
                int at = -1;
                for (int i = 0; i < count; i++)
                {
                    if (!done[i] && (at < 0 || cost[i] < cost[at])) at = i;
                }
                if (cost[at] >= best) break;
                done[at] = true;
                float total = cost[at] + Vector2.Distance(this.nodes[at], to) * OffRoadCost;
                if (total < best)
                {
                    best = total;
                    last = at;
                }
                foreach (int next in this.links[at])
                {
                    float through = cost[at] + Vector2.Distance(this.nodes[at], this.nodes[next]);
                    if (done[next] || through >= cost[next]) continue;
                    cost[next] = through;
                    previous[next] = at;
                }
            }

            var way = new List<Vector2>();
            for (int i = last; i >= 0; i = previous[i]) way.Add(this.nodes[i]);
            way.Reverse();
            way.Add(to);
            return way;
        }
    }
}
