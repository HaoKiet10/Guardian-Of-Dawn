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
    // Integration: map 1 as a new player opens it. The tutorial level plays in Outskirts' scene, its panels follow
    // the player's actions, and leaving it ("VÀO TRẬN THẬT") reloads the same scene as the real, harder level.
    public class OutskirtsTutorialSceneTests : GameplayTestBase
    {
        private const string ScenePath = "Assets/Scenes/Outskirts/Outskirts.unity";
        // Longer than a panel's fade out and in (TutorialOverlay), on unscaled time.
        private const float PanelSwap = 0.7f;

        private bool tutorialWasDone;
        private string campaign;

        [SetUp]
        public void StashProgress()
        {
            this.tutorialWasDone = TutorialProgress.IsDone;
            this.campaign = PlayerPrefs.GetString(CampaignSave.SaveKey, null);
        }

        [TearDown]
        public void RestoreProgress()
        {
            if (this.tutorialWasDone) TutorialProgress.MarkDone();
            else TutorialProgress.ResetTutorial();
            if (this.campaign != null) PlayerPrefs.SetString(CampaignSave.SaveKey, this.campaign);
            else PlayerPrefs.DeleteKey(CampaignSave.SaveKey);
        }

        // The map was loaded on its own (the tutorial starts on a single-scene load, as from the menu): put an
        // empty scene in its place, so the tests after this one do not find its level, lights or HUD.
        [UnityTearDown]
        public IEnumerator UnloadMap()
        {
            Time.timeScale = 1f;
            Scene empty = SceneManager.CreateScene("Empty After Tutorial Test " + Time.frameCount);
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
            yield return null;
        }

        private static string PanelTitle()
        {
            TutorialDirector director = Object.FindAnyObjectByType<TutorialDirector>();
            if (director == null) return null;
            TMP_Text title = director.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "Title");
            return title != null && title.gameObject.activeInHierarchy ? title.text : null;
        }

        private static void Press(string button)
        {
            TutorialDirector director = Object.FindAnyObjectByType<TutorialDirector>();
            director.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b => b.name == button).onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator NewPlayer_IsTaughtTheLoop_ThenEntersTheRealMap()
        {
            TutorialProgress.ResetTutorial();
            yield return LoadMap();
            LevelRun run = Object.FindAnyObjectByType<LevelRun>();

            Assert.IsTrue(run.IsTutorial, "map 1 should open as the tutorial level");
            Assert.AreEqual(2, run.DayCount);
            Assert.IsNotNull(Object.FindAnyObjectByType<TutorialDirector>(), "no tutorial on the tutorial level");

            yield return new WaitForSecondsRealtime(2.4f + PanelSwap);
            Assert.AreEqual("BẢO VỆ DAWNHOLD", PanelTitle());
            Press("NextButton");
            yield return new WaitForSecondsRealtime(PanelSwap);
            Assert.AreEqual("TÀI NGUYÊN", PanelTitle());
            Press("NextButton");
            yield return new WaitForSecondsRealtime(PanelSwap);
            Assert.AreEqual("CHỌN NỀN MÓNG", PanelTitle());

            // Building, building again and upgrading move the lesson on by themselves.
            LevelDefinition.BuildOption gun = run.Definition.BuildOptions[0];
            Assert.IsTrue(run.Build(run.Plots[0], gun));
            yield return new WaitForSecondsRealtime(PanelSwap);
            Assert.AreEqual("XÂY THÊM", PanelTitle());
            Assert.IsTrue(run.Build(run.Plots[1], gun));
            yield return new WaitForSecondsRealtime(PanelSwap);
            Assert.AreEqual("NÂNG CẤP", PanelTitle());
            yield return new WaitForSecondsRealtime(1.5f); // the structure finishes going up before it can be upgraded
            Assert.IsTrue(run.Upgrade(run.Plots[0]));
            yield return new WaitForSecondsRealtime(PanelSwap);
            Assert.AreEqual("DỰ BÁO", PanelTitle());

            run.BeginDay();
            yield return new WaitForSecondsRealtime(PanelSwap);
            Assert.AreEqual("BAN NGÀY: PHÒNG THỦ", PanelTitle());
            Press("NextButton");
            yield return new WaitForSecondsRealtime(PanelSwap);
            Assert.AreEqual("TUA NHANH", PanelTitle());
            run.SetSpeed(2f);
            yield return new WaitForSecondsRealtime(PanelSwap);
            Assert.AreEqual("TẠM DỪNG", PanelTitle());

            // Skipping asks first, then the same scene loads as the real level.
            Press("SkipButton");
            yield return new WaitForSecondsRealtime(PanelSwap);
            Assert.AreEqual("BỎ QUA HUẤN LUYỆN?", PanelTitle());
            Press("NextButton");
            Assert.IsTrue(TutorialProgress.IsDone);

            float waited = 0f;
            while (waited < 5f && (Object.FindAnyObjectByType<LevelRun>() == null || Object.FindAnyObjectByType<LevelRun>().IsTutorial))
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return null;
            LevelRun real = Object.FindAnyObjectByType<LevelRun>();
            Assert.IsNotNull(real);
            Assert.IsFalse(real.IsTutorial);
            Assert.AreEqual(8, real.DayCount);
            Assert.Less(real.Resources, 250, "the real map starts with less than the tutorial");
            Assert.IsNull(Object.FindAnyObjectByType<TutorialDirector>(), "the real map runs without the tutorial");
        }
    }
}
#endif
