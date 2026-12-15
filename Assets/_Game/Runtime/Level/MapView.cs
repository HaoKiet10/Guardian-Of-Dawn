using UnityEngine;

namespace GuardianOfDawn
{
    // The parts of a map scene that follow the level's state: the camera framing, the wall layer for the
    // current wall level, the night tint, and the markers on empty foundations.
    public class MapView : MonoBehaviour
    {
        [SerializeField] private LevelRun run;
        [SerializeField] private Camera mapCamera;
        // Map size in units; the camera keeps all of it on screen at any aspect ratio.
        [SerializeField] private Vector2 mapSize = new Vector2(20f, 12f);
        [SerializeField, Min(0f)] private float margin = 0.35f;
        // One renderer per wall level, lowest first. Only the current one is shown.
        [SerializeField] private SpriteRenderer[] wallLayers = new SpriteRenderer[0];
        [SerializeField] private SpriteRenderer nightTint;
        [SerializeField, Range(0f, 1f)] private float nightAlpha = 0.5f;
        [SerializeField, Min(0.01f)] private float tintSeconds = 1.2f;

        private float tint = 1f;

        public Camera MapCamera => this.mapCamera;
        public Vector2 MapSize => this.mapSize;

        private void OnEnable()
        {
            this.run.WallLevelChanged += ShowWall;
        }

        private void OnDisable()
        {
            this.run.WallLevelChanged -= ShowWall;
        }

        private void Start()
        {
            ShowWall(this.run.WallLevel);
            ApplyTint();
        }

        private void Update()
        {
            float halfHeight = this.mapSize.y * 0.5f + this.margin;
            float halfWidth = this.mapSize.x * 0.5f + this.margin;
            this.mapCamera.orthographicSize = Mathf.Max(halfHeight, halfWidth / this.mapCamera.aspect);

            float target = this.run.Phase == LevelPhase.Night ? 1f : 0f;
            if (!Mathf.Approximately(this.tint, target))
            {
                this.tint = Mathf.MoveTowards(this.tint, target, Time.unscaledDeltaTime / this.tintSeconds);
                ApplyTint();
            }

            bool showMarkers = this.run.CanBuild;
            foreach (BuildPlot plot in this.run.Plots)
            {
                plot.ShowMarker(showMarkers);
            }
        }

        private void ShowWall(int level)
        {
            for (int i = 0; i < this.wallLayers.Length; i++)
            {
                this.wallLayers[i].enabled = i == Mathf.Min(level, this.wallLayers.Length - 1);
            }
        }

        private void ApplyTint()
        {
            Color c = this.nightTint.color;
            c.a = this.nightAlpha * this.tint;
            this.nightTint.color = c;
        }
    }
}
