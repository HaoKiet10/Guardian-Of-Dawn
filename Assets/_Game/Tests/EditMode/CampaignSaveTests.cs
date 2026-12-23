using System.IO;
using System.Linq;
using GuardianOfDawn.Editor;
using NUnit.Framework;
using UnityEngine;

namespace GuardianOfDawn.Tests
{
    // The campaign save behind "Tiếp tục" and the campaign map's open cards (CampaignSave): what a win and a
    // map start write, where "Tiếp tục" goes, what a new campaign forgets, and that a broken save never blocks
    // the menu. The player's real save and squads are put back after each test.
    public class CampaignSaveTests
    {
        private string savedCampaign;
        private string savedRoster;

        [SetUp]
        public void SetUp()
        {
            this.savedCampaign = PlayerPrefs.HasKey(CampaignSave.SaveKey) ? PlayerPrefs.GetString(CampaignSave.SaveKey) : null;
            this.savedRoster = PlayerPrefs.HasKey(SquadRoster.SaveKey) ? PlayerPrefs.GetString(SquadRoster.SaveKey) : null;
            PlayerPrefs.DeleteKey(CampaignSave.SaveKey);
            PlayerPrefs.DeleteKey(SquadRoster.SaveKey);
        }

        [TearDown]
        public void TearDown()
        {
            Restore(CampaignSave.SaveKey, this.savedCampaign);
            Restore(SquadRoster.SaveKey, this.savedRoster);
            PlayerPrefs.Save();
        }

        private static void Restore(string key, string value)
        {
            if (value != null) PlayerPrefs.SetString(key, value);
            else PlayerPrefs.DeleteKey(key);
        }

        [Test]
        public void NoSave_FreshCampaign_ContinueIsFirstMap()
        {
            Assert.That(CampaignSave.HasSave, Is.False);
            Assert.That(CampaignSave.Load().cleared, Is.Empty);
            Assert.That(CampaignSave.ContinueScene(), Is.EqualTo("Outskirts"));
        }

        [Test]
        public void MenuReadsTheSameKey()
        {
            Assert.That(GuardianOfDawn.UI.MainMenu.SaveKey, Is.EqualTo(CampaignSave.SaveKey));
        }

        [Test]
        public void RecordStarted_WritesSave_AndContinueReturnsToThatMap()
        {
            CampaignSave.RecordStarted("Outskirts");

            Assert.That(CampaignSave.HasSave, Is.True, "starting a campaign map shows Tiếp tục");
            Assert.That(CampaignSave.Load().lastPlayed, Is.EqualTo("Outskirts"));
            Assert.That(CampaignSave.ContinueScene(), Is.EqualTo("Outskirts"));
        }

        [Test]
        public void RecordStartedAndCleared_IgnoreScenesOutsideTheCampaign()
        {
            CampaignSave.RecordStarted("SampleScene");
            CampaignSave.RecordCleared("SampleScene");

            Assert.That(CampaignSave.HasSave, Is.False);
        }

        [Test]
        public void RecordCleared_MarksTheMap_AndContinueGoesToTheNextMap()
        {
            CampaignSave.RecordStarted("Outskirts");
            CampaignSave.RecordCleared("Outskirts");

            Assert.That(CampaignSave.IsCleared("Outskirts"), Is.True);
            Assert.That(CampaignSave.IsCleared("Harbor"), Is.False);
            Assert.That(CampaignSave.ContinueScene(), Is.EqualTo("Harbor"));
        }

        [Test]
        public void RecordCleared_Twice_KeepsOneEntry()
        {
            CampaignSave.RecordCleared("Harbor");
            CampaignSave.RecordCleared("Harbor");

            Assert.That(CampaignSave.Load().cleared.Count(scene => scene == "Harbor"), Is.EqualTo(1));
        }

        [Test]
        public void LostMap_KeepsProgress_AndContinueRetriesIt()
        {
            CampaignSave.RecordCleared("Outskirts");
            CampaignSave.RecordCleared("Harbor");
            // OldTown started, then lost or left: nothing more is written.
            CampaignSave.RecordStarted("OldTown");

            Assert.That(CampaignSave.Load().cleared, Is.EquivalentTo(new[] { "Outskirts", "Harbor" }));
            Assert.That(CampaignSave.ContinueScene(), Is.EqualTo("OldTown"));
        }

        [Test]
        public void ReplayingAClearedMap_ContinueStillGoesToTheFirstUnclearedMap()
        {
            CampaignSave.RecordCleared("Outskirts");
            CampaignSave.RecordCleared("Harbor");
            CampaignSave.RecordStarted("Outskirts");

            Assert.That(CampaignSave.ContinueScene(), Is.EqualTo("OldTown"));
        }

