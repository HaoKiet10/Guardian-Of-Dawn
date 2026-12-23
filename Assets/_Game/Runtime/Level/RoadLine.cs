using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // The centre line of a road, measured by the distance walked along it. A place on the road is that distance
    // and a lane: units to the left of the walking direction.
    public class RoadLine
    {
        // The direction is read across this much road, so a corner turns the lanes gradually.
        private const float Smoothing = 0.25f;

        private readonly Vector2[] points;
        private readonly float[] distances;

        public float Length => this.distances[this.distances.Length - 1];

        public RoadLine(IReadOnlyList<Vector2> path)
        {
            var kept = new List<Vector2>();
            foreach (Vector2 point in path)
            {
                if (kept.Count == 0 || (kept[kept.Count - 1] - point).sqrMagnitude > 1e-6f) kept.Add(point);
            }
            this.points = kept.ToArray();
            this.distances = new float[Mathf.Max(1, this.points.Length)];
            for (int i = 1; i < this.points.Length; i++)
            {
                this.distances[i] = this.distances[i - 1] + Vector2.Distance(this.points[i - 1], this.points[i]);
            }
        }

        public Vector2 PointAt(float distance)
        {
            if (distance <= 0f || this.points.Length < 2) return this.points[0];
            for (int i = 1; i < this.points.Length; i++)
            {
                if (distance > this.distances[i]) continue;
                float share = (distance - this.distances[i - 1]) / (this.distances[i] - this.distances[i - 1]);
                return Vector2.Lerp(this.points[i - 1], this.points[i], share);
            }
            return this.points[this.points.Length - 1];
        }

        public Vector2 DirectionAt(float distance)
        {
            Vector2 along = PointAt(Mathf.Min(this.Length, distance + Smoothing)) - PointAt(Mathf.Max(0f, distance - Smoothing));
            return along.sqrMagnitude > 1e-8f ? along.normalized : Vector2.right;
        }

        public Vector2 At(float distance, float lane)
        {
            Vector2 along = DirectionAt(distance);
            return PointAt(distance) + new Vector2(-along.y, along.x) * lane;
        }

        // The place on the line closest to `point`, and how far off it the point is.
        public float Project(Vector2 point, out float offRoad)
        {
            float best = 0f;
            offRoad = Vector2.Distance(point, this.points[0]);
            for (int i = 1; i < this.points.Length; i++)
            {
                Vector2 from = this.points[i - 1], leg = this.points[i] - from;
                float share = Mathf.Clamp01(Vector2.Dot(point - from, leg) / leg.sqrMagnitude);
                float distance = Vector2.Distance(point, from + leg * share);
                if (distance >= offRoad) continue;
                offRoad = distance;
                best = Mathf.Lerp(this.distances[i - 1], this.distances[i], share);
            }
            return best;
        }

        public float LaneOf(Vector2 point, float distance)
        {
            Vector2 along = DirectionAt(distance);
            return Vector2.Dot(point - PointAt(distance), new Vector2(-along.y, along.x));
        }

        // The stretch between two distances, in walking order (backwards when `to` is the smaller).
        public List<Vector2> Stretch(float from, float to)
        {
            var part = new List<Vector2> { PointAt(from) };
            if (from <= to)
            {
                for (int i = 0; i < this.points.Length; i++)
                {
                    if (this.distances[i] > from && this.distances[i] < to) part.Add(this.points[i]);
                }
            }
            else
            {
                for (int i = this.points.Length - 1; i >= 0; i--)
                {
                    if (this.distances[i] < from && this.distances[i] > to) part.Add(this.points[i]);
                }
            }
            part.Add(PointAt(to));
            return part;
        }
    }

    // Every road of a map (one line per wax route), and the way from one place on them to another.
    public class RoadNet
    {
        // Two roads this close are one road there: soldiers can change from one to the other.
        private const float JunctionReach = 0.35f;
        private const float JunctionStep = 0.1f;
        // Road kept behind the start and past the end of a journey, for the soldiers ahead of and behind the middle.
        private const float Tail = 0.7f;

        private readonly List<RoadLine> lines = new List<RoadLine>();
        // The roads, and the walkways soldiers use to get from one to another. Nobody is posted on a walkway.
        private readonly List<RoadLine> ways = new List<RoadLine>();

        public IReadOnlyList<RoadLine> Lines => this.lines;

        public RoadNet(IEnumerable<WaxPath> routes, IEnumerable<LevelDefinition.Footpath> walkways = null)
        {
            foreach (WaxPath route in routes)
            {
                if (route == null || route.Count < 2) continue;
                var points = new List<Vector2>();
                for (int i = 0; i < route.Count; i++) points.Add(route.GetPoint(i));
                var line = new RoadLine(points);
                if (line.Length > 0.01f) this.lines.Add(line);
            }
            this.ways.AddRange(this.lines);
            if (walkways == null) return;
            foreach (LevelDefinition.Footpath walkway in walkways)
            {
                if (walkway.points != null && walkway.points.Length > 1) this.ways.Add(new RoadLine(walkway.points));
            }
        }

        // The road closest to `point`, or null on a map without roads.
        public RoadLine Nearest(Vector2 point, out float distance, out float offRoad)
        {
            RoadLine best = null;
            distance = 0f;
            offRoad = float.PositiveInfinity;
            foreach (RoadLine line in this.lines)
            {
                float at = line.Project(point, out float off);
                if (off >= offRoad) continue;
                best = line;
                distance = at;
                offRoad = off;
            }
            return best;
        }

        // A line that leads from one place on the roads to the other, or null when no road joins them.
        public RoadLine Journey(Vector2 from, Vector2 to)
        {
            RoadLine best = null;
            float bestLength = float.PositiveInfinity;
            foreach (RoadLine start in this.ways)
            {
                float a = start.Project(from, out float offStart);
                if (offStart > JunctionReach) continue;
                float same = start.Project(to, out float offSame);
                if (offSame <= JunctionReach && Mathf.Abs(same - a) < bestLength)
                {
                    best = start;
                    bestLength = Mathf.Abs(same - a);
                }
                foreach (RoadLine end in this.lines)
                {
                    if (end == start) continue;
                    float b = end.Project(to, out float offEnd);
                    if (offEnd > JunctionReach) continue;
                    if (!Junction(start, a, end, b, bestLength, out float leave, out float join, out float length)) continue;
                    var way = start.Stretch(Before(start, a, leave), leave);
                    way.AddRange(end.Stretch(join, Before(end, b, join)));
                    best = new RoadLine(way);
                    bestLength = length;
                }
            }
            return best ?? LongJourney(from, to);
        }

        // The way when no two roads that touch lead there: over a third road, or a walkway, between them.
        private RoadLine LongJourney(Vector2 from, Vector2 to)
        {
            RoadLine best = null;
            float bestLength = float.PositiveInfinity;
            foreach (RoadLine start in this.ways)
            {
                float a = start.Project(from, out float offStart);
                if (offStart > JunctionReach) continue;
                foreach (RoadLine end in this.lines)
                {
                    float b = end.Project(to, out float offEnd);
                    if (end == start || offEnd > JunctionReach) continue;
                    foreach (RoadLine middle in this.ways)
                    {
                        if (middle == start || middle == end) continue;
                        // Where to leave the middle road depends on where it is joined, and the other way round: guess, then settle both.
                        const float any = float.PositiveInfinity;
                        if (!Junction(start, a, middle, middle.Length * 0.5f, any, out _, out float join, out _)) continue;
                        if (!Junction(middle, join, end, b, any, out float leave, out float last, out float rest)) continue;
                        Junction(start, a, middle, leave, any, out float first, out join, out float walk);
                        float length = walk + rest;
                        if (length >= bestLength) continue;
                        bestLength = length;
                        var way = start.Stretch(Before(start, a, first), first);
                        way.AddRange(middle.Stretch(join, leave));
                        way.AddRange(end.Stretch(last, Before(end, b, last)));
                        best = new RoadLine(way);
                    }
                }
            }
            return best;
        }

        // `place` moved a little further from `other`, within the line.
        private static float Before(RoadLine line, float place, float other) =>
            Mathf.Clamp(place + (place >= other ? Tail : -Tail), 0f, line.Length);

        private static bool Junction(RoadLine start, float a, RoadLine end, float b, float under,
                                     out float leave, out float join, out float length)
        {
            leave = join = 0f;
            length = under;
            bool found = false;
            for (float at = 0f; at <= start.Length; at += JunctionStep)
            {
                float other = end.Project(start.PointAt(at), out float gap);
                if (gap > JunctionReach) continue;
                float walk = Mathf.Abs(at - a) + gap + Mathf.Abs(other - b);
                if (walk >= length - 1e-3f) continue;
                length = walk;
                leave = at;
                join = other;
                found = true;
            }
            return found;
        }
    }
}
