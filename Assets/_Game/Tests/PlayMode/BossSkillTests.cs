using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // The boss skills of GDD 5.3 one by one, on a straight road.
    public class BossSkillTests : GameplayTestBase
    {
        private Wall wall;

        private Wax Boss(WaxTrait trait, float hp = 100f, float speed = 1f, float length = 40f)
        {
            this.wall = MakeWall(new Vector2(length, 0f));
            return SpawnWax(WaxDef(maxHp: hp, speed: speed, wallDps: 0f, traits: trait), MakePath(this.wall, Vector2.zero, new Vector2(length, 0f)));
        }

        private static Hit Shot(float amount, bool bySquad = false) => new Hit(amount, DamageType.Bullet, Vector2.left, bySquad);

        private SummonBrood Brood(WaxDefinition kind) => Trait<SummonBrood>(("skill", WaxSkill.Shed), ("thresholds", new[] { 0.66f, 0.33f }), ("windUp", 0.3f),
            ("groups", new[] { new SummonBrood.Group { wax = kind, min = 3, max = 3 } }));

        [UnityTest]
        public IEnumerator Brood_ComesOncePerMark_AfterTheWarning()
        {
            WaxDefinition small = WaxDef(maxHp: 5f);
            Wax boss = Boss(Brood(small));
            yield return null;
            yield return null;

            boss.TakeHit(Shot(40f));
            yield return null;
            Assert.AreEqual(WaxSkill.Shed, boss.Skill);
            Assert.AreEqual(1, WaxRegistry.Waxes.Count, "warned first");
            yield return Seconds(0.5f);
            Assert.AreEqual(3, WaxRegistry.Waxes.Count(w => w.Definition == small));
            boss.TakeHit(Shot(5f));
            yield return Seconds(0.5f);
            Assert.AreEqual(3, WaxRegistry.Waxes.Count(w => w.Definition == small), "the same mark again");
            boss.TakeHit(Shot(30f));
            yield return Seconds(0.5f);
            Assert.AreEqual(6, WaxRegistry.Waxes.Count(w => w.Definition == small));
        }

        [UnityTest]
        public IEnumerator ShowsEverySkill_OneHugeHit_StillShowsBothMarksBeforeItDies()
        {
            WaxDefinition small = WaxDef(maxHp: 5f);
            Wax boss = Boss(Brood(small));
            boss.ShowsEverySkill = true;
            yield return null;
            yield return null;

            for (float t = 0f; boss != null && t < 3f; t += Time.deltaTime)
            {
                boss.TakeHit(Shot(1000f));
                yield return null;
            }
            Assert.IsTrue(boss == null, "it dies once everything was shown");
            Assert.AreEqual(6, WaxRegistry.Waxes.Count(w => w.Definition == small));
        }

        [UnityTest]
        public IEnumerator Pounce_LeapsDownTheRoad()
        {
            Wax boss = Boss(Trait<Pounce>(("firstAfter", 0.1f), ("crouchSeconds", 0.3f), ("distance", 5f), ("leapSeconds", 0.3f)), speed: 0.1f);
            yield return Seconds(1.2f);
            Assert.That(boss.DistanceTraveled, Is.InRange(4.5f, 5.6f));
            Assert.AreEqual(boss.DistanceTraveled, boss.transform.position.x, 0.05f);
        }

        [UnityTest]
        public IEnumerator Pounce_InterruptedWhileCrouching_DoesNotLeap()
        {
            Wax boss = Boss(Trait<Pounce>(("firstAfter", 0.1f), ("crouchSeconds", 0.4f), ("distance", 5f), ("leapSeconds", 0.3f)), speed: 0.1f);
            yield return Until(() => boss.Skill == WaxSkill.Crouch, 2f);
            boss.Interrupt();
            yield return Seconds(1f);
            Assert.That(boss.DistanceTraveled, Is.LessThan(0.5f));
        }

        [UnityTest]
        public IEnumerator RamWall_HitsTheWallHardOnce()
        {
            Wax boss = Boss(Trait<RamWall>(("windUp", 0.3f), ("damage", 40f)), speed: 10f, length: 1f);
            float before = this.wall.Hp;
            yield return Until(() => boss.State == WaxState.AttackingTheWall, 2f);
            Assert.AreEqual(before, this.wall.Hp, "warned first");
            yield return Seconds(1f);
            Assert.AreEqual(before - 40f, this.wall.Hp, 0.01f);
        }

        [UnityTest]
        public IEnumerator Seeds_LieStill_ThenHatch()
        {
            WaxDefinition healer = WaxDef(maxHp: 30f, speed: 2f);
            Wax boss = Boss(Trait<SowSeeds>(("skill", WaxSkill.Seed), ("thresholds", new[] { 0.66f }), ("windUp", 0.1f), ("standStill", false),
                ("hatchling", healer), ("min", 4), ("max", 4), ("hatchSeconds", 0.6f)), speed: 4f);
            yield return Seconds(1f);
            boss.TakeHit(Shot(50f));
            yield return Seconds(0.3f);
            List<Wax> seeds = WaxRegistry.Waxes.Where(w => w.Definition == healer).ToList();
            Assert.AreEqual(4, seeds.Count);
            Assert.IsTrue(seeds.All(s => s.IsDormant && s.DistanceTraveled < boss.DistanceTraveled), "behind the tree, not open yet");
            float before = seeds[0].DistanceTraveled;
            seeds[1].TakeHit(Shot(100f));
            Assert.AreEqual(WaxState.Dead, seeds[1].State, "a seed can be shot");
            yield return null;
            Assert.AreEqual(before, seeds[0].DistanceTraveled);
            yield return Seconds(0.8f);
            Assert.IsFalse(seeds[0].IsDormant);
            Assert.That(seeds[0].DistanceTraveled, Is.GreaterThan(before));
        }

        [UnityTest]
        public IEnumerator Absorb_NearbyDeathHeals_FarOneDoesNot()
        {
            Wax boss = Boss(Trait<AbsorbDead>(("radius", 3f), ("healShare", 0.5f)), speed: 0.1f);
            WaxDefinition small = WaxDef(maxHp: 20f, speed: 0.1f);
            Wax near = SpawnWax(small, MakePath(this.wall, new Vector2(1f, 0f), new Vector2(40f, 0f)));
            Wax far = SpawnWax(small, MakePath(this.wall, new Vector2(20f, 0f), new Vector2(40f, 0f)));
            yield return null;
            yield return null;
            boss.TakeHit(Shot(50f));
            far.TakeHit(Shot(100f));
            Assert.AreEqual(50f, boss.Hp, 0.01f);
            near.TakeHit(Shot(100f));
            Assert.AreEqual(60f, boss.Hp, 0.01f);
        }

        [UnityTest]
        public IEnumerator LastHeart_OnlySquadsHurtIt_UntilTheStoneFalls()
        {
            Wax boss = Boss(Trait<LastHeart>(("windUp", 0.1f), ("stoneSecondsWithoutSquads", 1f)), speed: 0.1f);
            yield return null;
            yield return null;
            boss.TakeHit(Shot(92f));
            Assert.AreEqual(8f, boss.Hp, 0.01f);
            boss.TakeHit(Shot(5f));
            Assert.AreEqual(8f, boss.Hp, 0.01f, "a tower");
            boss.TakeHit(Shot(5f, true));
            Assert.AreEqual(3f, boss.Hp, 0.01f, "a squad");
            yield return Seconds(1.4f);
            boss.TakeHit(Shot(5f));
            Assert.AreEqual(WaxState.Dead, boss.State);
        }
    }
}
