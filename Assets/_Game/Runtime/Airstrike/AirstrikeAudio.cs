using GuardianOfDawn.Audio;
using UnityEngine;

namespace GuardianOfDawn
{
    // The airstrike's sounds: the bomber droning in, over and away when it is called, a falling whistle for
    // each bomb and a blast where each one lands. The clips are made by Tools/Audio/compose_ability_sounds.py
    // and loaded from Resources/AirstrikeAudio, so nothing has to be wired in by hand; a missing clip just
    // stays silent. Whistles and blasts alternate between two takes so the four bombs of a strip, landing a
    // tenth of a second apart, all get a voice. Blast volume sits with the mortar's impact, not above it.
    [RequireComponent(typeof(Airstrike))]
    public class AirstrikeAudio : MonoBehaviour
    {
        private const string Folder = "AirstrikeAudio/";

        [SerializeField, Range(0f, 1f)] private float flybyVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float whistleVolume = 0.3f;
        [SerializeField, Range(0f, 1f)] private float blastVolume = 0.4f;

        private Airstrike strike;
        private AudioClip flyby;
        private AudioClip[] whistles;
        private AudioClip[] blasts;
        private int dropped;
        private int landed;

        private void Awake()
        {
            this.strike = GetComponent<Airstrike>();
            this.flyby = Resources.Load<AudioClip>(Folder + "airstrike_flyby");
            this.whistles = new[] { Resources.Load<AudioClip>(Folder + "airstrike_whistle_a"), Resources.Load<AudioClip>(Folder + "airstrike_whistle_b") };
            this.blasts = new[] { Resources.Load<AudioClip>(Folder + "airstrike_blast_a"), Resources.Load<AudioClip>(Folder + "airstrike_blast_b") };
        }

        private void OnEnable()
        {
            this.strike.Launched += OnLaunched;
            this.strike.BombDropped += OnBombDropped;
            this.strike.BombLanded += OnBombLanded;
        }

        private void OnDisable()
        {
            this.strike.Launched -= OnLaunched;
            this.strike.BombDropped -= OnBombDropped;
            this.strike.BombLanded -= OnBombLanded;
        }

        private void OnLaunched(Airstrike _, Vector2 target, Vector2 direction)
        {
            this.dropped = 0;
            this.landed = 0;
            Sfx.PlayAt(this.flyby, target, this.flybyVolume);
        }

        private void OnBombDropped(Airstrike _, Vector2 point) => Sfx.PlayAt(this.whistles[this.dropped++ % 2], point, this.whistleVolume);

        private void OnBombLanded(Airstrike _, Vector2 point) => Sfx.PlayAt(this.blasts[this.landed++ % 2], point, this.blastVolume);
    }
}
