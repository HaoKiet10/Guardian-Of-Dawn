using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // The squads' roles in the day (GDD 4.6): Thợ săn's solvent rounds and blocking, Công binh's wall repair and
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

        private SquadPost Post(SquadPostKind kind, Vector2 position)
        {
            var go = Track(new GameObject(kind + " Post"));
            go.transform.position = position;
            SquadPost post = go.AddComponent<SquadPost>();
            SetField(post, "kind", kind);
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

        // Three hunters on the road at the origin (they shoot for nothing); wax come down it from (0, 5).
        private Squad Blockers(out LevelRun run, params (string field, object value)[] fields)
        {
            var all = new System.Collections.Generic.List<(string field, object value)> { ("blocksPerSoldier", 1), ("blockRadius", 0.6f), ("maxHp", 90f) };
            all.AddRange(fields);
            Squad prefab = Prefab("Hunter", SquadPostKind.Road, all.ToArray());
            run = Run(new[] { prefab }, new[] { Post(SquadPostKind.Road, Vector2.zero), Post(SquadPostKind.Road, new Vector2(0f, 3.5f)) });
            return run.Train(prefab);
        }

        private Wax Walker(float y = 1.5f, bool boss = false, float wallDps = 1f)
        {
            WaxDefinition def = WaxDef(maxHp: 100000f, speed: 2f, wallDps: wallDps);
            SetField(def, "isBoss", boss);
            return SpawnWaxAt(def, MakePath(this.wall, new Vector2(0f, 5f), new Vector2(0f, -5f)), new Vector2(0f, y), 1);
        }

        [UnityTest]
        public IEnumerator Hunter_StopsAWaxOnTheRoad_WhichFightsTheSquad()
        {
            Squad squad = Blockers(out LevelRun run);
            Wax wax = Walker(wallDps: 5f);
            run.BeginDay();

            yield return Seconds(1.2f);
            Assert.IsTrue(wax.IsFightingSquad, "stopped by the squad");
            Assert.AreSame(squad, wax.Blocker);
            float stoppedAt = wax.transform.position.y;
            Assert.AreEqual(0.6f, stoppedAt, 0.2f, "it stops at the block radius");

            yield return Until(() => squad.Hp < 90f, 2f);
            Assert.AreEqual(85f, squad.Hp, 0.01f, "one blow is a second of its wall damage");
            Assert.AreEqual(stoppedAt, wax.transform.position.y, 0.001f, "and it does not move on");
        }

        // The wall of light of Giữ vững is drawn well in front of the squad: the wax have to stop there, however
        // many they are, bosses included, and the ones already at the squad are thrown back outside it.
        [UnityTest]
        public IEnumerator Hold_StopsEveryWaxOutsideTheWallOfLight()
        {
            Squad squad = Blockers(out LevelRun run);
            var waxes = new[] { Walker(0.65f), Walker(2.5f), Walker(2.6f), Walker(2.7f), Walker(2.8f), Walker(2.9f) };
            Wax boss = Walker(2.5f, boss: true);
            KeepTheDayGoing();
            run.BeginDay();
            yield return null;
            HoldSkill hold = squad.gameObject.AddComponent<HoldSkill>();
            Assert.IsTrue(hold.TryUse());

            float edge = HoldVisual.OuterRadius(1) * Squad.WallSquash;
            yield return Seconds(2f);
            foreach (Wax wax in waxes)
            {
                Assert.Greater(wax.transform.position.y, edge, "outside the panes");
                Assert.IsTrue(wax.IsFightingSquad);
            }
            Assert.Greater(boss.transform.position.y, edge, "the wall of light stops a boss too");
            Assert.IsTrue(boss.IsFightingSquad);
            Assert.AreEqual(squad.MaxHp, squad.Hp, 0.01f);

            yield return Seconds(3.5f);
            Assert.Greater(System.Linq.Enumerable.Count(waxes, w => w.transform.position.y < edge), 2, "over: they come on again");
        }

        [UnityTest]
        public IEnumerator Hunter_StopsOneWaxPerSoldier_AndTheRestWalkBy()
        {
            Blockers(out LevelRun run);
            var waxes = new[] { Walker(), Walker(), Walker(), Walker(), Walker() };
            run.BeginDay();

            yield return Seconds(1.6f);
            Assert.AreEqual(3, System.Linq.Enumerable.Count(waxes, w => w.IsFightingSquad), "three soldiers, three wax");
            Assert.AreEqual(2, System.Linq.Enumerable.Count(waxes, w => w.transform.position.y < -0.7f), "the others are past");
        }

        [UnityTest]
        public IEnumerator Hunter_DoesNotStopABoss_NorAnyoneBlockWithoutTheRole()
        {
            Blockers(out LevelRun run);
            Wax boss = Walker(boss: true);
            run.BeginDay();
            yield return Seconds(1.6f);
            Assert.Less(boss.transform.position.y, -0.7f, "a boss walks through");
            Object.Destroy(boss.gameObject);

            foreach (Squad squad in System.Linq.Enumerable.ToArray(Squad.All)) Object.Destroy(squad.gameObject);
            yield return null;
            Blockers(out LevelRun other, ("blocksPerSoldier", 0));
            Wax wax = Walker();
            other.BeginDay();
            yield return Seconds(1.6f);
            Assert.Less(wax.transform.position.y, -0.7f, "a squad that does not block lets it by");
        }

        [UnityTest]
        public IEnumerator StoppedWax_WalksOn_WhenTheSquadFallsOrLeaves()
        {
            Squad squad = Blockers(out LevelRun run);
            Wax wax = Walker();
            run.BeginDay();
            yield return Until(() => wax.IsFightingSquad, 2f);
            Assert.IsTrue(wax.IsFightingSquad);

            Assert.IsTrue(run.MoveSquad(squad, run.SquadPosts[1]));
            yield return Seconds(0.8f);
            Assert.IsFalse(wax.IsFightingSquad, "the squad was sent away");
            Assert.Less(wax.transform.position.y, 0f);

            Squad second = Blockers(out LevelRun other);
            Wax next = Walker();
            other.BeginDay();
            yield return Until(() => next.IsFightingSquad, 2f);
            Assert.IsTrue(next.IsFightingSquad);
            second.TakeDamage(1000f);
            yield return Seconds(0.8f);
            Assert.IsFalse(next.IsFightingSquad, "nobody is left to stop it");
            Assert.Less(next.transform.position.y, 0f);
        }

        [UnityTest]
        public IEnumerator Hunter_ShootsTheWaxItHolds_BeforeOneCloserToTheWall()
        {
            Blockers(out LevelRun run, ("range", 3f), ("damage", 1f), ("tba", 0.1f));
            Wax held = Walker(0.5f);
            Wax closer = SpawnWaxAt(WaxDef(maxHp: 100000f, speed: 0.1f), MakePath(this.wall, new Vector2(0f, 5f), new Vector2(0f, -5f)), new Vector2(0f, -1.5f), 1, 6.5f);
            yield return Until(() => held.IsFightingSquad, 1f);
            run.BeginDay();
            float heldHp = held.Hp, closerHp = closer.Hp;

            yield return Seconds(0.5f);
            Assert.Less(held.Hp, heldHp);
            Assert.AreEqual(closerHp, closer.Hp, 0.01f, "the one past them waits");
        }

        [UnityTest]
        public IEnumerator Hunter_OnlyMovesWhenThePlayerSendsIt()
        {
            Squad squad = Blockers(out LevelRun run, ("range", 1f), ("moveSpeed", 4f));
            Vector2 post = squad.Post.Position;
            // One wax just out of its range beside the road, and one that walks past on a road 2 units away.
            Park(WaxDef(maxHp: 100000f), new Vector2(1.8f, 0f));
            SpawnWaxAt(WaxDef(maxHp: 100000f, speed: 2f), MakePath(this.wall, new Vector2(-2f, 5f), new Vector2(-2f, -5f)), new Vector2(-2f, 1.5f), 1);
            run.BeginDay();
            yield return Seconds(1.5f);
            Assert.AreEqual(post, (Vector2)squad.transform.position, "no wax draws it off its post");

            Assert.IsTrue(run.MoveSquad(squad, run.SquadPosts[1]));
            yield return Until(() => !squad.IsMoving, 5f);
            Assert.Less(Vector2.Distance(run.SquadPosts[1].Position, squad.transform.position), 0.01f, "the player's order does");
        }

        // ── Công binh ──

        // An engineer squad at a post by the wall, and a tower at `at` on a plot of its own.
        private Squad Engineers(Vector2 at, out LevelRun run, out BuildPlot plot, params (string, object)[] fields)
        {
            Squad prefab = Prefab("Engineer", SquadPostKind.Support, fields);
            plot = Track(new GameObject("Plot")).AddComponent<BuildPlot>();
            run = Run(new[] { prefab }, new[] { Post(SquadPostKind.Support, new Vector2(1f, -4f)) }, new[] { plot }, resources: 200);
            Structure tower = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), at);
            plot.Place(tower, "Test", 50);
            return run.Train(prefab);
        }

        [UnityTest]
        public IEnumerator Engineer_RepairsTheWall_OnlyNextToIt()
        {
            Squad engineer = Prefab("Engineer", SquadPostKind.Road, ("wallRepairPerSecond", 10f), ("wallHpPerXp", 5f));
            SquadPost far = Post(SquadPostKind.Road, new Vector2(0f, 1f));
            SquadPost near = Post(SquadPostKind.Support, new Vector2(1f, -4f));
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
        public IEnumerator Engineer_RebuildsARuinInRange_ForFree_AndComesBack()
        {
            Squad squad = Engineers(new Vector2(1.2f, -3f), out LevelRun run, out BuildPlot plot,
                ("range", 3f), ("moveSpeed", 6f), ("rebuildSeconds", 0.5f), ("xpPerRebuild", 3));
            yield return null;
            Structure tower = plot.Occupant;
            int before = run.Resources;
            tower.Shatter();
            KeepTheDayGoing();
            run.BeginDay();
            yield return Until(() => squad.Crew.WorkerCount > 0, 1f);
            Assert.AreEqual(1, squad.Crew.WorkerCount, "one soldier sets off");
            Assert.AreEqual(StructureState.Rubble, tower.State, "nothing happens before he gets there");

            yield return Until(() => squad.Rebuilding != null, 3f);
            Assert.AreSame(plot, squad.Rebuilding);
            Assert.IsTrue(tower.IsBuilding);
            yield return Until(() => squad.Rebuilding == null, 3f);
            Assert.AreEqual(StructureState.Active, tower.State);
            Assert.IsFalse(tower.IsBuilding);
            Assert.AreEqual(before, run.Resources, "free");
            Assert.AreEqual(3, squad.Xp);
            yield return Until(() => squad.Crew.WorkerCount == 0, 3f);
            Assert.AreEqual(3, squad.PresentCount, "back in the row");
        }

        [UnityTest]
        public IEnumerator Engineer_MendsFurtherThanHeShoots()
        {
            Squad squad = Engineers(new Vector2(1.2f, -2.5f), out LevelRun run, out BuildPlot plot,
                ("range", 0.5f), ("repairRange", 3f), ("moveSpeed", 6f), ("rebuildSeconds", 0.5f));
            yield return null;
            plot.Occupant.Shatter();
            KeepTheDayGoing();
            run.BeginDay();
            yield return Until(() => squad.Crew.WorkerCount > 0, 1f);
            Assert.AreEqual(1, squad.Crew.WorkerCount);
        }

        [UnityTest]
        public IEnumerator Engineer_LeavesARuinOutOfRangeAlone()
        {
            Squad squad = Engineers(new Vector2(1f, 3f), out LevelRun run, out BuildPlot plot, ("range", 3f), ("rebuildSeconds", 0.2f));
            yield return null;
            plot.Occupant.Shatter();
            KeepTheDayGoing();
            run.BeginDay();
            yield return Seconds(0.5f);
            Assert.AreEqual(0, squad.Crew.WorkerCount);
        }

        [UnityTest]
        public IEnumerator Engineer_CoolsAnOverheatedTower_WhichKeepsItsTier()
        {
            Squad squad = Engineers(new Vector2(1.2f, -3f), out LevelRun run, out BuildPlot plot,
                ("range", 3f), ("moveSpeed", 6f), ("rebuildSeconds", 5f), ("coolSeconds", 0.4f), ("xpPerRebuild", 3));
            yield return null;
            Structure tower = plot.Occupant;
            SetField(tower, "tier", 1);
            tower.HitByLight(true);
            Assert.AreEqual(StructureState.Overheated, tower.State);
            KeepTheDayGoing();
            run.BeginDay();
            yield return Until(() => tower.State == StructureState.Active, 5f);
            Assert.AreEqual(StructureState.Active, tower.State);
            Assert.AreEqual(1, tower.Tier);
            Assert.AreEqual(3, squad.Xp);
        }

        [UnityTest]
        public IEnumerator Engineer_ClosesTheCracksOfAStormBolt()
        {
            Squad squad = Engineers(new Vector2(1.2f, -3f), out LevelRun run, out BuildPlot plot,
                ("range", 3f), ("moveSpeed", 6f), ("rebuildSeconds", 5f), ("coolSeconds", 0.3f));
            yield return null;
            plot.Occupant.HitByStorm(false);
            Assert.IsTrue(plot.Occupant.IsCracked);
            KeepTheDayGoing();
            run.BeginDay();
            yield return Until(() => !plot.Occupant.IsCracked, 5f);
            Assert.IsFalse(plot.Occupant.IsCracked);
            yield return Until(() => squad.Crew.WorkerCount == 0, 3f);
            Assert.AreEqual(0, squad.Crew.WorkerCount);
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
