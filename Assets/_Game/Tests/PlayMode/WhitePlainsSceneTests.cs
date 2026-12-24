#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // Integration: the built map 4 scene as the player opens it (production/plans/map-4-white-plains.md).
    public class WhitePlainsSceneTests : GameplayTestBase
    {
        private const string ScenePath = "Assets/Scenes/WhitePlains/WhitePlains.unity";

        private Scene loaded;

        [UnityTearDown]
        public IEnumerator UnloadScene()
        {
            if (this.loaded.IsValid() && this.loaded.isLoaded) yield return SceneManager.UnloadSceneAsync(this.loaded);
        }

        private IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            this.loaded = SceneManager.GetSceneByPath(ScenePath);
            yield return null;
            yield return null;
        }

        private T Find<T>() where T : Component =>
            this.loaded.GetRootGameObjects().Select(root => root.GetComponentInChildren<T>(true)).FirstOrDefault(c => c != null);

        [UnityTest]
        public IEnumerator Scene_Play_StartsAtNightOfDayOneOfTwelve()
        {
            yield return Load();
            LevelRun run = Find<LevelRun>();

            Assert.IsNotNull(run, "no LevelRun");
            Assert.AreEqual(LevelPhase.Night, run.Phase);
            Assert.AreEqual(1, run.Day);
            Assert.AreEqual(12, run.DayCount);
            Assert.AreEqual(10, run.Plots.Count);
        }

        [UnityTest]
        public IEnumerator Scene_Play_HasStormsResearchAndTheSunRod()
        {
            yield return Load();
            LevelRun run = Find<LevelRun>();
            LevelDefinition level = run.Definition;

            Assert.IsNotNull(run.Storm, "no SolarStorm on the level");
            Assert.AreEqual(0.3f, level.StormChance, 1e-4f);
            CollectionAssert.AreEquivalent(new[] { 6, 12 }, level.StormFreeDays);
            // Giáp phản quang and Xưởng dã chiến; the piercing cannon (R24) is the Observatory's.
            CollectionAssert.AreEquivalent(new[] { "R14", "R17" }, level.ResearchNodes.Select(n => n.Id));
            Assert.IsTrue(level.BuildOptions.Any(o => o.prefab != null && o.prefab.GetComponent<LightningRod>() != null), "no Cột thu sáng to build");
            Assert.IsTrue(run.Research.Has(ResearchState.SunRod), "starts with research from maps 1-3");
        }

        [UnityTest]
        public IEnumerator Scene_Play_LastDayBringsTheLivingPrismWithItsSkills()
        {
            yield return Load();
            LevelRun run = Find<LevelRun>();

            WaxDefinition boss = run.Definition.Days[11].entries.Select(e => e.wax).FirstOrDefault(w => w != null && w.IsBoss);
            Assert.IsNotNull(boss, "no boss on day 12");
            Assert.AreEqual("Lăng Kính Sống", boss.DisplayName);
            Assert.IsTrue(boss.Traits.Any(t => t is Convergence), "Hội tụ");
            Assert.IsTrue(boss.Traits.Any(t => t is MultiFocus), "Hội tụ đa điểm");
            Assert.IsTrue(boss.Traits.Any(t => t is Mirror), "Da gương");
            Assert.IsTrue(boss.Traits.Any(t => t is OpenCore), "Mở lõi");
        }
    }
}
#endif
