using NUnit.Framework;

namespace GuardianOfDawn.Tests
{
    // The ending's data: one cure material per campaign map, in campaign order, and only the last map ends the campaign.
    public class EndingDataTests
    {
        [Test]
        public void CureMaterials_OnePerCampaignMap_InOrder()
        {
            Assert.AreEqual(CampaignSave.Campaign.Length, CureMaterials.All.Count);
            for (int i = 0; i < CampaignSave.Campaign.Length; i++)
            {
                Assert.AreEqual(CampaignSave.Campaign[i], CureMaterials.All[i].Scene);
                Assert.AreEqual("NL" + (i + 1), CureMaterials.All[i].Code);
                Assert.IsFalse(string.IsNullOrEmpty(CureMaterials.All[i].Name));
            }
            Assert.AreEqual("NL5 · Tim sáp", CureMaterials.ForScene("Observatory")?.Label);
            Assert.IsNull(CureMaterials.ForScene("SampleScene"));
        }

        [Test]
        public void OnlyTheLastCampaignMap_IsFinal()
        {
            Assert.IsTrue(CampaignSave.IsFinalMap("Observatory"));
            foreach (string scene in new[] { "Outskirts", "Harbor", "OldTown", "WhitePlains", "SampleScene", "", null })
            {
                Assert.IsFalse(CampaignSave.IsFinalMap(scene), scene);
            }
        }
    }
}
