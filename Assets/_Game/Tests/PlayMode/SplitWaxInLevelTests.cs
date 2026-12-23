#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // The wax a Sáp bào tử bursts into belong to the level like the ones it sends out itself:
    // same health and speed scaling, and killing them pays out.
    public class SplitWaxInLevelTests : GameplayTestBase
    {
        private const string WaxPrefabPath = "Assets/_Game/Prefabs/Wax/Wax.prefab";

        private WaxDefinition childDef;
        private LevelRun run;

        private IEnumerator BurstASporeOnDayOne()
        {
            this.childDef = WaxDef(maxHp: 5f, speed: 1f);
            SetField(this.childDef, "resourceDrop", 3);
            SetField(this.childDef, "sampleTier", 1);
            WaxDefinition spore = WaxDef(maxHp: 20f, speed: 1f,
                traits: Trait<SplitOnDeath>(("spawnDefinition", this.childDef), ("count", 3), ("spread", 0.1f)));
            SetField(spore, "resourceDrop", 0);
            SetField(spore, "sampleTier", 0);

            LevelDefinition level = Track(ScriptableObject.CreateInstance<LevelDefinition>());
            var entry = new LevelDefinition.WaveEntry { wax = spore, count = 1, groupSize = 1 };
            SetField(level, "days", new[] { new LevelDefinition.Day { healthScale = 2f, entries = new[] { entry } }, new LevelDefinition.Day() });
            SetField(level, "wallLevels", new[] { new LevelDefinition.WallLevel { label = "Wall", maxHp = 100f } });
            SetField(level, "startResources", 100);
            SetField(level, "dropScale", 1f);
            SetField(level, "dayClearBonus", 0);
            SetField(level, "dayClearBonusPerDay", 0);
            SetField(level, "stormChance", 0f);
            SetField(level, "startingResearch", new string[0]);
            SetField(level, "researchNodes", new ResearchNode[0]);

            Wall wall = MakeWall(new Vector2(0f, -20f));
            var go = new GameObject("Test Level");
            go.SetActive(false);
            this.run = go.AddComponent<LevelRun>();
            SetField(this.run, "definition", level);
            SetField(this.run, "wall", wall);
            SetField(this.run, "routes", new[] { MakePath(wall, new Vector2(0f, 20f), new Vector2(0f, -20f)) });
            SetField(this.run, "plots", new BuildPlot[0]);
            SetField(this.run, "waxPrefab", AssetDatabase.LoadAssetAtPath<Wax>(WaxPrefabPath));
            SetField(this.run, "waxSpeedScale", 0.5f);
            go.SetActive(true);
            Track(go);
            yield return null;

            this.run.BeginDay();
            yield return Until(() => WaxRegistry.Waxes.Count == 1, 2f);
            yield return null;
            WaxRegistry.Waxes[0].TakeHit(new Hit(1000f, DamageType.Bullet, Vector2.down));
            yield return null;
            yield return null;
            Assert.AreEqual(3, WaxRegistry.Waxes.Count, "test setup: the spore should have burst into 3");
        }

        [UnityTest]
        public IEnumerator SplitWax_TakeTheDaysHealthAndTheMapsSpeed()
        {
            yield return BurstASporeOnDayOne();

            Wax child = WaxRegistry.Waxes[0];
            Assert.AreEqual(10f, child.MaxHp, 0.001f, "day health scale x2");
            Assert.AreEqual(10f, child.Hp, 0.001f, "starts at full health");
            float from = child.DistanceTraveled;
            float start = Time.time;
            yield return Seconds(0.5f);
            Assert.AreEqual(0.5f * (Time.time - start), child.DistanceTraveled - from, 0.05f, "map speed scale x0.5");
        }

        [UnityTest]
        public IEnumerator SplitWax_Killed_PayOutLikeAnyOther()
        {
            yield return BurstASporeOnDayOne();
            Assert.AreEqual(1, this.run.Kills, "only the spore so far");

            foreach (Wax child in WaxRegistry.Waxes.ToList()) child.TakeHit(new Hit(1000f, DamageType.Bullet, Vector2.down));

            Assert.AreEqual(4, this.run.Kills);
            Assert.AreEqual(109, this.run.Resources, "3 wax x 3 resources");
            Assert.AreEqual(3, this.run.Samples(1), "one tier 1 sample each");
        }
    }
}
#endif
