using NUnit.Framework;

namespace GuardianOfDawn.Tests
{
    // The story library: the opening and the scenes after map 1 and map 5 are there, each with pictures and text.
    public class StoryDataTests
    {
        [Test]
        public void Library_HasTheOpening_AndTheScenesAfterMap1AndMap5()
        {
            StoryLibrary library = StoryLibrary.Instance;
            Assert.IsNotNull(library, "Resources/StoryLibrary");
            AssertFilled(library.Opening, "opening");
            AssertFilled(library.After("Outskirts"), "after Outskirts");
            AssertFilled(library.After("Observatory"), "after Observatory");
            Assert.IsNull(library.After("SampleScene"));
        }

        [Test]
        public void EveryListedScene_IsACampaignMap()
        {
            foreach (string scene in CampaignSave.Campaign)
            {
                StoryScene story = StoryLibrary.AfterMap(scene);
                if (story != null) AssertFilled(story, scene);
            }
        }

        private static void AssertFilled(StoryScene story, string what)
        {
            Assert.IsNotNull(story, what);
            Assert.IsFalse(string.IsNullOrEmpty(story.Title), what + ": title");
            Assert.That(story.Pages.Length, Is.GreaterThan(0), what + ": pages");
            Assert.IsNotNull(story.Pages[0].backdrop, what + ": the first page needs a picture");
            foreach (StoryScene.Page page in story.Pages) Assert.IsFalse(string.IsNullOrEmpty(page.text), what + ": page text");
        }
    }
}
