using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GuardianOfDawn.Tests
{
    // Demo mode's data: every campaign map has a demo, and it shows everything the map has.
    public static class BossSkillList
    {
        // GDD 5.3.
        public static readonly Dictionary<string, WaxSkill[]> Of = new Dictionary<string, WaxSkill[]>
        {
            { "Primordial Wax", new[] { WaxSkill.Shed } },
            { "Alpha Tiger Wax", new[] { WaxSkill.Crouch, WaxSkill.Pounce, WaxSkill.Roar, WaxSkill.Headbutt } },
            { "Mother Tree Wax", new[] { WaxSkill.Roots, WaxSkill.Bark, WaxSkill.Seed } },
            { "Prism Wax", new[] { WaxSkill.Focus, WaxSkill.MultiFocus, WaxSkill.MirrorSkin, WaxSkill.OpenCore } },
            { "Myriad Wax", new[] { WaxSkill.Absorb, WaxSkill.Scream, WaxSkill.LastHeart, WaxSkill.Charge } },
        };
    }

    public class DemoDataTests
    {
        // Left out because the map has fewer plots than kinds of tower.
        private static readonly Dictionary<string, string[]> LeftOut = new Dictionary<string, string[]>
        {
            { "Observatory", new[] { "Machine Gun", "Fortifier" } },
        };

        private static LevelDefinition Level(string scene) =>
            AssetDatabase.LoadAssetAtPath<LevelDefinition>("Assets/_Game/Data/Levels/" + scene + ".asset");

        [Test]
        public void EveryCampaignMap_HasOneDemo()
        {
            Assert.IsNotNull(DemoLibrary.Instance, "Resources/DemoLibrary");
            CollectionAssert.AreEqual(CampaignSave.Campaign, DemoLibrary.Instance.Maps.Select(m => m.scene).ToArray());
        }

        [TestCaseSource(typeof(CampaignSave), nameof(CampaignSave.Campaign))]
        public void Towers_ShowEveryKindTheMapOffers(string scene)
        {
            DemoLibrary.Map demo = DemoLibrary.Find(scene);
            string[] shown = demo.towers.Where(t => t.structure != null).Select(t => t.structure.name).Distinct().ToArray();
            string[] left = LeftOut.TryGetValue(scene, out string[] names) ? names : new string[0];
            CollectionAssert.AreEquivalent(Level(scene).BuildOptions.Select(o => o.prefab.Definition.name).Except(left), shown);
            foreach (DemoLibrary.Tower tower in demo.towers.Where(t => t.structure != null)) Assert.That(tower.tier, Is.LessThanOrEqualTo(tower.structure.MaxTier), tower.structure.name);
        }

        // Every skill of a boss has a trait behind it and an animation that is all there.
        [Test]
        public void BossSkills_HaveTheirAnimation()
        {
            var art = AssetDatabase.LoadAssetAtPath<WaxArtLibrary>("Assets/_Game/Data/Presentation/Wax Art Library.asset");
            foreach (KeyValuePair<string, WaxSkill[]> boss in BossSkillList.Of)
            {
                var wax = AssetDatabase.LoadAssetAtPath<WaxDefinition>("Assets/_Game/Data/Wax/" + boss.Key + ".asset");
                Assert.IsTrue(DemoLibrary.SkillsOf(wax).All(t => t != null), boss.Key);
                foreach (WaxSkill skill in boss.Value)
                {
                    WaxArtLibrary.SkillClip clip = art.FindSkill(wax, skill);
                    Assert.IsNotNull(clip, boss.Key + " " + skill);
                    Assert.AreEqual(clip.columns * 3, clip.frames.Length, boss.Key + " " + skill);
                    Assert.IsTrue(clip.frames.All(f => f != null), boss.Key + " " + skill + ": a frame is missing");
                    Assert.That(clip.impactFrame, Is.LessThan(clip.columns));
                }
            }
        }

        [TestCaseSource(typeof(CampaignSave), nameof(CampaignSave.Campaign))]
        public void Day_ShowsEveryWaxOfTheMap(string scene)
        {
            LevelDefinition real = Level(scene);
            LevelDefinition demo = DemoLevel.Create(real, DemoLibrary.Find(scene), new Squad[0], 3);
            try
            {
                WaxDefinition[] all = real.Days.SelectMany(d => d.entries).Select(e => e.wax).Distinct().ToArray();
                WaxDefinition[] common = all.Where(w => !w.IsBoss).ToArray(), bosses = all.Where(w => w.IsBoss).ToArray();
                Assert.AreEqual(1, demo.Days.Length);
                CollectionAssert.AreEquivalent(common, demo.Days[0].entries.Select(e => e.wax).Where(w => !w.IsBoss).Distinct());
                Assert.That(demo.Days[0].entries.Sum(e => e.count), Is.InRange(180, 340), "a horde, but one that can still be made out");
                CollectionAssert.IsSubsetOf(bosses, demo.Days[0].entries.Select(e => e.wax));
                Assert.That(bosses, Is.Not.Empty);
                // Every kind has its own moment before the flood.
                LevelDefinition.WaveEntry[] intro = demo.Days[0].entries.Where(e => e.wave == 0).ToArray();
                CollectionAssert.AreEquivalent(demo.Days[0].entries.Select(e => e.wax).Distinct(), intro.Select(e => e.wax));
                Assert.That(intro.Zip(intro.Skip(1), (a, b) => b.startDelay - a.startDelay), Is.All.GreaterThanOrEqualTo(4f));
                Assert.That(demo.Days[0].entries.Where(e => e.wave == 1).Min(e => e.startDelay), Is.GreaterThan(intro.Max(e => e.startDelay)));
                Assert.That(demo.Days[0].entries.Where(e => e.wax.IsBoss).Sum(e => e.count), Is.GreaterThanOrEqualTo(4), "many bosses");
                Assert.IsFalse(demo.IsGuided);
                Assert.IsNull(demo.TutorialLevel);
            }
            finally
            {
                Object.DestroyImmediate(demo);
            }
        }
    }
}
