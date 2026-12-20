using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Draws the drone flight. Display only; DroneStrike does the damage. For each drone:
    //   flying   the 16-heading flight sheet at cruise height with its shadow on the ground, dropping to the
    //            wax's head as it closes in;
    //   latched  the grip sheet on the wax's hood (claws closed, current running down, red tail light); two
    //            drones on one wax sit side by side; a blue −4% each jolt;
    //   blast    the blue blast sheet, a flash, two shock rings and sparks, all round and soft.
    // Each held wax gets one badge over its head (bolt, slow chevrons) with a blue ring that empties as the
    // longest hold on it runs out.
    //
    // Art (rendered from the design canvas's Drone boards), loaded from Resources/DroneStrike:
    //   drone_fly    4 frames x 16 rows, 192 px cells; row = heading (0 = E, counting anticlockwise)
    //   drone_grip   6 frames, 192 px cells, pivot on the claw tips (111.6 px down)
    //   drone_blast  8 frames, 420 x 320 cells, ground point at (210, 210)
    //   drone_badge  6 frames, 112 x 80 cells, disc centre at (46, 40); the time ring is drawn here
    [RequireComponent(typeof(DroneStrike))]
    public class DroneStrikeVisual : MonoBehaviour
    {
        private const string ArtFolder = "DroneStrike/";
        private const int MaxBadges = 8;

        public static readonly Color BlueDeep = new Color32(0x1d, 0x4f, 0xd8, 0xff);
        public static readonly Color BlueMid = new Color32(0x3d, 0x8b, 0xff, 0xff);
        public static readonly Color BlueLight = new Color32(0x8f, 0xd0, 0xff, 0xff);
        public static readonly Color BlueCore = new Color32(0xea, 0xf6, 0xff, 0xff);

        [SerializeField, Min(10f)] private float dronePpu = 230f;
        [SerializeField, Min(10f)] private float blastPpu = 200f;
        [SerializeField, Min(10f)] private float badgePpu = 175f;
        [SerializeField, Min(0f)] private float cruiseHeight = 0.95f;
        [SerializeField, Min(1f)] private float flyFps = 24f;
        [SerializeField, Min(1f)] private float gripFps = 10f;
        [SerializeField, Min(1f)] private float blastFps = 16f;
        // Where the claws close, as a share of the wax's head height (the hood is a little under the bar).
        [SerializeField, Range(0.5f, 1.2f)] private float gripHeight = 0.86f;
        // How far apart two drones holding one wax sit.
        [SerializeField, Min(0f)] private float shareSpacing = 0.26f;
        [SerializeField, Min(0f)] private float badgeAbove = 0.42f;

        // One drone on screen.
        private class View
        {
            public SpriteRenderer body;
            public SpriteRenderer shadow;
            public int heading = 12;
            public float latchedAt;
        }

        // One badge over a held wax.
        private class Badge
        {
            public SpriteRenderer disc;
            public LineRenderer track;
            public LineRenderer ring;
        }

        private DroneStrike drone;
        private Sprite[][] flyFrames;
        private Sprite[] gripFrames;
        private Sprite[] blastFrames;
        private Sprite[] badgeFrames;
        private readonly List<View> views = new List<View>();
        private readonly Badge[] badges = new Badge[MaxBadges];
        // Per held wax this frame: the drones on it (in index order) and the most time left among them.
        private readonly Dictionary<Wax, List<DroneStrike.Unit>> holders = new Dictionary<Wax, List<DroneStrike.Unit>>();

        private void Awake()
        {
            this.drone = GetComponent<DroneStrike>();
            LoadArt();
            for (int i = 0; i < MaxBadges; i++)
            {
                this.badges[i] = new Badge
                {
                    disc = NewRenderer("Badge", SortOrder.HealthBar + 5),
                    track = Arc("RingTrack", SortOrder.HealthBar + 6),
                    ring = Arc("Ring", SortOrder.HealthBar + 7),
                };
                ShowBadge(this.badges[i], false);
            }
        }

        private void OnEnable()
        {
            this.drone.Latched += OnLatched;
            this.drone.Zapped += OnZapped;
            this.drone.Exploded += OnExploded;
        }

        private void OnDisable()
        {
            this.drone.Latched -= OnLatched;
            this.drone.Zapped -= OnZapped;
            this.drone.Exploded -= OnExploded;
        }

        private SpriteRenderer NewRenderer(string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(this.transform, false);
            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = order;
            return renderer;
        }

        private LineRenderer Arc(string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(this.transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = FxShapes.LineMaterial;
            line.useWorldSpace = true;
            line.numCapVertices = 2;
            line.sortingOrder = order;
            return line;
        }

        private View ViewFor(int index)
        {
            while (this.views.Count <= index)
            {
                var view = new View
                {
                    body = NewRenderer("Drone", SortOrder.Weather + 5),
                    shadow = NewRenderer("DroneShadow", SortOrder.GroundMarker + 5),
                };
                view.shadow.sprite = FxShapes.SoftDot;
                this.views.Add(view);
            }
            return this.views[index];
        }

        private void LoadArt()
        {
            Texture2D fly = Resources.Load<Texture2D>(ArtFolder + "drone_fly");
            this.flyFrames = new Sprite[16][];
            if (fly != null)
            {
                float w = fly.width / 4f, h = fly.height / 16f;
                for (int r = 0; r < 16; r++)
                {
                    this.flyFrames[r] = new Sprite[4];
                    for (int f = 0; f < 4; f++)
                        this.flyFrames[r][f] = Sprite.Create(fly, new Rect(f * w, fly.height - (r + 1) * h, w, h), new Vector2(0.5f, 0.5f), this.dronePpu * w / 192f);
                }
            }
            this.gripFrames = Strip("drone_grip", 6, new Vector2(0.5f, (192f - 111.6f) / 192f), this.dronePpu, 192f);
            this.blastFrames = Strip("drone_blast", 8, new Vector2(0.5f, 110f / 320f), this.blastPpu, 420f);
            this.badgeFrames = Strip("drone_badge", 6, new Vector2(46f / 112f, 0.5f), this.badgePpu, 112f);
        }

        // A one-row sheet; `specCell` is the cell width the ppu was chosen for, so a repainted sheet at another
        // size still comes out the same size on the map.
        private static Sprite[] Strip(string name, int count, Vector2 pivot, float ppu, float specCell)
        {
            Texture2D sheet = Resources.Load<Texture2D>(ArtFolder + name);
            if (sheet == null) return new Sprite[0];
            float w = sheet.width / (float)count;
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++) frames[i] = Sprite.Create(sheet, new Rect(i * w, 0f, w, sheet.height), pivot, ppu * w / specCell);
            return frames;
        }

        // The 16-way compass index of a direction on the map (0 = E, anticlockwise), undoing the foreshortening.
        private static int HeadingIndex(Vector2 direction)
        {
            float angle = Mathf.Atan2(direction.y / Mathf.Max(0.1f, AbilityFx.GroundSquash), direction.x) * Mathf.Rad2Deg;
            return ((Mathf.RoundToInt(angle / 22.5f) % 16) + 16) % 16;
        }

        private void LateUpdate()
        {
            // Who holds which wax, so drones sharing one sit side by side and the wax gets a single badge.
            this.holders.Clear();
            IReadOnlyList<DroneStrike.Unit> drones = this.drone.Drones;
            foreach (DroneStrike.Unit d in drones)
            {
                if (d.state != DroneStrike.Phase.Latched || d.target == null) continue;
                if (!this.holders.TryGetValue(d.target, out List<DroneStrike.Unit> list)) this.holders[d.target] = list = new List<DroneStrike.Unit>();
                list.Add(d);
            }

            for (int i = 0; i < this.views.Count || i < drones.Count; i++)
            {
                View view = ViewFor(i);
                DroneStrike.Unit d = i < drones.Count ? drones[i] : null;
                if (d == null || d.state == DroneStrike.Phase.Idle || d.target == null)
                {
                    view.body.enabled = false;
                    view.shadow.enabled = false;
                    continue;
                }
                DrawDrone(view, d);
            }

            int b = 0;
            foreach (KeyValuePair<Wax, List<DroneStrike.Unit>> pair in this.holders)
            {
                if (pair.Value.Count == 0 || pair.Key == null || b >= MaxBadges) continue;
                float left = 0f;
                foreach (DroneStrike.Unit d in pair.Value) left = Mathf.Max(left, this.drone.LatchShareLeft(d));
                DrawBadge(this.badges[b++], pair.Key, left);
            }
            for (; b < MaxBadges; b++) ShowBadge(this.badges[b], false);
        }

        private void DrawDrone(View view, DroneStrike.Unit d)
        {
            Vector2 ground = d.position;
            float head = AbilityFx.HeadHeight(d.target);
            view.body.enabled = true;
            view.shadow.enabled = true;

            if (d.state == DroneStrike.Phase.Flying)
            {
                if (d.velocity.sqrMagnitude > 0.01f) view.heading = HeadingIndex(d.velocity);
                float distance = Vector2.Distance(ground, d.target.transform.position);
                // Each drone of the flight cruises at a slightly different height so they don't stack.
                float cruise = this.cruiseHeight + 0.12f * (d.index % 3);
                float height = Mathf.Lerp(head * this.gripHeight + 0.18f, cruise, Mathf.Clamp01(distance / 1.4f));
                Sprite[] frames = this.flyFrames[view.heading];
                if (frames != null) view.body.sprite = frames[(Mathf.FloorToInt(Time.time * this.flyFps) + d.index) % frames.Length];
                view.body.transform.position = ground + new Vector2(0f, height);
                view.body.sortingOrder = SortOrder.Weather + 5 + d.index;
                SetShadow(view.shadow, ground, height);
                return;
            }

            // Latched on the hood, side by side with any other drone on the same wax.
            float offset = 0f;
            if (this.holders.TryGetValue(d.target, out List<DroneStrike.Unit> mates) && mates.Count > 1)
            {
                int slot = mates.IndexOf(d);
                offset = (slot - (mates.Count - 1) * 0.5f) * this.shareSpacing;
            }
            int frame = Mathf.FloorToInt((Time.time - view.latchedAt) * this.gripFps) + d.index * 2;
            if (this.gripFrames.Length > 0) view.body.sprite = this.gripFrames[frame % this.gripFrames.Length];
            view.body.transform.position = ground + new Vector2(offset, head * this.gripHeight - Mathf.Abs(offset) * 0.15f);
            view.body.sortingOrder = SortOrder.ForY(ground.y) + 20 + d.index;
            SetShadow(view.shadow, ground + new Vector2(offset, 0f), head * this.gripHeight);
        }

        private void DrawBadge(Badge badge, Wax wax, float left)
        {
            Vector2 at = (Vector2)wax.transform.position + new Vector2(0f, AbilityFx.HeadHeight(wax) + this.badgeAbove);
            badge.disc.enabled = this.badgeFrames.Length > 0;
            if (badge.disc.enabled) badge.disc.sprite = this.badgeFrames[Mathf.FloorToInt(Time.time * 6f) % this.badgeFrames.Length];
            badge.disc.transform.position = at;
            float ringRadius = 16.3f / this.badgePpu, ringWidth = 4.6f / this.badgePpu;
            DrawArc(badge.track, at, ringRadius, 1f, new Color(BlueMid.r, BlueMid.g, BlueMid.b, 0.25f), ringWidth);
            DrawArc(badge.ring, at, ringRadius, left, BlueMid, ringWidth);
        }

        private static void ShowBadge(Badge badge, bool on)
        {
            badge.disc.enabled = on;
            badge.track.enabled = on;
            badge.ring.enabled = on;
        }

        private static void SetShadow(SpriteRenderer shadow, Vector2 ground, float height)
        {
            shadow.transform.position = ground;
            float s = Mathf.Lerp(0.5f, 0.28f, Mathf.Clamp01(height / 1.2f));
            shadow.transform.localScale = new Vector3(s, s * AbilityFx.GroundSquash, 1f);
            shadow.color = new Color(0.17f, 0.13f, 0.25f, 0.3f);
        }

        // An arc from the top of the badge, clockwise, `share` of the way round.
        private static void DrawArc(LineRenderer line, Vector2 center, float radius, float share, Color color, float width)
        {
            line.enabled = share > 0.01f;
            if (!line.enabled) return;
            int n = Mathf.Max(2, Mathf.CeilToInt(40 * share) + 1);
            line.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI / 2f - share * Mathf.PI * 2f * i / (n - 1);
                line.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * radius, center.y + Mathf.Sin(a) * radius, 0f));
            }
            AbilityFx.SetColor(line, color, width);
        }

        private void OnLatched(DroneStrike _, DroneStrike.Unit d)
        {
            ViewFor(d.index).latchedAt = Time.time;
            Wax wax = d.target;
            if (wax == null) return;
            Vector2 at = (Vector2)wax.transform.position + new Vector2(0f, AbilityFx.HeadHeight(wax) * this.gripHeight);
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = at, lifetime = 0.25f, startScale = 0.3f, endScale = 0.9f,
                color = new Color(BlueLight.r, BlueLight.g, BlueLight.b, 0.8f), fadeOutFrom = 0.1f, order = SortOrder.Tracer + 4,
            });
        }

        private void OnZapped(DroneStrike _, DroneStrike.Unit d, Wax wax, float damage, float percent)
        {
            if (wax == null) return;
            float head = AbilityFx.HeadHeight(wax);
            Vector2 feet = wax.transform.position;
            // Two drones on one wax: their numbers pop on either side.
            float side = d.index % 2 == 0 ? 0.32f : -0.32f;
            AbilityFx.Float("−" + Mathf.RoundToInt(percent) + "%", feet + new Vector2(side, head * 0.7f), BlueLight, 2.6f);
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = feet + new Vector2(0f, head * 0.5f), lifetime = 0.18f,
                startScale = 0.5f, endScale = 0.8f, stretch = new Vector2(0.8f, 1.2f), color = new Color(BlueMid.r, BlueMid.g, BlueMid.b, 0.45f),
                fadeOutFrom = 0.05f, order = SortOrder.Tracer + 3,
            });
            for (int i = 0; i < 6; i++)
            {
                Vector2 way = Random.insideUnitCircle.normalized * Random.Range(1.2f, 2.4f);
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = feet + new Vector2(0f, head * this.gripHeight),
                    velocity = new Vector2(way.x, Mathf.Abs(way.y) * 0.5f + 0.6f), gravity = new Vector2(0f, -6f),
                    lifetime = Random.Range(0.2f, 0.35f), startScale = 0.07f, endScale = 0.03f, stretch = new Vector2(2.6f, 0.7f),
                    alignToVelocity = true, color = i % 2 == 0 ? BlueCore : BlueLight, fadeOutFrom = 0.3f, order = SortOrder.Tracer + 6,
                });
            }
        }

        private void OnExploded(DroneStrike _, DroneStrike.Unit d, Vector2 point)
        {
            float k = this.drone.BlastRadius / 0.7f;
            float squash = AbilityFx.GroundSquash;
            OneShotSprite.Play(this.blastFrames, this.blastFps, point, false, SortOrder.Tracer + d.index, k);
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = point + new Vector2(0f, 0.25f * k), lifetime = 0.2f,
                startScale = 1.4f * k, endScale = 2.4f * k, color = new Color(BlueLight.r, BlueLight.g, BlueLight.b, 0.7f),
                fadeOutFrom = 0.01f, order = SortOrder.Tracer + 5,
            });
            FxRing.Spawn(new FxRing.Spec
            {
                center = point, startRadius = 0.1f, endRadius = 1.1f * k, duration = 0.45f, squash = squash,
                width = 0.08f * k, color = BlueLight, order = SortOrder.Tracer - 1,
            });
            FxRing.Spawn(new FxRing.Spec
            {
                center = point, startRadius = 0.2f, endRadius = 1.6f * k, duration = 0.7f, delay = 0.05f, squash = squash,
                width = 0.05f * k, color = new Color(BlueCore.r, BlueCore.g, BlueCore.b, 0.5f), order = SortOrder.Tracer - 2,
            });
            for (int i = 0; i < 14; i++)
            {
                Vector2 way = Random.insideUnitCircle.normalized * Random.Range(1.8f, 3.6f) * k;
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = point + new Vector2(0f, 0.25f * k),
                    velocity = new Vector2(way.x, way.y * squash + 1.2f * k), gravity = new Vector2(0f, -6f * k), drag = 1.2f,
                    lifetime = Random.Range(0.35f, 0.6f), startScale = 0.09f, endScale = 0.04f,
                    color = i % 3 == 0 ? BlueCore : BlueLight, fadeOutFrom = 0.35f, order = SortOrder.Tracer + 6,
                });
            }
        }
    }
}
