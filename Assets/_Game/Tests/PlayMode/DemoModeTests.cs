#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GuardianOfDawn.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    // Demo mode in the real scenes: the base stands ready, its one day can be played to the end, the
    // presenter's shortcuts work, and nothing the player saved changes.
    public class DemoModeTests : GameplayTestBase
    {
        private static readonly string[] Maps = { "Outskirts", "Harbor", "OldTown", "WhitePlains", "Observatory" };
        private static readonly string[] Keys = { CampaignSave.SaveKey, SquadRoster.SaveKey, WaxCodex.SaveKey, TowerWorkshop.SaveKey };

        // Every skill each boss has (GDD 5.3).
        private static readonly Dictionary<string, WaxSkill[]> Skills = new Dictionary<string, WaxSkill[]>
        {
            { "Primordial Wax", new[] { WaxSkill.Shed } },
            { "Alpha Tiger Wax", new[] { WaxSkill.Crouch, WaxSkill.Pounce, WaxSkill.Roar, WaxSkill.Headbutt } },
            { "Mother Tree Wax", new[] { WaxSkill.Roots, WaxSkill.Bark, WaxSkill.Seed } },
            { "Prism Wax", new[] { WaxSkill.Focus, WaxSkill.MultiFocus, WaxSkill.MirrorSkin, WaxSkill.OpenCore } },
            { "Myriad Wax", new[] { WaxSkill.Absorb, WaxSkill.Scream, WaxSkill.LastHeart, WaxSkill.Charge } },
        };

        private Scene loaded;
        private System.Action<Structure, Structure, Vector2?> onStruck;
        private Dictionary<string, string> players;
        private int playersTutorial;

        [SetUp]
        public void FakeSaves()
        {
            this.players = Keys.ToDictionary(k => k, k => PlayerPrefs.GetString(k, null));
            this.playersTutorial = PlayerPrefs.GetInt(TutorialProgress.Key, -1);
            PlayerPrefs.SetString(CampaignSave.SaveKey, "{\"version\":1,\"cleared\":[\"Outskirts\"],\"lastPlayed\":\"Harbor\"}");
            PlayerPrefs.SetString(SquadRoster.SaveKey, "{\"squads\":[{\"type\":\"Hunter\",\"xp\":7}]}");
            PlayerPrefs.SetString(WaxCodex.SaveKey, "{\"seen\":[\"Standard Wax\"]}");
            // The tutorial not done: a demo of map 1 must still not turn into it.
            PlayerPrefs.DeleteKey(TutorialProgress.Key);
        }

        [TearDown]
        public void RestoreSaves()
        {
            DemoMode.End();
            DemoMode.Armed = false;
            LightStrike.Struck -= this.onStruck;
            Time.captureDeltaTime = 0f;
            foreach (KeyValuePair<string, string> save in this.players)
            {
                if (string.IsNullOrEmpty(save.Value)) PlayerPrefs.DeleteKey(save.Key);
                else PlayerPrefs.SetString(save.Key, save.Value);
            }
            if (this.playersTutorial >= 0) PlayerPrefs.SetInt(TutorialProgress.Key, this.playersTutorial);
            else PlayerPrefs.DeleteKey(TutorialProgress.Key);
        }

        [UnityTearDown]
        public IEnumerator UnloadScene()
        {
            // The last scene cannot be unloaded.
            if (SceneManager.sceneCount == 1) SceneManager.SetActiveScene(SceneManager.CreateScene("Empty After Demo Test " + Time.frameCount));
            if (this.loaded.IsValid() && this.loaded.isLoaded) yield return SceneManager.UnloadSceneAsync(this.loaded);
        }

        private IEnumerator Load(string map)
        {
            string path = "Assets/Scenes/" + map + "/" + map + ".unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            this.loaded = SceneManager.GetSceneByPath(path);
            yield return null;
            yield return null;
        }

        // As in the game: the HUD asks the active scene which map this is while it starts, and each ability and its
        // tile, made in the active scene, are this map's own.
        private IEnumerator LoadAlone(string map)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/" + map + "/" + map + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
            this.loaded = SceneManager.GetSceneByName(map);
            yield return null;
            yield return null;
        }

        private T Find<T>() where T : Component =>
            this.loaded.GetRootGameObjects().Select(root => root.GetComponentInChildren<T>(true)).FirstOrDefault(c => c != null);

        private static string Saves() => string.Join("|", Keys.Select(k => PlayerPrefs.GetString(k, "-"))) + PlayerPrefs.GetInt(TutorialProgress.Key, -1);

        [UnityTest]
        public IEnumerator Demo_StartsWithTheBaseReady([ValueSource(nameof(Maps))] string map)
        {
            DemoMode.Begin();
            yield return Load(map);
            LevelRun run = Find<LevelRun>();
            DemoLibrary.Map demo = DemoLibrary.Find(map);

            Assert.IsTrue(run.IsDemo);
            Assert.IsFalse(run.IsTutorial);
            Assert.AreEqual(1, run.DayCount);
            Assert.AreEqual(demo.resources, run.Resources);
            Assert.IsTrue(run.Wall.Invincible);
            float wall = run.Wall.Hp;
            run.Wall.TakeDamage(50f);
            Assert.AreEqual(wall, run.Wall.Hp);
            Assert.AreEqual(run.Plots.Count, demo.towers.Length, "one tower per plot");
            for (int i = 0; i < demo.towers.Length; i++)
            {
                Structure tower = run.Plots[i].Occupant;
                if (demo.towers[i].structure == null)
                {
                    Assert.IsTrue(run.Plots[i].IsEmpty, "left free to build on");
                    continue;
                }
                Assert.IsNotNull(tower, "plot " + (i + 1));
                Assert.AreEqual(demo.towers[i].structure, tower.Definition);
                Assert.AreEqual(demo.towers[i].tier, tower.Tier, tower.Definition.name);
                Assert.IsTrue(tower.IsActive);
            }
            CollectionAssert.AreEquivalent(new[] { "Warden", "Hunter", "Engineer" }, run.Squads.Select(s => s.Definition.name));
            Assert.IsTrue(run.Squads.All(s => s.Rank == SquadDefinition.MaxRank && s.Post != null));
            foreach (Squad squad in run.Squads)
            {
                foreach (Squad other in run.Squads)
                {
                    if (other != squad) Assert.That(Vector2.Distance(squad.Post.Position, other.Post.Position), Is.GreaterThan(4f), squad.Definition.name + " and " + other.Definition.name + " stand together");
                }
            }
            Debug.Log("DEMO " + map + " squads at " + string.Join(" ", run.Squads.Select(s => s.Definition.name + s.Post.Position)));
            Assert.IsNotNull(Find<HudDemo>());
            foreach (ResearchNode node in run.Definition.ResearchNodes) Assert.IsTrue(run.Research.Has(node.Id) || run.CanResearch(node), node.Id + " can be neither shown nor bought");

            // The new-wax cards come only when asked for, and mark nothing as met.
            string before = Saves();
            HudWaxIntro cards = Find<HudWaxIntro>();
            Assert.IsFalse(cards.HoldsDawn);
            cards.ShowAll();
            Assert.IsTrue(cards.IsOpen);
            cards.Next();
            Assert.AreEqual(before, Saves());
        }

        // Nobody touches anything but the dawn button: the day must end by itself, at ×4.
        [UnityTest, Timeout(600000)]
        public IEnumerator Demo_PlaysToTheWin([ValueSource(nameof(Maps))] string map)
        {
            string before = Saves();
            DemoMode.Begin();
            yield return Load(map);
            LevelRun run = Find<LevelRun>();
            bool storm = false;
            run.Storm.Struck += _ => storm = true;
            int beams = 0, broken = 0;
            this.onStruck = (aimed, hit, source) => beams += source.HasValue ? 1 : 0;
            LightStrike.Struck += this.onStruck;
            Structure[] towers = run.Plots.Where(p => !p.IsEmpty).Select(p => p.Occupant).ToArray();
            foreach (Structure tower in towers) tower.Shattered += _ => broken++;
            var idle = new HashSet<Structure>(towers);
            Squad hunter = run.Squads.First(s => s.Definition.name == "Hunter");
            Vector2 hunterAt = hunter.transform.position;
            float hunterRange = hunter.Definition.Range;
            bool hunted = false, wallHit = false;
            var seen = new HashSet<string>();
            var bosses = new List<(string name, HashSet<WaxSkill> shown)>();
            run.WaxSpawned += wax =>
            {
                seen.Add(wax.Definition.name);
                if (!wax.Definition.IsBoss) return;
                var shown = new HashSet<WaxSkill>();
                bosses.Add((wax.Definition.name, shown));
                wax.SkillShown += (_, skill) => shown.Add(skill);
            };
            Time.captureDeltaTime = 0.02f;

            run.BeginDay();
            run.SetSpeed(4f);
            float start = Time.time;
            int most = 0, mostBosses = 0, frames = 0, early = 0;
            float real = Time.realtimeSinceStartup, crowd = 0f;
            bool reached = false;
            float atWall = 0f, flood = start, told = 100f;
            int alone = 0;
            var fought = new HashSet<string>();
            var lived = new Dictionary<string, float>();
            float bossUntil = 0f;
            while (run.Phase == LevelPhase.Day && Time.time - start < 300f)
            {
                most = Mathf.Max(most, WaxRegistry.Waxes.Count);
                mostBosses = Mathf.Max(mostBosses, WaxRegistry.Waxes.Count(w => w.Definition.IsBoss));
                crowd += WaxRegistry.Waxes.Count;
                frames++;
                if (run.IsIntroducing)
                {
                    flood = Time.time;
                    alone = Mathf.Max(alone, WaxRegistry.Waxes.Count(w => !w.Definition.IsBoss));
                    foreach (Wax w in WaxRegistry.Waxes) if (w.IsFightingSquad || w.State == WaxState.AttackingTheWall) fought.Add(w.Definition.name);
                    foreach (Wax w in WaxRegistry.Waxes) lived[w.Definition.name] = lived.TryGetValue(w.Definition.name, out float l) ? l + Time.deltaTime : 0f;
                }
                else if (Time.time - flood <= 12f) early = Mathf.Max(early, WaxRegistry.Waxes.Count);
                if (WaxRegistry.Boss != null) bossUntil = Time.time - start;
                bool now = WaxRegistry.Waxes.Any(w => w != null && w.State == WaxState.AttackingTheWall);
                reached |= now;
                if (now) atWall += Time.deltaTime;
                foreach (Wax wax in WaxRegistry.Waxes)
                {
                    Vector2 at = wax.transform.position;
                    idle.RemoveWhere(t => Vector2.Distance(t.transform.position, at) <= t.Range);
                    hunted |= Vector2.Distance(hunterAt, at) <= hunterRange;
                }
                if (Time.time - flood > told)
                {
                    told += 40f;
                    Debug.Log($"DEMO {map} still at {Time.time - start:0}s: " + string.Join(", ", WaxRegistry.Waxes.Take(8).Select(w => $"{w.Definition.name} {w.Hp:0}/{w.MaxHp:0} at {(Vector2)w.transform.position} {w.State} by {(w.Blocker != null ? w.Blocker.Definition.name : "none")} speed {w.SpeedMultiplier:0.0} free {w.BreaksFree} light {w.IsChannelingLight} dormant {w.IsDormant}")));
                }
                yield return null;
            }
            wallHit |= reached;
            Debug.Log($"DEMO {map} intro {flood - start:0}s, most at once {alone}, fought [{string.Join(",", fought)}], lived {string.Join(" ", lived.Select(l => l.Key + ":" + l.Value.ToString("0")))}");
            Debug.Log($"DEMO {map}: {Time.time - start:0}s, most wax {most} (mean {crowd / frames:0}, in 12 s {early}), bosses {mostBosses}, frame {(Time.realtimeSinceStartup - real) / frames * 1000f:0.0} ms, at wall {atWall:0}s, boss gone {bossUntil:0}s, broken {broken}, beams {beams}, idle [{string.Join(",", idle.Select(t => t.Definition.name))}], hunted {hunted}, squads {run.Squads.Count}, left {string.Join(",", WaxRegistry.Waxes.Select(w => $"{w.Definition.name}:{w.Hp} at {w.transform.position} {w.State} speed {w.SpeedMultiplier} netted {w.HasEffect<Netted>()} frozen {w.HasEffect<Frozen>()}"))}");
            Assert.That(early, Is.InRange(150, 320), map + ": a flood, not a trickle, and not a carpet");
            Assert.That(Time.time - flood, Is.LessThan(150f), map + " drags on");
            Assert.That(bossUntil, Is.GreaterThan(15f), map + ": the bosses were hardly there");
            Assert.AreNotEqual(LevelPhase.Day, run.Phase, map + " never ended");

            Assert.AreEqual(LevelPhase.Won, run.Phase);
            Debug.Log("DEMO " + map + " skills: " + string.Join(" | ", bosses.Select(b => b.name + " missing [" + string.Join(",", Skills[b.name].Except(b.shown)) + "]")));
            foreach ((string name, HashSet<WaxSkill> shown) in bosses) CollectionAssert.IsSubsetOf(Skills[name], shown, name + " did not use every skill");
            // Fortifiers and sun rods do not need a wax in range.
            CollectionAssert.IsEmpty(idle.Select(t => t.Definition.name).Except(new[] { "Fortifier", "Sun Rod" }), "towers no wax came near");
            Assert.IsTrue(hunted, "the hunters never had a target");
            Assert.IsTrue(wallHit, "nothing reached the wall");
            if (seen.Contains("Lens Wax")) Assert.That(beams, Is.GreaterThan(0), "no focused light");
            Assert.AreEqual(run.Wall.MaxHp, run.Wall.Hp, 0.01f);
            Assert.AreEqual(DemoLibrary.Find(map).storm, storm, "storm");
            foreach (LevelDefinition.WaveEntry entry in run.Definition.Days.SelectMany(d => d.entries)) Assert.Contains(entry.wax.name, seen.ToList());
            Assert.AreEqual(before, Saves(), "a demo changed the player's saves");
        }

        [UnityTest]
        public IEnumerator Shortcuts_GiveResources_AndWin()
        {
            DemoMode.Begin();
            yield return Load("OldTown");
            LevelRun run = Find<LevelRun>();
            run.AddResources(1000);
            Assert.AreEqual(6000, run.Resources);

            run.BeginDay();
            // One kind walks in by itself first, and is named; the presenter can call the flood early.
            yield return Until(() => WaxRegistry.Waxes.Count > 0, 3f);
            yield return Seconds(0.5f);
            Assert.IsTrue(run.IsIntroducing);
            Assert.AreEqual(1, WaxRegistry.Waxes.Select(w => w.Definition).Distinct().Count());
            Assert.That(Find<HudDemo>().CaptionText, Is.Not.Empty, "the first kind is named");
            run.FloodNow();
            yield return Until(() => WaxRegistry.Boss != null, 3f);
            Assert.IsFalse(run.IsIntroducing);
            Assert.That(Find<HudDemo>().CaptionText, Is.Not.Empty, "the boss is named");
            run.WinNow();
            Assert.AreEqual(LevelPhase.Won, run.Phase);
            Assert.AreEqual(0, WaxRegistry.Waxes.Count);
        }

        // Straight to the item, with no story scene, then what follows it in a real win; nothing saved.
        [UnityTest]
        public IEnumerator Win_SkipsTheStory_ShowsTheCureItem_ThenTheRewardsOrTheEnding([ValueSource(nameof(Maps))] string map)
        {
            DemoMode.Begin();
            yield return LoadAlone(map);
            string before = Saves();
            LevelRun run = Find<LevelRun>();
            run.WinNow();
            yield return null;

            Assert.IsNull(StoryPlayer.Showing, "a demo goes straight to the item");
            Assert.IsNotNull(CureItemScreen.Showing, "no item");
            Assert.AreEqual(CureMaterials.ForScene(map).Value.Code, CureItemScreen.Showing.Material.Code);
            Assert.IsFalse(EndShown(), "the end screen waits for the item");
            yield return new WaitForSecondsRealtime(1f);
            CureItemScreen.Showing.Close();
            if (CampaignSave.IsFinalMap(map))
            {
                yield return UntilReal(() => CampaignEnding.Showing != null);
                Assert.IsNotNull(CampaignEnding.Showing, "no ending");
            }
            else
            {
                yield return UntilReal(EndShown);
                Assert.IsTrue(EndShown(), "no end screen after the item");
                Assert.IsTrue(Find<HudVictoryRewards>().IsOpen, "no reward card");
            }
            Assert.That(run.PartsEarned, Is.GreaterThan(0), "paid into the demo's workshop");
            Assert.AreEqual(before, Saves(), "a demo changed the player's saves");
        }

        private static IEnumerator UntilReal(System.Func<bool> condition)
        {
            float end = Time.realtimeSinceStartup + 4f;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator Tutorial_InADemo_IsNotRecorded()
        {
            // Done before: it plays all the same.
            PlayerPrefs.SetInt(TutorialProgress.Key, 1);
            string before = Saves();
            DemoMode.BeginTutorial();
            yield return Load("Outskirts");
            LevelRun run = Find<LevelRun>();
            Assert.IsTrue(run.IsTutorial);
            Assert.IsFalse(run.IsDemo);
            Assert.IsFalse(run.Wall.Invincible);
            Assert.AreEqual(before, Saves());
        }

        // The switch on the campaign map: the tutorial and the film appear, the collection is all open, and what is
        // bought there stays in the demo.
        [UnityTest]
        public IEnumerator Menu_DemoSwitch_OpensEverything_AndSavesNothing()
        {
            string path = UnityEditor.AssetDatabase.FindAssets("MainMenu t:Scene").Select(UnityEditor.AssetDatabase.GUIDToAssetPath).First();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            this.loaded = SceneManager.GetSceneByPath(path);
            yield return new WaitForSecondsRealtime(1.5f);
            string before = Saves();
            var menu = Find<MainMenu>();
            CollectionScreen collection = Find<CollectionScreen>();
            GameObject Named(string name) => this.loaded.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).First(c => c.name == name).gameObject;
            Assert.IsFalse(Named("DemoTutorial").activeSelf);
            Assert.IsFalse(CollectionScreen.CampaignDone);

            menu.ToggleDemo();
            Assert.IsTrue(Named("DemoTutorial").activeSelf);
            Assert.IsTrue(Named("DemoFilm").activeSelf);
            Assert.IsTrue(CollectionScreen.CampaignDone);
            menu.OpenCollection();
            yield return new WaitForSecondsRealtime(1f);
            Assert.IsTrue(collection.Towers.All(t => !collection.IsLocked(t)));
            TowerWorkshop.State workshop = TowerWorkshop.Load();
            int parts = workshop.parts;
            Assert.IsTrue(workshop.Buy("Machine Gun", 1, 2, true));
            TowerWorkshop.Save(workshop);
            Assert.That(TowerWorkshop.Load().parts, Is.LessThan(parts));

            menu.ToggleDemo();
            Assert.AreEqual(0, TowerWorkshop.Load().TierOf("Machine Gun"), "the player's own workshop is back");
            Assert.AreEqual(before, Saves());
        }

        private bool EndShown() => this.loaded.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TMPro.TMP_Text>())
            .Any(text => text.text == "DEMO KẾT THÚC");

        // A net launcher alone would pin a wax for ever; the demo lets it go so the day can end.
        [UnityTest]
        public IEnumerator WaxThatBreaksFree_IsNotNettedOrLured()
        {
            Wax wax = SpawnWax(WaxDef(), MakePath(MakeWall(new Vector2(50f, 0f)), Vector2.zero, new Vector2(50f, 0f)));
            yield return null;
            yield return null;
            wax.BreaksFree = true;
            wax.AddEffect(new Netted(5f));
            wax.LureTowards(new Vector2(0f, 50f), 5f);
            yield return Seconds(0.3f);

            Assert.IsFalse(wax.HasEffect<Netted>());
            Assert.AreEqual(0f, wax.transform.position.y, 0.001f);
            Assert.That(wax.transform.position.x, Is.GreaterThan(0.1f));
        }

        // A cryo tower must not keep a wax focusing its light for ever.
        [UnityTest]
        public IEnumerator WaxThatBreaksFree_WalksOn_OnceItsBeamIsFrozen()
        {
            Structure tower = MakeStructure<SingleShot>(StructDef(0.1f, 1f, 0f), new Vector2(0f, 0.5f));
            Convergence focus = Trait<Convergence>(("channelTime", 1f), ("reach", 1.2f));
            Wax wax = SpawnWax(WaxDef(traits: focus), MakePath(MakeWall(new Vector2(50f, 0f)), Vector2.zero, new Vector2(50f, 0f)));
            yield return Seconds(0.3f);
            Assert.IsTrue(wax.IsChannelingLight);
            wax.BreaksFree = true;
            wax.AddEffect(new Frozen(0.2f));
            yield return Seconds(0.8f);

            Assert.IsFalse(wax.IsChannelingLight);
            Assert.That(wax.transform.position.x, Is.GreaterThan(0.2f));
            Assert.IsTrue(tower.IsActive);
        }

        [UnityTest]
        public IEnumerator BreakTower_LeavesRubble_ForTheEngineersSkill()
        {
            DemoMode.Begin();
            yield return Load("Outskirts");
            LevelRun run = Find<LevelRun>();
            run.BreakTower();
            Assert.IsTrue(run.Plots.All(p => p.IsEmpty || p.Occupant.IsActive), "not at night");
            run.BeginDay();
            run.BreakTower();
            yield return Seconds(1f);

            Assert.AreEqual(1, run.Plots.Count(p => !p.IsEmpty && p.Occupant.State == StructureState.Rubble));
            SquadSkill skill = run.Squads.First(s => s.Definition.name == "Engineer").GetComponent<SquadSkill>();
            Assert.IsTrue(skill.CanUse);
        }

        // A demo has no three-minute waits: heal and shield again at once, a squad's skill once it has played out.
        [UnityTest]
        public IEnumerator Abilities_HaveNoWait_InADemo()
        {
            DemoMode.Begin();
            yield return LoadAlone("Outskirts");
            LevelRun run = Find<LevelRun>();
            run.BeginDay();
            yield return null;
            MassHeal heal = MassHeal.Current;
            TowerShield shield = TowerShield.Current;
            Assert.AreSame(run, heal.Run);
            for (int i = 1; i <= 2; i++)
            {
                run.Squads[0].TakeDamage(5f);
                Assert.IsTrue(heal.Use(), "heal " + i);
                Assert.IsTrue(shield.Use(), "shield " + i);
                Assert.AreEqual(0f, heal.CooldownLeft + shield.CooldownLeft);
                Assert.AreEqual(i, heal.Calls);
            }

            SquadSkill hold = run.Squads.First(s => s.Definition.name == "Warden").GetComponent<SquadSkill>();
            Assert.IsTrue(hold.TryUse());
            Assert.That(hold.CooldownLeft, Is.InRange(0.1f, 6.1f), "only while it plays");
            Assert.That(hold.Cooldown, Is.GreaterThan(20f), "the real game's wait is untouched");
        }

        // An ability's card is read at night; in the day it would cover the fight.
        [UnityTest]
        public IEnumerator AbilityCard_ShowsOnHover_OnlyAtNight()
        {
            DemoMode.Begin();
            yield return LoadAlone("Outskirts");
            LevelRun run = Find<LevelRun>();
            HudSupplyDrop supply = Find<HudSupplyDrop>();
            Transform tile = supply.transform.Find("Slot/Tile"), card = supply.transform.Find("Card");
            var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);

            Assert.IsTrue(tile.gameObject.activeInHierarchy, "there to be read about at night");
            Assert.IsFalse(tile.GetComponent<UnityEngine.UI.Button>().interactable, "but not used");
            tile.GetComponent<UnityEngine.EventSystems.EventTrigger>().OnPointerEnter(pointer);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsTrue(card.gameObject.activeSelf);

            run.BeginDay();
            yield return new WaitForSecondsRealtime(1f);
            Assert.IsTrue(tile.GetComponent<UnityEngine.UI.Button>().interactable);
            Assert.IsFalse(card.gameObject.activeSelf, "gone in the day, even with the pointer still on the tile");
        }

        // Skipping while the Living Prism charges its beams must not leave their rings on the towers.
        [UnityTest]
        public IEnumerator Skip_WhileABossChargesItsBeams_LeavesNoMarkers()
        {
            DemoMode.Begin();
            yield return Load("WhitePlains");
            LevelRun run = Find<LevelRun>();
            run.BeginDay();
            WaxDefinition prism = run.Definition.Days[0].entries.Select(e => e.wax).First(w => w.Traits.Any(t => t is MultiFocus));
            Wax boss = SpawnWaxAt(prism, MakePath(run.Wall, new Vector2(-50f, 0f), new Vector2(-40f, 0f)), new Vector2(-50f, 0f), 1);
            yield return null;
            yield return null;
            while (!boss.IsChannelingLight && boss.Hp > 1f) boss.TakeHit(new Hit(boss.MaxHp * 0.1f, DamageType.Bullet, Vector2.right));
            Assert.That(Object.FindObjectsByType<TargetMarker>(FindObjectsInactive.Include), Is.Not.Empty, "no beams to interrupt");
            run.WinNow();
            yield return null;

            Assert.That(Object.FindObjectsByType<TargetMarker>(FindObjectsInactive.Include), Is.Empty);
        }

        [UnityTest]
        public IEnumerator NormalPlay_HasNoneOfIt()
        {
            yield return Load("Harbor");
            LevelRun run = Find<LevelRun>();

            Assert.IsFalse(run.IsDemo);
            Assert.AreEqual(10, run.DayCount);
            Assert.IsFalse(run.Wall.Invincible);
            Assert.IsTrue(run.Plots.All(p => p.IsEmpty));
            Assert.IsNull(Find<HudDemo>());
            int resources = run.Resources;
            run.AddResources(1000);
            run.WinNow();
            Assert.AreEqual(resources, run.Resources);
            Assert.AreEqual(LevelPhase.Night, run.Phase);
        }
    }
}
#endif
