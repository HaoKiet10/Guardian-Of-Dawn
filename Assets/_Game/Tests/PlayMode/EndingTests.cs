#if UNITY_EDITOR
using System.Collections;
using GuardianOfDawn.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace GuardianOfDawn.Tests
{
    // Integration: map 5's HUD carries the campaign ending. Played, it fills the serum vial with the five
    // materials and ends on the dawn with its buttons; a click skips straight to that last frame. The main
    // menu's collection screen replays it once the campaign is done, and only then.
    public class EndingTests : GameplayTestBase
    {
        private const string ScenePath = "Assets/Scenes/Observatory/Observatory.unity";
        private const string MenuPath = "Assets/Scenes/Menus/MainMenu.unity";

        private string campaign;

        [SetUp]
        public void StashCampaign() => this.campaign = PlayerPrefs.GetString(CampaignSave.SaveKey, null);

        [TearDown]
        public void RestoreCampaign()
        {
            if (this.campaign != null) PlayerPrefs.SetString(CampaignSave.SaveKey, this.campaign);
            else PlayerPrefs.DeleteKey(CampaignSave.SaveKey);
        }

        [UnityTearDown]
        public IEnumerator UnloadMap()
        {
            Time.timeScale = 1f;
            Scene empty = SceneManager.CreateScene("Empty After Ending Test " + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != empty && scene.isLoaded && (scene.path == ScenePath || scene.path == MenuPath)) yield return SceneManager.UnloadSceneAsync(scene);
            }
            yield return null;
        }

        private static IEnumerator LoadEnding(System.Action<CampaignEnding> found)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            CampaignEnding ending = Object.FindAnyObjectByType<CampaignEnding>(FindObjectsInactive.Include);
            Assert.IsNotNull(ending, "the level HUD adds the ending");
            Assert.IsFalse(ending.IsOpen, "closed until the last map is won");
            found(ending);
        }

        private static Button FindButton(Component ending, string name)
        {
            foreach (Button button in ending.GetComponentsInChildren<Button>(true))
            {
                if (button.name == name) return button;
            }
            return null;
        }

        private static bool Clickable(Button button)
        {
            foreach (CanvasGroup group in button.GetComponentsInParent<CanvasGroup>(true))
            {
                if (!group.interactable || !group.blocksRaycasts) return false;
                if (group.ignoreParentGroups) break;
            }
            return button.IsInteractable();
        }

        [UnityTest]
        public IEnumerator Ending_FillsTheSerum_AndEndsOnTheDawn()
        {
            CampaignEnding ending = null;
            yield return LoadEnding(e => ending = e);
            ending.Play("42");
            Assert.IsTrue(ending.IsOpen);
            Assert.AreEqual(0f, ending.VialFill);
            Assert.IsFalse(Clickable(FindButton(ending, "MenuButton")), "no buttons mid-way");

            yield return Until(() => ending.IsFinished, 45f);
            Assert.IsTrue(ending.IsFinished, "the ending runs to its end on its own");
            Assert.AreEqual(1f, ending.VialFill, 1e-4f, "all five materials went into the serum");
            Assert.AreEqual("BÌNH MINH TRỞ LẠI", ending.TitleText);
            Assert.IsTrue(Clickable(FindButton(ending, "MenuButton")));
            Assert.IsTrue(Clickable(FindButton(ending, "ReplayButton")));
        }

        [UnityTest]
        public IEnumerator Click_SkipsToTheLastFrame()
        {
            CampaignEnding ending = null;
            yield return LoadEnding(e => ending = e);
            ending.Play("");
            yield return Seconds(0.5f);
            Assert.IsFalse(ending.IsFinished);
            ending.Skip();
            Assert.IsTrue(ending.IsFinished);
            Assert.IsTrue(Clickable(FindButton(ending, "MenuButton")));
        }

        [UnityTest]
        public IEnumerator Collection_ReplaysTheEnding_OnceTheCampaignIsDone()
        {
            CampaignSave.Clear();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(MenuPath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            MainMenu menu = Object.FindAnyObjectByType<MainMenu>();
            CollectionScreen collection = Object.FindAnyObjectByType<CollectionScreen>(FindObjectsInactive.Include);
            yield return Seconds(1.5f);
            // The menu takes no clicks while the loading gates (GateTransition) open on it.
            while (GateTransition.Busy) yield return null;
            menu.OpenCollection();
            yield return Seconds(1f);
            Button replay = FindButton(collection, "EndingButton");
            Assert.IsNotNull(replay, "the collection screen adds the button");
            Assert.IsFalse(replay.gameObject.activeInHierarchy, "hidden before the campaign is done");
            menu.CloseCollection();
            yield return Seconds(1f);

            foreach (string scene in CampaignSave.Campaign) CampaignSave.RecordCleared(scene);
            menu.OpenCollection();
            yield return Seconds(1f);
            Assert.IsTrue(replay.gameObject.activeInHierarchy, "shown once the last map is cleared");
            replay.onClick.Invoke();
            CampaignEnding ending = CampaignEnding.Showing;
            Assert.IsNotNull(ending);
            ending.Skip();
            Button close = FindButton(ending, "CloseButton");
            Assert.IsTrue(Clickable(close));
            close.onClick.Invoke();
            Assert.IsNull(CampaignEnding.Showing);
            yield return Seconds(0.6f);
            Assert.IsFalse(ending.IsOpen, "closed back to the collection screen");
        }
    }
}
#endif
