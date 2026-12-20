using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    public class SupplyDropTests : GameplayTestBase
    {
        // A fast plane, crates that fall in a tenth of a second, +30% for one second.
        private SupplyDrop MakeDrop()
        {
            var go = Track(new GameObject("SupplyDrop"));
            SupplyDrop drop = go.AddComponent<SupplyDrop>();
            SetField(drop, "planeSpeed", 200f);
            SetField(drop, "approachDistance", 1f);
            SetField(drop, "fallSeconds", 0.1f);
            SetField(drop, "boostPercent", 30f);
            SetField(drop, "boostSeconds", 1f);
            return drop;
        }

        [UnityTest]
        public IEnumerator Call_EachTowerInTheZoneGetsACrateAndIsBoostedWhenItLands()
        {
            StructureDefinition def = StructDef(range: 0.1f, tba: 1f, damage: 10f);
            Structure left = MakeStructure<SingleShot>(def, new Vector2(-0.8f, 0f));
            Structure right = MakeStructure<SingleShot>(def, new Vector2(0.8f, 0.2f));
            Structure outside = MakeStructure<SingleShot>(def, new Vector2(6f, 0f));
            yield return null;
            SupplyDrop drop = MakeDrop();

            Assert.AreEqual(2, drop.Plan(Vector2.zero).Count);
            Assert.IsTrue(drop.Call(Vector2.zero));
            Assert.AreEqual(10f, left.Damage, 0.001f, "nothing until a crate lands");
            yield return Until(() => drop.Crates.Count == 2 && drop.Crates[0].landed && drop.Crates[1].landed, 2f);

            Assert.AreEqual(13f, left.Damage, 0.001f);
            Assert.AreEqual(13f, right.Damage, 0.001f);
            Assert.AreEqual(10f, outside.Damage, 0.001f, "outside the zone: no crate");
        }

        [UnityTest]
        public IEnumerator Call_OverAnEmptyZoneFailsAndCostsNothing()
        {
            MakeStructure<SingleShot>(StructDef(range: 0.1f, tba: 1f, damage: 10f), new Vector2(6f, 0f));
            yield return null;
            SupplyDrop drop = MakeDrop();

            bool called = drop.Call(Vector2.zero);

            Assert.IsFalse(called);
            Assert.IsFalse(drop.Active);
            Assert.IsTrue(drop.IsReady);
        }

        [UnityTest]
        public IEnumerator BoostRunsOut_DamageReturnsAndTheDropEnds()
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(range: 0.1f, tba: 1f, damage: 10f), Vector2.zero);
            yield return null;
            SupplyDrop drop = MakeDrop();
            drop.Call(Vector2.zero);

            yield return Until(() => !drop.Active, 3f);

            Assert.IsFalse(drop.Active);
            Assert.IsFalse(tower.IsBoosted);
            Assert.AreEqual(10f, tower.Damage, 0.001f);
            Assert.IsTrue(drop.IsReady);
        }
    }
}
