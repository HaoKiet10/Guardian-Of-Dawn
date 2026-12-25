using GuardianOfDawn.Audio;
using UnityEngine;

namespace GuardianOfDawn
{
    // The squads' sounds: a rifle crack for every ordinary shot, a thud when a blow lands at close quarters,
    // a quiet wrench click each turn while an engineer mends a tower, and one sound per skill (Giữ vững's
    // shields locking, a heavy "bùm" for every Kết liễu shot, an upgrade cue for Xây khẩn cấp).
    // Made by Tools/Audio/compose_squad_sounds.py and loaded from Resources/SquadAudio, so nothing is wired
    // by hand; a missing clip just stays silent. All of it plays through Sfx, under the Effects volume.
    // The rifle stays the quietest: a squad of soldiers shooting together must not drown the guns.
    public static class SquadAudio
    {
        private const string Folder = "SquadAudio/";

        public const float ShotVolume = 0.22f;
        public const float StrikeVolume = 0.32f;
        public const float RepairVolume = 0.4f;
        public const float HoldVolume = 0.45f;
        public const float ExecuteVolume = 0.38f;
        public const float BuildVolume = 0.45f;

        private static AudioClip shot, strike, repair, hold, build;
        private static readonly AudioClip[] execute = new AudioClip[2];
        private static int executeTake;
        private static bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            // Domain reload is off: take the handlers off before putting them on, or they pile up each play.
            Soldier.Shot -= OnShot;
            Soldier.Shot += OnShot;
            Soldier.Struck -= OnStruck;
            Soldier.Struck += OnStruck;
            RepairCrew.WrenchTurned -= OnWrenchTurned;
            RepairCrew.WrenchTurned += OnWrenchTurned;
            SquadSkill.AnyUsed -= OnSkillUsed;
            SquadSkill.AnyUsed += OnSkillUsed;
        }

        private static void Load()
        {
            if (loaded) return;
            loaded = true;
            shot = Resources.Load<AudioClip>(Folder + "squad_shot");
            strike = Resources.Load<AudioClip>(Folder + "squad_strike");
            repair = Resources.Load<AudioClip>(Folder + "squad_repair");
            hold = Resources.Load<AudioClip>(Folder + "squad_hold");
            build = Resources.Load<AudioClip>(Folder + "squad_build");
            execute[0] = Resources.Load<AudioClip>(Folder + "squad_execute_a");
            execute[1] = Resources.Load<AudioClip>(Folder + "squad_execute_b");
        }

        private static void OnShot(Soldier soldier)
        {
            Load();
            if (soldier.LastShotWasSkill)
            {
                // Two takes in turn: a 9-shot burst 0.085 s apart stays under Sfx's three voices per clip.
                Sfx.PlayAt(execute[executeTake++ % 2], soldier.transform.position, ExecuteVolume);
                return;
            }
            Sfx.PlayAt(shot, soldier.transform.position, ShotVolume);
        }

        private static void OnStruck(Soldier soldier, Vector2 at)
        {
            Load();
            Sfx.PlayAt(strike, at, StrikeVolume);
        }

        private static void OnWrenchTurned(Vector2 tower)
        {
            Load();
            Sfx.PlayAt(repair, tower, RepairVolume);
        }

        private static void OnSkillUsed(SquadSkill skill)
        {
            Load();
            Vector3 at = skill.transform.position;
            if (skill is HoldSkill) Sfx.PlayAt(hold, at, HoldVolume);
            else if (skill is EmergencyBuildSkill) Sfx.PlayAt(build, at, BuildVolume);
            // Kết liễu is heard shot by shot, through OnShot.
        }
    }
}
