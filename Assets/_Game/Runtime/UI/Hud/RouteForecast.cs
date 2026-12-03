using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn.UI
{
    // The night forecast on the map itself: a small badge where each route used tomorrow enters the map,
    // showing the wax that leads it (the boss if one comes that way, else the biggest crowd) and pointing the
    // way they walk, so the player can see where to build. Routes that enter at the same spot share one badge.
    // Shown at night only; display only, it reads LevelRun and the routes.
    public class RouteForecast : MonoBehaviour
    {
        [SerializeField] private LevelRun run;
        [SerializeField] private Camera mapCamera;
        [SerializeField] private WaxPath[] routes = new WaxPath[0];
        // Wax portraits come from their walk sheets.
        [SerializeField] private WaxArtLibrary library;
        // Map size in units; badges sit where a route has come this far inside the map's edge.
        [SerializeField] private Vector2 mapSize = new Vector2(20f, 12f);
        [SerializeField, Min(0f)] private float edgeInset = 0.7f;
        // Routes whose entry points are closer than this share one badge.
        [SerializeField, Min(0f)] private float mergeDistance = 0.6f;
        // Keeps badges clear of the screen edges and the HUD bands, in canvas pixels.
        [SerializeField] private float sideMargin = 60f;
        [SerializeField] private float topBand = 150f;
        [SerializeField] private float bottomBand = 200f;
        [SerializeField] private RouteMarker template;

        private struct Sign
        {
            public RouteMarker marker;
            public Vector2 entry;
            public Vector2 direction;
        }

        private readonly List<Sign> signs = new List<Sign>();
        private readonly List<RouteMarker> pool = new List<RouteMarker>();
        private RectTransform area;

        private void Awake()
        {
            this.area = (RectTransform)this.transform;
            if (this.template != null) this.template.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            this.run.PhaseChanged += OnPhaseChanged;
        }

        private void OnDisable()
        {
            this.run.PhaseChanged -= OnPhaseChanged;
        }

        private void Start()
        {
            Refresh();
        }

        private void OnPhaseChanged(LevelPhase phase)
        {
            Refresh();
        }

        private void Refresh()
        {
            this.signs.Clear();
            foreach (RouteMarker marker in this.pool) marker.gameObject.SetActive(false);
            if (this.run.Phase != LevelPhase.Night || this.routes.Length == 0 || this.template == null) return;

            LevelDefinition.Day[] days = this.run.Definition.Days;
            if (this.run.Day < 1 || this.run.Day > days.Length) return;
            List<(WaxDefinition wax, int count)>[] counts = LevelRun.RouteCounts(days[this.run.Day - 1], this.routes.Length);

            // Group the used routes by where they come in.
            var groups = new List<(Vector2 entry, Vector2 direction, List<int> routes)>();
            for (int r = 0; r < this.routes.Length; r++)
            {
                if (counts[r].Count == 0 || this.routes[r] == null || this.routes[r].Count == 0) continue;
                Entry(this.routes[r], out Vector2 entry, out Vector2 direction);
                int at = groups.FindIndex(g => Vector2.Distance(g.entry, entry) < this.mergeDistance);
                if (at < 0) groups.Add((entry, direction, new List<int> { r }));
                else groups[at].routes.Add(r);
            }

            for (int g = 0; g < groups.Count; g++)
            {
                WaxDefinition lead = Lead(groups[g].routes, counts);
                RouteMarker marker = Marker(g);
                marker.Show(Portrait(lead), lead != null && lead.IsBoss);
                marker.gameObject.SetActive(true);
                this.signs.Add(new Sign { marker = marker, entry = groups[g].entry, direction = groups[g].direction });
            }
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (this.signs.Count == 0 || this.mapCamera == null) return;
            Rect rect = this.area.rect;
            foreach (Sign sign in this.signs)
            {
                Vector2 at = ToArea(sign.entry);
                Vector2 ahead = ToArea(sign.entry + sign.direction);
                Vector2 walk = (ahead - at).sqrMagnitude > 0.0001f ? (ahead - at).normalized : Vector2.right;

                at.x = Mathf.Clamp(at.x, rect.xMin + this.sideMargin, rect.xMax - this.sideMargin);
                at.y = Mathf.Clamp(at.y, rect.yMin + this.bottomBand, rect.yMax - this.topBand);
                sign.marker.Badge.anchoredPosition = at;
                sign.marker.Point(walk);
                sign.marker.Animate(Time.unscaledTime, walk);
            }
        }

        private Vector2 ToArea(Vector2 world)
        {
            Vector2 screen = this.mapCamera.WorldToScreenPoint(world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(this.area, screen, null, out Vector2 local);
            return local;
        }

        private RouteMarker Marker(int index)
        {
            while (this.pool.Count <= index)
            {
                RouteMarker copy = Instantiate(this.template, this.transform);
                copy.name = "Badge " + this.pool.Count;
                this.pool.Add(copy);
            }
            return this.pool[index];
        }

        // The first point of the route that is inside the map by edgeInset, and the walking direction there.
        private void Entry(WaxPath path, out Vector2 entry, out Vector2 direction)
        {
            var inner = new Rect(this.edgeInset, this.edgeInset, this.mapSize.x - 2f * this.edgeInset, this.mapSize.y - 2f * this.edgeInset);
            entry = path.GetPoint(0);
            direction = path.Count > 1 ? (path.GetPoint(1) - entry).normalized : Vector2.right;
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector2 a = path.GetPoint(i);
                Vector2 b = path.GetPoint(i + 1);
                float length = Vector2.Distance(a, b);
                if (length < 0.0001f) continue;
                for (float t = 0f; t <= length; t += 0.1f)
                {
                    Vector2 point = Vector2.Lerp(a, b, t / length);
                    if (!inner.Contains(point)) continue;
                    entry = point;
                    direction = (b - a) / length;
                    return;
                }
            }
        }

        // The boss if one comes this way, else the wax with the most coming down these routes.
        private static WaxDefinition Lead(List<int> routeIndices, List<(WaxDefinition wax, int count)>[] counts)
        {
            WaxDefinition lead = null;
            int most = 0;
            foreach (int r in routeIndices)
            {
                foreach ((WaxDefinition wax, int count) item in counts[r])
                {
                    if (item.wax.IsBoss) return item.wax;
                    if (item.count > most)
                    {
                        most = item.count;
                        lead = item.wax;
                    }
                }
            }
            return lead;
        }

        private Sprite Portrait(WaxDefinition wax)
        {
            if (wax == null || this.library == null) return null;
            WaxArtLibrary.Entry entry = this.library.Find(wax);
            return entry != null && entry.walk.Length > 0 ? entry.walk[0] : null;
        }
    }
}
