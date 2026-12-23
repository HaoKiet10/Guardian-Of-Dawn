using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // Bringing squads into a level (GDD 4.5, 4.6, 4.9): training at night onto posts, moving between posts,
    // the three-squad cap, dismissing wiped squads, and carrying squads to the next map.
    public class SquadTrainingTests : GameplayTestBase
    {
        private const int Cost = 60;

        private GameObject prefabHolder;

        // A squad "prefab": a Squad under an inactive holder, so it never wakes; its copies do.
        private Squad Prefab(string name, SquadPostKind kind)
        {
            if (this.prefabHolder == null)
            {
                this.prefabHolder = Track(new GameObject("Prefabs"));
                this.prefabHolder.SetActive(false);
            }
            SquadDefinition def = Track(ScriptableObject.CreateInstance<SquadDefinition>());
            def.name = name;
            SetField(def, "displayName", name);
            SetField(def, "trainCost", Cost);
            SetField(def, "postKind", kind);
            SetField(def, "range", 0.1f);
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

        private LevelRun Run(Squad[] prefabs, SquadPost[] posts, int days = 2, int resources = 500, bool roster = false)
        {
            LevelDefinition level = Track(ScriptableObject.CreateInstance<LevelDefinition>());
            var dayList = new LevelDefinition.Day[days];
            for (int i = 0; i < days; i++) dayList[i] = new LevelDefinition.Day();
            SetField(level, "days", dayList);
            SetField(level, "wallLevels", new[] { new LevelDefinition.WallLevel { label = "Wall", maxHp = 100f } });
            SetField(level, "startResources", resources);
            SetField(level, "dayClearBonus", 0);
            SetField(level, "dayClearBonusPerDay", 0);

            Wall wall = MakeWall(new Vector2(0f, -5f));
            WaxPath path = MakePath(wall, new Vector2(0f, 5f), new Vector2(0f, -5f));
            var go = new GameObject("Test Level");
            go.SetActive(false);
            LevelRun run = go.AddComponent<LevelRun>();
            SetField(run, "definition", level);
            SetField(run, "wall", wall);
            SetField(run, "routes", new[] { path });
            SetField(run, "squadPrefabs", prefabs);
            SetField(run, "squadPosts", posts);
            SetField(run, "useRoster", roster);
            go.SetActive(true);
            Track(go);
            run.SquadJoined += squad => Track(squad.gameObject);
            return run;
        }

        [UnityTest]
        public IEnumerator Train_IsLockedUntilItsResearchIsDone()
        {
            Squad warden = Prefab("Warden", SquadPostKind.Wall);
            SetField(warden.Definition, "research", ResearchState.LightSurvival);
            SquadPost post = Post(SquadPostKind.Wall, new Vector2(5f, -4f));
            LevelRun run = Run(new[] { warden }, new[] { post });
            yield return null;

            Assert.IsFalse(run.IsUnlocked(warden.Definition));
            Assert.IsFalse(run.HasSquads, "no squad type researched, so no squads on this map yet");
            Assert.IsNull(run.Train(warden));
            Assert.AreEqual(0, run.Squads.Count);

            run.Research.Complete(ResearchState.LightSurvival);
            Assert.IsTrue(run.HasSquads);
            Assert.IsNotNull(run.Train(warden));
            Assert.AreEqual(1, run.Squads.Count);
        }

        // ── squads on the wall lend it their health ──

        [UnityTest]
        public IEnumerator Warden_AddsItsHealthToTheWall_GrowingWithItsRank()
        {
            Squad warden = Prefab("Warden", SquadPostKind.Wall);
            SetField(warden.Definition, "maxHp", 120f);
            Squad hunter = Prefab("Hunter", SquadPostKind.Road);
            LevelRun run = Run(new[] { warden, hunter }, new[]
            {
                Post(SquadPostKind.Wall, new Vector2(5f, -4f)), Post(SquadPostKind.Wall, new Vector2(-5f, -4f)), Post(SquadPostKind.Road, new Vector2(2f, 1f)),
            }, resources: 1000);
            yield return null;
            Wall wall = run.Wall;
            wall.TakeDamage(40f);

            run.Train(hunter);
            Assert.AreEqual(100f, wall.MaxHp, "squads on the road leave the wall as it is");

            Squad first = run.Train(warden);
            Assert.AreEqual(220f, wall.MaxHp, 0.01f);
            Assert.AreEqual(180f, wall.Hp, 0.01f, "the wall gains the health at once, but its damage stays");

            first.AddXp(1000);
            Assert.AreEqual(100f + first.MaxHp, wall.MaxHp, 0.01f, "a rank up raises it");
            Assert.Greater(first.MaxHp, 120f);

            Squad second = run.Train(warden);
            Assert.AreEqual(100f + first.MaxHp + second.MaxHp, wall.MaxHp, 0.01f, "two squads add up");

            Assert.IsTrue(run.RepairWall());
            Assert.AreEqual(wall.MaxHp, wall.Hp, 0.01f, "repairs fill the added part too");
        }

        [UnityTest]
        public IEnumerator Warden_BroughtFromTheLastMap_AddsItsHealth_AndAWallUpgradeKeepsIt()
        {
            var wall = MakeWall(new Vector2(20f, 0f));
            var guard = Track(new GameObject("Guard"));
            wall.SetGuard(guard, 120f);
            wall.Reinforce(180f);
            Assert.AreEqual(300f, wall.MaxHp, 0.01f, "the upgrade raises the wall's own part");
            Assert.AreEqual(300f, wall.Hp, 0.01f);
            wall.TakeDamage(50f);
            wall.SetGuard(guard, 0f);
            Assert.AreEqual(180f, wall.MaxHp, 0.01f);
            Assert.AreEqual(180f, wall.Hp, 0.01f, "taking it back only trims what is above the new maximum");

            Squad warden = Prefab("Warden", SquadPostKind.Wall);
            LevelRun first = Run(new[] { warden }, new[] { Post(SquadPostKind.Wall, new Vector2(5f, -4f)) }, days: 1, resources: 1000, roster: true);
            yield return null;
            Squad veteran = first.Train(warden);
            veteran.AddXp(1000);
            first.BeginDay();
            yield return Until(() => first.Phase == LevelPhase.Won, 3f);
            Assert.AreEqual(LevelPhase.Won, first.Phase);

            LevelRun next = Run(new[] { warden }, new[] { Post(SquadPostKind.Wall, new Vector2(5f, 4f)) }, roster: true);
            yield return null;
            Assert.AreEqual(1, next.Squads.Count);
            Assert.AreEqual(100f + next.Squads[0].MaxHp, next.Wall.MaxHp, 0.01f, "with the rank it kept");
            Assert.AreEqual(next.Wall.MaxHp, next.Wall.Hp, 0.01f);
        }

        // ── healing at night (GDD 4.5, 4.9) ──

        [UnityTest]
        public IEnumerator Heal_CostsByHowHurtTheSquadIs_BringsBackTheFallen_AndKeepsTheRank()
        {
            Squad hunter = Prefab("Hunter", SquadPostKind.Road);
            LevelRun run = Run(new[] { hunter }, new[] { Post(SquadPostKind.Road, new Vector2(2f, 1f)) }, resources: 1000);
            yield return null;
            Squad squad = run.Train(hunter);
            squad.AddXp(1000);
            int rank = squad.Rank;
            Assert.Greater(rank, 1);
            Assert.AreEqual(0, run.HealCost(squad), "nothing to pay for a healthy squad");
            Assert.IsFalse(run.HealSquad(squad));

            var places = new System.Collections.Generic.List<Vector3>();
            foreach (Soldier soldier in squad.Members) places.Add(soldier.transform.localPosition);
            // The first one falls, so the replacement has to find his place rather than the end of the row.
            squad.TakeDamage(squad.MaxHp * 0.5f, squad.Members[0]);
            Assert.AreEqual(2, squad.AliveCount);
            int before = run.Resources;
            int cost = run.HealCost(squad);
            Assert.AreEqual(Mathf.CeilToInt(Cost * 0.5f * 0.5f), cost, "half the training price for a squad all but gone, so a quarter at half health");

            Assert.IsTrue(run.HealSquad(squad));
            yield return null;
            Assert.AreEqual(before - cost, run.Resources);
            Assert.AreEqual(squad.MaxHp, squad.Hp, 0.01f);
            Assert.AreEqual(3, squad.AliveCount);
            Assert.AreEqual(rank, squad.Rank, "the rank stays");
            foreach (Vector3 place in places)
            {
                Assert.IsTrue(System.Linq.Enumerable.Any(squad.Members, s => (s.transform.localPosition - place).sqrMagnitude < 1e-6f), "every place in the row is filled");
            }

            // The new soldier shares the health like the others.
            squad.TakeDamage(squad.MaxHp * 0.4f);
            Assert.AreEqual(2, squad.AliveCount);
            Assert.IsTrue(run.HealSquad(squad), "and can be healed again");
            Assert.AreEqual(3, squad.AliveCount);
        }

        [UnityTest]
        public IEnumerator Heal_OnlyAtNight_WithEnoughResources_AndNotAWipedSquad()
        {
            Squad hunter = Prefab("Hunter", SquadPostKind.Road);
            LevelRun run = Run(new[] { hunter }, new[] { Post(SquadPostKind.Road, new Vector2(2f, 1f)) }, resources: Cost);
            yield return null;
            Squad squad = run.Train(hunter);
            squad.TakeDamage(squad.MaxHp * 0.5f);
            Assert.Greater(run.HealCost(squad), run.Resources);
            Assert.IsFalse(run.HealSquad(squad), "can't pay");
            Assert.AreEqual(2, squad.AliveCount);

            LevelRun rich = Run(new[] { hunter }, new[] { Post(SquadPostKind.Road, new Vector2(-2f, 1f)) }, resources: 1000);
            yield return null;
            Squad other = rich.Train(hunter);
            other.TakeDamage(other.MaxHp * 0.5f);
            Assert.IsFalse(rich.HealSquad(squad), "not this level's squad");
            Park(WaxDef(maxHp: 100000f), new Vector2(40f, 40f));
            rich.BeginDay();
            Assert.IsFalse(rich.HealSquad(other), "not during the day");
            other.TakeDamage(1000f);
            Assert.AreEqual(0, rich.HealCost(other), "a wiped squad is gone");
        }

        [UnityTest]
        public IEnumerator Train_PaysAndStandsOnTheFirstFreePostOfItsKind()
        {
            Squad hunter = Prefab("Hunter", SquadPostKind.Road);
            Squad warden = Prefab("Warden", SquadPostKind.Wall);
            SquadPost wallPost = Post(SquadPostKind.Wall, new Vector2(5f, -4f));
            SquadPost field1 = Post(SquadPostKind.Road, new Vector2(2f, 1f));
            SquadPost field2 = Post(SquadPostKind.Road, new Vector2(-2f, 1f));
            LevelRun run = Run(new[] { warden, hunter }, new[] { wallPost, field1, field2 }, resources: 200);
            yield return null;

            Squad trained = run.Train(hunter);
            Assert.IsNotNull(trained);
            Assert.AreEqual(200 - Cost, run.Resources, "training costs the squad's price");
            Assert.AreSame(field1, trained.Post);
            Assert.AreSame(trained, field1.Occupant);
            Assert.AreEqual((Vector2)field1.transform.position, (Vector2)trained.transform.position);

            Squad second = run.Train(hunter);
            Assert.AreSame(field2, second.Post, "the next squad of that kind takes the next free post");
            Squad onWall = run.Train(warden);
            Assert.AreSame(wallPost, onWall.Post, "a wall squad stands on a wall post");
            Assert.AreEqual(3, run.Squads.Count);
        }

        [UnityTest]
        public IEnumerator Train_NeedsNightMoneyRoomAndAPost()
        {
            Squad hunter = Prefab("Hunter", SquadPostKind.Road);
            Squad warden = Prefab("Warden", SquadPostKind.Wall);
            SquadPost[] posts =
            {
                Post(SquadPostKind.Road, new Vector2(1f, 0f)), Post(SquadPostKind.Road, new Vector2(2f, 0f)),
                Post(SquadPostKind.Road, new Vector2(3f, 0f)), Post(SquadPostKind.Road, new Vector2(4f, 0f)),
                Post(SquadPostKind.Wall, new Vector2(0f, -4f)),
            };
            LevelRun run = Run(new[] { hunter, warden }, posts, resources: Cost * 5);
            yield return null;

            Assert.IsNotNull(run.Train(warden));
            Assert.IsFalse(run.CanTrain(warden), "the only wall post is taken");
            Assert.IsNotNull(run.Train(hunter));
            Assert.IsNotNull(run.Train(hunter));
            Assert.IsFalse(run.CanTrain(hunter), "three squads at most (GDD 4.5)");
            Assert.IsNull(run.Train(hunter));
            Assert.AreEqual(3, run.Squads.Count);

            LevelRun poor = Run(new[] { hunter }, new[] { Post(SquadPostKind.Road, new Vector2(9f, 0f)) }, resources: Cost - 1);
            yield return null;
            Assert.IsFalse(poor.CanTrain(hunter), "not enough resources");

            LevelRun daytime = Run(new[] { hunter }, new[] { Post(SquadPostKind.Road, new Vector2(9f, 2f)) });
            yield return null;
            daytime.BeginDay();
            Assert.IsFalse(daytime.CanTrain(hunter), "training is a night action");
        }

        [UnityTest]
        public IEnumerator MoveSquad_GoesToAFreePostOfItsKindOnly()
        {
            Squad hunter = Prefab("Hunter", SquadPostKind.Road);
            Squad engineer = Prefab("Engineer", SquadPostKind.Support);
            SquadPost road1 = Post(SquadPostKind.Road, new Vector2(1f, 0f));
            SquadPost road2 = Post(SquadPostKind.Road, new Vector2(3f, 2f));
            SquadPost wallPost = Post(SquadPostKind.Wall, new Vector2(0f, -4f));
            SquadPost support = Post(SquadPostKind.Support, new Vector2(-2f, -3f));
            LevelRun run = Run(new[] { hunter, engineer }, new[] { road1, road2, wallPost, support });
            yield return null;
            Squad squad = run.Train(hunter);
            Squad builder = run.Train(engineer);
            Assert.AreSame(support, builder.Post, "an engineer stands on a support post");

            Assert.IsFalse(run.MoveSquad(squad, wallPost), "a road squad can't stand on the wall");
            Assert.IsFalse(run.MoveSquad(squad, support), "nor on an engineer's post");
            Assert.IsTrue(run.MoveSquad(squad, road2));
            Assert.AreSame(road2, squad.Post);
            Assert.IsTrue(road1.IsFree, "the old post is free again");
            Assert.AreEqual((Vector2)road2.transform.position, (Vector2)squad.transform.position, "at night it moves at once");
        }

        [UnityTest]
        public IEnumerator MoveSquad_InTheDay_RoadSquadsWalk_WallSquadsHold()
        {
            Squad hunter = Prefab("Hunter", SquadPostKind.Road);
            Squad warden = Prefab("Warden", SquadPostKind.Wall);
            SquadPost road1 = Post(SquadPostKind.Road, new Vector2(1f, 0f));
            SquadPost road2 = Post(SquadPostKind.Road, new Vector2(2f, 0f));
            SquadPost wall1 = Post(SquadPostKind.Wall, new Vector2(0f, -4f));
            SquadPost wall2 = Post(SquadPostKind.Wall, new Vector2(1f, -4f));
            // Wax keep the day going while the squad walks.
            LevelRun run = Run(new[] { hunter, warden }, new[] { road1, road2, wall1, wall2 });
            yield return null;
            Squad walker = run.Train(hunter);
            Squad holder = run.Train(warden);
            run.BeginDay();
            Wax keepsDayGoing = Park(WaxDef(maxHp: 100000f), new Vector2(30f, 30f));

            Assert.IsFalse(run.MoveSquad(holder, wall2), "Lính trấn thủ hold the wall in the day (GDD 4.6)");
            Assert.IsTrue(run.MoveSquad(walker, road2));
            Assert.AreSame(road2, walker.Post, "the post is taken at once");
            Assert.IsTrue(road1.IsFree);
            Assert.IsTrue(walker.IsMoving, "in the day the squad walks there");
            Assert.AreNotEqual((Vector2)road2.transform.position, (Vector2)walker.transform.position);

            yield return Until(() => !walker.IsMoving, 3f);
            Assert.Less(Vector2.Distance(road2.transform.position, walker.transform.position), 0.01f, "the road squad walked to its new post");
            Assert.IsNotNull(keepsDayGoing);
        }

        [UnityTest]
        public IEnumerator WipedSquad_LeavesAtDusk_FreeingItsPlace()
        {
            Squad hunter = Prefab("Hunter", SquadPostKind.Road);
            SquadPost post = Post(SquadPostKind.Road, new Vector2(1f, 0f));
            LevelRun run = Run(new[] { hunter }, new[] { post }, days: 3);
            yield return null;
            Squad squad = run.Train(hunter);
            yield return null;

            run.BeginDay();
            squad.TakeDamage(10000f);
            Assert.IsTrue(squad.IsWiped);
            // No wax that day, so the day ends on the next frame.
            yield return Until(() => run.Phase == LevelPhase.Night, 2f);

            Assert.AreEqual(0, run.Squads.Count, "the wiped squad is gone");
            Assert.IsTrue(post.IsFree);
            Assert.IsTrue(run.CanTrain(hunter), "its place can be trained again");
        }

        [UnityTest]
        public IEnumerator Roster_CarriesSquadsAndTheirRankToTheNextMap()
        {
            Squad hunter = Prefab("Hunter", SquadPostKind.Road);
            Squad warden = Prefab("Warden", SquadPostKind.Wall);
            LevelRun first = Run(new[] { warden, hunter },
                new[] { Post(SquadPostKind.Road, new Vector2(1f, 0f)), Post(SquadPostKind.Wall, new Vector2(0f, -4f)) },
                days: 1, roster: true);
            yield return null;
            Assert.AreEqual(0, first.Squads.Count, "no saved squads yet");
            Squad veteran = first.Train(hunter);
            first.Train(warden);
            veteran.AddXp(15); // rank 2 at 10 XP
            Assert.AreEqual(2, veteran.Rank);

            first.BeginDay();
            yield return Until(() => first.Phase == LevelPhase.Won, 2f);
            Assert.AreEqual(2, SquadRoster.Load().Count, "winning saves the squads");

            int resources = 300;
            LevelRun next = Run(new[] { warden, hunter },
                new[] { Post(SquadPostKind.Wall, new Vector2(20f, -4f)), Post(SquadPostKind.Road, new Vector2(21f, 0f)) },
                resources: resources, roster: true);
            yield return null;
            Assert.AreEqual(2, next.Squads.Count, "the saved squads join the next map");
            Squad carried = null;
            foreach (Squad squad in next.Squads)
            {
                if (squad.Definition.name == "Hunter") carried = squad;
            }
            Assert.IsNotNull(carried);
            Assert.AreEqual(2, carried.Rank, "rank carries over");
            Assert.AreEqual(15, carried.Xp);
            Assert.AreEqual(carried.MaxHp, carried.Hp, "at full health");
            Assert.IsNotNull(carried.Post);
            Assert.AreEqual(resources, next.Resources, "carried squads are free");
        }

        [UnityTest]
        public IEnumerator Roster_IsLeftAloneWhenTheLevelDoesNotUseIt()
        {
            Squad hunter = Prefab("Hunter", SquadPostKind.Road);
            LevelRun run = Run(new[] { hunter }, new[] { Post(SquadPostKind.Road, new Vector2(1f, 0f)) }, days: 1);
            yield return null;
            run.Train(hunter);
            run.BeginDay();
            yield return Until(() => run.Phase == LevelPhase.Won, 2f);
            Assert.AreEqual(0, SquadRoster.Load().Count);
        }
    }
}