        [Test]
        public void AllCleared_ContinueGoesToTheLastMapPlayed()
        {
            foreach (string scene in CampaignSave.Campaign) CampaignSave.RecordCleared(scene);
            CampaignSave.RecordStarted("WhitePlains");

            Assert.That(CampaignSave.ContinueScene(), Is.EqualTo("WhitePlains"));
        }

        [Test]
        public void ContinueScene_FollowsTheGivenOrder()
        {
            CampaignSave.RecordCleared("Outskirts");

            Assert.That(CampaignSave.ContinueScene(new[] { "Outskirts", "OldTown", "Harbor" }), Is.EqualTo("OldTown"));
        }

        [Test]
        public void NextAfter_FollowsCampaignOrder_AndIsEmptyAfterTheLastMap()
        {
            Assert.That(CampaignSave.NextAfter("Outskirts"), Is.EqualTo("Harbor"));
            Assert.That(CampaignSave.NextAfter("WhitePlains"), Is.EqualTo("Observatory"));
            Assert.That(CampaignSave.NextAfter("Observatory"), Is.Empty);
            Assert.That(CampaignSave.NextAfter("SampleScene"), Is.Empty);
        }

        [Test]
        public void Clear_ForgetsProgress_ButKeepsTheSquads()
        {
            CampaignSave.RecordCleared("Outskirts");
            PlayerPrefs.SetString(SquadRoster.SaveKey, "{\"squads\":[{\"type\":\"Warden\",\"xp\":5}]}");

            CampaignSave.Clear();

            Assert.That(CampaignSave.HasSave, Is.False);
            Assert.That(CampaignSave.ContinueScene(), Is.EqualTo("Outskirts"));
            Assert.That(SquadRoster.Load().Count, Is.EqualTo(1));
        }

        [Test]
        public void StartNew_ForgetsProgressAndSquads()
        {
            CampaignSave.RecordCleared("Outskirts");
            PlayerPrefs.SetString(SquadRoster.SaveKey, "{\"squads\":[{\"type\":\"Warden\",\"xp\":5}]}");

            CampaignSave.StartNew();

            Assert.That(CampaignSave.HasSave, Is.False);
            Assert.That(SquadRoster.Load(), Is.Empty);
        }

        [Test]
        public void CorruptedSave_LoadsAsFreshCampaign()
        {
            PlayerPrefs.SetString(CampaignSave.SaveKey, "{not json at all");

            CampaignSave.Progress progress = CampaignSave.Load();

            Assert.That(progress.cleared, Is.Empty);
            Assert.That(progress.lastPlayed, Is.Empty);
            Assert.That(CampaignSave.ContinueScene(), Is.EqualTo("Outskirts"));
        }

        [Test]
        public void CorruptedSave_IsReplacedByTheNextWrite()
        {
            PlayerPrefs.SetString(CampaignSave.SaveKey, "{not json at all");

            CampaignSave.RecordCleared("Outskirts");

            Assert.That(CampaignSave.IsCleared("Outskirts"), Is.True);
        }

        [Test]
        public void SaveFromANewerVersion_LoadsAsFreshCampaign()
        {
            PlayerPrefs.SetString(CampaignSave.SaveKey, "{\"version\":" + (CampaignSave.Version + 1) + ",\"cleared\":[\"Outskirts\"],\"lastPlayed\":\"Harbor\"}");

            Assert.That(CampaignSave.Load().cleared, Is.Empty);
        }

        [Test]
        public void SavedJson_CarriesTheVersion()
        {
            CampaignSave.RecordCleared("Outskirts");

            StringAssert.Contains("\"version\":" + CampaignSave.Version, PlayerPrefs.GetString(CampaignSave.SaveKey));
        }

        // CampaignSave.Campaign is written out by hand for runtime; it must match the maps' layout ids.
        [Test]
        public void CampaignOrder_MatchesTheMapLayouts()
        {
            string[] fromLayouts = MapLayout.AllFolders()
                .Select(folder => (id: MapLayout.Load(folder).Id, scene: Path.GetFileName(folder.TrimEnd('/'))))
                .OrderBy(map => map.id)
                .Select(map => map.scene)
                .ToArray();

            Assert.That(CampaignSave.Campaign, Is.EqualTo(fromLayouts));
        }

        // Squads do not carry over between maps: no campaign map loads or saves the squad roster.
        [Test]
        public void EveryCampaignMap_StartsWithoutCarriedSquads()
        {
            foreach (string map in CampaignSave.Campaign)
            {
                string scene = File.ReadAllText("Assets/Scenes/" + map + "/" + map + ".unity");
                Assert.That(scene, Does.Contain("useRoster: 0"), map);
                Assert.That(scene, Does.Not.Contain("useRoster: 1"), map);
            }
        }
    }
}
