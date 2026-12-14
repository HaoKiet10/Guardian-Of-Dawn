using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // The squads' roles in the day (GDD 4.6): Thợ săn's solvent rounds and hunting, Công binh's wall repair and
    // day rebuilds. Also structures locked behind research (GDD 4.9).
    public class SquadRoleTests : GameplayTestBase
    {
        private GameObject prefabHolder;
        private Wall wall;

        private Squad Prefab(string name, SquadPostKind kind, params (string field, object value)[] fields)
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
            SetField(def, "postKind", kind);
            SetField(def, "range", 0.1f);
            SetField(def, "damage", 0f);
            foreach (var (field, value) in fields) SetField(def, field, value);
            var go = new GameObject(name + " Squad");
            go.transform.SetParent(this.prefabHolder.transform, false);
            Squad squad = go.AddComponent<Squad>();
            SetField(squad, "definition", def);
            return squad;
        }

        private SquadPost Post(SquadPostKind kind, Vector2 position, bool nearWall = false)
        {
            var go = Track(new GameObject(kind + " Post"));
            go.transform.position = position;
            SquadPost post = go.AddComponent<SquadPost>();
            SetField(post, "kind", kind);
            SetField(post, "nearWall", nearWall);
            return post;
        }

        private LevelRun Run(Squad[] prefabs, SquadPost[] posts, BuildPlot[] plots = null,
                             LevelDefinition.BuildOption[] options = null, int resources = 500)
        {
            LevelDefinition level = Track(ScriptableObject.CreateInstance<LevelDefinition>());
            SetField(level, "days", new[] { new LevelDefinition.Day(), new LevelDefinition.Day() });
            SetField(level, "wallLevels", new[] { new LevelDefinition.WallLevel { label = "Wall", maxHp = 100f } });
            SetField(level, "startResources", resources);
            SetField(level, "dayClearBonus", 0);
            SetField(level, "dayClearBonusPerDay", 0);
            SetField(level, "buildOptions", options ?? new LevelDefinition.BuildOption[0]);

            this.wall = MakeWall(new Vector2(0f, -5f));
            WaxPath path = MakePath(this.wall, new Vector2(0f, 5f), new Vector2(0f, -5f));
            var go = new GameObject("Test Level");
            go.SetActive(false);
            LevelRun run = go.AddComponent<LevelRun>();
            SetField(run, "definition", level);
            SetField(run, "wall", this.wall);
            SetField(run, "routes", new[] { path });
            SetField(run, "plots", plots ?? new BuildPlot[0]);
            SetField(run, "squadPrefabs", prefabs);
            SetField(run, "squadPosts", posts);
            go.SetActive(true);
            Track(go);
            run.SquadJoined += squad => Track(squad.gameObject);
            return run;
        }

        // A wax far from everything that keeps the day going.
        private void KeepTheDayGoing() => Park(WaxDef(maxHp: 100000f), new Vector2(40f, 40f));

        // ── Thợ săn ──

        [UnityTest]
        public IEnumerator Hunter_Hits_StopTheWaxHealing()
        {
            Squad hunter = Prefab("Hunter", SquadPostKind.Road, ("range", 3f), ("damage", 1f), ("healBlockSeconds", 2f));
            LevelRun run = Run(new[] { hunter }, new[] { Post(SquadPostKind.Road, Vector2.zero) });
            yield return null;
            run.Train(hunter);
            Wax wax = Park(WaxDef(maxHp: 100000f), new Vector2(1f, 0f));

            yield return Until(() => wax.HasEffect<HealBlocked>(), 3f);
            Assert.IsTrue(wax.HasEffect<HealBlocked>(), "solvent rounds keep the wax from healing");
        }

        [UnityTest]
        public IEnumerator Hunter_ChasesWaxNearItsPost_ThenGoesBackAtDusk()
        {
            Squad hunterPrefab = Prefab("Hunter", SquadPostKind.Road, ("range", 1f), ("huntRadius", 3f), ("moveSpeed", 4f));
            SquadPost post = Post(SquadPostKind.Road, Vector2.zero);
            LevelRun run = Run(new[] { hunterPrefab }, new[] { post });
            yield return null;
            Squad hunter = run.Train(hunterPrefab);
            Wax quarry = Park(WaxDef(maxHp: 100000f), new Vector2(3.5f, 0f));
            Wax farAway = Park(WaxDef(maxHp: 100000f), new Vector2(30f, 0f));
            run.BeginDay();

            yield return Seconds(1.5f);
            Assert.IsTrue(hunter.IsHunting, "the hunter leaves its post for wax inside its hunting radius");
            float fromQuarry = Vector2.Distance(hunter.transform.position, quarry.transform.position);
            Assert.LessOrEqual(fromQuarry, 1f + 0.05f, "it closes in until the wax is in range");
            Assert.LessOrEqual(Vector2.Distance(hunter.transform.position, post.Position), 3f + 0.05f, "never past its radius");
            Assert.Greater(Vector2.Distance(farAway.transform.position, hunter.transform.position), 20f, "wax outside the radius are left alone");

            Object.Destroy(quarry.gameObject);
            Object.Destroy(farAway.gameObject);
            yield return Until(() => run.Phase == LevelPhase.Night, 3f);
            Assert.AreEqual((Vector2)post.Position, (Vector2)hunter.transform.position, "back on its post at dusk");
            Assert.IsFalse(hunter.IsHunting);
        }

        // ── Công binh ──

        [UnityTest]
        public IEnumerator Engineer_RepairsTheWall_OnlyFromAPostNextToIt()
        {
            Squad engineer = Prefab("Engineer", SquadPostKind.Support, ("wallRepairPerSecond", 10f), ("wallHpPerXp", 5f));
            SquadPost far = Post(SquadPostKind.Support, new Vector2(4f, 0f));
            SquadPost near = Post(SquadPostKind.Support, new Vector2(1f, -4f), nearWall: true);
            LevelRun run = Run(new[] { engineer }, new[] { far, near });
            yield return null;
            Squad squad = run.Train(engineer);
            Assert.AreSame(far, squad.Post);
            this.wall.TakeDamage(60f);
            KeepTheDayGoing();
            run.BeginDay();

            yield return Seconds(0.5f);
            Assert.AreEqual(40f, this.wall.Hp, 0.01f, "no repair away from the wall");

            run.MoveSquad(squad, near);
            yield return Until(() => !squad.IsMoving, 5f);
            yield return Seconds(1f);
            Assert.Greater(this.wall.Hp, 45f, "repairs the wall from a post next to it");
            Assert.Greater(squad.Xp, 0, "earns XP for the repair (GDD 4.9)");
        }

        [UnityTest]
        public IEnumerator Engineer_RebuildsRuinsInRange_InTheDay_AtTheRebuildPrice()
        {
            Squad engineer = Prefab("Engineer", SquadPostKind.Support, ("range", 3f), ("rebuildSeconds", 0.5f), ("xpPerRebuild", 3));
            var plot = Track(new GameObject("Plot")).AddComponent<BuildPlot>();
            LevelRun run = Run(new[] { engineer }, new[] { Post(SquadPostKind.Support, Vector2.zero) }, new[] { plot }, resources: 200);
            yield return null;
            Squad squad = run.Train(engineer);
            Structure tower = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), new Vector2(2f, 0f));
            plot.Place(tower, "Test", 50);
            int before = run.Resources;
            tower.Shatter();
            KeepTheDayGoing();
            run.BeginDay();

            yield return null;
            Assert.AreSame(plot, squad.Rebuilding, "starts on the ruin within its range");
            Assert.AreEqual(before - run.RebuildCost(plot), run.Resources, "pays the rebuild price (GDD 4.6)");
            Assert.IsTrue(tower.IsBuilding);
            yield return Until(() => squad.Rebuilding == null, 3f);
            Assert.AreEqual(StructureState.Active, tower.State);
            Assert.AreEqual(3, squad.Xp);
        }

        // ── research locks ──

        [UnityTest]
        public IEnumerator BuildOption_IsLockedUntilItsResearchIsDone()
        {
            Structure prefab = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), new Vector2(50f, 50f));
            var option = new LevelDefinition.BuildOption { label = "Sprayer", prefab = prefab, research = ResearchState.SolventSprayer };
            var plot = Track(new GameObject("Plot")).AddComponent<BuildPlot>();
            LevelRun run = Run(new Squad[0], new SquadPost[0], new[] { plot }, new[] { option });
            yield return null;

            Assert.IsFalse(run.IsUnlocked(option));
            Assert.IsFalse(run.Build(plot, option), "can't build before the research");
            run.Research.Complete(ResearchState.SolventSprayer);
            Assert.IsTrue(run.IsUnlocked(option));
            Assert.IsTrue(run.Build(plot, option));
            Track(plot.Occupant.gameObject);
        }
    }
}
