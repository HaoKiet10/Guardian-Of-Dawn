using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GuardianOfDawn.Tests
{
    public class SquadTests : GameplayTestBase
    {
        private SquadDefinition SquadDef(int members = 3, float hp = 90f, float range = 3f, float tba = 0.2f, float damage = 5f)
        {
            SquadDefinition def = Track(ScriptableObject.CreateInstance<SquadDefinition>());
            SetField(def, "displayName", "Test Squad");
            SetField(def, "memberCount", members);
            SetField(def, "maxHp", hp);
            SetField(def, "range", range);
            SetField(def, "tba", tba);
            SetField(def, "damage", damage);
            return def;
        }

        private Squad MakeSquad(SquadDefinition def, Vector2 position)
        {
            var go = new GameObject("Test Squad");
            go.SetActive(false);
            go.transform.position = position;
            Squad squad = go.AddComponent<Squad>();
            SetField(squad, "definition", def);
            go.SetActive(true);
            Track(go);
            return squad;
        }

        [UnityTest]
        public IEnumerator Squad_SpawnsItsMembers()
        {
            Squad squad = MakeSquad(SquadDef(members: 3), new Vector2(1f, 2f));
            yield return null;

            Assert.AreEqual(3, squad.AliveCount);
            Assert.AreEqual(3, SoldierRegistry.Soldiers.Count(s => s.Squad == squad));
            Assert.AreEqual(90f, squad.Hp, "the squad starts at full health");
            foreach (Soldier soldier in squad.Members)
            {
                Assert.IsTrue(soldier.IsAlive);
                Assert.Less(Vector2.Distance(soldier.transform.position, squad.transform.position), 1f,
                            "soldiers should stand around the squad's point");
            }
        }

        [UnityTest]
        public IEnumerator Soldiers_ShootWaxInRange()
        {
            Wax wax = Park(WaxDef(maxHp: 1000f), new Vector2(2f, 0f));
            MakeSquad(SquadDef(members: 2, range: 4f, tba: 10f, damage: 5f), Vector2.zero);

            yield return Seconds(0.3f);
            Assert.AreEqual(990f, wax.Hp, "2 soldiers x one shot of 5 damage each");
        }

        [UnityTest]
        public IEnumerator Soldiers_IgnoreWaxOutOfRange()
        {
            Wax wax = Park(WaxDef(maxHp: 100f), new Vector2(6f, 0f));
            MakeSquad(SquadDef(range: 3f), Vector2.zero);

            yield return Seconds(0.3f);
            Assert.AreEqual(100f, wax.Hp);
        }

        [UnityTest]
        public IEnumerator SharedHealth_ASoldierFallsAtEachThirdLost_LastOneWipesSquad()
        {
            Squad squad = MakeSquad(SquadDef(members: 3, hp: 90f), Vector2.zero);
            yield return null;
            int wipedEvents = 0;
            squad.Wiped += _ => wipedEvents++;
            Soldier first = squad.Members[0];
            Soldier second = squad.Members[1];
            Soldier third = squad.Members[2];

            first.TakeDamage(20f);
            Assert.AreEqual(70f, squad.Hp, "hits come off the squad's shared health");
            Assert.AreEqual(3, squad.AliveCount, "above 2/3: everyone still stands");

            second.TakeDamage(10f);
            yield return null;
            Assert.AreEqual(60f, squad.Hp);
            Assert.AreEqual(2, squad.AliveCount, "at 2/3 one soldier falls");
            Assert.IsFalse(second.IsAlive, "the one whose hit crossed the line");
            Assert.IsFalse(SoldierRegistry.Soldiers.Contains(second), "and he leaves the registry, so wax stop targeting him");
            Assert.IsTrue(first.IsAlive);

            first.TakeDamage(30f);
            yield return null;
            Assert.AreEqual(1, squad.AliveCount, "at 1/3 the second falls");
            Assert.IsFalse(first.IsAlive);
            Assert.AreEqual(0, wipedEvents);

            third.TakeDamage(30f);
            yield return null;
            Assert.IsTrue(squad.IsWiped, "at 0 the last one falls");
            Assert.AreEqual(1, wipedEvents);
            Assert.AreEqual(0, SoldierRegistry.Soldiers.Count(s => s != null && s.Squad == squad));

            yield return Seconds(1f);
            Assert.IsTrue(IsGone(first), "the bodies are removed after the death animation");
            Assert.IsTrue(IsGone(second));
            Assert.IsTrue(IsGone(third));
        }

        [UnityTest]
        public IEnumerator SharedHealth_ABigHitCanDropTwoSoldiersAtOnce()
        {
            Squad squad = MakeSquad(SquadDef(members: 3, hp: 90f), Vector2.zero);
            yield return null;
            Soldier hit = squad.Members[0];

            hit.TakeDamage(70f);
            yield return null;
            Assert.AreEqual(20f, squad.Hp);
            Assert.AreEqual(1, squad.AliveCount, "below 1/3 only one is left standing");
            Assert.IsFalse(hit.IsAlive, "the soldier who took the hit is among the fallen");
        }

        [UnityTest]
        public IEnumerator SquadPrefab_HoldsItsThreeSoldiers_AndTheSquadTakesThemOver()
        {
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<Squad>("Assets/_Game/Prefabs/Squads/Warden Squad.prefab");
            Assert.IsNotNull(prefab);
            Soldier[] placed = prefab.GetComponentsInChildren<Soldier>(true);
            Assert.AreEqual(3, placed.Length, "the prefab holds its soldiers, so they show in the editor");
            foreach (Soldier soldier in placed)
            {
                Assert.IsNotNull(soldier.GetComponentInChildren<SpriteRenderer>().sprite, "each shows the squad's sprite");
            }

            Transform plateInPrefab = prefab.transform.Find("Squad Plate");
            Assert.IsNotNull(plateInPrefab, "the rank plate is part of the prefab, so it shows in the editor");
            Assert.IsNotNull(plateInPrefab.Find("Star 1").GetComponent<SpriteRenderer>().sprite);
            Assert.IsNotNull(plateInPrefab.Find("Health/Soldier 3"), "one health segment per soldier");

            Squad squad = Object.Instantiate(prefab);
            Track(squad.gameObject);
            yield return null;
            yield return null;

            Assert.AreEqual(3, squad.AliveCount);
            Assert.AreEqual(3, squad.GetComponentsInChildren<Soldier>().Length, "no extra soldiers are spawned");
            Assert.AreEqual(1, squad.GetComponentsInChildren<SquadPlate>().Length);
            Assert.AreEqual(1, squad.transform.Cast<Transform>().Count(t => t.name == "Squad Plate"), "the prefab's plate is used, not a second one");
            Assert.AreEqual(1, squad.GetComponent<SquadPlate>().StarsShown);
            Assert.AreEqual(3, SoldierRegistry.Soldiers.Count(s => s.Squad == squad));
            Assert.AreEqual(squad.Definition.MaxHp, squad.Hp);
            foreach (Soldier soldier in squad.Members)
            {
                Assert.IsNotNull(soldier.GetComponent<SoldierAnimator>());
                Transform body = soldier.transform.Find("Body");
                Assert.IsNotNull(body, "the sprite sits on a Body child");
                Assert.IsNotNull(body.GetComponent<SpriteRenderer>().sprite);
                Assert.AreSame(squad.Definition.Animator, body.GetComponent<Animator>().runtimeAnimatorController);
                Assert.AreEqual(1, body.GetComponents<Animator>().Length, "the prefab's Animator is reused, not doubled");
            }
#else
            Assert.Ignore("needs the editor's asset database");
            yield break;
#endif
        }

        [Test]
        public void Facing_FollowsDirection_WithCameraSquash()
        {
            Assert.AreEqual(Facing.E, SoldierAnimator.FacingFor(Vector2.right));
            Assert.AreEqual(Facing.W, SoldierAnimator.FacingFor(Vector2.left));
            Assert.AreEqual(Facing.N, SoldierAnimator.FacingFor(Vector2.up));
            Assert.AreEqual(Facing.S, SoldierAnimator.FacingFor(Vector2.down));
            // world y is foreshortened by the 3/4 camera (x 0.72), so it counts for more:
            // (1, 0.6) is still sideways, a 45 degree diagonal already faces up
            Assert.AreEqual(Facing.E, SoldierAnimator.FacingFor(new Vector2(1f, 0.6f)));
            Assert.AreEqual(Facing.N, SoldierAnimator.FacingFor(new Vector2(1f, 1f)));
        }

        [UnityTest]
        public IEnumerator Shooting_TurnsSoldierToTarget_AndShowsFirePose()
        {
            Park(WaxDef(maxHp: 1000f), new Vector2(-2f, 0f));
            Squad squad = MakeSquad(SquadDef(members: 1, range: 4f, tba: 10f), Vector2.zero);
            yield return Seconds(0.1f);

            SoldierAnimator anim = squad.Members[0].GetComponent<SoldierAnimator>();
            Assert.IsNotNull(anim);
            Assert.AreEqual(Facing.W, anim.Facing, "the wax is to the left");
            Assert.AreEqual(SoldierPose.Fire, anim.Pose);

            yield return Seconds(0.5f);
            Assert.AreEqual(SoldierPose.Idle, anim.Pose, "back to idle once the shot is over");
        }

        [UnityTest]
        public IEnumerator Idle_BodyBreathes_WhileSoldierStaysPut()
        {
            Squad squad = MakeSquad(SquadDef(members: 1), Vector2.zero);
            yield return null;
            Soldier soldier = squad.Members[0];
            Transform body = soldier.transform.Find("Body");
            Vector3 root = soldier.transform.position;

            float low = float.MaxValue, high = float.MinValue;
            for (float t = 0f; t < 2.2f; t += Time.deltaTime)
            {
                low = Mathf.Min(low, body.localPosition.y);
                high = Mathf.Max(high, body.localPosition.y);
                yield return null;
            }
            Assert.Greater(high - low, 0.5f / 128f, "the body bobs");
            Assert.AreEqual(root, soldier.transform.position, "the soldier itself does not move");
        }

        // A copy of a real squad, with its Animator controller and clips, tuned for a test.
        private SquadDefinition RealSquad(string name, float range = 4f, float tba = 10f, float hp = 30f)
        {
#if UNITY_EDITOR
            var source = UnityEditor.AssetDatabase.LoadAssetAtPath<SquadDefinition>($"Assets/_Game/Data/Squads/{name}.asset");
            Assert.IsNotNull(source, name + " squad asset");
            Assert.IsNotNull(source.Animator, "run Guardian Of Dawn > Art > Build Squad Animations");
            SquadDefinition def = Track(Object.Instantiate(source));
            SetField(def, "memberCount", 1);
            SetField(def, "range", range);
            SetField(def, "tba", tba);
            SetField(def, "maxHp", hp);
            return def;
#else
            Assert.Ignore("needs the editor's asset database");
            return null;
#endif
        }

        private static Sprite[] Frames(SquadDefinition def, string field) =>
            GetField<Sprite[]>(GetField<SoldierPoses>(def, "poses"), field);

        private static SpriteRenderer Body(Soldier soldier) =>
            soldier.transform.Find("Body").GetComponent<SpriteRenderer>();

        [UnityTest]
        public IEnumerator Animator_IsAddedToTheBody_WithTheSquadsController()
        {
            SquadDefinition def = RealSquad("Warden");
            Squad squad = MakeSquad(def, Vector2.zero);
            yield return null;
            yield return null;

            Animator animator = Body(squad.Members[0]).GetComponent<Animator>();
            Assert.IsNotNull(animator);
            Assert.AreSame(def.Animator, animator.runtimeAnimatorController);
            Assert.AreSame(animator, squad.Members[0].GetComponent<SoldierAnimator>().Animator);
            Assert.AreSame(Frames(def, "idle")[0], Body(squad.Members[0]).sprite, "standing, facing the camera");
        }

        [UnityTest]
        public IEnumerator Walking_PlaysTheWalkClip_FlippedForWest_ThenBackToIdle()
        {
            SquadDefinition def = RealSquad("Warden");
            Sprite[] walkE = Frames(def, "walkE");
            Squad squad = MakeSquad(def, Vector2.zero);
            yield return null;
            SoldierAnimator anim = squad.Members[0].GetComponent<SoldierAnimator>();
            SpriteRenderer body = Body(squad.Members[0]);

            anim.SetVelocity(Vector2.left);
            yield return null;
            yield return null;
            var seen = new System.Collections.Generic.HashSet<Sprite>();
            for (float t = 0f; t < 1.1f; t += Time.deltaTime)
            {
                Assert.IsTrue(anim.Walking, "the Walk state plays");
                Assert.Contains(body.sprite, walkE, "only walk frames are shown");
                Assert.IsTrue(body.flipX, "west is the east walk flipped");
                Assert.AreEqual(0f, body.transform.localPosition.y, 1e-5f, "the walk carries its own bounce");
                seen.Add(body.sprite);
                yield return null;
            }
            Assert.GreaterOrEqual(seen.Count, 6, "a stride per second goes through most of the 8 frames");

            anim.SetVelocity(Vector2.zero);
            yield return null;
            yield return null;
            Assert.IsFalse(anim.Walking);
            Assert.AreSame(Frames(def, "idle")[1], body.sprite, "the idle still for the last facing");
        }

        [UnityTest]
        public IEnumerator Fire_PlaysTheShotClipOnce_ThenBackToIdle()
        {
            SquadDefinition def = RealSquad("Warden", range: 4f, tba: 10f);
            Sprite[] fireE = Frames(def, "fireE");
            Park(WaxDef(maxHp: 1000f), new Vector2(2f, 0f));
            Squad squad = MakeSquad(def, Vector2.zero);
            SpriteRenderer body = null;
            SoldierAnimator anim = null;
            var seen = new System.Collections.Generic.List<Sprite>();
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                yield return null;
                if (squad.Members.Count == 0) continue;
                anim = anim ?? squad.Members[0].GetComponent<SoldierAnimator>();
                body = body ?? Body(squad.Members[0]);
                if (anim.Pose != SoldierPose.Fire) continue;
                Assert.AreEqual(Facing.E, anim.Facing, "the wax is to the right");
                Assert.Contains(body.sprite, fireE, "only shot frames while firing");
                Assert.AreEqual(0f, body.transform.localPosition.x, 1e-5f, "the drawn kick, no code recoil");
                if (seen.Count == 0 || seen[seen.Count - 1] != body.sprite) seen.Add(body.sprite);
            }
            var expected = new[] { fireE[2], fireE[0], fireE[1], fireE[2] };
            CollectionAssert.AreEqual(expected, seen, "the aim with the flash, then the kick back to the aim, which holds");
            Assert.AreEqual(SoldierPose.Idle, anim.Pose, "back to idle once the shot is over");
            Assert.AreSame(Frames(def, "idle")[1], body.sprite);
        }

        [UnityTest]
        public IEnumerator Death_PlaysTheDeathClipFlippedForWest_ThenRemovesTheBody()
        {
            SquadDefinition def = RealSquad("Warden", hp: 10f);
            Sprite[] death = Frames(def, "death");
            Squad squad = MakeSquad(def, Vector2.zero);
            yield return null;
            Soldier soldier = squad.Members[0];
            SoldierAnimator anim = soldier.GetComponent<SoldierAnimator>();
            SpriteRenderer body = Body(soldier);
            anim.Face(Vector2.left);
            yield return null;

            soldier.TakeDamage(10f);
            Assert.IsTrue(anim.IsDying);
            float duration = anim.DeathDuration;
            Assert.AreEqual(0.5f + 0.4f + 0.3f, duration, 0.01f, "the clip (4 frames at 8 fps), a rest on the ground and the fade");

            var seen = new System.Collections.Generic.List<Sprite>();
            for (float t = 0f; t < duration - 0.1f; t += Time.deltaTime)
            {
                yield return null;
                if (IsGone(soldier)) break;
                Assert.Contains(body.sprite, death, "only death frames are shown");
                Assert.IsTrue(body.flipX, "west is the east death flipped");
                Assert.AreEqual(Quaternion.identity, body.transform.localRotation, "drawn frames are not tipped");
                if (seen.Count == 0 || seen[seen.Count - 1] != body.sprite) seen.Add(body.sprite);
            }
            CollectionAssert.AreEqual(death, seen, "the frames play once, in order, and the last one holds");

            yield return Seconds(0.3f);
            Assert.IsTrue(IsGone(soldier), "the body is removed after the fade");
        }
        // ── rank (GDD 4.9, QA-06) ──

        private SquadDefinition RankDef(int members = 3, float hp = 90f, float damage = 5f, int perKill = 0,
                                        int perWave = 0, int flawless = 0, float range = 3f, float tba = 0.2f)
        {
            SquadDefinition def = SquadDef(members: members, hp: hp, damage: damage, range: range, tba: tba);
            SetField(def, "rankXp", new[] { 10, 30 });
            SetField(def, "rankHpBonus", 0.15f);
            SetField(def, "rankDamageBonus", 0.15f);
            SetField(def, "xpPerKill", perKill);
            SetField(def, "xpPerWave", perWave);
            SetField(def, "xpFlawlessWave", flawless);
            return def;
        }

        [UnityTest]
        public IEnumerator Rank_ClimbsWithXp_AndEachRankAddsHealthAndDamage()
        {
            Squad squad = MakeSquad(RankDef(hp: 90f, damage: 5f), Vector2.zero);
            yield return null;
            int rankEvents = 0;
            squad.RankChanged += _ => rankEvents++;
            Assert.AreEqual(1, squad.Rank);
            Assert.AreEqual(0, squad.Xp);
            Assert.AreEqual(5f, squad.Damage);

            squad.AddXp(9);
            Assert.AreEqual(1, squad.Rank, "9 of 10 XP: not yet");

            squad.AddXp(1);
            Assert.AreEqual(2, squad.Rank);
            Assert.AreEqual(90f * 1.15f, squad.MaxHp, 0.001f);
            Assert.AreEqual(90f * 1.15f, squad.Hp, 0.001f, "a full squad stays full");
            Assert.AreEqual(5f * 1.15f, squad.Damage, 0.001f);

            squad.AddXp(100);
            Assert.AreEqual(3, squad.Rank, "rank 3 is the top");
            Assert.IsTrue(squad.IsMaxRank);
            Assert.AreEqual(90f * 1.3f, squad.MaxHp, 0.001f);
            Assert.AreEqual(5f * 1.3f, squad.Damage, 0.001f);
            Assert.AreEqual(2, rankEvents);
        }

        [UnityTest]
        public IEnumerator Rank_UpWhileHurt_AddsTheNewHealthOnTop()
        {
            Squad squad = MakeSquad(RankDef(hp: 90f), Vector2.zero);
            yield return null;
            squad.Members[0].TakeDamage(30f);
            yield return null;
            Assert.AreEqual(2, squad.AliveCount);

            squad.AddXp(10);
            Assert.AreEqual(60f + 13.5f, squad.Hp, 0.001f);
            Assert.AreEqual(2, squad.AliveCount, "a rank up does not bring the fallen back");
        }

        [UnityTest]
        public IEnumerator Rank_SoldiersShootWithTheRanksDamage()
        {
            Squad squad = MakeSquad(RankDef(members: 1, damage: 10f, range: 4f, tba: 10f), Vector2.zero);
            yield return null;
            squad.AddXp(30);
            // Parked after the rank up, so the first shot already carries the bonus.
            Wax wax = Park(WaxDef(maxHp: 1000f), new Vector2(2f, 0f));
            yield return Seconds(0.3f);
            Assert.AreEqual(1000f - 13f, wax.Hp, 0.001f, "rank 3: +30% damage");
        }

        [UnityTest]
        public IEnumerator Hunter_EarnsXpForEachKill()
        {
            Wax first = Park(WaxDef(maxHp: 5f), new Vector2(1.5f, 0f));
            Squad squad = MakeSquad(RankDef(members: 1, damage: 10f, perKill: 1, range: 4f, tba: 0.1f), Vector2.zero);

            yield return Until(() => IsGone(first), 2f);
            Assert.AreEqual(1, squad.Xp, "one kill, one XP");

            Wax tough = Park(WaxDef(maxHp: 1000f), new Vector2(2f, 0f));
            yield return Seconds(0.5f);
            Assert.Less(tough.Hp, 1000f, "the squad keeps shooting the next one");
            Assert.AreEqual(1, squad.Xp, "hits that don't kill earn nothing");
        }

        [UnityTest]
        public IEnumerator Warden_EarnsXpForSurvivingAWave_AndMoreIfNobodyFell()
        {
            Squad squad = MakeSquad(RankDef(hp: 90f, perWave: 5, flawless: 3), Vector2.zero);
            yield return null;

            squad.BeginWave();
            squad.EndWave();
            Assert.AreEqual(8, squad.Xp, "survived, and nobody fell");

            squad.BeginWave();
            squad.Members[0].TakeDamage(30f);
            yield return null;
            squad.EndWave();
            Assert.AreEqual(13, squad.Xp, "survived with a loss: no bonus");
            Assert.AreEqual(2, squad.Rank, "a squad keeps its rank while someone stands");
        }

        [UnityTest]
        public IEnumerator Rank_IsLostWhenTheSquadIsWiped()
        {
            Squad squad = MakeSquad(RankDef(hp: 90f, perWave: 5), Vector2.zero);
            yield return null;
            squad.AddXp(30);
            Assert.AreEqual(3, squad.Rank);

            squad.BeginWave();
            squad.Members[0].TakeDamage(1000f);
            yield return null;
            Assert.IsTrue(squad.IsWiped);
            Assert.AreEqual(1, squad.Rank, "the whole squad fell: the rank is gone");
            Assert.AreEqual(0, squad.Xp);

            squad.EndWave();
            Assert.AreEqual(0, squad.Xp, "a wiped squad earns nothing for the wave");
        }

        [UnityTest]
        public IEnumerator Warden_EarnsWaveXp_WhenTheLevelsDayEnds()
        {
            // A level whose day has no wax, so dawn ends the day at once.
            LevelDefinition level = Track(ScriptableObject.CreateInstance<LevelDefinition>());
            SetField(level, "days", new[] { new LevelDefinition.Day(), new LevelDefinition.Day() });
            SetField(level, "wallLevels", new[] { new LevelDefinition.WallLevel { label = "Wall", maxHp = 100f } });
            Wall wall = MakeWall(new Vector2(0f, -5f));
            WaxPath path = MakePath(wall, new Vector2(0f, 5f), new Vector2(0f, -5f));
            var go = new GameObject("Test Level");
            go.SetActive(false);
            LevelRun run = go.AddComponent<LevelRun>();
            SetField(run, "definition", level);
            SetField(run, "wall", wall);
            SetField(run, "routes", new[] { path });
            SetField(run, "plots", new BuildPlot[0]);
            SetField(run, "seed", 1234);
            go.SetActive(true);
            Track(go);

            Squad squad = MakeSquad(RankDef(perWave: 5, flawless: 3), new Vector2(5f, 0f));
            yield return null;

            run.BeginDay();
            yield return Until(() => run.Day == 2, 2f);
            Assert.AreEqual(8, squad.Xp, "the squad lived through day 1 without a loss");
        }
        // ── squad plate ──

        private SquadPlate AddPlate(Squad squad) => squad.gameObject.AddComponent<SquadPlate>();

        [UnityTest]
        public IEnumerator Plate_ShowsOneStarPerRank_AndARankUpMakesTheSoldiersGlow()
        {
            Squad squad = MakeSquad(RankDef(), new Vector2(20f, 20f));
            SquadPlate plate = AddPlate(squad);
            yield return null;
            Assert.AreEqual(1, plate.StarsShown, "rank 1: one star");

            squad.AddXp(10);
            yield return null;
            Assert.AreEqual(2, plate.StarsShown);
            foreach (Soldier soldier in squad.Members)
            {
                Color c = Body(soldier).color;
                Assert.Less(c.b, 0.9f, "the soldiers glow gold just after the rank up");
            }
            Assert.IsNotNull(squad.transform.Find("Squad Plate/Rank Up"), "\"Cấp 2\" floats up");

            yield return Seconds(1.2f);
            foreach (Soldier soldier in squad.Members) Assert.AreEqual(Color.white, Body(soldier).color, "the glow fades");
            Assert.IsNull(squad.transform.Find("Squad Plate/Rank Up"), "the label is gone");

            squad.AddXp(100);
            yield return null;
            Assert.AreEqual(3, plate.StarsShown);
        }

        [UnityTest]
        public IEnumerator Plate_HealthBar_HiddenAtFull_ASegmentPerSoldier_EmptiesAsTheyFall()
        {
            Squad squad = MakeSquad(RankDef(hp: 90f), new Vector2(20f, 20f));
            SquadPlate plate = AddPlate(squad);
            yield return null;
            Assert.IsFalse(plate.BarVisible, "a squad at full health shows no bar");

            squad.Members[0].TakeDamage(45f);
            yield return null;
            Assert.IsTrue(plate.BarVisible);
            Assert.AreEqual(1f, plate.SegmentFill(0), 0.001f);
            Assert.AreEqual(0.5f, plate.SegmentFill(1), 0.001f, "the second soldier's share is half gone");
            Assert.AreEqual(0f, plate.SegmentFill(2), 0.001f, "the third soldier fell with his share");
            Assert.AreEqual(2, squad.AliveCount);

            squad.Members[0].TakeDamage(1000f);
            yield return null;
            Assert.IsFalse(squad.transform.Find("Squad Plate").gameObject.activeSelf, "a wiped squad has no plate");
        }
    }
}
