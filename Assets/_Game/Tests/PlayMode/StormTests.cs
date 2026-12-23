using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // Solar storm schedule and bolts, light strikes, reflective plating (GDD 4.4, 4.11; quick spec Q4).
    public class StormTests : GameplayTestBase
    {
        private const int Seed = 1234;

        // ── schedule ──

        [Test]
        public void Decide_BlockedDays_NeverHaveAStorm()
        {
            for (int run = 0; run < 500; run++)
            {
                var schedule = new StormScheduler(1f, new[] { 6, 12 });
                var random = new System.Random(run);
                for (int day = 1; day <= 12; day++) schedule.Decide(day, random);

                Assert.IsFalse(schedule.HasStorm(6), $"run {run}");
                Assert.IsFalse(schedule.HasStorm(12), $"run {run}");
            }
        }

        [Test]
        public void Decide_AfterAStorm_TwoDaysWithoutStorm()
        {
            var schedule = new StormScheduler(1f, new int[0], cooldownDays: 2);
            var random = new System.Random(Seed);

            bool[] storms = Enumerable.Range(1, 7).Select(day => schedule.Decide(day, random)).ToArray();

            CollectionAssert.AreEqual(new[] { true, false, false, true, false, false, true }, storms);
        }

        [Test]
        public void Decide_BlockedDay_DoesNotStartTheCooldown()
        {
            var schedule = new StormScheduler(1f, new[] { 1 }, cooldownDays: 2);
            var random = new System.Random(Seed);

            Assert.IsFalse(schedule.Decide(1, random));
            Assert.IsTrue(schedule.Decide(2, random));
        }

        [Test]
        public void Decide_SameDayTwice_KeepsTheFirstAnswer()
        {
            var schedule = new StormScheduler(0.5f, new int[0]);
            var random = new System.Random(Seed);

            bool first = schedule.Decide(3, random);
            for (int i = 0; i < 20; i++) Assert.AreEqual(first, schedule.Decide(3, random));
        }

        [Test]
        public void Decide_ManyRuns_StormRateNearTheChanceOnFreeDays()
        {
            // Day 1 is never in a cooldown, so its storm rate is the plain chance.
            int storms = 0;
            const int runs = 4000;
            for (int run = 0; run < runs; run++)
            {
                var schedule = new StormScheduler(0.15f, new[] { 6, 12 });
                if (schedule.Decide(1, new System.Random(run))) storms++;
            }
            Assert.AreEqual(0.15, storms / (double)runs, 0.02);
        }

        [Test]
        public void ChanceFor_BlockedOrCoolingDown_IsZero()
        {
            var schedule = new StormScheduler(1f, new[] { 6 });
            schedule.Decide(3, new System.Random(Seed));

            Assert.AreEqual(0f, schedule.ChanceFor(6));
            Assert.AreEqual(0f, schedule.ChanceFor(4));
            Assert.AreEqual(1f, schedule.ChanceFor(7));
        }

        // ── strikes and plating ──

        [Test]
        public void StormBolt_FirstHit_CracksButKeepsWorking()
        {
            Structure tower = MakeStructure<SingleShot>(UpgradableDef(), Vector2.zero);
            tower.Upgrade();

            LightStrike.Hit(tower);

            Assert.AreEqual(StructureState.Active, tower.State);
            Assert.IsTrue(tower.IsCracked);
            Assert.AreEqual(1, tower.Tier, "a cracked structure keeps its tier");
        }

        [Test]
        public void StormBolt_SecondHit_Destroys()
        {
            Structure tower = MakeStructure<SingleShot>(UpgradableDef(), Vector2.zero);

            LightStrike.Hit(tower);
            LightStrike.Hit(tower);

            Assert.AreEqual(StructureState.Rubble, tower.State);
            Assert.IsFalse(tower.IsCracked);
        }

        [Test]
        public void StormBolt_WithPlating_TakesThreeHits()
        {
            Structure tower = MakeStructure<SingleShot>(UpgradableDef(), Vector2.zero);
            ResearchState.Active = new ResearchState(new[] { ResearchState.ReflectivePlating });

            LightStrike.Hit(tower);
            Assert.AreEqual(StructureState.Overheated, tower.State);
            LightStrike.Hit(tower);
            Assert.AreEqual(StructureState.Overheated, tower.State);
            Assert.IsTrue(tower.IsCracked);
            LightStrike.Hit(tower);

            Assert.AreEqual(StructureState.Rubble, tower.State);
        }

        [Test]
        public void WaxBeam_StillDestroysInOneHit()
        {
            Structure tower = MakeStructure<SingleShot>(UpgradableDef(), Vector2.zero);

            LightStrike.Hit(tower, new Vector2(3f, 3f));

            Assert.AreEqual(StructureState.Rubble, tower.State);
        }

        [Test]
        public void Rebuild_ClearsTheCracks()
        {
            Structure tower = MakeStructure<SingleShot>(UpgradableDef(), Vector2.zero);
            LightStrike.Hit(tower);
            LightStrike.Hit(tower);

            tower.Rebuild();
            LightStrike.Hit(tower);

            Assert.AreEqual(StructureState.Active, tower.State, "a rebuilt structure takes two bolts again");
        }

        [Test]
        public void HitByLight_WithoutPlating_DestroysAndDropsTheTier()
        {
            Structure tower = MakeStructure<SingleShot>(UpgradableDef(), Vector2.zero);
            tower.Upgrade();

            tower.HitByLight(false);

            Assert.AreEqual(StructureState.Rubble, tower.State);
            Assert.AreEqual(0, tower.Tier);
        }

        [Test]
        public void HitByLight_WithPlating_OverheatsAndKeepsTheTier()
        {
            Structure tower = MakeStructure<SingleShot>(UpgradableDef(), Vector2.zero);
            tower.Upgrade();

            tower.HitByLight(true);

            Assert.AreEqual(StructureState.Overheated, tower.State);
            Assert.AreEqual(1, tower.Tier);
            Assert.IsFalse(tower.IsActive);
        }

        [Test]
        public void HitByLight_OverheatedHitAgain_IsDestroyed()
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), Vector2.zero);
            tower.HitByLight(true);

            tower.HitByLight(true);

            Assert.AreEqual(StructureState.Rubble, tower.State);
        }

        [Test]
        public void CoolDown_Overheated_WorksAgain()
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), Vector2.zero);
            tower.HitByLight(true);

            tower.CoolDown();

            Assert.AreEqual(StructureState.Active, tower.State);
        }

        [UnityTest]
        public IEnumerator Overheated_AfterFiveSeconds_FiresAgain()
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), Vector2.zero);
            tower.HitByLight(true);
            float scale = Time.timeScale;
            Time.timeScale = 10f;
            try
            {
                yield return new WaitForSeconds(Structure.OverheatSeconds * 0.8f);
                Assert.AreEqual(StructureState.Overheated, tower.State, "still cooling before the five seconds are up");

                yield return new WaitForSeconds(Structure.OverheatSeconds * 0.4f);

                Assert.AreEqual(StructureState.Active, tower.State);
            }
            finally
            {
                Time.timeScale = scale;
            }
        }

        [Test]
        public void Plating_CooledDownSameDay_DoesNotShieldAgain()
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), Vector2.zero);
            tower.HitByLight(true);
            tower.CoolDown();

            tower.HitByLight(true);

            Assert.AreEqual(StructureState.Rubble, tower.State, "the plating only saves the first hit of the day");
        }

        [Test]
        public void Plating_AfterTheNight_ShieldsAgain()
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), Vector2.zero);
            tower.HitByLight(true);
            tower.RestForNight();

            tower.HitByLight(true);

            Assert.AreEqual(StructureState.Overheated, tower.State);
        }

        [Test]
        public void LightStrike_ReflectivePlatingResearched_Overheats()
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), Vector2.zero);
            ResearchState.Active = new ResearchState(new[] { ResearchState.ReflectivePlating });

            LightStrike.Hit(tower);

            Assert.AreEqual(StructureState.Overheated, tower.State);
        }

        [Test]
        public void LightStrike_SunRodInRange_TakesTheHit()
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), Vector2.zero);
            Structure rod = MakeStructure<LightningRod>(StructDef(2.5f, 1f, 0f), new Vector2(1f, 0f));

            Structure hit = LightStrike.Hit(tower);

            Assert.AreSame(rod, hit);
            Assert.AreEqual(StructureState.Active, tower.State);
            Assert.AreEqual(StructureState.Rubble, rod.State);
        }

        [Test]
        public void LightStrike_RaisesStruck_WithTheRedirectedHitAndTheSource()
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), Vector2.zero);
            Structure rod = MakeStructure<LightningRod>(StructDef(2.5f, 1f, 0f), new Vector2(1f, 0f));
            Structure aimed = null, hit = null;
            Vector2? source = null;
            void OnStruck(Structure a, Structure h, Vector2? s) { aimed = a; hit = h; source = s; }

            LightStrike.Struck += OnStruck;
            try
            {
                LightStrike.Hit(tower, new Vector2(4f, 2f));
            }
            finally
            {
                LightStrike.Struck -= OnStruck;
            }

            Assert.AreSame(tower, aimed);
            Assert.AreSame(rod, hit, "the presentation draws the bolt to the sun rod that took it");
            Assert.AreEqual(new Vector2(4f, 2f), source);
        }

        [UnityTest]
        public IEnumerator SolarStorm_MarksThenStrikesAfterTheWarning()
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), Vector2.zero);
            var go = Track(new GameObject("Storm"));
            SolarStorm storm = go.AddComponent<SolarStorm>();
            SetField(storm, "twoTargetChance", 0f);

            storm.Begin(0.1f, 0.3f, new System.Random(Seed));
            yield return Until(() => storm.IsMarking, 1f);
            Assert.AreSame(tower, storm.Targets[0]);
            Assert.AreEqual(StructureState.Active, tower.State, "not before the warning ends");

            yield return Until(() => !storm.IsMarking, 1f);
            Assert.AreEqual(StructureState.Active, tower.State, "the first bolt only cracks it");
            Assert.IsTrue(tower.IsCracked);

            yield return Until(() => !storm.IsArmed, 3f);
            Assert.AreEqual(StructureState.Rubble, tower.State, "a later round of the same storm destroys it");
        }

        [UnityTest]
        public IEnumerator SolarStorm_NoStructures_FallsHarmlessly()
        {
            var go = Track(new GameObject("Storm"));
            SolarStorm storm = go.AddComponent<SolarStorm>();
            bool struck = false;
            storm.Struck += hit => struck = hit.Count == 0;

            storm.Begin(0.05f, 0.1f, new System.Random(Seed));
            yield return Until(() => !storm.IsArmed, 2f);

            Assert.IsTrue(struck);
        }

        private StructureDefinition UpgradableDef()
        {
            StructureDefinition definition = StructDef(3f, 0.5f, 1f);
            SetField(definition, "upgrades", new[] { new StructureUpgrade(10, 3f, 0.5f, 2f) });
            return definition;
        }
    }
}
