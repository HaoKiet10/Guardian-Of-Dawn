using UnityEngine;
using UnityEngine.Audio;

namespace GuardianOfDawn.Audio
{
    public enum AudioKind
    {
        Master,
        Music,
        Effects,
        Interface,
    }

    // The player's volumes (GDD 10.4): one for everything and one for each kind of sound, 0..1, kept in
    // PlayerPrefs and applied to the groups of the Game Mixer (AudioLibrary). Every AudioSource must play
    // through its kind's Group, or the sliders do not reach it. VolumeSlider is the UI for it.
    // The mixer's volumes belong to the sliders: to lower a sound for a while, use its source (MusicPlayer.Duck).
    public static class AudioVolumes
    {
        public const float Default = 0.8f;
        private const float SilentDb = -80f;

        // The first is the key the single volume slider used, so players keep what they had set.
        private static readonly string[] Keys =
        {
            "GuardianOfDawn.MasterVolume",
            "GuardianOfDawn.MusicVolume",
            "GuardianOfDawn.EffectsVolume",
            "GuardianOfDawn.InterfaceVolume",
        };

        // The mixer's group paths and exposed parameters, in the order of AudioKind.
        private static readonly string[] Paths = { "Master", "Master/Music", "Master/SFX", "Master/UI" };
        private static readonly string[] Parameters = { "MasterVol", "MusicVol", "SFXVol", "UIVol" };

        private static readonly float[] values = new float[Keys.Length];
        private static readonly AudioMixerGroup[] groups = new AudioMixerGroup[Keys.Length];
        private static bool loaded;

        private static AudioMixer Mixer => AudioLibrary.Instance != null ? AudioLibrary.Instance.Mixer : null;

        // Before the first scene, so a level started on its own is as loud as one opened from the menu.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            Load();
            var go = new GameObject("AudioVolumes");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<AudioVolumesStarter>();
        }

        // Reads the saved volumes. They reach the mixer with Apply.
        public static void Load()
        {
            for (int i = 0; i < Keys.Length; i++)
            {
                // The kinds start at full: only the overall volume was turned down before they existed.
                values[i] = Mathf.Clamp01(PlayerPrefs.GetFloat(Keys[i], i == (int)AudioKind.Master ? Default : 1f));
            }
            loaded = true;
        }

        // Not from Awake or OnEnable: Unity ignores or undoes a mixer change made that early.
        public static void Apply()
        {
            for (int i = 0; i < Keys.Length; i++) Apply(i);
        }

        public static float Get(AudioKind kind)
        {
            if (!loaded) Load();
            return values[(int)kind];
        }

        public static void Set(AudioKind kind, float volume)
        {
            if (!loaded) Load();
            values[(int)kind] = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(Keys[(int)kind], values[(int)kind]);
            Apply((int)kind);
        }

        // The mixer group a source of this kind plays through (AudioSource.outputAudioMixerGroup).
        public static AudioMixerGroup Group(AudioKind kind)
        {
            int i = (int)kind;
            if (groups[i] != null || Mixer == null) return groups[i];
            AudioMixerGroup[] found = Mixer.FindMatchingGroups(Paths[i]);
            if (found.Length > 0) groups[i] = found[0];
            else Debug.LogWarning("AudioVolumes: the mixer has no group " + Paths[i]);
            return groups[i];
        }

        private static void Apply(int i)
        {
            if (Mixer == null) return;
            // Half on the slider is half the signal; the mixer counts in decibels.
            float db = values[i] > 0.0001f ? Mathf.Log10(values[i]) * 20f : SilentDb;
            if (!Mixer.SetFloat(Parameters[i], db)) Debug.LogWarning("AudioVolumes: the mixer does not expose " + Parameters[i]);
        }
    }
}
