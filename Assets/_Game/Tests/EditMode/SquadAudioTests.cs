using NUnit.Framework;
using UnityEngine;

namespace GuardianOfDawn.Tests
{
    // The squads' sounds are all there to be loaded (SquadAudio takes them from Resources/SquadAudio).
    public class SquadAudioTests
    {
        [Test]
        public void SquadSounds_AllLoad()
        {
            foreach (string name in new[] { "shot", "strike", "repair", "hold", "execute_a", "execute_b", "build" })
            {
                Assert.IsNotNull(Resources.Load<AudioClip>("SquadAudio/squad_" + name), name);
            }
        }

        [Test]
        public void SquadSounds_RifleIsTheQuietest()
        {
            // Every soldier of a squad shoots, so the shot plays most often of all: it stays under the rest.
            foreach (float volume in new[] { SquadAudio.StrikeVolume, SquadAudio.RepairVolume,
                SquadAudio.HoldVolume, SquadAudio.ExecuteVolume, SquadAudio.BuildVolume })
            {
                Assert.Less(SquadAudio.ShotVolume, volume);
                Assert.LessOrEqual(volume, 1f);
            }
        }
    }
}
