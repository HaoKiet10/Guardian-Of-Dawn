using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // The squads' active skills (GDD 4.6): Hold, Execute and Emergency Build, their cooldowns and the
    // rank 3 boost (GDD 4.9).
    public class SquadSkillTests : GameplayTestBase
    {
        private SquadDefinition SquadDef(float damage = 5f, float range = 4f)
        {
            SquadDefinition def = Track(ScriptableObject.CreateInstance<SquadDefinition>());
            SetField(def, "displayName", "Test Squad");
            SetField(def, "memberCount", 1);
            SetField(def, "maxHp", 90f);
            SetField(def, "range", range);
            // One shot when a wax comes in range, then none for the rest of the test.
            SetField(def, "tba", 100f);
            SetField(def, "damage", damage);
            SetField(def, "rankXp", new[] { 10, 30 });
            return def;
        }

        private T MakeSquad<T>(SquadDefinition def, Vector2 position, float cooldown = 30f) where T : SquadSkill
        {
            var go = new GameObject("Test Squad");
            go.SetActive(false);
            go.transform.position = position;
            Squad squad = go.AddComponent<Squad>();
            SetField(squad, "definition", def);
            T skill = go.AddComponent<T>();
            SetField(skill, "cooldown", cooldown);
            go.SetActive(true);
            Track(go);
            return skill;
        }

        // ── Hold ──

        [UnityTest]
        public IEnumerator Hold_WallTakesNoDamage_ThenTakesItAgain()
        {
            Wall wall = MakeWall(new Vector2(0f, -3f), maxHp: 100f);
            HoldSkill hold = MakeSquad<HoldSkill>(SquadDef(), Vector2.zero);
            SetField(hold, "seconds", 0.3f);
            yield return null;

            Assert.IsTrue(hold.CanUse);
            Assert.IsTrue(hold.TryUse());
            Assert.IsTrue(wall.IsHeld);
            wall.TakeDamage(40f);
            Assert.AreEqual(100f, wall.Hp, "held: no damage");

            yield return Seconds(0.4f);
            Assert.IsFalse(wall.IsHeld);
            wall.TakeDamage(40f);
            Assert.AreEqual(60f, wall.Hp);
        }

        [UnityTest]
        public IEnumerator Hold_LastsLongerAtRankThree()
        {
            MakeWall(new Vector2(0f, -3f));
            HoldSkill hold = MakeSquad<HoldSkill>(SquadDef(), Vector2.zero);
            yield return null;
            Assert.AreEqual(4f, hold.Seconds);
            hold.GetComponent<Squad>().AddXp(30);
            Assert.IsTrue(hold.IsBoosted);
            Assert.AreEqual(6f, hold.Seconds);
        }

        [UnityTest]
        public IEnumerator Skill_WaitsForItsCooldown()
        {
            MakeWall(new Vector2(0f, -3f));
            HoldSkill hold = MakeSquad<HoldSkill>(SquadDef(), Vector2.zero, cooldown: 0.3f);
            int used = 0;
            hold.Used += _ => used++;
            yield return null;

            Assert.IsTrue(hold.TryUse());
            Assert.IsFalse(hold.CanUse);
            Assert.IsFalse(hold.TryUse(), "still cooling down");
            Assert.Greater(hold.CooldownShare, 0.5f);

            yield return Seconds(0.4f);
            Assert.AreEqual(0f, hold.CooldownShare);
            Assert.IsTrue(hold.TryUse());
            Assert.AreEqual(2, used);
        }

        [UnityTest]
        public IEnumerator Skill_CannotBeUsedOnceTheSquadIsWiped()
        {
            MakeWall(new Vector2(0f, -3f));
            HoldSkill hold = MakeSquad<HoldSkill>(SquadDef(), Vector2.zero);
            yield return null;
            hold.GetComponent<Squad>().Members[0].TakeDamage(1000f);
            yield return null;
            Assert.IsFalse(hold.CanUse);
            Assert.IsFalse(hold.TryUse());
        }

        // ── Execute ──

        [UnityTest]
        public IEnumerator Execute_HitsForTenShots_AndHasNothingToDoWithoutWax()
        {
            ExecuteSkill execute = MakeSquad<ExecuteSkill>(SquadDef(damage: 5f), Vector2.zero);
            yield return null;
            Assert.IsFalse(execute.CanUse, "no wax in range");

            Wax wax = Park(WaxDef(maxHp: 1000f), new Vector2(2f, 0f));
            // Let the soldier's own shot land first.
            yield return Seconds(0.3f);
            float before = wax.Hp;

            Assert.IsTrue(execute.TryUse());
            Assert.AreEqual(before - 50f, wax.Hp, 0.001f);
        }

        [UnityTest]
        public IEnumerator Execute_DoesDoubleToHealers_AndMoreAtRankThree()
        {
            ExecuteSkill execute = MakeSquad<ExecuteSkill>(SquadDef(damage: 5f), Vector2.zero);
            yield return null;
            Wax plain = Park(WaxDef(maxHp: 1000f), new Vector2(2f, 0f));
            Wax healer = Park(WaxDef(maxHp: 1000f, traits: Trait<SelfRegen>(("regenPerSecond", 0f))), new Vector2(2f, 1f));

            Assert.AreEqual(50f, execute.DamageTo(plain), 0.001f);
            Assert.AreEqual(100f, execute.DamageTo(healer), 0.001f);

            execute.GetComponent<Squad>().AddXp(30);
            // Rank 3: +30% shot damage, then x1.5 for the boosted skill.
            Assert.AreEqual(5f * 1.3f * 10f * 1.5f, execute.DamageTo(plain), 0.001f);
        }

        [UnityTest]
        public IEnumerator Execute_KillCountsTowardTheSquadsXp()
        {
            SquadDefinition def = SquadDef(damage: 5f);
            SetField(def, "xpPerKill", 1);
            ExecuteSkill execute = MakeSquad<ExecuteSkill>(def, Vector2.zero);
            yield return null;
            Wax wax = Park(WaxDef(maxHp: 40f), new Vector2(2f, 0f));
            yield return Seconds(0.3f);
            Assert.IsTrue(execute.TryUse());
            yield return null;
            Assert.IsTrue(IsGone(wax) || wax.State == WaxState.Dead);
            Assert.AreEqual(1, execute.GetComponent<Squad>().Xp);
        }

        // ── Emergency Build ──

        private StructureDefinition UpgradableDef()
        {
            StructureDefinition def = StructDef(0.1f, 100f, 0f);
            SetField(def, "upgrades", new[] { new StructureUpgrade(30, 0.1f, 100f, 0f), new StructureUpgrade(60, 0.1f, 100f, 0f) });
            return def;
        }

        [UnityTest]
        public IEnumerator EmergencyBuild_RebuildsTheNearestRuinAtTierZero()
        {
            Structure near = MakeStructure<SingleShot>(UpgradableDef(), new Vector2(2f, 0f));
            Structure far = MakeStructure<SingleShot>(UpgradableDef(), new Vector2(8f, 0f));
            EmergencyBuildSkill build = MakeSquad<EmergencyBuildSkill>(SquadDef(), Vector2.zero);
            yield return null;
            Assert.IsFalse(build.CanUse, "nothing in ruins");

            near.Upgrade();
            near.Shatter();
            far.Shatter();
            Assert.IsTrue(build.TryUse());
            Assert.AreEqual(StructureState.Active, near.State);
            Assert.AreEqual(0, near.Tier, "the storm took its upgrades");
            Assert.AreEqual(StructureState.Rubble, far.State, "one ruin per use");
        }

        [UnityTest]
        public IEnumerator EmergencyBuild_AtRankThree_RebuildsAtTierOne()
        {
            Structure ruin = MakeStructure<SingleShot>(UpgradableDef(), new Vector2(2f, 0f));
            EmergencyBuildSkill build = MakeSquad<EmergencyBuildSkill>(SquadDef(), Vector2.zero);
            yield return null;
            build.GetComponent<Squad>().AddXp(30);
            ruin.Shatter();
            Assert.IsTrue(build.TryUse());
            Assert.AreEqual(StructureState.Active, ruin.State);
            Assert.AreEqual(1, ruin.Tier);
        }

        // ── prefabs ──

        [Test]
        public void SquadPrefabs_EachCarryTheirSkill()
        {
#if UNITY_EDITOR
            Assert.IsInstanceOf<HoldSkill>(Prefab("Warden"));
            Assert.IsInstanceOf<ExecuteSkill>(Prefab("Hunter"));
            Assert.IsInstanceOf<EmergencyBuildSkill>(Prefab("Engineer"));
            Assert.Greater(GetField<Sprite[]>(Prefab("Hunter"), "effectFrames").Length, 0);
#endif
        }

#if UNITY_EDITOR
        private static SquadSkill Prefab(string name) =>
            UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Squads/{name} Squad.prefab").GetComponent<SquadSkill>();
#endif
    }
}
