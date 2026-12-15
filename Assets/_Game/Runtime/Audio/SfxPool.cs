using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Every one-shot sound the game plays. The clips live in Assets/_Game/Audio/Resources/Audio/ and are
    // written by Tools/AudioGen/gen_audio.py (the file name is the clip name below).
    public enum Sfx
    {
        Gun,
        Mortar,
        Explosion,
        Flame,
        Tesla,
        Cryo,
        Net,
        Sniper,
        Shot,
        Solvent,
        WaxDeath,
        WaxDeathBig,
        WallHit,
        WallDestroyed,
        Build,
        Upgrade,
        Shatter,
        Overheat,
        Research,
        StormWarning,
        StormStrike,
        SoldierShot,
        SoldierDeath,
        SquadSkill,
        UiClick,
        UiHover,
        UiDenied,
    }

    // A fixed pool of 2D voices for the one-shots. The camera is an orthographic top-down view, so sounds
    // are not spatialized; a position only pans them a little left or right.
    //
    // Twenty towers firing at once would be noise, not drama, so each sound has a minimum gap between plays
    // and a cap on how many copies ring at once; the extra plays are simply dropped. Pitch and volume are
    // nudged on every play so repeats don't sound like a machine gun of the same sample.
    internal sealed class SfxPool
    {
        private readonly struct Spec
        {
            public readonly string clip;
            public readonly float volume;
            // Seconds (unscaled) before the same sound may start again.
            public readonly float minGap;
            public readonly int maxVoices;
            // Random pitch range, as a share (0.07 = +-7%).
            public readonly float pitchJitter;

            public Spec(string clip, float volume, float minGap, int maxVoices, float pitchJitter = 0.07f)
            {
                this.clip = clip;
                this.volume = volume;
                this.minGap = minGap;
                this.maxVoices = maxVoices;
                this.pitchJitter = pitchJitter;
            }
        }

        // Mix levels live here so the whole balance can be tuned in one place.
        private static readonly Dictionary<Sfx, Spec> specs = new Dictionary<Sfx, Spec>
        {
            { Sfx.Gun, new Spec("sfx_gun", 0.32f, 0.07f, 3) },
            { Sfx.Mortar, new Spec("sfx_mortar", 0.5f, 0.12f, 2) },
            { Sfx.Explosion, new Spec("sfx_explosion", 0.62f, 0.1f, 3) },
            { Sfx.Flame, new Spec("sfx_flame", 0.42f, 0.35f, 2) },
            { Sfx.Tesla, new Spec("sfx_tesla", 0.42f, 0.08f, 3) },
            { Sfx.Cryo, new Spec("sfx_cryo", 0.32f, 0.6f, 2) },
            { Sfx.Net, new Spec("sfx_net", 0.5f, 0.12f, 2) },
            { Sfx.Sniper, new Spec("sfx_sniper", 0.55f, 0.1f, 2) },
            { Sfx.Shot, new Spec("sfx_shot", 0.32f, 0.06f, 3) },
            { Sfx.Solvent, new Spec("sfx_solvent", 0.38f, 0.3f, 2) },
            { Sfx.WaxDeath, new Spec("sfx_wax_death", 0.48f, 0.05f, 4) },
            { Sfx.WaxDeathBig, new Spec("sfx_wax_death_big", 1f, 0f, 2, 0.04f) },
            { Sfx.WallHit, new Spec("sfx_wall_hit", 0.55f, 0.3f, 1) },
            { Sfx.WallDestroyed, new Spec("sfx_wall_destroyed", 1f, 0f, 1, 0f) },
            { Sfx.Build, new Spec("sfx_build", 0.65f, 0.05f, 2) },
            { Sfx.Upgrade, new Spec("sfx_upgrade", 0.65f, 0.05f, 2, 0.03f) },
            { Sfx.Shatter, new Spec("sfx_shatter", 0.85f, 0.1f, 2) },
            { Sfx.Overheat, new Spec("sfx_overheat", 0.7f, 0.1f, 2) },
            { Sfx.Research, new Spec("sfx_research", 0.75f, 0f, 1, 0f) },
            { Sfx.StormWarning, new Spec("sfx_storm_warning", 0.75f, 1f, 1, 0f) },
            { Sfx.StormStrike, new Spec("sfx_storm_strike", 1f, 0.1f, 2, 0.05f) },
            { Sfx.SoldierShot, new Spec("sfx_soldier_shot", 0.22f, 0.06f, 3) },
            { Sfx.SoldierDeath, new Spec("sfx_soldier_death", 0.6f, 0.1f, 2) },
            { Sfx.SquadSkill, new Spec("sfx_squad_skill", 0.8f, 0.1f, 2, 0.02f) },
            { Sfx.UiClick, new Spec("ui_click", 0.55f, 0.03f, 2, 0.04f) },
            { Sfx.UiHover, new Spec("ui_hover", 0.3f, 0.05f, 1, 0.03f) },
            { Sfx.UiDenied, new Spec("ui_denied", 0.5f, 0.15f, 1, 0.02f) },
        };

        private readonly AudioSource[] voices;
        private readonly Sfx[] voiceSound;
        private readonly float[] voiceStarted;
        private readonly Dictionary<Sfx, float> lastPlayed = new Dictionary<Sfx, float>();
        private readonly System.Func<string, AudioClip> load;

        public SfxPool(Transform parent, int voiceCount, System.Func<string, AudioClip> load)
        {
            this.load = load;
            this.voices = new AudioSource[voiceCount];
            this.voiceSound = new Sfx[voiceCount];
            this.voiceStarted = new float[voiceCount];
            for (int i = 0; i < voiceCount; i++)
            {
                AudioSource source = parent.gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.loop = false;
                source.priority = 160;
                this.voices[i] = source;
            }
        }

        // Plays a sound now, unless it played too recently or enough copies already ring. `at` (world
        // position) pans it toward its side of the screen.
        public void Play(Sfx sound, Vector3? at = null, float volumeScale = 1f)
        {
            if (!specs.TryGetValue(sound, out Spec spec)) return;

            float now = Time.unscaledTime;
            if (this.lastPlayed.TryGetValue(sound, out float last) && now - last < spec.minGap) return;
            if (CountPlaying(sound) >= spec.maxVoices) return;

            AudioClip clip = this.load(spec.clip);
            if (clip == null) return;

            int voice = PickVoice();
            AudioSource source = this.voices[voice];
            source.Stop();
            source.clip = clip;
            source.volume = Mathf.Clamp01(spec.volume * volumeScale * Random.Range(0.88f, 1f) * AudioDirector.SfxVolume);
            source.pitch = 1f + Random.Range(-spec.pitchJitter, spec.pitchJitter);
            source.panStereo = at.HasValue ? PanOf(at.Value) : 0f;
            source.Play();
            this.voiceSound[voice] = sound;
            this.voiceStarted[voice] = now;
            this.lastPlayed[sound] = now;
        }

        public void StopAll()
        {
            foreach (AudioSource source in this.voices) source.Stop();
        }

        private int CountPlaying(Sfx sound)
        {
            int count = 0;
            for (int i = 0; i < this.voices.Length; i++)
            {
                if (this.voices[i].isPlaying && this.voiceSound[i] == sound) count++;
            }
            return count;
        }

        // A free voice, or else the one that has rung the longest (its tail is the least missed).
        private int PickVoice()
        {
            int oldest = 0;
            for (int i = 0; i < this.voices.Length; i++)
            {
                if (!this.voices[i].isPlaying) return i;
                if (this.voiceStarted[i] < this.voiceStarted[oldest]) oldest = i;
            }
            return oldest;
        }

        private static float PanOf(Vector3 world)
        {
            Camera camera = Camera.main;
            if (camera == null) return 0f;
            float x = camera.WorldToViewportPoint(world).x;
            return Mathf.Clamp((x - 0.5f) * 1.2f, -0.6f, 0.6f);
        }
    }
}
