#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using GuardianOfDawn.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // Integration: map 1's real level introduces the standard wax on its first night, the day cannot start
    // while the card is open, and once seen the card does not come back when the map is played again.
    public class WaxIntroTests : GameplayTestBase
    {
        private const string ScenePath = "Assets/Scenes/Outskirts/Outskirts.unity";
        // Past the card's delay (after the level's first banner) and its fade.
        private const float CardShows = 4f;

        private bool tutorialWasDone;
        private string codex;
        private string campaign;

        [SetUp]
        public void StashProgress()
        {
            this.tutorialWasDone = TutorialProgress.IsDone;
            this.codex = PlayerPrefs.GetString(WaxCodex.SaveKey, null);
            this.campaign = PlayerPrefs.GetString(CampaignSave.SaveKey, null);
            TutorialProgress.MarkDone();
            WaxCodex.Clear();
        }

        [TearDown]
        public void RestoreProgress()
        {
            if (!this.tutorialWasDone) TutorialProgress.ResetTutorial();
            if (this.codex != null) PlayerPrefs.SetString(WaxCodex.SaveKey, this.codex);
            else WaxCodex.Clear();
            if (this.campaign != null) PlayerPrefs.SetString(CampaignSave.SaveKey, this.campaign);
            else PlayerPrefs.DeleteKey(CampaignSave.SaveKey);
        }

        [UnityTearDown]
        public IEnumerator UnloadMap()
        {
            Time.timeScale = 1f;
            Scene empty = SceneManager.CreateScene("Empty After Wax Intro Test " + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != empty && scene.isLoaded && scene.path == ScenePath) yield return SceneManager.UnloadSceneAsync(scene);
            }
            yield return null;
        }

        private static IEnumerator LoadMap()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
        }

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator FirstNight_IntroducesStandardWax_Once()
        {
            yield return LoadMap();
            LevelRun run = Object.FindAnyObjectByType<LevelRun>();
            Assert.That(run.IsTutorial, Is.False);
            // Before the card comes up, dawn waits for it.
            Object.FindAnyObjectByType<HudDawn>().TryBeginDay();
            Assert.That(run.Phase, Is.EqualTo(LevelPhase.Night));
            yield return Wait(CardShows);

            HudWaxIntro intro = Object.FindAnyObjectByType<HudWaxIntro>();
            Assert.That(intro, Is.Not.Null);
            Assert.That(intro.IsOpen, Is.True);
            Assert.That(intro.Current.name, Is.EqualTo("Standard Wax"));
            TMP_Text title = intro.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "Title");
            Assert.That(title.text, Is.EqualTo(intro.Current.DisplayName.ToUpperInvariant()));
            // Map 1 offers all four of the standard wax's counters.
            Assert.That(intro.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Counter"), Is.EqualTo(4));

            // Enter does not start the day under the card.
            LevelHud hud = Object.FindAnyObjectByType<LevelHud>();
            Assert.That(hud.DawnKeyLocked, Is.True);

            intro.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b => b.name == "OkButton").onClick.Invoke();
            yield return Wait(0.6f);
            Assert.That(intro.IsOpen, Is.False);
            Assert.That(hud.DawnKeyLocked, Is.False);
            Assert.That(WaxCodex.HasSeen(run.Definition.Days[0].entries[0].wax), Is.True);

            // Night 4 brings the shards for the first time: their card comes after the nightfall banner.
            typeof(LevelRun).GetProperty("Day").SetValue(run, 3);
            typeof(LevelRun).GetMethod("EndDay", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(run, null);
            Assert.That(run.Day, Is.EqualTo(4));
            yield return Wait(CardShows);
            Assert.That(intro.IsOpen, Is.True);
            Assert.That(intro.Current.name, Is.EqualTo("Shard Wax"));
            intro.Next();
            yield return Wait(0.6f);
            Assert.That(intro.IsOpen, Is.False);

            // Played again: no card.
            yield return LoadMap();
            yield return Wait(CardShows);
            Assert.That(Object.FindAnyObjectByType<HudWaxIntro>().IsOpen, Is.False);
        }
    }
}
#endif
