using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn.Audio
{
    // Plays one looping music track for the scene it lives in: fades in when the scene starts and
    // fades out on request, so a scene change never cuts the music mid-note. A track can have layers
    // (e.g. drums) as long as itself: they start on the same sample and are faded in and out on top of it.
    // Runs on unscaled time, so pausing the game does not freeze a fade. Plays through the mixer's
    // Music group, which the player's volumes are set on (AudioVolumes).
    [RequireComponent(typeof(AudioSource))]
    public class MusicPlayer : MonoBehaviour
    {
        // Enough for the audio thread to have every layer ready, so they start together.
        private const double StartDelay = 0.1;

        private class Layer
        {
            public AudioSource source;
            public float level;
            public float target;
            public float speed;
        }

        [SerializeField] private AudioClip track;
        [SerializeField, Range(0f, 1f)] private float volume = 0.6f;
        [SerializeField, Min(0f)] private float fadeInSeconds = 2.5f;

        private readonly List<Layer> layers = new List<Layer>();
        private AudioSource source;
        // The last fade or track change started; kept once it is over, so a newer one can always stop it.
        private Coroutine fading;
        // 0..1: how far the music as a whole is faded in.
        private float fade;
        // 0..1: held down for a while under something more important (Duck).
        private float duck = 1f;
        private float duckTarget = 1f;
        private float duckSpeed;

        public AudioClip Track => this.track;
        public bool IsPlaying => this.source != null && this.source.isPlaying;

        private void Awake()
        {
            this.source = this.GetComponent<AudioSource>();
            this.source.clip = this.track;
            Prepare(this.source);
        }

        private void Start()
        {
            // Play may have been called already, before this object's first frame.
            if (this.track == null || this.source.isPlaying || this.fading != null) return;
            this.source.Play();
            this.FadeTo(1f, this.fadeInSeconds);
        }

        private void Update()
        {
            this.duck = Mathf.MoveTowards(this.duck, this.duckTarget, this.duckSpeed * Time.unscaledDeltaTime);
            foreach (Layer layer in this.layers)
            {
                layer.level = Mathf.MoveTowards(layer.level, layer.target, layer.speed * Time.unscaledDeltaTime);
            }
            this.ApplyVolumes();
        }

        // Changes to another track: the current one fades out, then the new one starts and fades in.
        // The track already playing carries on; null fades to silence. The layers start silent (SetLayer).
        public void Play(AudioClip clip, float fadeOutSeconds, float fadeInSeconds, params AudioClip[] layerClips)
        {
            if (clip == this.track && this.source.isPlaying) return;
            this.track = clip;
            if (this.fading != null) this.StopCoroutine(this.fading);
            this.fading = this.StartCoroutine(this.Switch(clip, fadeOutSeconds, fadeInSeconds, layerClips));
        }

        // Fades the layer (its place in Play's list) in or out. Remembered while a track change is under way.
        public void SetLayer(int index, bool on, float seconds)
        {
            Layer layer = this.LayerAt(index);
            layer.target = on ? 1f : 0f;
            layer.speed = Speed(seconds);
        }

        // Holds all the music at a share of its volume, until called again with 1.
        public void Duck(float share, float seconds)
        {
            this.duckTarget = Mathf.Clamp01(share);
            this.duckSpeed = Speed(seconds);
        }

        // Fades the music out over the given time and stops it.
        public void FadeOut(float seconds)
        {
            this.FadeTo(0f, seconds);
        }

        // Starts the track again (with its layers, in step) if it stopped, and fades it back up: after the
        // menu's ending replay.
        public void FadeIn(float seconds)
        {
            if (this.track == null || this.source == null) return;
            if (this.source.isPlaying)
            {
                this.FadeTo(1f, seconds);
                return;
            }
            var layerClips = new AudioClip[this.layers.Count];
            for (int i = 0; i < layerClips.Length; i++) layerClips[i] = this.layers[i].source.clip;
            this.Play(this.track, 0f, seconds, layerClips);
        }

        private IEnumerator Switch(AudioClip clip, float fadeOutSeconds, float fadeInSeconds, AudioClip[] layerClips)
        {
            if (this.source.isPlaying) yield return this.Fade(0f, fadeOutSeconds);
            this.StopAll();
            this.fade = 0f;
            this.source.clip = clip;
            for (int i = 0; i < layerClips.Length; i++) this.LayerAt(i);
            for (int i = 0; i < this.layers.Count; i++)
            {
                this.layers[i].source.clip = i < layerClips.Length ? layerClips[i] : null;
            }
            if (clip == null) yield break;

            // Loaded first, or one could start later than the others.
            clip.LoadAudioData();
            foreach (Layer layer in this.layers)
            {
                if (layer.source.clip != null) layer.source.clip.LoadAudioData();
            }
            while (this.IsLoading()) yield return null;

            double start = AudioSettings.dspTime + StartDelay;
            this.source.PlayScheduled(start);
            foreach (Layer layer in this.layers)
            {
                if (layer.source.clip != null) layer.source.PlayScheduled(start);
            }
            yield return this.Fade(1f, fadeInSeconds);
        }

        private bool IsLoading()
        {
            if (this.source.clip.loadState == AudioDataLoadState.Loading) return true;
            foreach (Layer layer in this.layers)
            {
                if (layer.source.clip != null && layer.source.clip.loadState == AudioDataLoadState.Loading) return true;
            }
            return false;
        }

        private void FadeTo(float target, float seconds)
        {
            if (this.fading != null) this.StopCoroutine(this.fading);
            this.fading = this.StartCoroutine(this.Fade(target, seconds));
        }

        private IEnumerator Fade(float target, float seconds)
        {
            float from = this.fade;
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / seconds);
                // Ease in-out, so the start and the end of the fade are both soft.
                this.fade = Mathf.Lerp(from, target, t * t * (3f - 2f * t));
                this.ApplyVolumes();
                yield return null;
            }
            this.fade = target;
            this.ApplyVolumes();
            if (target <= 0f) this.StopAll();
        }

        private void ApplyVolumes()
        {
            float all = this.volume * this.fade * this.duck;
            this.source.volume = all;
            foreach (Layer layer in this.layers) layer.source.volume = all * layer.level;
        }

        private void StopAll()
        {
            this.source.Stop();
            foreach (Layer layer in this.layers) layer.source.Stop();
        }

        private Layer LayerAt(int index)
        {
            while (this.layers.Count <= index)
            {
                var layer = new Layer { source = this.gameObject.AddComponent<AudioSource>() };
                Prepare(layer.source);
                this.layers.Add(layer);
            }
            return this.layers[index];
        }

        private static void Prepare(AudioSource source)
        {
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.outputAudioMixerGroup = AudioVolumes.Group(AudioKind.Music);
            // Never the voice dropped when a big fight has too many sounds at once.
            source.priority = 0;
        }

        private static float Speed(float seconds) => seconds > 0f ? 1f / seconds : 1000000f;
    }
}
