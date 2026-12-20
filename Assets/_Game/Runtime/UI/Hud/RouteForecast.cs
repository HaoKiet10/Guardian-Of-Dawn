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
        // The same pictures drawn bigger elsewhere in the HUD (HudWaxIntro).
        public WaxArtLibrary Library => this.library;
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
            public WaxPath path;
            public Vector2 entry;
            public Vector2 direction;
        }

        private readonly List<Sign> signs = new List<Sign>();
        private readonly List<RouteMarker> pool = new List<RouteMarker>();
        private RectTransform area;

        private void Awake()
        {
            // In the Level HUD prefab the level, the routes and the map camera come from the scene.
            LevelHud hud = GetComponentInParent<LevelHud>(true);
            if (this.run == null && hud != null) this.run = hud.Run;
            if (this.run != null && (this.routes == null || this.routes.Length == 0)) this.routes = new List<WaxPath>(this.run.Routes).ToArray();
            if (this.mapCamera == null)
            {
                MapView view = FindAnyObjectByType<MapView>();
                if (view != null)
                {
                    this.mapCamera = view.MapCamera;
                    this.mapSize = view.MapSize;
                }
            }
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
            var paths = new List<WaxPath>();
            for (int r = 0; r < this.routes.Length; r++)
            {
                if (counts[r].Count == 0 || this.routes[r] == null || this.routes[r].Count == 0) continue;
                Entry(this.routes[r], out Vector2 entry, out Vector2 direction);
                int at = groups.FindIndex(g => Vector2.Distance(g.entry, entry) < this.mergeDistance);
                if (at < 0)
                {
                    groups.Add((entry, direction, new List<int> { r }));
                    paths.Add(this.routes[r]);
                }
                else groups[at].routes.Add(r);
            }

            for (int g = 0; g < groups.Count; g++)
            {
                WaxDefinition lead = Lead(groups[g].routes, counts);
                RouteMarker marker = Marker(g);
                marker.Show(Portrait(lead), lead != null && lead.IsBoss);
                marker.gameObject.SetActive(true);
                this.signs.Add(new Sign { marker = marker, path = paths[g], entry = groups[g].entry, direction = groups[g].direction });
            }
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (this.signs.Count == 0 || this.mapCamera == null) return;
            Rect rect = this.area.rect;
            var clear = Rect.MinMaxRect(rect.xMin + this.sideMargin, rect.yMin + this.bottomBand,
                                        rect.xMax - this.sideMargin, rect.yMax - this.topBand);
            foreach (Sign sign in this.signs)
            {
                // Slide along the route until the badge is clear of the HUD, so it stays on the road.
                Vector2 entry = sign.entry, direction = sign.direction;
                Clear(sign.path, clear, ref entry, ref direction);
                Vector2 at = ToArea(entry);
                Vector2 ahead = ToArea(entry + direction);
                Vector2 walk = (ahead - at).sqrMagnitude > 0.0001f ? (ahead - at).normalized : Vector2.right;

                at.x = Mathf.Clamp(at.x, clear.xMin, clear.xMax);
                at.y = Mathf.Clamp(at.y, clear.yMin, clear.yMax);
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

        // The first point of the route, from its entry on, that shows inside the clear canvas area.
        // Leaves entry and direction as they are if the route never gets there.
        private void Clear(WaxPath path, Rect clear, ref Vector2 entry, ref Vector2 direction)
        {
            if (path == null || clear.Contains(ToArea(entry))) return;
            bool started = false;
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector2 a = path.GetPoint(i);
                Vector2 b = path.GetPoint(i + 1);
                float length = Vector2.Distance(a, b);
                if (length < 0.0001f) continue;
                for (float t = 0f; t <= length; t += 0.1f)
                {
                    Vector2 point = Vector2.Lerp(a, b, t / length);
                    started |= Vector2.Distance(point, entry) < 0.1f;
                    if (!started || !clear.Contains(ToArea(point))) continue;
                    entry = point;
                    direction = (b - a) / length;
                    return;
                }
            }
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
