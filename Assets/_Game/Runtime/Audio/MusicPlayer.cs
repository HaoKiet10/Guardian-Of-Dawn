using System.Collections;
using UnityEngine;

namespace GuardianOfDawn.Audio
{
    // Plays one looping music track for the scene it lives in: fades in when the scene starts and
    // fades out on request, so a scene change never cuts the music mid-note. Runs on unscaled time,
    // so pausing the game does not freeze a fade. The master volume (AudioListener.volume, set from
    // the settings screen) scales it like every other sound.
    [RequireComponent(typeof(AudioSource))]
    public class MusicPlayer : MonoBehaviour
    {
        [SerializeField] private AudioClip track;
        [SerializeField, Range(0f, 1f)] private float volume = 0.6f;
        [SerializeField, Min(0f)] private float fadeInSeconds = 2.5f;

        private AudioSource source;
        private Coroutine fading;

        public AudioClip Track => this.track;
        public bool IsPlaying => this.source != null && this.source.isPlaying;

        private void Awake()
        {
            this.source = this.GetComponent<AudioSource>();
            this.source.clip = this.track;
            this.source.loop = true;
            this.source.playOnAwake = false;
            this.source.spatialBlend = 0f;
            this.source.volume = 0f;
        }

        private void Start()
        {
            if (this.track == null) return;
            this.source.Play();
            this.FadeTo(this.volume, this.fadeInSeconds);
        }

        // Fades the music out over the given time and stops it.
        public void FadeOut(float seconds)
        {
            this.FadeTo(0f, seconds);
        }

        private void FadeTo(float target, float seconds)
        {
            if (this.fading != null) this.StopCoroutine(this.fading);
            this.fading = this.StartCoroutine(this.Fade(target, seconds));
        }

        private IEnumerator Fade(float target, float seconds)
        {
            float from = this.source.volume;
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / seconds);
                // Ease in-out, so the start and the end of the fade are both soft.
                this.source.volume = Mathf.Lerp(from, target, t * t * (3f - 2f * t));
                yield return null;
            }
            this.source.volume = target;
            if (target <= 0f) this.source.Stop();
            this.fading = null;
        }
    }
}
