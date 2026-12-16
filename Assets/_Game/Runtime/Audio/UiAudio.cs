using UnityEngine;

namespace GuardianOfDawn.Audio
{
    // The UI sounds a screen can ask for. Screens name a cue; UiAudio owns the clips and plays them.
    public enum UiCue
    {
        Click,
        SelectLevel,
        // The end of a map: played with the end screen.
        Victory,
        Defeat,
    }

    // The one place UI sounds are played from (rules: UI sounds go through the audio system, not
    // straight from UI code). Anything calls UiAudio.Play(cue). A scene can hold one with its own clips
    // (the main menu does); a scene without one gets one made on first use from the AudioLibrary.
    // Cues that start a scene change are played on a detached source that survives the load,
    // so the sound is not cut off when the next scene starts.
    [RequireComponent(typeof(AudioSource))]
    public class UiAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip click;
        [SerializeField] private AudioClip selectLevel;
        [SerializeField] private AudioClip victory;
        [SerializeField] private AudioClip defeat;
        [SerializeField, Range(0f, 1f)] private float volume = 0.8f;

        private static UiAudio active;
        private AudioSource source;

        private void Awake()
        {
            this.source = this.GetComponent<AudioSource>();
            this.source.playOnAwake = false;
            this.source.spatialBlend = 0f;
            active = this;
        }

        private void OnDestroy()
        {
            if (active == this) active = null;
        }

        public static void Play(UiCue cue)
        {
            if (!Application.isPlaying) return;
            if (active == null) CreateFromLibrary();
            if (active != null) active.PlayCue(cue);
        }

        private static void CreateFromLibrary()
        {
            AudioLibrary library = AudioLibrary.Instance;
            if (library == null) return;
            var go = new GameObject("UiAudio");
            go.SetActive(false);
            go.AddComponent<AudioSource>();
            UiAudio audio = go.AddComponent<UiAudio>();
            audio.click = library.Click;
            audio.selectLevel = library.SelectLevel;
            audio.victory = library.Victory;
            audio.defeat = library.Defeat;
            audio.volume = library.UiVolume;
            go.SetActive(true);
        }

        private void PlayCue(UiCue cue)
        {
            switch (cue)
            {
                case UiCue.Click:
                    if (this.click != null) this.source.PlayOneShot(this.click, this.volume);
                    break;
                case UiCue.SelectLevel:
                    if (this.selectLevel != null) PlayDetached(this.selectLevel, this.volume);
                    break;
                case UiCue.Victory:
                    if (this.victory != null) this.source.PlayOneShot(this.victory, this.volume);
                    break;
                case UiCue.Defeat:
                    if (this.defeat != null) this.source.PlayOneShot(this.defeat, this.volume);
                    break;
            }
        }

        private static void PlayDetached(AudioClip clip, float volume)
        {
            var go = new GameObject("UiSound " + clip.name);
            DontDestroyOnLoad(go);
            var detached = go.AddComponent<AudioSource>();
            detached.spatialBlend = 0f;
            detached.volume = volume;
            detached.clip = clip;
            detached.Play();
            Destroy(go, clip.length + 0.1f);
        }
    }
}
