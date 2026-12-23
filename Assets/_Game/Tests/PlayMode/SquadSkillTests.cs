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
            Vector2 shielded = Vector2.zero;
            Squad squad = hold.GetComponent<Squad>();
            squad.Shielded += from => shielded = from;
            float hp = squad.Hp;
            squad.Members[0].TakeBlow(20f, new Vector2(-1f, 0f));
            Assert.AreEqual(hp, squad.Hp, "the squad is covered too");
            Assert.AreEqual(new Vector2(-1f, 0f), shielded, "and the wall of light knows where the blow came from");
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

        private static readonly WaitForSeconds BurstOver = new WaitForSeconds(ExecuteSkill.Aiming + 9 * ExecuteSkill.Gap + 0.2f);

        [UnityTest]
        public IEnumerator Execute_ShootsFourWaxOnceEach_NearestTheWallFirst()
        {
            ExecuteSkill execute = MakeSquad<ExecuteSkill>(SquadDef(damage: 5f), Vector2.zero);
            yield return null;
            Assert.IsFalse(execute.CanUse, "no wax in range");

            var crowd = new Wax[5];
            for (int i = 0; i < crowd.Length; i++) crowd[i] = Park(WaxDef(maxHp: 1000f), new Vector2(2f, i * 0.4f - 0.8f));
            // Let the soldier's own shot land first; he has no second one.
            yield return Seconds(0.4f);
            var before = new float[crowd.Length];
            for (int i = 0; i < crowd.Length; i++) before[i] = crowd[i].Hp;

            Assert.IsTrue(execute.TryUse());
            yield return BurstOver;
            int hit = 0;
            for (int i = 0; i < crowd.Length; i++)
            {
                float lost = before[i] - crowd[i].Hp;
                if (lost <= 0f) continue;
                hit++;
                Assert.AreEqual(25f, lost, 0.01f, "one shot each, five times a normal one");
            }
            Assert.AreEqual(4, hit);
        }

        [UnityTest]
        public IEnumerator Execute_WithOneWax_PutsEveryShotIntoIt()
        {
            ExecuteSkill execute = MakeSquad<ExecuteSkill>(SquadDef(damage: 5f), Vector2.zero);
            Wax boss = Park(WaxDef(maxHp: 1000f), new Vector2(2f, 0f));
            yield return Seconds(0.4f);
            float before = boss.Hp;
            Assert.IsTrue(execute.TryUse());
            yield return BurstOver;
            Assert.AreEqual(before - 4 * 25f, boss.Hp, 0.01f);
        }

        [UnityTest]
        public IEnumerator Execute_ShootsHealersFirst_ForDouble()
        {
            ExecuteSkill execute = MakeSquad<ExecuteSkill>(SquadDef(damage: 5f), Vector2.zero);
            SetField(execute, "shots", new[] { 1, 1, 1 });
            Wax plain = Park(WaxDef(maxHp: 1000f), new Vector2(2f, 0f));
            Wax healer = Park(WaxDef(maxHp: 1000f, traits: Trait<SelfRegen>(("regenPerSecond", 0f))), new Vector2(2f, 1f));
            yield return Seconds(0.4f);
            float plainBefore = plain.Hp, healerBefore = healer.Hp;
            Assert.IsTrue(execute.TryUse());
            yield return BurstOver;
            Assert.AreEqual(plainBefore, plain.Hp, 0.01f);
            Assert.AreEqual(healerBefore - 50f, healer.Hp, 0.01f);
        }

        [UnityTest]
        public IEnumerator Execute_TakesMoreWaxAndHitsHarder_WithRank()
        {
            SquadDefinition def = SquadDef(damage: 5f);
            ExecuteSkill execute = MakeSquad<ExecuteSkill>(def, Vector2.zero);
            yield return null;
            Wax plain = Park(WaxDef(maxHp: 1000f), new Vector2(2f, 0f));
            Assert.AreEqual(4, execute.ShotsAt(1));
            Assert.AreEqual(6, execute.ShotsAt(2));
            Assert.AreEqual(9, execute.ShotsAt(3));

            execute.GetComponent<Squad>().AddXp(30);
            // Rank 3: +30% shot damage, then the boosted skill's own share.
            Assert.AreEqual(5f * 1.3f * 5f * 1.15f, execute.DamageTo(plain), 0.001f);
            Assert.AreEqual(execute.ShotDamage(def, 3), execute.DamageTo(plain), 0.001f, "the guide says the same");
        }

        [UnityTest]
        public IEnumerator Execute_KillsCountTowardTheSquadsXp()
        {
            SquadDefinition def = SquadDef(damage: 5f);
            SetField(def, "xpPerKill", 1);
            ExecuteSkill execute = MakeSquad<ExecuteSkill>(def, Vector2.zero);
            yield return null;
            Park(WaxDef(maxHp: 20f), new Vector2(2f, 0f));
            Park(WaxDef(maxHp: 20f), new Vector2(2f, 1f));
            yield return Seconds(0.4f);
            Assert.IsTrue(execute.TryUse());
            yield return BurstOver;
            Assert.AreEqual(2, execute.GetComponent<Squad>().Xp);
        }

        // ── Emergency Build ──

        private StructureDefinition UpgradableDef()
        {
            StructureDefinition def = StructDef(0.1f, 100f, 10f);
            SetField(def, "upgrades", new[] { new StructureUpgrade(30, 0.1f, 100f, 10f), new StructureUpgrade(60, 0.1f, 100f, 10f) });
            return def;
        }

        private EmergencyBuildSkill Builders(int xp)
        {
            EmergencyBuildSkill build = MakeSquad<EmergencyBuildSkill>(SquadDef(), Vector2.zero);
            if (xp > 0) build.GetComponent<Squad>().AddXp(xp);
            return build;
        }

        [UnityTest]
        public IEnumerator EmergencyBuild_RankOne_RebuildsTheNearestRuinAtLevelOne()
        {
            Structure near = MakeStructure<SingleShot>(UpgradableDef(), new Vector2(2f, 0f));
            Structure far = MakeStructure<SingleShot>(UpgradableDef(), new Vector2(8f, 0f));
            EmergencyBuildSkill build = Builders(0);
            yield return null;
            StructureHealth.Of(near).TakeDamage(1f);
            Assert.IsFalse(build.CanUse, "a hurt tower is not enough at rank 1");

            near.Upgrade();
            near.Shatter();
            far.Shatter();
            Assert.IsTrue(build.TryUse());
            Assert.AreEqual(StructureState.Rubble, near.State, "it is still being put together");
            yield return Seconds(EmergencyRaise.Seconds + 0.1f);
            Assert.AreEqual(StructureState.Active, near.State);
            Assert.AreEqual(0, near.Tier, "the storm took its upgrades");
            Assert.AreEqual(1f, StructureHealth.ShareOf(near), 0.001f);
            Assert.IsFalse(near.IsPowered);
            Assert.AreEqual(StructureState.Rubble, far.State, "one ruin per use");
        }

        // The engineers start on a ruin by themselves: that must not take the skill away.
        [UnityTest]
        public IEnumerator EmergencyBuild_RuinASoldierHasBegunOn_IsFinishedAtOnce()
        {
            Structure tower = MakeStructure<SingleShot>(UpgradableDef(), new Vector2(2f, 0f));
            EmergencyBuildSkill build = Builders(0);
            yield return null;
            tower.Shatter();
            tower.StartRebuild(60f);
            Assert.IsTrue(tower.IsBuilding);
            Assert.IsTrue(build.TryUse());
            yield return Seconds(EmergencyRaise.Seconds + 0.1f);
            Assert.IsFalse(tower.IsBuilding);
            Assert.IsTrue(tower.IsActive);
        }

        [UnityTest]
        public IEnumerator EmergencyBuild_RankTwo_MendsAHurtTowerAndRaisesItToLevelTwo()
        {
            Structure tower = MakeStructure<SingleShot>(UpgradableDef(), new Vector2(2f, 0f));
            EmergencyBuildSkill build = Builders(10);
            yield return null;
            Assert.IsFalse(build.CanUse, "nothing hurt or in ruins");
            StructureHealth.Of(tower).TakeDamage(StructureHealth.Of(tower).MaxHp * 0.5f);
            Assert.IsTrue(build.TryUse());
            yield return Seconds(EmergencyRaise.Seconds + 0.1f);
            Assert.AreEqual(1, tower.Tier);
            Assert.AreEqual(1f, StructureHealth.ShareOf(tower), 0.001f);
            Assert.IsFalse(tower.IsPowered, "the extra damage is rank 3's");
        }

        [UnityTest]
        public IEnumerator EmergencyBuild_RankTwo_NeverLowersATower_AndTakesRuinsFirst()
        {
            Structure tall = MakeStructure<SingleShot>(UpgradableDef(), new Vector2(1f, 0f));
            Structure ruin = MakeStructure<SingleShot>(UpgradableDef(), new Vector2(5f, 0f));
            EmergencyBuildSkill build = Builders(10);
            SetField(build, "cooldown", 0f);
            yield return null;
            tall.Upgrade();
            tall.Upgrade();
            StructureHealth.Of(tall).TakeDamage(5f);
            ruin.Shatter();
            Assert.IsTrue(build.TryUse());
            yield return Seconds(EmergencyRaise.Seconds + 0.1f);
            Assert.AreEqual(StructureState.Active, ruin.State);
            Assert.AreEqual(1, ruin.Tier);
            Assert.Less(StructureHealth.ShareOf(tall), 1f);

            Assert.IsTrue(build.TryUse());
            yield return Seconds(EmergencyRaise.Seconds + 0.1f);
            Assert.AreEqual(2, tall.Tier);
            Assert.AreEqual(1f, StructureHealth.ShareOf(tall), 0.001f);
        }

        [UnityTest]
        public IEnumerator EmergencyBuild_RankThree_AddsTwentyPercentDamage_UntilDestroyed_WithoutAddingUp()
        {
            Structure tower = MakeStructure<SingleShot>(UpgradableDef(), new Vector2(2f, 0f));
            EmergencyBuildSkill build = Builders(30);
            SetField(build, "cooldown", 0f);
            yield return null;
            tower.Shatter();
            Assert.IsTrue(build.TryUse());
            yield return Seconds(EmergencyRaise.Seconds + 0.1f);
            Assert.AreEqual(1, tower.Tier);
            Assert.AreEqual(12f, tower.Damage, 0.001f);

            StructureHealth.Of(tower).TakeDamage(5f);
            Assert.IsTrue(build.TryUse());
            yield return Seconds(EmergencyRaise.Seconds + 0.1f);
            Assert.AreEqual(12f, tower.Damage, 0.001f, "used twice, still 20%");

            tower.Shatter();
            Assert.IsFalse(tower.IsPowered);
            Assert.AreEqual(10f, tower.Damage, 0.001f);
        }

        // ── prefabs ──

        [Test]
        public void SquadPrefabs_EachCarryTheirSkill()
        {
#if UNITY_EDITOR
            Assert.IsInstanceOf<HoldSkill>(Prefab("Warden"));
            Assert.IsInstanceOf<ExecuteSkill>(Prefab("Hunter"));
            Assert.IsInstanceOf<EmergencyBuildSkill>(Prefab("Engineer"));
            Assert.Greater(GetField<Sprite[]>(Prefab("Warden"), "effectFrames").Length, 0);
#endif
        }

        // The guide in the Collection: every squad points at its own skill, with a picture and words for each rank,
        // and the words carry the numbers the skill really uses.
        [Test]
        public void SquadGuide_HasAPictureAndTheRealNumbers_ForEveryRank()
        {
#if UNITY_EDITOR
            foreach (string name in new[] { "Warden", "Hunter", "Engineer" })
            {
                var def = UnityEditor.AssetDatabase.LoadAssetAtPath<SquadDefinition>($"Assets/_Game/Data/Squads/{name}.asset");
                Assert.AreSame(Prefab(name), def.Skill, name);
                Assert.IsNotEmpty(def.Skill.GuideText);
                for (int rank = 1; rank <= SquadDefinition.MaxRank; rank++)
                {
                    Assert.IsNotNull(def.SkillPicture(rank), $"{name} rank {rank}");
                    Assert.IsNotEmpty(def.Skill.GuideTitle(def, rank));
                    Assert.IsNotEmpty(def.Skill.GuideLine(def, rank));
                }
                Assert.IsNotNull(GetField<Shader>(def.LookAt(1).Effects, "spriteLight"));
            }
            var hunter = UnityEditor.AssetDatabase.LoadAssetAtPath<SquadDefinition>("Assets/_Game/Data/Squads/Hunter.asset");
            StringAssert.Contains("9", hunter.Skill.GuideTitle(hunter, 3));
            // The numbers drawn in the pictures (Assets/_Game/UI/Squads/skill_hunter_*.png).
            StringAssert.Contains("40", hunter.Skill.GuideLine(hunter, 1));
            StringAssert.Contains("54", hunter.Skill.GuideLine(hunter, 2));
            StringAssert.Contains("78", hunter.Skill.GuideLine(hunter, 3));
#endif
        }

#if UNITY_EDITOR
        private static SquadSkill Prefab(string name) =>
            UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Squads/{name} Squad.prefab").GetComponent<SquadSkill>();
#endif
    }
}
