using UnityEngine;
using UnityEngine.Audio;

namespace GuardianOfDawn.Audio
{
    // The game-wide sounds that belong to no single scene object: UI cues and the sounds every structure
    // shares. One asset at Resources/AudioLibrary, filled by Guardian Of Dawn > Audio > Set Up Game Audio.
    // Per-structure attack sounds live on each StructureDefinition instead.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Audio Library")]
    public class AudioLibrary : ScriptableObject
    {
        public const string ResourcePath = "AudioLibrary";

        // Master > Music, SFX, UI, with their volumes exposed; see AudioVolumes.
        [SerializeField] private AudioMixer mixer;

        [Header("UI")]
        [SerializeField] private AudioClip click;
        [SerializeField] private AudioClip selectLevel;
        [SerializeField] private AudioClip victory;
        [SerializeField] private AudioClip defeat;
        [SerializeField] private AudioClip dawn;
        [SerializeField] private AudioClip stormWarning;
        [SerializeField] private AudioClip dayCleared;
        [SerializeField, Range(0f, 1f)] private float uiVolume = 0.8f;

        [Header("Structures (shared by all)")]
        [SerializeField] private AudioClip buildStart;
        [SerializeField] private AudioClip buildDone;
        [SerializeField] private AudioClip destroyed;
        [SerializeField, Range(0f, 1f)] private float buildVolume = 0.75f;
        [SerializeField, Range(0f, 1f)] private float destroyedVolume = 0.9f;

        private static AudioLibrary instance;
        private static bool looked;

        public AudioMixer Mixer => this.mixer;
        public AudioClip Click => this.click;
        public AudioClip SelectLevel => this.selectLevel;
        public AudioClip Victory => this.victory;
        public AudioClip Defeat => this.defeat;
        public AudioClip Dawn => this.dawn;
        public AudioClip StormWarning => this.stormWarning;
        public AudioClip DayCleared => this.dayCleared;
        public float UiVolume => this.uiVolume;
        public AudioClip BuildStart => this.buildStart;
        public AudioClip BuildDone => this.buildDone;
        public AudioClip Destroyed => this.destroyed;
        public float BuildVolume => this.buildVolume;
        public float DestroyedVolume => this.destroyedVolume;

        // Null when the asset is missing: callers then simply stay silent.
        public static AudioLibrary Instance
        {
            get
            {
                if (!looked)
                {
                    instance = Resources.Load<AudioLibrary>(ResourcePath);
                    looked = true;
                }
                return instance;
            }
        }
    }
}
