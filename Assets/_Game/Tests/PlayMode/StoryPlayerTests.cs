using System.Collections;
using GuardianOfDawn.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // The story player on a bare canvas: it starts on the chapter card, clicks finish the text then turn the
    // page, and both reaching the end and skipping call back once and remove it.
    public class StoryPlayerTests
    {
        private GameObject canvas;

        [SetUp]
        public void MakeCanvas()
        {
            this.canvas = new GameObject("Story Test Canvas", typeof(RectTransform), typeof(Canvas));
            this.canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        }

        [TearDown]
        public void RemoveCanvas() => Object.Destroy(this.canvas);

        private static IEnumerator Until(System.Func<bool> condition, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator Clicks_FinishTheText_ThenTurnThePage_ToTheEnd()
        {
            StoryScene story = StoryLibrary.AfterMap("Outskirts");
            int done = 0;
            StoryPlayer player = StoryPlayer.Play(this.canvas.transform, story, this.canvas.transform, () => done++);
            Assert.IsNotNull(player);
            Assert.AreSame(player, StoryPlayer.Showing);
            Assert.AreEqual(-1, player.Page, "the chapter card first");

            for (int i = 0; i < story.Pages.Length; i++)
            {
                yield return Until(() => player.Page == i, 5f);
                Assert.AreEqual(i, player.Page);
                Assert.AreEqual(story.Pages[i].text, player.BodyText);
                player.Next();
                yield return Until(() => player.Waiting, 2f);
                Assert.IsTrue(player.TextComplete, "a click shows the whole text");
                player.Next();
            }
            yield return Until(() => done > 0, 3f);
            yield return null;
            Assert.AreEqual(1, done);
            Assert.IsTrue(player == null, "removed itself");
            Assert.IsNull(StoryPlayer.Showing);
        }

        [UnityTest]
        public IEnumerator Skip_CallsBackOnce()
        {
            int done = 0;
            StoryPlayer player = StoryPlayer.Play(this.canvas.transform, StoryLibrary.OpeningScene, this.canvas.transform, () => done++);
            yield return new WaitForSecondsRealtime(0.3f);
            player.Skip();
            player.Skip();
            yield return Until(() => done > 0, 2f);
            yield return null;
            Assert.AreEqual(1, done);
            Assert.IsTrue(player == null);
        }

        [Test]
        public void NoStory_CallsBackAtOnce()
        {
            int done = 0;
            Assert.IsNull(StoryPlayer.Play(this.canvas.transform, null, null, () => done++));
            Assert.AreEqual(1, done);
        }
    }
}
