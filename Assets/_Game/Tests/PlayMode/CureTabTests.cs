#if UNITY_EDITOR
using System.Collections;
using GuardianOfDawn.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace GuardianOfDawn.Tests
{
    // Integration: the collection's third tab shows how far the cure has come. A material is found once its map
    // is cleared; the serum's page shows the vial until all five are in, then the finished serum.
    public class CureTabTests : GameplayTestBase
    {
        private const string MenuPath = "Assets/Scenes/Menus/MainMenu.unity";

        private string campaign;
        private bool armed;

        [SetUp]
        public void StashCampaign()
        {
            this.campaign = PlayerPrefs.GetString(CampaignSave.SaveKey, null);
            this.armed = DemoMode.Armed;
            DemoMode.Armed = false;
        }

        [TearDown]
        public void RestoreCampaign()
        {
            DemoMode.Armed = this.armed;
            if (this.campaign != null) PlayerPrefs.SetString(CampaignSave.SaveKey, this.campaign);
            else PlayerPrefs.DeleteKey(CampaignSave.SaveKey);
        }

        [UnityTearDown]
        public IEnumerator UnloadMenu()
        {
            Scene empty = SceneManager.CreateScene("Empty After Cure Tab Test " + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != empty && scene.isLoaded && scene.path == MenuPath) yield return SceneManager.UnloadSceneAsync(scene);
            }
            yield return null;
        }

        private static Button FindButton(Component under, string name)
        {
            foreach (Button button in under.GetComponentsInChildren<Button>(true))
            {
                if (button.name == name) return button;
            }
            return null;
        }

        private static string Label(Button button) => button.GetComponentInChildren<TMP_Text>(true).text;

        [UnityTest]
        public IEnumerator CureTab_ShowsHowFarTheCureHasCome()
        {
            CampaignSave.Clear();
            CampaignSave.RecordCleared("Outskirts");
            CampaignSave.RecordCleared("Harbor");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(MenuPath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            MainMenu menu = Object.FindAnyObjectByType<MainMenu>();
            CollectionScreen collection = Object.FindAnyObjectByType<CollectionScreen>(FindObjectsInactive.Include);
            yield return Seconds(1.5f);
            menu.OpenCollection();
            yield return Seconds(1f);
            Assert.IsFalse(collection.ShowingCure, "the screen opens on the towers");
            Transform firstCard = collection.transform.Find("Detail/Level 1");
            Assert.IsTrue(firstCard.gameObject.activeSelf);

            Button tab = FindButton(collection, "CureTab");
            Assert.IsNotNull(tab, "the collection adds the tab");
            tab.onClick.Invoke();
            Assert.IsTrue(collection.ShowingCure);
            Assert.AreEqual(0, collection.CureIndex, "the serum first");
            Assert.AreEqual(2, collection.CureCount);
            Assert.AreEqual(CureMaterials.All.Count + 1, collection.CureRows.Count, "the serum and one row a material");
            StringAssert.Contains("2 / 5", Label(collection.CureRows[0]));
            StringAssert.Contains("ĐÃ CÓ", Label(collection.CureRows[1]));
            StringAssert.Contains("ĐÃ CÓ", Label(collection.CureRows[2]));
            StringAssert.Contains("KHÓA", Label(collection.CureRows[3]));
            Assert.IsFalse(collection.SerumShown, "not all five yet");
            Assert.IsFalse(firstCard.gameObject.activeSelf, "the level cards give way to the picture");
            yield return Seconds(0.5f);

            collection.CureRows[1].onClick.Invoke();
            Assert.AreEqual(1, collection.CureIndex);
            collection.CureRows[4].onClick.Invoke();
            Assert.AreEqual(4, collection.CureIndex, "a locked material can be looked at too");
            yield return Seconds(0.3f);

            FindButton(collection, "TowerTab").onClick.Invoke();
            Assert.IsFalse(collection.ShowingCure);
            Assert.IsTrue(firstCard.gameObject.activeSelf, "the towers' cards are back");

            menu.CloseCollection();
            yield return Seconds(1f);
            foreach (string scene in CampaignSave.Campaign) CampaignSave.RecordCleared(scene);
            menu.OpenCollection();
            yield return Seconds(1f);
            tab.onClick.Invoke();
            Assert.AreEqual(CureMaterials.All.Count, collection.CureCount);
            StringAssert.Contains("5 / 5", Label(collection.CureRows[0]));
            Assert.IsTrue(collection.SerumShown, "all five make the serum");
            yield return Seconds(0.5f);
        }

        [Test]
        public void EveryLand_HasItsPicture()
        {
            foreach (CureMaterials.Material material in CureMaterials.All)
            {
                Assert.IsNotNull(CureItemScreen.Picture("Land_" + material.Scene), material.Scene);
            }
        }
    }
}
#endif
