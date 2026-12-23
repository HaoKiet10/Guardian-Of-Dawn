using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn.Audio
{
    // The pool behind Sfx; see Sfx for what it does.
    internal class SfxPlayer : MonoBehaviour
    {
        private const int PoolSize = 24;
        private const int MaxVoicesPerClip = 3;
        private const float MinInterval = 0.06f;
        private const float PitchSpread = 0.05f;

        private static SfxPlayer instance;

        private readonly List<AudioSource> sources = new List<AudioSource>();
        private readonly Dictionary<AudioClip, float> lastPlayed = new Dictionary<AudioClip, float>();

        public static SfxPlayer Get()
        {
            if (instance == null)
            {
                var go = new GameObject("Sfx");
                instance = go.AddComponent<SfxPlayer>();
            }
            return instance;
        }

        private void Awake()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                var source = this.gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.outputAudioMixerGroup = AudioVolumes.Group(AudioKind.Effects);
                this.sources.Add(source);
            }
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        public void Play(AudioClip clip, float volume, float pan)
        {
            float now = Time.unscaledTime;
            if (this.lastPlayed.TryGetValue(clip, out float last) && now - last < MinInterval) return;

            AudioSource free = null;
            int voices = 0;
            foreach (AudioSource source in this.sources)
            {
                // A source reads as playing in the frame it is made, before it has a clip; without the first
                // check, the first sound of every scene would find no free one and be dropped.
                if (source.clip == null || !source.isPlaying)
                {
                    if (free == null) free = source;
                }
                else if (source.clip == clip)
                {
                    voices++;
                }
            }
            if (free == null || voices >= MaxVoicesPerClip) return;

            this.lastPlayed[clip] = now;
            free.clip = clip;
            free.volume = volume;
            free.panStereo = pan;
            free.pitch = 1f + Random.Range(-PitchSpread, PitchSpread);
            free.Play();
        }
    }
}
