using System.Collections;
using GuardianOfDawn.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // The cure item screen on a bare canvas: every campaign map has its picture, closing calls back once and
    // removes it, and a map without an item goes straight on.
    public class CureItemScreenTests
    {
        private GameObject canvas;

        [SetUp]
        public void MakeCanvas()
        {
            this.canvas = new GameObject("Cure Item Test Canvas", typeof(RectTransform), typeof(Canvas));
            this.canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        }

        [TearDown]
        public void RemoveCanvas() => Object.Destroy(this.canvas);

        [Test]
        public void EveryMaterial_AndTheSerum_HasAPicture()
        {
            foreach (CureMaterials.Material material in CureMaterials.All)
            {
                Assert.IsNotNull(CureItemScreen.Picture(material.Code), material.Code);
                Assert.IsNotEmpty(material.About, material.Code);
            }
            Assert.IsNotNull(CureItemScreen.Picture("Serum"));
        }

        [UnityTest]
        public IEnumerator Close_CallsBackOnce_AndRemovesIt()
        {
            int done = 0;
            CureItemScreen screen = CureItemScreen.Play(this.canvas.transform, CureMaterials.ForScene("Harbor"), this.canvas.transform, null, () => done++);
            Assert.AreSame(screen, CureItemScreen.Showing);
            Assert.AreEqual("NƯỚC VỰC SÂU", screen.transform.Find("Panel/Picture/Words/Name").GetComponent<TMP_Text>().text);
            screen.Close();
            yield return null;
            Assert.IsTrue(screen != null, "the click that ended the scene before does not close it");

            yield return new WaitForSecondsRealtime(1.2f);
            screen.Close();
            screen.Close();
            float end = Time.realtimeSinceStartup + 2f;
            while (done == 0 && Time.realtimeSinceStartup < end) yield return null;
            yield return null;
            Assert.AreEqual(1, done);
            Assert.IsTrue(screen == null, "removed itself");
            Assert.IsNull(CureItemScreen.Showing);
        }

        [Test]
        public void NoMaterial_CallsBackAtOnce()
        {
            int done = 0;
            Assert.IsNull(CureItemScreen.Play(this.canvas.transform, CureMaterials.ForScene("SampleScene"), null, null, () => done++));
            Assert.AreEqual(1, done);
        }
    }
}
