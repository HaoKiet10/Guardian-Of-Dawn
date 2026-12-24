using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // Map 4 additions to LevelRun (production/plans/map-4-white-plains.md): storm days, overheated structures
    // cooling at night, rebuilding rubble, research bought with samples.
    public class LevelRunTests : GameplayTestBase
    {
        private const int Seed = 1234;

        // A level whose days have no wax, so every dawn ends the day at once.
        private LevelDefinition Level(int days = 3, float stormChance = 0f, int[] stormFreeDays = null,
                                      string[] research = null, ResearchNode[] nodes = null)
        {
            LevelDefinition level = Track(ScriptableObject.CreateInstance<LevelDefinition>());
            var dayList = new LevelDefinition.Day[days];
            for (int i = 0; i < days; i++) dayList[i] = new LevelDefinition.Day();
            SetField(level, "days", dayList);
            SetField(level, "wallLevels", new[] { new LevelDefinition.WallLevel { label = "Wall", maxHp = 100f } });
            SetField(level, "startResources", 200);
            SetField(level, "dayClearBonus", 0);
            SetField(level, "dayClearBonusPerDay", 0);
            SetField(level, "stormChance", stormChance);
            SetField(level, "stormFreeDays", stormFreeDays ?? new int[0]);
            SetField(level, "stormDelaySeconds", 0.05f);
            SetField(level, "stormWarningSeconds", 0.1f);
            SetField(level, "startingResearch", research ?? new string[0]);
            SetField(level, "researchNodes", nodes ?? new ResearchNode[0]);
            return level;
        }

        private LevelRun Run(LevelDefinition level, out BuildPlot plot)
        {
            Wall wall = MakeWall(new Vector2(0f, -5f));
            WaxPath path = MakePath(wall, new Vector2(0f, 5f), new Vector2(0f, -5f));

            var plotGo = Track(new GameObject("Plot"));
            plot = plotGo.AddComponent<BuildPlot>();

            // The prefab stand-in sits under an inactive parent, so it never runs itself but its clones are active.
            var holder = Track(new GameObject("Prefab Holder"));
            holder.SetActive(false);
            var template = new GameObject("Wax Template");
            template.transform.SetParent(holder.transform, false);
            Wax waxPrefab = template.AddComponent<Wax>();

            var go = new GameObject("Test Level");
            go.SetActive(false);
            SolarStorm storm = go.AddComponent<SolarStorm>();
            SetField(storm, "twoTargetChance", 0f);
            LevelRun run = go.AddComponent<LevelRun>();
            SetField(run, "definition", level);
            SetField(run, "waxPrefab", waxPrefab);
            SetField(run, "wall", wall);
            SetField(run, "routes", new[] { path });
            SetField(run, "plots", new[] { plot });
            SetField(run, "storm", storm);
            SetField(run, "seed", Seed);
            go.SetActive(true);
            Track(go);
            return run;
        }

        private Structure PlaceTower(BuildPlot plot, int paid)
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), new Vector2(2f, 0f));
            plot.Place(tower, "Test", paid);
            return tower;
        }

        private static void Kill(LevelRun run, WaxDefinition definition)
        {
            // LevelRun pays out for the wax it spawned; call its handler as a spawned wax's death would.
            // Inactive: it never starts walking or registers, it only carries the definition.
            var go = new GameObject("Dead Wax");
            go.SetActive(false);
            Wax wax = go.AddComponent<Wax>();
            wax.Init(definition, null);
            typeof(LevelRun).GetMethod("OnWaxDied", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(run, new object[] { wax });
            Object.Destroy(go);
        }

        // ── rebuild ──

        [UnityTest]
        public IEnumerator Rebuild_Rubble_CostsHalfWhatWasPaid()
        {
            LevelRun run = Run(Level(), out BuildPlot plot);
            yield return null;
            Structure tower = PlaceTower(plot, 50);
            tower.Shatter();

            Assert.AreEqual(25, run.RebuildCost(plot));
            Assert.IsTrue(run.Rebuild(plot));
            Assert.AreEqual(175, run.Resources);
            Assert.AreEqual(StructureState.Active, tower.State);
        }

        [UnityTest]
        public IEnumerator Rebuild_WithFieldWorkshop_CostsAQuarter()
        {
            LevelRun run = Run(Level(research: new[] { ResearchState.FieldWorkshop }), out BuildPlot plot);
            yield return null;
            PlaceTower(plot, 50).Shatter();

            Assert.AreEqual(13, run.RebuildCost(plot));
        }

        [UnityTest]
        public IEnumerator Rebuild_StandingTower_IsRefused()
        {
            LevelRun run = Run(Level(), out BuildPlot plot);
            yield return null;
            PlaceTower(plot, 50);

            Assert.IsFalse(run.Rebuild(plot));
            Assert.AreEqual(200, run.Resources);
        }

        [UnityTest]
        public IEnumerator SellValue_Rubble_IsNothing()
        {
            LevelRun run = Run(Level(), out BuildPlot plot);
            yield return null;
            Structure tower = PlaceTower(plot, 50);
            Assert.AreEqual(25, run.SellValue(plot));

            tower.Shatter();

            Assert.AreEqual(0, run.SellValue(plot));
        }

        // ── night ──

        [UnityTest]
        public IEnumerator NextNight_OverheatedStructure_WorksAgain()
        {
            LevelRun run = Run(Level(), out BuildPlot plot);
            yield return null;
            Structure tower = PlaceTower(plot, 50);
            tower.HitByLight(true);

            run.BeginDay();
            yield return Until(() => run.Day == 2, 2f);

            Assert.AreEqual(LevelPhase.Night, run.Phase);
            Assert.AreEqual(StructureState.Active, tower.State);
        }

        [UnityTest]
        public IEnumerator DayHeld_WallGetsBackATenthOfItsMaximum()
        {
            LevelRun run = Run(Level(), out BuildPlot _);
            yield return null;
            run.Wall.TakeDamage(50f);
            float hurt = run.Wall.Hp;

            run.BeginDay();
            yield return Until(() => run.Day == 2, 2f);

            Assert.AreEqual(hurt + run.Wall.MaxHp * 0.1f, run.Wall.Hp, 0.01f);
            Assert.AreEqual(Mathf.RoundToInt(run.Wall.MaxHp * 0.1f), run.LastWallHeal);
        }

        [UnityTest]
        public IEnumerator DayHeld_WallNearlyFull_StopsAtItsMaximum()
        {
            LevelRun run = Run(Level(), out BuildPlot _);
            yield return null;
            run.Wall.TakeDamage(3f);

            run.BeginDay();
            yield return Until(() => run.Day == 2, 2f);

            Assert.AreEqual(run.Wall.MaxHp, run.Wall.Hp, 0.01f);
        }

        [UnityTest]
        public IEnumerator SpeedPicked_RunsTheNightAtOne_AndComesBackNextDay()
        {
            LevelRun run = Run(Level(days: 3), out BuildPlot _);
            yield return null;
            run.BeginDay();
            run.SetSpeed(2f);
            Assert.AreEqual(2f, Time.timeScale);

            yield return Until(() => run.Day == 2, 2f);
            Assert.AreEqual(LevelPhase.Night, run.Phase);
            Assert.AreEqual(1f, Time.timeScale, "the night runs at x1");
            Assert.AreEqual(2f, run.Speed, "the pick is kept");

            run.BeginDay();
            Assert.AreEqual(2f, Time.timeScale, "the next day is x2 again without a new click");
        }

        [UnityTest]
        public IEnumerator WavedDay_CountsTheWavesAsTheyStart()
        {
            LevelDefinition level = Level();
            level.Days[0].entries = new[]
            {
                new LevelDefinition.WaveEntry { wax = WaxDef(), count = 1, route = 0, startDelay = 0f },
                new LevelDefinition.WaveEntry { wax = WaxDef(), count = 1, route = 0, startDelay = 0.3f, wave = 1 },
                new LevelDefinition.WaveEntry { wax = WaxDef(), count = 1, route = 0, startDelay = 30f, wave = 2 },
            };
            LevelRun run = Run(level, out BuildPlot _);
            yield return null;
            var started = new System.Collections.Generic.List<int>();
            run.WaveStarted += started.Add;

            run.BeginDay();
            yield return Until(() => run.CurrentWave == 2, 2f);

            Assert.AreEqual(3, run.WaveCount);
            CollectionAssert.AreEqual(new[] { 1, 2 }, started, "the third wave waits for its start");
        }

        // ── storm ──

        [UnityTest]
        public IEnumerator StormDay_BoltHitsTheStructureDuringTheDay()
        {
            LevelDefinition level = Level(stormChance: 1f);
            // Keep the day going until the bolt falls: one wax still waiting to spawn 30 s in.
            level.Days[0].entries = new[] { new LevelDefinition.WaveEntry { wax = WaxDef(), count = 1, route = 0, startDelay = 30f } };
            LevelRun run = Run(level, out BuildPlot plot);
            yield return null;
            Structure tower = PlaceTower(plot, 50);
            Assert.IsTrue(run.StormToday, "chance 1: day 1 has a storm");

            run.BeginDay();
            yield return Until(() => tower.State == StructureState.Rubble, 2f);

            Assert.AreEqual(StructureState.Rubble, tower.State);
        }

        [UnityTest]
        public IEnumerator StormFreeDay_HasNoStorm()
        {
            LevelRun run = Run(Level(stormChance: 1f, stormFreeDays: new[] { 1 }), out BuildPlot _);
            yield return null;

            Assert.IsFalse(run.StormToday);
        }

        [UnityTest]
        public IEnumerator NoStormChance_NeverStorms()
        {
            LevelRun run = Run(Level(days: 4), out BuildPlot _);
            yield return null;

            for (int day = 1; day <= 3; day++)
            {
                Assert.IsFalse(run.StormToday, $"day {day}");
                run.BeginDay();
                yield return Until(() => run.Day == day + 1, 2f);
            }
        }

        // ── research ──

        private static ResearchNode Plating(int cost = 2) =>
            new ResearchNode(ResearchState.ReflectivePlating, "Giáp phản quang", "", 4, cost, ResearchState.SunRod);

        private static ResearchNode Workshop(int cost = 2) =>
            new ResearchNode(ResearchState.FieldWorkshop, "Xưởng dã chiến", "", 4, cost);

        [UnityTest]
        public IEnumerator WaxDeath_DropsItsSample()
        {
            LevelRun run = Run(Level(), out BuildPlot _);
            yield return null;
            WaxDefinition lens = WaxDef();
            SetField(lens, "sampleTier", 4);

            Kill(run, lens);
            Kill(run, lens);

            Assert.AreEqual(2, run.Samples(4));
            Assert.AreEqual(0, run.Samples(3));
        }

        [UnityTest]
        public IEnumerator WaxDeath_PaysExactlyItsBounty()
        {
            LevelRun run = Run(Level(), out BuildPlot _);
            yield return null;
            WaxDefinition tiger = WaxDef();
            SetField(tiger, "resourceDrop", 3);
            int before = run.Resources;

            Kill(run, tiger);
            Kill(run, tiger);
            Kill(run, tiger);

            Assert.AreEqual(before + 9, run.Resources);
        }

        [UnityTest]
        public IEnumerator TryResearch_PaysSamplesAndTurnsTheEffectOn()
        {
            ResearchNode plating = Plating();
            LevelRun run = Run(Level(research: new[] { ResearchState.SunRod }, nodes: new[] { plating }), out BuildPlot plot);
            yield return null;
            WaxDefinition lens = WaxDef();
            SetField(lens, "sampleTier", 4);
            for (int i = 0; i < 3; i++) Kill(run, lens);

            Assert.IsTrue(run.TryResearch(plating));
            Assert.AreEqual(1, run.Samples(4));
            Assert.IsTrue(ResearchState.Active.Has(ResearchState.ReflectivePlating), "light strikes read the run's research");

            Structure tower = PlaceTower(plot, 50);
            LightStrike.Hit(tower);
            Assert.AreEqual(StructureState.Overheated, tower.State);
        }

        [UnityTest]
        public IEnumerator TryResearch_OneNodeAPerNight()
        {
            ResearchNode plating = Plating(), workshop = Workshop();
            LevelRun run = Run(Level(research: new[] { ResearchState.SunRod }, nodes: new[] { plating, workshop }), out BuildPlot _);
            yield return null;
            WaxDefinition lens = WaxDef();
            SetField(lens, "sampleTier", 4);
            for (int i = 0; i < 6; i++) Kill(run, lens);

            Assert.IsTrue(run.TryResearch(plating));
            Assert.IsFalse(run.TryResearch(workshop), "second node the same night");

            run.BeginDay();
            yield return Until(() => run.Day == 2, 2f);
            Assert.IsTrue(run.TryResearch(workshop), "next night");
        }

        [UnityTest]
        public IEnumerator TryResearch_MissingPrerequisiteOrSamples_IsRefused()
        {
            ResearchNode plating = Plating(), workshop = Workshop(cost: 9);
            LevelRun run = Run(Level(nodes: new[] { plating, workshop }), out BuildPlot _);
            yield return null;
            WaxDefinition lens = WaxDef();
            SetField(lens, "sampleTier", 4);
            for (int i = 0; i < 5; i++) Kill(run, lens);

            Assert.IsFalse(run.TryResearch(plating), "needs R07 first");
            Assert.IsFalse(run.TryResearch(workshop), "needs 9 samples");
            Assert.AreEqual(5, run.Samples(4));
        }

        // The night forecast signs count wax per route with the same rule BeginDay spawns them with.
        [Test]
        public void RouteCounts_FollowTheSpawnRule()
        {
            WaxDefinition standard = Track(ScriptableObject.CreateInstance<WaxDefinition>());
            WaxDefinition tiger = Track(ScriptableObject.CreateInstance<WaxDefinition>());
            var day = new LevelDefinition.Day
            {
                entries = new[]
                {
                    new LevelDefinition.WaveEntry { wax = standard, count = 7, groupSize = 2, route = 1 },
                    // -1 spreads the groups over every route in turn: groups of 2 -> routes 0, 1, 2, 0.
                    new LevelDefinition.WaveEntry { wax = tiger, count = 7, groupSize = 2, route = -1 },
                    // A route past the last one walks the last route.
                    new LevelDefinition.WaveEntry { wax = standard, count = 1, groupSize = 1, route = 9 },
                },
            };

            var counts = LevelRun.RouteCounts(day, 3);

            Assert.AreEqual(3, counts.Length);
            CollectionAssert.AreEqual(new[] { (tiger, 3) }, counts[0]);
            CollectionAssert.AreEqual(new[] { (standard, 7), (tiger, 2) }, counts[1]);
            CollectionAssert.AreEqual(new[] { (tiger, 2), (standard, 1) }, counts[2]);
        }

        // ── tutorial level (TutorialDirector) ──

        private LevelDefinition WithTutorial(out LevelDefinition tutorial)
        {
            LevelDefinition real = Level(days: 4);
            tutorial = Level(days: 2);
            SetField(tutorial, "startResources", 300);
            SetField(tutorial, "guided", true);
            SetField(real, "tutorialLevel", tutorial);
            return real;
        }

        [UnityTest]
        public IEnumerator Tutorial_PlaysInTheMapsPlace_UntilItIsDone()
        {
            bool wasDone = UI.TutorialProgress.IsDone;
            try
            {
                UI.TutorialProgress.ResetTutorial();
                LevelRun first = Run(WithTutorial(out LevelDefinition tutorial), out BuildPlot _);
                yield return null;

                Assert.IsTrue(first.IsTutorial);
                Assert.AreSame(tutorial, first.Definition);
                Assert.AreEqual(2, first.DayCount);
                Assert.AreEqual(300, first.Resources);

                UI.TutorialProgress.MarkDone();
                LevelRun real = Run(WithTutorial(out LevelDefinition _), out BuildPlot _);
                yield return null;

                Assert.IsFalse(real.IsTutorial);
                Assert.AreEqual(4, real.DayCount);
                Assert.AreEqual(200, real.Resources);
            }
            finally
            {
                if (wasDone) UI.TutorialProgress.MarkDone();
                else UI.TutorialProgress.ResetTutorial();
            }
        }

        [UnityTest]
        public IEnumerator Tutorial_IsWonAfterItsOwnDays()
        {
            bool wasDone = UI.TutorialProgress.IsDone;
            try
            {
                UI.TutorialProgress.ResetTutorial();
                LevelRun run = Run(WithTutorial(out LevelDefinition _), out BuildPlot _);
                yield return null;

                // Days without wax end on the next frame.
                run.BeginDay();
                yield return null;
                run.BeginDay();
                yield return null;

                Assert.AreEqual(LevelPhase.Won, run.Phase);
            }
            finally
            {
                if (wasDone) UI.TutorialProgress.MarkDone();
                else UI.TutorialProgress.ResetTutorial();
            }
        }
    }
}
