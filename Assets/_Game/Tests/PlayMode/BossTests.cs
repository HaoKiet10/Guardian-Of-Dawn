using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // Trùm 4 – Lăng Kính Sống (GDD 5.3; quick spec Q5): multi focus, open core, mirror skin, focus cooldown.
    public class BossTests : GameplayTestBase
    {
        private StructureDefinition Def(int upgrades = 2)
        {
            StructureDefinition definition = StructDef(3f, 0.5f, 1f);
            var tiers = new StructureUpgrade[upgrades];
            for (int i = 0; i < upgrades; i++) tiers[i] = new StructureUpgrade(10, 3f, 0.5f, 1f);
            SetField(definition, "upgrades", tiers);
            return definition;
        }

        private Structure Tower(Vector2 position, int tier)
        {
            Structure tower = MakeStructure<SingleShot>(Def(), position);
            for (int i = 0; i < tier; i++) tower.Upgrade();
            return tower;
        }

        private MultiFocus MultiFocusTrait(float charge = 0.3f)
        {
            return Trait<MultiFocus>(("hpThreshold", 0.5f), ("targetCount", 3), ("chargeTime", charge));
        }

        // ── target choice ──

        [Test]
        public void SelectTargets_HighestTiersFirst_TiesByDistance()
        {
            Structure t3 = Tower(new Vector2(9f, 0f), 2);
            Structure t2Far = Tower(new Vector2(8f, 0f), 1);
            Structure t2Near = Tower(new Vector2(2f, 0f), 1);
            Tower(new Vector2(1f, 0f), 0);
            Tower(new Vector2(1.5f, 0f), 0);

            List<Structure> targets = MultiFocus.SelectTargets(StructureRegistry.Structures, Vector2.zero, 3);

            CollectionAssert.AreEqual(new[] { t3, t2Near, t2Far }, targets);
        }

        [Test]
        public void SelectTargets_FewerStructures_TakesAllStanding()
        {
            Structure a = Tower(new Vector2(1f, 0f), 0);
            Structure b = Tower(new Vector2(2f, 0f), 0);
            Structure rubble = Tower(new Vector2(3f, 0f), 0);
            rubble.Shatter();

            List<Structure> targets = MultiFocus.SelectTargets(StructureRegistry.Structures, Vector2.zero, 3);

            CollectionAssert.AreEquivalent(new[] { a, b }, targets);
        }

        [Test]
        public void SelectTargets_OverheatedOnlyFillUp()
        {
            Structure hot = Tower(new Vector2(1f, 0f), 2);
            hot.HitByLight(true);
            Structure active = Tower(new Vector2(5f, 0f), 0);

            List<Structure> targets = MultiFocus.SelectTargets(StructureRegistry.Structures, Vector2.zero, 3);

            CollectionAssert.AreEqual(new[] { active, hot }, targets);
        }

        // ── multi focus ──

        [UnityTest]
        public IEnumerator MultiFocus_CrossingHalfHp_StrikesThreeStructuresOnce()
        {
            Structure a = Tower(new Vector2(1f, 0f), 0), b = Tower(new Vector2(2f, 0f), 0), c = Tower(new Vector2(3f, 0f), 0);
            Structure spare = Tower(new Vector2(4f, 0f), 0);
            Wax boss = Park(WaxDef(maxHp: 100f, traits: MultiFocusTrait()), Vector2.zero);
            yield return null;

            boss.TakeHit(new Hit(60f, DamageType.Explosive, Vector2.right)); // 100 -> 40: crosses 50% once
            Assert.IsTrue(boss.IsChannelingLight, "charging");
            yield return Seconds(0.5f);

            Assert.AreEqual(StructureState.Rubble, a.State);
            Assert.AreEqual(StructureState.Rubble, b.State);
            Assert.AreEqual(StructureState.Rubble, c.State);
            Assert.AreEqual(StructureState.Active, spare.State);
            Assert.IsFalse(boss.IsChannelingLight);

            boss.TakeHit(new Hit(10f, DamageType.Explosive, Vector2.right));
            yield return Seconds(0.5f);
            Assert.AreEqual(StructureState.Active, spare.State, "the skill fires only once");
        }

        [UnityTest]
        public IEnumerator MultiFocus_AboveThreshold_DoesNothing()
        {
            Structure a = Tower(new Vector2(1f, 0f), 0);
            Wax boss = Park(WaxDef(maxHp: 100f, traits: MultiFocusTrait()), Vector2.zero);
            yield return null;

            boss.TakeHit(new Hit(40f, DamageType.Explosive, Vector2.right));
            yield return Seconds(0.5f);

            Assert.IsFalse(boss.IsChannelingLight);
            Assert.AreEqual(StructureState.Active, a.State);
        }

        [UnityTest]
        public IEnumerator MultiFocus_FrozenWhileCharging_CancelsEveryBeam()
        {
            Structure a = Tower(new Vector2(1f, 0f), 0);
            Wax boss = Park(WaxDef(maxHp: 100f, traits: MultiFocusTrait(charge: 0.5f)), Vector2.zero);
            yield return null;
            boss.TakeHit(new Hit(60f, DamageType.Explosive, Vector2.right));

            boss.AddEffect(new Frozen(1f));
            yield return Seconds(0.8f);

            Assert.AreEqual(StructureState.Active, a.State);
            Assert.IsFalse(boss.IsChannelingLight);
        }

        [UnityTest]
        public IEnumerator MultiFocus_SunRodNearTarget_TakesTheBeam()
        {
            Structure tower = Tower(new Vector2(1f, 0f), 2);
            Structure rod = MakeStructure<LightningRod>(StructDef(2.5f, 1f, 0f), new Vector2(1.5f, 0f));
            Wax boss = Park(WaxDef(maxHp: 100f, traits: Trait<MultiFocus>(("targetCount", 1), ("chargeTime", 0.2f))), Vector2.zero);
            yield return null;

            boss.TakeHit(new Hit(60f, DamageType.Explosive, Vector2.right));
            yield return Seconds(0.4f);

            Assert.AreEqual(StructureState.Active, tower.State);
            Assert.AreEqual(StructureState.Rubble, rod.State);
        }

        // ── open core and mirror ──

        [UnityTest]
        public IEnumerator OpenCore_WhileChanneling_TakesDoubleDamageAndBulletsPassTheMirror()
        {
            WaxDefinition def = WaxDef(maxHp: 1000f);
            SetField(def, "traits", new WaxTrait[] { Trait<Mirror>(("reflectedShare", 0.5f)), Trait<OpenCore>(("damageMultiplier", 2f)) });
            Wax boss = Park(def, Vector2.zero);
            yield return null;

            boss.TakeHit(new Hit(10f, DamageType.Bullet, Vector2.right));
            Assert.AreEqual(995f, boss.Hp, 1e-3f, "closed core: the mirror halves bullets");

            boss.SetChannelingLight(this, true);
            boss.TakeHit(new Hit(10f, DamageType.Bullet, Vector2.right));
            Assert.AreEqual(975f, boss.Hp, 1e-3f, "open core: full bullet damage, doubled");
        }

        [UnityTest]
        public IEnumerator Convergence_Cooldown_WaitsBeforeTheNextBeam()
        {
            Structure first = Tower(new Vector2(0.5f, 0f), 0);
            Structure second = Tower(new Vector2(-0.5f, 0f), 0);
            Convergence focus = Trait<Convergence>(("channelTime", 0.2f), ("reach", 3f), ("cooldown", 1f));
            Wax boss = SpawnWaxAt(WaxDef(maxHp: 1000f, speed: 0.01f, traits: focus),
                                  MakePath(null, new Vector2(0f, 0f), new Vector2(0f, -100f)), Vector2.zero, 1);
            yield return Seconds(0.4f);

            int destroyed = (first.State == StructureState.Rubble ? 1 : 0) + (second.State == StructureState.Rubble ? 1 : 0);
            Assert.AreEqual(1, destroyed, "one beam so far");
            yield return Seconds(0.4f);
            destroyed = (first.State == StructureState.Rubble ? 1 : 0) + (second.State == StructureState.Rubble ? 1 : 0);
            Assert.AreEqual(1, destroyed, "still cooling down");

            yield return Seconds(1.2f);
            Assert.AreEqual(StructureState.Rubble, first.State);
            Assert.AreEqual(StructureState.Rubble, second.State);
            Assert.IsTrue(boss != null);
        }
    }
}
