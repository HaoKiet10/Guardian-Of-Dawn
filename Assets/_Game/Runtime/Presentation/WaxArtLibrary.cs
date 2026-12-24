using System;
using UnityEngine;

namespace GuardianOfDawn
{
    // Which sprite sheets draw which wax, and the effect sheets every wax shares.
    // Wax sheets follow Assets/Art/Wax/README.md: 3 rows (S, E, N), frames left to right; W is the E row flipped.
    // Effect sheets follow Assets/Art/VFX/vfx_manifest.json: one row of frames.
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Wax Art Library")]
    public class WaxArtLibrary : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public WaxDefinition wax;
            // Row after row, columns sprites in each.
            public Sprite[] walk = new Sprite[0];
            public Sprite[] attack = new Sprite[0];
            public Sprite[] hit = new Sprite[0];
            public Sprite[] die = new Sprite[0];
            [Min(1)] public int walkColumns = 8;
            [Min(1)] public int attackColumns = 7;
            [Min(1)] public int hitColumns = 4;
            [Min(1)] public int dieColumns = 7;
            [Min(1f)] public float walkFps = 10f;
            [Min(1f)] public float attackFps = 12f;
            [Min(1f)] public float hitFps = 14f;
            [Min(1f)] public float dieFps = 16f;
            // The attack frame on which the blow lands.
            [Min(0)] public int attackImpactFrame = 3;
            // Claws (tigers, crab) or a swung weapon.
            public bool clawAttack;
            // Size of the shared effects on this wax: about 0.6 for the small ones, 1.8 for bosses.
            [Min(0.1f)] public float effectScale = 1f;
            // True when the S, E and N rows are each drawn for their own direction (S faces down-left,
            // E faces right, N walks away up-right). Otherwise only the S row is used, mirrored.
            public bool directional;
            // Optional: standing still (netted, frozen) and rising out of the ground when spawned.
            public Sprite[] idle = new Sprite[0];
            public Sprite[] spawn = new Sprite[0];
            [Min(1)] public int idleColumns = 6;
            [Min(1)] public int spawnColumns = 6;
            [Min(1f)] public float idleFps = 8f;
            [Min(1f)] public float spawnFps = 10f;
            // Distance covered by one whole walk cycle, as a fraction of the sprite cell. Above 0 the walk
            // plays by distance walked instead of by clock, so the feet stay planted on the ground.
            [Min(0f)] public float walkStride;
        }

        [Serializable]
        public class Effect
        {
            public Sprite[] frames = new Sprite[0];
            [Min(1f)] public float fps = 12f;
        }

        // A boss skill's sheet, laid out like the others.
        [Serializable]
        public class SkillClip
        {
            public WaxDefinition wax;
            public WaxSkill skill;
            public Sprite[] frames = new Sprite[0];
            [Min(1)] public int columns = 6;
            [Min(1f)] public float fps = 8f;
            // The frame on which the blow lands; the frames before it are spread over the wind-up.
            [Min(0)] public int impactFrame;
        }

        [SerializeField] private Entry[] entries = new Entry[0];
        // Kept apart from the entries, which the level builder writes anew.
        [SerializeField] private Entry[] extraEntries = new Entry[0];
        [SerializeField] private SkillClip[] skills = new SkillClip[0];

        [Header("Footsteps, one per ground type")]
        public Effect stepDust;
        public Effect stepSplash;
        public Effect stepSalt;
        public Effect stepSnow;

        [Header("Shared effects")]
        public Effect hitSplash;
        public Effect hitFlash;
        public Effect attackSwipe;
        public Effect attackSlash;
        public Effect attackImpact;
        public Effect deathMelt;
        public Effect dropResource;

        [Header("Status loops")]
        public Effect burning;
        public Effect frozen;
        public Effect solvent;
        public Effect netted;
        public Effect slowed;

        [Header("Status badges over the head (Art/VFX/Status/vfx_status_icons)")]
        // One frame per status: 0 burning, 1 frozen, 2 solvent, 3 netted, 4 slowed, 5 tar, 6 haste, 7 regen.
        public Sprite[] statusIcons = new Sprite[0];

        public Effect Step(GroundType ground)
        {
            switch (ground)
            {
                case GroundType.Splash: return this.stepSplash;
                case GroundType.Salt: return this.stepSalt;
                case GroundType.Snow: return this.stepSnow;
                default: return this.stepDust;
            }
        }

        public Entry Find(WaxDefinition wax)
        {
            foreach (Entry entry in this.entries)
            {
                if (entry.wax == wax) return entry;
            }
            foreach (Entry entry in this.extraEntries)
            {
                if (entry.wax == wax) return entry;
            }
            return null;
        }

        public SkillClip FindSkill(WaxDefinition wax, WaxSkill skill)
        {
            foreach (SkillClip clip in this.skills)
            {
                if (clip.wax == wax && clip.skill == skill) return clip;
            }
            return null;
        }
    }
}
