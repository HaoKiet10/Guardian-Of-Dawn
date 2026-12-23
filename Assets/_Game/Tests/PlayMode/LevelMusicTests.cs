using System.Collections;
using GuardianOfDawn.Audio;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // Level music (GDD 10.2): which track MusicPlayer ends on, and that every map has one.
    public class LevelMusicTests : GameplayTestBase
    {
        private AudioClip Clip(string name) => Track(AudioClip.Create(name, 44100, 1, 44100, false));

        private MusicPlayer Player() => Track(new GameObject("Music", typeof(MusicPlayer))).GetComponent<MusicPlayer>();

        [UnityTest]
        public IEnumerator Play_ChangesTrack_AndPlaysIt()
        {
            MusicPlayer player = Player();
            AudioClip map = Clip("map"), boss = Clip("boss");
            player.Play(map, 0f, 0.05f);
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.AreEqual(map, player.GetComponent<AudioSource>().clip);

            player.Play(boss, 0.05f, 0.05f);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(boss, player.GetComponent<AudioSource>().clip);
            Assert.IsTrue(player.IsPlaying);
            Assert.Greater(player.GetComponent<AudioSource>().volume, 0f);
        }

        [UnityTest]
        public IEnumerator FadeOut_WhileTheNewTrackFadesIn_StaysSilent()
        {
            MusicPlayer player = Player();
            player.Play(Clip("map"), 0f, 0f);
            yield return null;
            player.Play(Clip("boss"), 0.05f, 1f);
            yield return new WaitForSecondsRealtime(0.25f);
            player.FadeOut(0.05f);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(player.IsPlaying);
            Assert.AreEqual(0f, player.GetComponent<AudioSource>().volume);
        }

        [UnityTest]
        public IEnumerator Layer_StartsWithTheTrack_AndIsHeardOnlyWhenOn()
        {
            MusicPlayer player = Player();
            player.Play(Clip("map"), 0f, 0f, Clip("drums"));
            yield return new WaitForSecondsRealtime(0.3f);
            AudioSource[] sources = player.GetComponents<AudioSource>();
            Assert.AreEqual(2, sources.Length);
            Assert.IsTrue(sources[1].isPlaying);
            Assert.AreEqual(0f, sources[1].volume);

            player.SetLayer(0, true, 0.05f);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual(sources[0].volume, sources[1].volume, 0.001f);

            player.SetLayer(0, false, 0.05f);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual(0f, sources[1].volume);
            Assert.Greater(sources[0].volume, 0f);
        }

        [UnityTest]
        public IEnumerator Duck_LowersEverything_ThenComesBack()
        {
            MusicPlayer player = Player();
            player.Play(Clip("map"), 0f, 0f);
            yield return new WaitForSecondsRealtime(0.2f);
            AudioSource source = player.GetComponent<AudioSource>();
            float full = source.volume;

            player.Duck(0.5f, 0.05f);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual(full * 0.5f, source.volume, 0.001f);

            player.Duck(1f, 0.05f);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.AreEqual(full, source.volume, 0.001f);
        }

        [Test]
        public void AudioLibrary_HasTheDayAndStormCues()
        {
            Assert.IsNotNull(AudioLibrary.Instance.Dawn);
            Assert.IsNotNull(AudioLibrary.Instance.StormWarning);
            Assert.IsNotNull(AudioLibrary.Instance.DayCleared);
        }

#if UNITY_EDITOR
        [Test]
        public void EveryLevel_HasItsMusicAndABossTrack()
        {
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:LevelDefinition", new[] { "Assets/_Game/Data/Levels" }))
            {
                var level = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelDefinition>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNotNull(level.Music, level.name + " has no music");
                Assert.IsNotNull(level.BossMusic, level.name + " has no boss music");
                Assert.IsNotNull(level.DayDrums, level.name + " has no day drums");
                Assert.IsNotNull(level.LowWallDrums, level.name + " has no low-wall drums");
                // A layer of another length would drift away from its track at the first loop.
                Assert.AreEqual(level.Music.samples, level.DayDrums.samples, level.name + " day drums' length");
                Assert.AreEqual(level.Music.samples, level.LowWallDrums.samples, level.name + " low-wall drums' length");
            }
        }
#endif
    }
}
