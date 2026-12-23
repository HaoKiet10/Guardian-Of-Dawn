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
        // The day/night cycle inside a map.
        Dawn,
        StormWarning,
        DayCleared,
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
        [SerializeField] private AudioClip dawn;
        [SerializeField] private AudioClip stormWarning;
        [SerializeField] private AudioClip dayCleared;
        [SerializeField, Range(0f, 1f)] private float volume = 0.8f;

        private static UiAudio active;
        private AudioSource source;
        // Alarms and results are part of the fight: turning the button sounds down must not hide them.
        private AudioSource effects;

        private void Awake()
        {
            this.source = this.GetComponent<AudioSource>();
            this.source.playOnAwake = false;
            this.source.spatialBlend = 0f;
            this.source.outputAudioMixerGroup = AudioVolumes.Group(AudioKind.Interface);
            this.effects = this.gameObject.AddComponent<AudioSource>();
            this.effects.playOnAwake = false;
            this.effects.spatialBlend = 0f;
            this.effects.outputAudioMixerGroup = AudioVolumes.Group(AudioKind.Effects);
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
            audio.dawn = library.Dawn;
            audio.stormWarning = library.StormWarning;
            audio.dayCleared = library.DayCleared;
            audio.volume = library.UiVolume;
            go.SetActive(true);
        }

        private void PlayCue(UiCue cue)
        {
            AudioClip clip = ClipFor(cue);
            if (clip == null) return;
            if (cue == UiCue.SelectLevel) PlayDetached(clip, this.volume);
            else (cue == UiCue.Click ? this.source : this.effects).PlayOneShot(clip, this.volume);
        }

        private AudioClip ClipFor(UiCue cue)
        {
            switch (cue)
            {
                case UiCue.Click: return this.click;
                case UiCue.SelectLevel: return this.selectLevel;
                case UiCue.Victory: return this.victory;
                case UiCue.Defeat: return this.defeat;
                case UiCue.Dawn: return this.dawn;
                case UiCue.StormWarning: return this.stormWarning;
                case UiCue.DayCleared: return this.dayCleared;
                default: return null;
            }
        }

        private static void PlayDetached(AudioClip clip, float volume)
        {
            var go = new GameObject("UiSound " + clip.name);
            DontDestroyOnLoad(go);
            var detached = go.AddComponent<AudioSource>();
            detached.spatialBlend = 0f;
            detached.outputAudioMixerGroup = AudioVolumes.Group(AudioKind.Interface);
            detached.volume = volume;
            detached.clip = clip;
            detached.Play();
            Destroy(go, clip.length + 0.1f);
        }
    }
}
