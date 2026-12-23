using UnityEngine;

namespace GuardianOfDawn.Audio
{
    // The music of a level (GDD 10.2): the map's track from its LevelDefinition, calm at night, with drums by
    // day and heavier drums while the wall is nearly down; the boss track while a boss is alive; half volume
    // during a storm's warning; and silence once the map is won or lost so the victory and defeat sounds are
    // heard. LevelHud adds it.
    [RequireComponent(typeof(MusicPlayer))]
    public class LevelMusic : MonoBehaviour
    {
        private const int DayLayer = 0;
        private const int LowWallLayer = 1;

        [SerializeField, Min(0f)] private float fadeInSeconds = 2f;
        // Into and out of the boss track.
        [SerializeField, Min(0f)] private float bossFadeSeconds = 0.8f;
        [SerializeField, Min(0f)] private float stopSeconds = 0.6f;

        [Header("Drums")]
        [SerializeField, Min(0f)] private float dayFadeSeconds = 2f;
        [SerializeField, Min(0f)] private float lowWallFadeSeconds = 1f;
        // On below the first share of the wall's health; off again above the second, so repairs near the
        // limit do not make the drums come and go.
        [SerializeField, Range(0f, 1f)] private float lowWallShare = 0.25f;
        [SerializeField, Range(0f, 1f)] private float safeWallShare = 0.3f;

        [Header("Storm warning")]
        [SerializeField, Range(0f, 1f)] private float stormShare = 0.5f;
        [SerializeField, Min(0f)] private float stormFadeSeconds = 0.5f;

        private LevelRun run;
        private MusicPlayer player;
        private bool wallLow;
        private bool stopped;

        public MusicPlayer Player => this.player;

        private void Awake()
        {
            this.player = GetComponent<MusicPlayer>();
            this.run = FindAnyObjectByType<LevelRun>();
        }

        private void Start()
        {
            if (this.run != null) PlayMap(0f, this.fadeInSeconds);
        }

        private void Update()
        {
            if (this.run == null || this.stopped) return;
            if (this.run.IsOver)
            {
                Stop();
                return;
            }

            LevelDefinition level = this.run.Definition;
            bool boss = level.BossMusic != null && WaxRegistry.Boss != null;
            if (boss && this.player.Track != level.BossMusic) this.player.Play(level.BossMusic, this.bossFadeSeconds, this.bossFadeSeconds);
            else if (!boss && this.player.Track != level.Music) PlayMap(this.bossFadeSeconds, this.bossFadeSeconds);

            bool day = this.run.Phase == LevelPhase.Day;
            float share = this.run.Wall.Hp / this.run.Wall.MaxHp;
            this.wallLow = share < (this.wallLow ? this.safeWallShare : this.lowWallShare);
            this.player.SetLayer(DayLayer, day, this.dayFadeSeconds);
            this.player.SetLayer(LowWallLayer, day && this.wallLow, this.lowWallFadeSeconds);

            bool storm = this.run.Storm != null && this.run.Storm.IsMarking;
            this.player.Duck(storm ? this.stormShare : 1f, this.stormFadeSeconds);
        }

        public void Stop()
        {
            if (this.stopped) return;
            this.stopped = true;
            this.player.FadeOut(this.stopSeconds);
        }

        private void PlayMap(float fadeOutSeconds, float fadeInSeconds)
        {
            LevelDefinition level = this.run.Definition;
            this.player.Play(level.Music, fadeOutSeconds, fadeInSeconds, level.DayDrums, level.LowWallDrums);
        }
    }
}
