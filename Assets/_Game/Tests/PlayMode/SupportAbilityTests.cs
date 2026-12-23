using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // The two support abilities the campaign opens (Hồi máu toàn quân after map 3, Khiên cầu after map 4), their
    // cooldown that waits through the night, and squads ranked in the workshop (no experience in a campaign map).
    public class SupportAbilityTests : GameplayTestBase
    {
        private GameObject prefabHolder;

        private Squad Prefab(string name)
        {
            if (this.prefabHolder == null)
            {
                this.prefabHolder = Track(new GameObject("Prefabs"));
                this.prefabHolder.SetActive(false);
            }
            SquadDefinition def = Track(ScriptableObject.CreateInstance<SquadDefinition>());
            def.name = name;
            SetField(def, "displayName", name);
            SetField(def, "trainCost", 10);
            SetField(def, "postKind", SquadPostKind.Road);
            SetField(def, "range", 0.1f);
            SetField(def, "damage", 0f);
            SetField(def, "maxHp", 90f);
            var go = new GameObject(name + " Squad");
            go.transform.SetParent(this.prefabHolder.transform, false);
            Squad squad = go.AddComponent<Squad>();
            SetField(squad, "definition", def);
            return squad;
        }

        private SquadPost Post(Vector2 position)
        {
            var go = Track(new GameObject("Road Post"));
            go.transform.position = position;
            SquadPost post = go.AddComponent<SquadPost>();
            SetField(post, "kind", SquadPostKind.Road);
            return post;
        }

        private LevelRun Run(params Squad[] prefabs)
        {
            LevelDefinition level = Track(ScriptableObject.CreateInstance<LevelDefinition>());
            SetField(level, "days", new[] { new LevelDefinition.Day(), new LevelDefinition.Day(), new LevelDefinition.Day() });
            SetField(level, "wallLevels", new[] { new LevelDefinition.WallLevel { label = "Wall", maxHp = 100f } });
            SetField(level, "startResources", 500);
            SetField(level, "dayClearBonus", 0);
            SetField(level, "dayClearBonusPerDay", 0);
            SetField(level, "buildOptions", new LevelDefinition.BuildOption[0]);

            Wall wall = MakeWall(new Vector2(0f, -5f));
            WaxPath path = MakePath(wall, new Vector2(0f, 5f), new Vector2(0f, -5f));
            var go = new GameObject("Test Level");
            go.SetActive(false);
            LevelRun run = go.AddComponent<LevelRun>();
            SetField(run, "definition", level);
            SetField(run, "wall", wall);
            SetField(run, "routes", new[] { path });
            SetField(run, "plots", new BuildPlot[0]);
            SetField(run, "squadPrefabs", prefabs);
            SetField(run, "squadPosts", new[] { Post(new Vector2(-2f, 0f)), Post(new Vector2(2f, 0f)) });
            go.SetActive(true);
            Track(go);
            run.SquadJoined += squad => Track(squad.gameObject);
            return run;
        }

        private T Ability<T>(LevelRun run) where T : PlayerAbility
        {
            var go = new GameObject(typeof(T).Name);
            go.SetActive(false);
            T ability = go.AddComponent<T>();
            SetField(ability, "run", run);
            go.SetActive(true);
            Track(go);
            return ability;
        }

        // A wax far from everything that keeps the day going.
        private Wax KeepTheDayGoing() => Park(WaxDef(maxHp: 100000f), new Vector2(40f, 40f));

        // ── Hồi máu toàn quân ──

        [UnityTest]
        public IEnumerator MassHeal_Use_HealsEveryHurtSquad_AndStartsTheCooldown()
        {
            Squad hunter = Prefab("Hunter"), engineer = Prefab("Engineer");
            LevelRun run = Run(hunter, engineer);
            yield return null;
            Squad a = run.Train(hunter), b = run.Train(engineer);
            KeepTheDayGoing();
            run.BeginDay();
            MassHeal heal = Ability<MassHeal>(run);
            a.TakeDamage(40f);
            b.TakeDamage(20f);
            int resources = run.Resources;

            Assert.IsTrue(heal.Use());

            Assert.AreEqual(a.MaxHp, a.Hp, 0.01f);
            Assert.AreEqual(b.MaxHp, b.Hp, 0.01f);
            Assert.AreEqual(heal.Cooldown, heal.CooldownLeft, 0.1f);
            Assert.AreEqual(resources, run.Resources, "it is free");
        }

        [UnityTest]
        public IEnumerator MassHeal_NobodyHurt_IsNotUsed()
        {
            Squad prefab = Prefab("Hunter");
            LevelRun run = Run(prefab);
            yield return null;
            run.Train(prefab);
            KeepTheDayGoing();
            run.BeginDay();
            MassHeal heal = Ability<MassHeal>(run);

            Assert.IsFalse(heal.Use());

            Assert.AreEqual(0f, heal.CooldownLeft, "no cooldown spent on nothing");
            Assert.IsNotNull(heal.NotNow);
        }

        [UnityTest]
        public IEnumerator MassHeal_Cooldown_WaitsThroughTheNight()
        {
            Squad prefab = Prefab("Hunter");
            LevelRun run = Run(prefab);
            yield return null;
            Squad squad = run.Train(prefab);
            Wax keeper = KeepTheDayGoing();
            run.BeginDay();
            MassHeal heal = Ability<MassHeal>(run);
            squad.TakeDamage(30f);
            heal.Use();

            Object.Destroy(keeper.gameObject);
            yield return Until(() => run.Phase == LevelPhase.Night, 2f);
            float atNight = heal.CooldownLeft;
            yield return Seconds(1f);

            Assert.AreEqual(atNight, heal.CooldownLeft, 0.01f, "the cooldown waits at night");
            Assert.Greater(atNight, heal.Cooldown - 5f);
            KeepTheDayGoing();
            run.BeginDay();
            yield return Seconds(0.5f);
            Assert.Less(heal.CooldownLeft, atNight, "and runs again in the day, not reset at dawn");
            Assert.Greater(heal.CooldownLeft, 0f);
        }

        // ── Khiên cầu ──

        [Test]
        public void Shielded_TakesNoStormBolt_NoBeam_NoBlow()
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), Vector2.zero);
            tower.Shield(60f);

            LightStrike.Hit(tower);
            LightStrike.Hit(tower);
            LightStrike.Hit(tower, new Vector2(3f, 3f));
            StructureHealth health = StructureHealth.Of(tower);
            health.TakeDamage(health.MaxHp * 2f);

            Assert.AreEqual(StructureState.Active, tower.State);
            Assert.IsFalse(tower.IsCracked);
            Assert.AreEqual(health.MaxHp, health.Hp, 0.01f);
        }

        [UnityTest]
        public IEnumerator Shield_RunsOut_ThenHitsLandAgain()
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), Vector2.zero);
            tower.Shield(0.2f);
            yield return Seconds(0.3f);

            LightStrike.Hit(tower);

            Assert.IsTrue(tower.IsCracked);
        }

        [Test]
        public void TowerShield_Use_CoversEveryStandingStructure_AndStartsTheCooldown()
        {
            Structure standing = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), Vector2.zero);
            Structure ruin = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), new Vector2(2f, 0f));
            ruin.Shatter();
            TowerShield shield = Ability<TowerShield>(null);

            Assert.IsTrue(shield.Use());

            Assert.IsTrue(standing.IsShielded);
            Assert.AreEqual(shield.Seconds, standing.ShieldLeft, 0.1f);
            Assert.IsFalse(ruin.IsShielded);
            Assert.AreEqual(shield.Cooldown, shield.CooldownLeft, 0.1f);
        }

        // ── squads ranked in the workshop ──

        [UnityTest]
        public IEnumerator FixedRank_EarnsNoExperience_AndIsKeptWhenWiped()
        {
            Squad prefab = Prefab("Hunter");
            LevelRun run = Run(prefab);
            yield return null;
            Squad squad = run.Train(prefab);

            squad.FixRank(2);
            squad.AddXp(1000);
            Assert.AreEqual(2, squad.Rank, "no experience once the rank comes from the workshop");
            Assert.AreEqual(squad.MaxHp, squad.Hp, 0.01f, "starts at full health for its rank");

            squad.TakeDamage(squad.MaxHp * 10f);
            yield return null;
            Assert.IsTrue(squad.IsWiped);
            Assert.AreEqual(2, squad.Rank, "a workshop rank is not lost with the squad");
        }
    }
}
