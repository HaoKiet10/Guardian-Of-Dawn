using System.Collections;
using System.Linq;
using GuardianOfDawn.Audio;
using GuardianOfDawn.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace GuardianOfDawn.Tests
{
    // The player's volumes (GDD 10.4): each kind of sound follows its own, and they are kept.
    public class AudioVolumesTests : GameplayTestBase
    {
        private static readonly AudioKind[] Kinds = { AudioKind.Master, AudioKind.Music, AudioKind.Effects, AudioKind.Interface };

        private float[] saved;

        [SetUp]
        public void KeepVolumes() => this.saved = Kinds.Select(AudioVolumes.Get).ToArray();

        [TearDown]
        public void RestoreVolumes()
        {
            for (int i = 0; i < Kinds.Length; i++) AudioVolumes.Set(Kinds[i], this.saved[i]);
        }

        private AudioClip Clip(string name) => Track(AudioClip.Create(name, 44100, 1, 44100, false));

        private static float Decibels(string parameter)
        {
            Assert.IsTrue(AudioLibrary.Instance.Mixer.GetFloat(parameter, out float db), parameter + " is not exposed");
            return db;
        }

        [UnityTest]
        public IEnumerator Volumes_AreKept_AndReachTheMixer()
        {
            yield return null;
            AudioVolumes.Set(AudioKind.Master, 0.5f);
            AudioVolumes.Set(AudioKind.Music, 0.25f);
            AudioVolumes.Set(AudioKind.Effects, 1f);
            AudioVolumes.Set(AudioKind.Interface, 0f);
            yield return null;
            Assert.AreEqual(-6.02f, Decibels("MasterVol"), 0.1f);
            Assert.AreEqual(-12.04f, Decibels("MusicVol"), 0.1f);
            Assert.AreEqual(0f, Decibels("SFXVol"), 0.1f);
            Assert.AreEqual(-80f, Decibels("UIVol"), 0.1f);

            AudioVolumes.Load();
            Assert.AreEqual(0.25f, AudioVolumes.Get(AudioKind.Music), 0.001f);
        }

        [Test]
        public void EverySound_PlaysThroughItsGroup()
        {
            MusicPlayer music = Track(new GameObject("Music", typeof(MusicPlayer))).GetComponent<MusicPlayer>();
            Assert.AreEqual("Music", music.GetComponent<AudioSource>().outputAudioMixerGroup.name);

            AudioClip clip = Clip("shot");
            Sfx.Play(clip, 0.8f);
            AudioSource shot = Object.FindObjectsByType<AudioSource>().First(s => s.clip == clip);
            Assert.AreEqual("SFX", shot.outputAudioMixerGroup.name);

            UiAudio.Play(UiCue.Click);
            var ui = Object.FindAnyObjectByType<UiAudio>().GetComponents<AudioSource>().Select(s => s.outputAudioMixerGroup.name);
            CollectionAssert.AreEquivalent(new[] { "UI", "SFX" }, ui);
        }

        [Test]
        public void Slider_ShowsItsVolume_AndChangesIt()
        {
            AudioVolumes.Set(AudioKind.Master, 0.3f);
            GameObject go = Track(new GameObject("Slider", typeof(RectTransform), typeof(Slider), typeof(VolumeSlider)));
            Slider slider = go.GetComponent<Slider>();
            Assert.AreEqual(0.3f, slider.value, 0.001f);
            slider.value = 0.6f;
            Assert.AreEqual(0.6f, AudioVolumes.Get(AudioKind.Master), 0.001f);
        }

#if UNITY_EDITOR
        [Test]
        public void PauseMenu_HasASliderForEveryKind()
        {
            var hud = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/UI/Level HUD.prefab");
            VolumeSlider[] sliders = hud.GetComponentInChildren<HudPauseMenu>(true).GetComponentsInChildren<VolumeSlider>(true);
            CollectionAssert.AreEquivalent(Kinds, sliders.Select(s => s.Kind));
        }
#endif
    }
}
