using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // Soldiers on the road: walking along it (also through a junction), holding wax there man to man, blows and
    // bullets that land when they arrive, a look per rank, and Công binh mending hurt towers.
    public class SoldierRoadTests : GameplayTestBase
    {
        private GameObject prefabHolder;
        private Wall wall;
        private readonly List<WaxPath> paths = new List<WaxPath>();

        // The real squad of the game, looks and all.
        private static Squad GamePrefab(string name) =>
            UnityEditor.AssetDatabase.LoadAssetAtPath<Squad>($"Assets/_Game/Prefabs/Squads/{name} Squad.prefab");

        private Squad Prefab(params (string field, object value)[] fields)
        {
            if (this.prefabHolder == null)
            {
                this.prefabHolder = Track(new GameObject("Prefabs"));
                this.prefabHolder.SetActive(false);
            }
            SquadDefinition def = Track(ScriptableObject.CreateInstance<SquadDefinition>());
            SetField(def, "trainCost", 10);
            SetField(def, "range", 0.1f);
            SetField(def, "damage", 0f);
            foreach (var (field, value) in fields) SetField(def, field, value);
            var go = new GameObject("Test Squad");
            go.transform.SetParent(this.prefabHolder.transform, false);
            Squad squad = go.AddComponent<Squad>();
            SetField(squad, "definition", def);
            return squad;
        }

        private SquadPost Post(Vector2 position)
        {
            var go = Track(new GameObject("Post"));
            go.transform.position = position;
            return go.AddComponent<SquadPost>();
        }

        private LevelRun Run(Squad prefab, SquadPost[] posts, BuildPlot[] plots = null, params Vector2[][] roads)
        {
            LevelDefinition level = Track(ScriptableObject.CreateInstance<LevelDefinition>());
            SetField(level, "days", new[] { new LevelDefinition.Day(), new LevelDefinition.Day() });
            SetField(level, "wallLevels", new[] { new LevelDefinition.WallLevel { label = "Wall", maxHp = 100000f } });
            SetField(level, "startResources", 500);
            this.wall = MakeWall(new Vector2(0f, -5f));
            if (roads.Length == 0) roads = new[] { new[] { new Vector2(0f, 5f), new Vector2(0f, -5f) } };
            this.paths.Clear();
            foreach (Vector2[] road in roads) this.paths.Add(MakePath(this.wall, road));
            var go = new GameObject("Test Level");
            go.SetActive(false);
            LevelRun run = go.AddComponent<LevelRun>();
            SetField(run, "definition", level);
            SetField(run, "wall", this.wall);
            SetField(run, "routes", this.paths.ToArray());
            SetField(run, "plots", plots ?? new BuildPlot[0]);
            SetField(run, "squadPrefabs", new[] { prefab });
            SetField(run, "squadPosts", posts);
            go.SetActive(true);
            Track(go);
            run.SquadJoined += squad => Track(squad.gameObject);
            return run;
        }

        private Squad TrainNow(LevelRun run, Squad prefab)
        {
            run.Research.Complete(prefab.Definition.Research);
            Squad squad = run.Train(prefab);
            Assert.IsNotNull(squad, "the squad could be trained");
            return squad;
        }

        private void KeepTheDayGoing() => Park(WaxDef(maxHp: 100000f), new Vector2(40f, 40f));

        private Wax Walker(float y, float speed = 1f, float wallDps = 0f, float hp = 100000f, bool boss = false)
        {
            WaxDefinition def = WaxDef(maxHp: hp, speed: speed, wallDps: wallDps);
            SetField(def, "isBoss", boss);
            return SpawnWaxAt(def, this.paths[0], new Vector2(0f, y), 1);
        }

        private float OffRoad(LevelRun run, Vector2 point)
        {
            run.Roads.Nearest(point, out _, out float off);
            return off;
        }

        // ── the road ──

        [Test]
        public void RoadLine_MeasuresAlongTheRoad_AndPutsLanesOnItsLeft()
        {
            var road = new RoadLine(new[] { Vector2.zero, new Vector2(4f, 0f), new Vector2(4f, 3f) });
            Assert.AreEqual(7f, road.Length, 1e-4f);
            Assert.AreEqual(new Vector2(4f, 1f), road.PointAt(5f));
            Assert.Less(Vector2.Distance(new Vector2(2f, 0.5f), road.At(2f, 0.5f)), 1e-4f);
            Assert.AreEqual(5.5f, road.Project(new Vector2(4.3f, 1.5f), out float off), 1e-4f);
            Assert.AreEqual(0.3f, off, 1e-4f);
        }

        [UnityTest]
        public IEnumerator Posts_BesideTheRoad_MoveOntoIt_ApartFromEachOther()
        {
            SquadPost[] posts = { Post(new Vector2(3f, 1f)), Post(new Vector2(-2f, 1f)), Post(new Vector2(1f, -4.9f)) };
            LevelRun run = Run(Prefab(), posts);
            yield return null;
            foreach (SquadPost post in posts) Assert.Less(OffRoad(run, post.Position), 1e-3f);
            Assert.GreaterOrEqual(Vector2.Distance(posts[0].Position, posts[1].Position), 0.99f);
            Assert.IsTrue(posts[2].NearWall, "the end of the road is by the wall");
            Assert.IsFalse(posts[0].NearWall);
        }

        [UnityTest]
        public IEnumerator Walk_ThroughAJunction_KeepsEverySoldierOnARoad()
        {
            // The second road comes from the east and joins the first at (0, 0).
            Squad prefab = Prefab(("moveSpeed", 3f));
            SquadPost from = Post(new Vector2(0f, 3f)), to = Post(new Vector2(4f, 0f));
            LevelRun run = Run(prefab, new[] { from, to }, null,
                new[] { new Vector2(0f, 5f), new Vector2(0f, -5f) },
                new[] { new Vector2(7f, 0f), Vector2.zero, new Vector2(0f, -5f) });
            yield return null;
            Squad squad = TrainNow(run, prefab);
            KeepTheDayGoing();
            run.BeginDay();
            Assert.IsTrue(run.MoveSquad(squad, to));

            var last = squad.Members.Select(s => (Vector2)s.transform.position).ToArray();
            float worst = 0f, longest = 0f;
            for (float end = Time.time + 6f; squad.IsMoving && Time.time < end;)
            {
                yield return null;
                for (int i = 0; i < 3; i++)
                {
                    Vector2 now = squad.Members[i].transform.position;
                    worst = Mathf.Max(worst, OffRoad(run, now));
                    longest = Mathf.Max(longest, Vector2.Distance(now, last[i]) - 3f * Time.deltaTime);
                    last[i] = now;
                }
            }
            Assert.IsFalse(squad.IsMoving, "arrived");
            Assert.AreEqual(to.Position, (Vector2)squad.transform.position);
            Assert.Less(worst, 0.6f, "nobody cuts the corner across the field");
            Assert.Less(longest, 0.12f, "nobody jumps");
        }

        [Test]
        public void Journey_OverAThirdRoad_StaysOnTheRoads()
        {
            this.wall = MakeWall(new Vector2(10f, 0f));
            var net = new RoadNet(new[]
            {
                MakePath(this.wall, new Vector2(0f, 5f), new Vector2(3f, 5f)),
                MakePath(this.wall, new Vector2(2f, 6f), new Vector2(2f, -1f)),
                MakePath(this.wall, new Vector2(0f, 0f), new Vector2(6f, 0f)),
            });
            RoadLine way = net.Journey(new Vector2(0.5f, 5f), new Vector2(5f, 0f));
            Assert.IsNotNull(way);
            for (float at = 0f; at <= way.Length; at += 0.1f)
            {
                net.Nearest(way.PointAt(at), out _, out float off);
                Assert.Less(off, 0.36f);
            }
        }

        // Soldiers only walk, so a road they cannot reach would be a road they cannot be sent to.
        [TestCase("Outskirts")]
        [TestCase("OldTown")]
        [TestCase("WhitePlains")]
        [TestCase("Harbor")]
        [TestCase("Observatory")]
        public void Maps_EveryRoadCanBeWalkedToFromEveryOther(string map)
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene($"Assets/Scenes/{map}/{map}.unity");
            try
            {
                LevelRun run = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LevelRun>(true)).First();
                var net = new RoadNet(GetField<WaxPath[]>(run, "routes"), run.Definition.Footpaths);
                foreach (RoadLine a in net.Lines)
                {
                    foreach (RoadLine b in net.Lines)
                    {
                        for (int k = 1; k < 8; k++)
                        {
                            Vector2 from = a.PointAt(a.Length * k / 8f), to = b.PointAt(b.Length * (8 - k) / 8f);
                            RoadLine way = net.Journey(from, to);
                            Assert.IsNotNull(way, $"{map}: {from} to {to}");
                            way.Project(from, out float offFrom);
                            way.Project(to, out float offTo);
                            Assert.Less(Mathf.Max(offFrom, offTo), 0.36f, $"{map}: {from} to {to}");
                        }
                    }
                }
            }
            finally
            {
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [UnityTest]
        public IEnumerator MoveSquadTo_SendsItToThatPlaceOnTheRoad_AndNowhereElse()
        {
            Squad prefab = Prefab(("moveSpeed", 6f));
            LevelRun run = Run(prefab, new[] { Post(new Vector2(0f, 3f)) });
            yield return null;
            Squad squad = TrainNow(run, prefab);
            KeepTheDayGoing();
            run.BeginDay();

            Assert.IsFalse(run.MoveSquadTo(squad, new Vector2(3f, 0f), 0.55f), "a field is no road");
            Assert.IsTrue(run.MoveSquadTo(squad, new Vector2(0.3f, -1f), 0.55f));
            yield return Until(() => !squad.IsMoving, 4f);
            Assert.Less(Vector2.Distance(new Vector2(0f, -1f), squad.transform.position), 0.01f);
            Assert.IsTrue(run.SquadPosts[0].IsFree);
        }

        [UnityTest]
        public IEnumerator Walk_StridesMatchTheRoadCovered()
        {
            Squad prefab = GamePrefab("Warden");
            SquadPost from = Post(new Vector2(0f, 3.5f)), to = Post(new Vector2(0f, -2f));
            LevelRun run = Run(prefab, new[] { from, to });
            yield return null;
            Squad squad = TrainNow(run, prefab);
            KeepTheDayGoing();
            run.BeginDay();
            yield return null;
            run.MoveSquad(squad, to);
            yield return Seconds(1f);

            Soldier soldier = squad.Members[0];
            SoldierAnimator anim = soldier.Animator;
            Vector2 start = soldier.transform.position;
            float strides = anim.Strides;
            yield return Seconds(1f);
            Assert.IsTrue(anim.Walking);
            float walked = Vector2.Distance(start, soldier.transform.position);
            Assert.Greater(walked, 0.8f);
            Assert.AreEqual(walked / anim.Look.Stride, anim.Strides - strides, 0.15f, "the feet keep to the ground they cover");
        }

        [UnityTest]
        public IEnumerator SentAtNight_WalksToTheFlag_WhichGoesWhenEveryoneIsThere()
        {
            Squad prefab = GamePrefab("Hunter");
            SquadPost from = Post(new Vector2(0f, 3f)), to = Post(new Vector2(0f, 0f));
            LevelRun run = Run(prefab, new[] { from, to });
            yield return null;
            Squad squad = TrainNow(run, prefab);
            var flag = squad.GetComponent<SquadFlag>();
            yield return null;
            Assert.IsFalse(flag.IsShown);

            Assert.AreEqual(LevelPhase.Night, run.Phase);
            Assert.IsTrue(run.MoveSquad(squad, to));
            Vector2 last = squad.transform.position;
            float longest = 0f;
            yield return null;
            Assert.IsTrue(flag.IsShown);
            Assert.AreEqual(to.Position, flag.Position);
            for (float end = Time.time + 6f; squad.IsMoving && Time.time < end;)
            {
                Assert.IsTrue(flag.IsShown, "until they are there");
                Vector2 now = squad.transform.position;
                longest = Mathf.Max(longest, Vector2.Distance(now, last));
                last = now;
                yield return null;
            }
            Assert.IsFalse(squad.IsMoving);
            Assert.AreEqual(to.Position, (Vector2)squad.transform.position);
            Assert.Less(longest, 1f, "on foot, never at once");
            yield return Seconds(0.5f);
            Assert.IsFalse(flag.IsShown);
        }

        [UnityTest]
        public IEnumerator Dusk_WhileWalking_TheSquadWalksOn()
        {
            Squad prefab = Prefab(("moveSpeed", 1f));
            SquadPost from = Post(new Vector2(0f, 3.5f)), to = Post(new Vector2(0f, -2f));
            LevelRun run = Run(prefab, new[] { from, to });
            yield return null;
            Squad squad = TrainNow(run, prefab);
            run.BeginDay();
            run.MoveSquad(squad, to);
            // No wax that day, so the day ends on the next frame.
            yield return Until(() => run.Phase == LevelPhase.Night, 2f);
            yield return null;
            Assert.IsTrue(squad.IsMoving);
            Assert.Greater(squad.transform.position.y, 2f, "not put on its post at dusk");
        }

        // ── the fight ──

        [UnityTest]
        public IEnumerator Blow_HurtsTheWaxWhenItLands_NotWhenItStarts()
        {
            Squad prefab = Prefab(("memberCount", 1), ("blocksPerSoldier", 1), ("damage", 5f), ("tba", 5f), ("strikeSeconds", 0.23f));
            LevelRun run = Run(prefab, new[] { Post(Vector2.zero) });
            yield return null;
            Squad squad = TrainNow(run, prefab);
            Wax wax = Walker(0.5f);
            run.BeginDay();

            yield return Until(() => squad.Members[0].IsStriking, 3f);
            Assert.IsTrue(squad.Members[0].IsStriking, "he strikes the wax he holds");
            Assert.AreEqual(100000f, wax.Hp, 0.001f, "the blow has only begun");
            float began = Time.time;
            yield return Until(() => wax.Hp < 100000f, 1f);
            Assert.AreEqual(99995f, wax.Hp, 0.001f);
            Assert.GreaterOrEqual(Time.time - began, 0.2f, "it lands after the wind-up");
        }

        [UnityTest]
        public IEnumerator Bullet_HurtsTheWaxOnArrival()
        {
            Squad prefab = GamePrefab("Hunter");
            LevelRun run = Run(prefab, new[] { Post(Vector2.zero) });
            yield return null;
            TrainNow(run, prefab);
            // Out of arm's reach, but well within its range.
            Wax wax = Park(WaxDef(maxHp: 100000f), new Vector2(0.75f * run.Squads[0].Definition.Range, 0f));
            int shots = 0;
            float hpAtShot = 0f;
            void OnShot(Soldier _) { if (shots++ == 0) hpAtShot = wax.Hp; }
            Soldier.Shot += OnShot;
            run.BeginDay();
            yield return Until(() => shots > 0, 3f);
            Soldier.Shot -= OnShot;

            Assert.Greater(shots, 0);
            Assert.AreEqual(100000f, hpAtShot, 0.001f, "the bullet is still in the air");
            yield return Seconds(0.4f);
            Assert.Less(wax.Hp, 100000f);
        }

        [UnityTest]
        public IEnumerator Blow_OnOneSoldier_LeavesTheOthersWhole()
        {
            Squad prefab = Prefab(("blocksPerSoldier", 2), ("maxHp", 90f));
            LevelRun run = Run(prefab, new[] { Post(Vector2.zero) });
            yield return null;
            Squad squad = TrainNow(run, prefab);
            Wax wax = Walker(0.5f, wallDps: 7f);
            run.BeginDay();
            yield return Until(() => squad.Hp < 90f, 3f);
            yield return Until(() => squad.Hp <= 76f, 2f);

            Assert.AreEqual(2, squad.Members.Count(s => s.Hp == 30f), "one wax fights one man");
            Assert.AreEqual(16f, squad.FoeOf(wax).Hp, 0.001f);
        }

        [UnityTest]
        public IEnumerator Boss_WalksThrough_StrikingWhoIsInItsWay()
        {
            Squad prefab = Prefab(("blocksPerSoldier", 2), ("maxHp", 90f));
            LevelRun run = Run(prefab, new[] { Post(Vector2.zero) });
            yield return null;
            Squad squad = TrainNow(run, prefab);
            Wax boss = Walker(1.5f, speed: 1.5f, wallDps: 10f, boss: true);
            run.BeginDay();
            yield return Seconds(2f);
            Assert.Less(boss.transform.position.y, -0.7f);
            Assert.Less(squad.Hp, 90f);
        }

        // ── the look ──

        [UnityTest]
        public IEnumerator RankUp_ChangesTheLook_AndTheSoldierWalksOutOfTheFightAlive()
        {
            Squad prefab = GamePrefab("Engineer");
            LevelRun run = Run(prefab, new[] { Post(Vector2.zero) });
            yield return null;
            Squad squad = TrainNow(run, prefab);
            yield return null;
            SoldierLook one = squad.Members[0].Animator.Look;
            Assert.IsNotNull(one);
            squad.AddXp(100000);
            yield return null;
            SoldierLook three = squad.Members[0].Animator.Look;
            Assert.AreSame(squad.Definition.LookAt(3), three);
            Assert.AreNotSame(one, three);
            Assert.AreNotSame(one.Stand(0f, 0f), three.Stand(0f, 0f), "drawn differently");
        }

        [UnityTest]
        public IEnumerator Soldiers_AreDrawnAtRealSize_AndWatchUpTheRoadTogether()
        {
            Squad prefab = GamePrefab("Hunter");
            LevelRun run = Run(prefab, new[] { Post(Vector2.zero) });
            yield return null;
            Squad squad = TrainNow(run, prefab);
            yield return Seconds(1f);
            foreach (Soldier soldier in squad.Members)
            {
                Assert.AreEqual(Vector3.one, soldier.GetComponentInChildren<SpriteRenderer>().transform.lossyScale, "no scaling on top of the drawn size");
                Assert.Less(soldier.Animator.HeadHeight, 0.8f, "no taller than a standard wax (0.8)");
                Assert.AreEqual(180f, soldier.Animator.Heading, 0.5f, "the wax come from the north");
            }
        }

        [Test]
        public void Looks_AreCompleteForEveryTypeAndRank()
        {
            foreach (string name in new[] { "Warden", "Hunter", "Engineer" })
            {
                for (int rank = 1; rank <= SquadDefinition.MaxRank; rank++)
                {
                    SoldierLook look = GamePrefab(name).Definition.LookAt(rank);
                    Assert.IsNotNull(look, $"{name} rank {rank}");
                    Assert.IsTrue(look.IsComplete, $"{name} rank {rank}");
                    Assert.IsNotNull(look.Effects);
                    foreach (string sheet in new[] { "walk", "fight", "shoot", "turn", "fall", "hit", "muzzleFlame" })
                        Assert.IsFalse(GetField<Sprite[]>(look, sheet).Any(s => s == null), $"{name} rank {rank} {sheet}");
                }
            }
            Assert.IsTrue(GamePrefab("Engineer").Definition.LookAt(1).HasWork);
        }

        // The wider types are drawn in wider cells; cut at another size, the soldiers come out in pieces.
        [TestCase("Warden")]
        [TestCase("Hunter")]
        [TestCase("Engineer")]
        public void Looks_FramesCoverTheirWholeSheet(string name)
        {
            for (int rank = 1; rank <= SquadDefinition.MaxRank; rank++)
            {
                SoldierLook look = GamePrefab(name).Definition.LookAt(rank);
                foreach (string sheet in new[] { "walk", "fight", "shoot", "turn", "fall", "work" })
                {
                    Sprite[] frames = GetField<Sprite[]>(look, sheet);
                    if (frames.Length == 0) continue;
                    float right = frames.Max(f => f.rect.xMax), top = frames.Max(f => f.rect.yMax);
                    Assert.AreEqual(frames[0].texture.width, right, 0.01f, $"{name} rank {rank} {sheet}: width");
                    Assert.AreEqual(frames[0].texture.height, top, 0.01f, $"{name} rank {rank} {sheet}: height");
                }
            }
        }

        // ── towers ──

        private Structure Tower(BuildPlot plot, Vector2 position)
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(0.1f, 5f, 0f), position);
            plot.Place(tower, "Test", 50);
            return tower;
        }

        [UnityTest]
        public IEnumerator Engineer_GoesToAHurtTowerInRange_MendsIt_AndComesBackToTheRoad()
        {
            Squad prefab = GamePrefab("Engineer");
            BuildPlot near = Track(new GameObject("Near")).AddComponent<BuildPlot>(), far = Track(new GameObject("Far")).AddComponent<BuildPlot>();
            LevelRun run = Run(prefab, new[] { Post(Vector2.zero) }, new[] { near, far });
            yield return null;
            Squad squad = TrainNow(run, prefab);
            Structure hurt = Tower(near, new Vector2(1.6f, 0.4f)), outside = Tower(far, new Vector2(4.5f, 0f));
            StructureHealth.Of(hurt).TakeDamage(20f);
            StructureHealth.Of(outside).TakeDamage(20f);
            KeepTheDayGoing();
            run.BeginDay();

            yield return Until(() => squad.Crew.IsMending(hurt), 4f);
            Assert.IsTrue(squad.Crew.IsMending(hurt));
            yield return null;
            yield return null;
            Assert.IsTrue(squad.Members.Any(s => s.IsAway && s.Animator.IsWorking), "and is seen working");
            Assert.AreEqual(2, squad.PresentCount, "one man is enough for this");
            yield return Until(() => squad.Crew.WorkerCount == 0, 6f);
            yield return Until(() => squad.Members.All(s => OffRoad(run, s.transform.position) < 0.45f), 2f);

            Assert.AreEqual(1f, StructureHealth.ShareOf(hurt), 1e-4f);
            Assert.AreEqual(0.8f, StructureHealth.ShareOf(outside), 1e-4f, "out of range");
            Assert.AreEqual(3, squad.PresentCount);
            Assert.IsTrue(squad.Members.All(s => OffRoad(run, s.transform.position) < 0.45f), "all back on the road");
        }

        [UnityTest]
        public IEnumerator Engineer_LastManOnTheRoadFalls_AWorkerComesBack()
        {
            Squad prefab = Prefab(("range", 3f), ("towerRepairPerSecond", 0.01f), ("moveSpeed", 4f), ("blocksPerSoldier", 1));
            BuildPlot plot = Track(new GameObject("Plot")).AddComponent<BuildPlot>();
            LevelRun run = Run(prefab, new[] { Post(Vector2.zero) }, new[] { plot });
            yield return null;
            Squad squad = TrainNow(run, prefab);
            Structure tower = Tower(plot, new Vector2(1.6f, 0f));
            StructureHealth.Of(tower).TakeDamage(80f);
            KeepTheDayGoing();
            run.BeginDay();
            yield return Until(() => squad.Crew.WorkerCount == 2, 3f);
            Assert.AreEqual(1, squad.PresentCount, "two at a badly hurt tower, one holds the road");

            squad.Members.First(s => !s.IsAway).Kill();
            yield return Until(() => squad.PresentCount == 1, 3f);
            Assert.AreEqual(1, squad.PresentCount);
            Assert.AreEqual(1, squad.Crew.WorkerCount);
        }

        [UnityTest]
        public IEnumerator Engineer_SentAway_DropsTheJob()
        {
            Squad prefab = Prefab(("range", 3f), ("towerRepairPerSecond", 0.01f), ("moveSpeed", 4f));
            BuildPlot plot = Track(new GameObject("Plot")).AddComponent<BuildPlot>();
            SquadPost away = Post(new Vector2(0f, 3.5f));
            LevelRun run = Run(prefab, new[] { Post(new Vector2(0f, -1f)), away }, new[] { plot });
            yield return null;
            Squad squad = TrainNow(run, prefab);
            Structure tower = Tower(plot, new Vector2(1.6f, -1f));
            StructureHealth.Of(tower).TakeDamage(30f);
            KeepTheDayGoing();
            run.BeginDay();
            yield return Until(() => squad.Crew.IsMending(tower), 3f);

            run.MoveSquad(squad, away);
            Assert.AreEqual(0, squad.Crew.WorkerCount);
            yield return Until(() => !squad.IsMoving, 5f);
            Assert.IsTrue(squad.Members.All(s => Vector2.Distance(s.transform.position, away.Position) < 0.8f), "everyone came along");
        }

        [UnityTest]
        public IEnumerator TowerHealth_AtZeroTheTowerIsDestroyed_AndIsWholeWhenRebuilt()
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(3f, 0.5f, 1f), new Vector2(3f, 0f));
            StructureHealth health = StructureHealth.Of(tower);
            health.TakeDamage(60f);
            Assert.AreEqual(0.4f, health.Share, 1e-4f);
            yield return null;
            health.TakeDamage(60f);
            Assert.AreEqual(StructureState.Rubble, tower.State);

            tower.Rebuild();
            yield return null;
            Assert.AreEqual(1f, health.Share, 1e-4f);
        }

        [UnityTest]
        public IEnumerator Siege_PassingWaxHurtsATower_FromTheThirdDay_AndNightMakesItWhole()
        {
            BuildPlot plot = Track(new GameObject("Plot")).AddComponent<BuildPlot>();
            LevelRun run = Run(Prefab(), new SquadPost[0], new[] { plot });
            yield return null;
            Structure tower = Tower(plot, new Vector2(1.2f, 1f));
            var siege = run.GetComponent<TowerSiege>();
            SetField(siege, "interval", 0.1f);
            Wax wax = Walker(1f, speed: 0.01f);
            run.BeginDay();
            yield return Seconds(1f);
            Assert.AreEqual(1f, StructureHealth.ShareOf(tower), "the first days are quiet");

            SetField(siege, "fromDay", 1);
            yield return Until(() => StructureHealth.ShareOf(tower) < 1f, 2f);
            Assert.Less(StructureHealth.ShareOf(tower), 1f);

            Object.Destroy(wax.gameObject);
            yield return Until(() => run.Phase == LevelPhase.Night, 3f);
            Assert.AreEqual(LevelPhase.Night, run.Phase);
            Assert.AreEqual(1f, StructureHealth.ShareOf(tower), 1e-4f);
        }
    }
}
