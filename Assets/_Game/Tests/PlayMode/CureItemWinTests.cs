#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GuardianOfDawn.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // Integration: a real campaign map won on its last day shows its cure item between the story scene and what
    // comes after it: the reward card, or on the last map the ending. The player's saves are put back.
    public class CureItemWinTests
    {
        private static readonly string[] Keys = { CampaignSave.SaveKey, SquadRoster.SaveKey, TowerWorkshop.SaveKey, WaxCodex.SaveKey };
        private readonly Dictionary<string, string> saved = new Dictionary<string, string>();

        [SetUp]
        public void StashSaves()
        {
            this.saved.Clear();
            foreach (string key in Keys)
            {
                if (PlayerPrefs.HasKey(key)) this.saved[key] = PlayerPrefs.GetString(key);
            }
        }

        [UnityTearDown]
        public IEnumerator PutBack()
        {
            Time.timeScale = 1f;
            Scene map = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Empty After Win Test " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(map);
            foreach (string key in Keys)
            {
                if (this.saved.TryGetValue(key, out string value)) PlayerPrefs.SetString(key, value);
                else PlayerPrefs.DeleteKey(key);
            }
            PlayerPrefs.Save();
        }

        private static IEnumerator Win(string scene)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/" + scene + "/" + scene + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            LevelRun run = Object.FindAnyObjectByType<LevelRun>();
            // The last day's end, without playing the days before it.
            typeof(LevelRun).GetProperty("Day").SetValue(run, run.DayCount);
            typeof(LevelRun).GetMethod("EndDay", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(run, null);
            Assert.AreEqual(LevelPhase.Won, run.Phase);
        }

        private static IEnumerator Until(System.Func<bool> condition, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        private static IEnumerator SeeItem(string code)
        {
            yield return Until(() => CureItemScreen.Showing != null, 3f);
            Assert.IsNotNull(CureItemScreen.Showing, "the item comes after the win");
            Assert.AreEqual(code, CureItemScreen.Showing.Material.Code);
            yield return new WaitForSecondsRealtime(1f);
        }

        [UnityTest]
        public IEnumerator WinningAMap_ShowsItsItem_ThenTheRewardCard()
        {
            yield return Win("Harbor");
            HudVictoryRewards card = Object.FindAnyObjectByType<HudVictoryRewards>(FindObjectsInactive.Include);
            if (StoryPlayer.Showing != null) StoryPlayer.Showing.Skip();
            yield return SeeItem("NL2");
            Assert.IsFalse(card.IsOpen, "the card waits for the item");
            CureItemScreen.Showing.Close();
            yield return Until(() => card.IsOpen, 3f);
            Assert.IsTrue(card.IsOpen);
        }

        [UnityTest]
        public IEnumerator WinningTheLastMap_PlaysTheStory_TheItem_ThenTheEnding()
        {
            yield return Win("Observatory");
            Assert.IsNotNull(StoryPlayer.Showing, "map 5's story scene first");
            Assert.IsNull(CureItemScreen.Showing);
            StoryPlayer.Showing.Skip();
            yield return SeeItem("NL5");
            Assert.IsNull(CampaignEnding.Showing, "the ending waits for the item");
            CureItemScreen.Showing.Close();
            yield return Until(() => CampaignEnding.Showing != null, 3f);
            Assert.IsNotNull(CampaignEnding.Showing);
            yield return Until(() => CampaignEnding.Showing.IsFinished, 110f);
            Assert.IsTrue(CampaignEnding.Showing.IsFinished, "it runs to its buttons on its own");
        }
    }
}
#endif
