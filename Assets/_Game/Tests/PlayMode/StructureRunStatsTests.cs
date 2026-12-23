using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // Stats changed on one placed tower (Inspector, or a bonus in code) last for that tower only.
    public class StructureRunStatsTests : GameplayTestBase
    {
        private StructureDefinition Def()
        {
            StructureDefinition def = StructDef(3f, 0.2f, 5f);
            SetField(def, "upgrades", new[] { new StructureUpgrade(30, 6f, 0.1f, 10f) });
            return def;
        }

        [UnityTest]
        public IEnumerator MapRangeScale_StretchesEveryTierAndKeepsSetRange()
        {
            Structure tower = MakeStructure<SingleShot>(Def(), Vector2.zero);
            yield return null;

            tower.SetMapRangeScale(1.5f);
            Assert.AreEqual(4.5f, tower.Range, 1e-3f);
            tower.Upgrade();
            Assert.AreEqual(9f, tower.Range, 1e-3f, "the upgrade's range, stretched too");
            tower.SetRange(7f);
            Assert.AreEqual(7f, tower.Range, 1e-3f, "a set range is the range");
        }

        [UnityTest]
        public IEnumerator SetStats_ChangeOnlyThatTower_NotTheAssetOrOthers()
        {
            StructureDefinition def = Def();
            Structure changed = MakeStructure<SingleShot>(def, Vector2.zero);
            Structure other = MakeStructure<SingleShot>(def, new Vector2(5f, 0f));
            yield return null;

            changed.SetDamage(50f);
            changed.SetRange(7f);
            changed.SetTBA(1f);

            Assert.AreEqual(50f, changed.Damage, 1e-3f);
            Assert.AreEqual(7f, changed.Range, 1e-3f);
            Assert.AreEqual(1f, changed.TBA, 1e-3f);
            Assert.AreEqual(5f, other.Damage, "the other tower");
            Assert.AreEqual(3f, other.Range);
            Assert.AreEqual(0.2f, other.TBA);
            Assert.AreEqual(5f, def.Damage, "the asset");
            Assert.AreEqual(3f, def.Range);
            Assert.AreEqual(0.2f, def.TBA);
        }

        [UnityTest]
        public IEnumerator SetDamage_IsWhatAWaxTakes()
        {
            Structure gun = MakeStructure<SingleShot>(StructDef(3f, 10f, 5f), Vector2.zero);
            gun.SetDamage(40f);
            Wax wax = Park(WaxDef(maxHp: 100f), new Vector2(1f, 0f));
            yield return Until(() => wax.Hp > 0f && wax.Hp < 100f, 1f);

            Assert.AreEqual(60f, wax.Hp, 1e-3f);
        }

        [UnityTest]
        public IEnumerator Upgrade_KeepsTheChangeInProportion_ResetDropsIt()
        {
            Structure gun = MakeStructure<SingleShot>(Def(), Vector2.zero);
            yield return null;
            gun.SetDamage(10f);

            Assert.IsTrue(gun.Upgrade());
            Assert.AreEqual(20f, gun.Damage, 1e-3f, "twice the tier 1 damage");

            gun.ResetStats();
            Assert.AreEqual(10f, gun.Damage);
        }
    }
}
