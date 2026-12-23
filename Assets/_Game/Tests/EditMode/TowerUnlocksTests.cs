using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace GuardianOfDawn.Tests
{
    // Towers come map by map (TowerUnlocks): each campaign map offers what the maps before it gave plus its own
    // new towers, no research gate holds them back, and every new tower beats a wax that map brings in first.
    public class TowerUnlocksTests
    {
        private static LevelDefinition Level(string map)
        {
            var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>("Assets/_Game/Data/Levels/" + map + ".asset");
            Assert.That(level, Is.Not.Null, map);
            return level;
        }

        private static IEnumerable<string> Offered(LevelDefinition level) =>
            level.BuildOptions.Where(o => o != null && o.prefab != null && o.prefab.Definition != null).Select(o => o.prefab.Definition.name);

        private static IEnumerable<WaxDefinition> WaxOf(LevelDefinition level) =>
            level.Days.SelectMany(d => d.entries).Select(e => e.wax).Where(w => w != null).Distinct();

        [Test]
        public void EveryCampaignMap_OffersExactlyTheTowersGivenUpToIt()
        {
            for (int i = 0; i < CampaignSave.Campaign.Length; i++)
            {
                string map = CampaignSave.Campaign[i];
                var expected = TowerUnlocks.All.Where(u => TowerUnlocks.MapNumber(u.scene) <= i + 1).Select(u => u.structure);
                Assert.That(Offered(Level(map)), Is.EquivalentTo(expected), map);
            }
        }

        [Test]
        public void CampaignTowers_AreNotHeldBackByResearch()
        {
            foreach (string map in CampaignSave.Campaign)
            {
                foreach (LevelDefinition.BuildOption option in Level(map).BuildOptions)
                {
                    Assert.That(option.research, Is.Empty.Or.Null, map + ": " + option.label);
                }
            }
        }

        [Test]
        public void EveryNewTower_CountersAWaxItsMapBringsIn()
        {
            var seen = new HashSet<WaxDefinition>();
            foreach (string map in CampaignSave.Campaign)
            {
                LevelDefinition level = Level(map);
                List<WaxDefinition> debut = WaxOf(level).Where(w => !seen.Contains(w)).ToList();
                foreach (TowerUnlocks.Unlock unlock in TowerUnlocks.NewOn(map))
                {
                    Assert.That(debut.Any(w => w.Counters.Any(c => c != null && c.name == unlock.structure)), Is.True,
                        map + ": " + unlock.structure + " beats none of the wax new on this map");
                    Assert.That(unlock.answers, Is.Not.Empty, unlock.structure);
                }
                seen.UnionWith(debut);
            }
        }

        [Test]
        public void IsOwned_FollowsTheMapsCleared()
        {
            var fresh = new CampaignSave.Progress();
            Assert.That(TowerUnlocks.IsOwned("Machine Gun", fresh), Is.True, "a starting tower");
            Assert.That(TowerUnlocks.IsOwned("Chain Tesla", fresh), Is.True, "map 1's tower comes with map 1");
            Assert.That(TowerUnlocks.IsOwned("Net Launcher", fresh), Is.False, "map 2's tower waits for map 1");

            var cleared = new CampaignSave.Progress();
            cleared.cleared.Add("Outskirts");
            Assert.That(TowerUnlocks.IsOwned("Net Launcher", cleared), Is.True);
            Assert.That(TowerUnlocks.IsOwned("Solvent Sprayer", cleared), Is.False);
            Assert.That(TowerUnlocks.IsOwned("Piercing Cannon", cleared), Is.False);
        }

        [Test]
        public void CampaignLevels_ListsTheCampaignInOrder()
        {
            CampaignLevels campaign = CampaignLevels.Load();
            Assert.That(campaign, Is.Not.Null, "Resources/" + CampaignLevels.ResourcePath);
            Assert.That(campaign.Levels.Select(l => l != null ? l.name : null), Is.EqualTo(CampaignSave.Campaign));
            Assert.That(campaign.For("Harbor"), Is.SameAs(Level("Harbor")));
            Assert.That(campaign.For("NotAMap"), Is.Null);
        }

        [Test]
        public void EveryNewTower_HasWhatTheRewardCardShows()
        {
            CampaignLevels campaign = CampaignLevels.Load();
            foreach (string map in CampaignSave.Campaign)
            {
                foreach (TowerUnlocks.Unlock unlock in TowerUnlocks.NewOn(map))
                {
                    LevelDefinition.BuildOption option = CampaignLevels.OptionFor(campaign.For(map), unlock.structure);
                    Assert.That(option, Is.Not.Null, map + ": " + unlock.structure);
                    Assert.That(option.label, Is.Not.Empty, unlock.structure);
                    Assert.That(option.description, Is.Not.Empty, unlock.structure);
                    Assert.That(option.prefab.Definition.Icon, Is.Not.Null, unlock.structure + " needs a picture");
                }
            }
        }

        [Test]
        public void EveryMapAfterTheFirst_AddsATower_AndTheWinScreenNamesIt()
        {
            for (int i = 1; i < CampaignSave.Campaign.Length; i++)
            {
                Assert.That(TowerUnlocks.NewOn(CampaignSave.Campaign[i]), Is.Not.Empty, CampaignSave.Campaign[i]);
                string line = TowerUnlocks.NextMapLine(CampaignSave.Campaign[i - 1]);
                foreach (TowerUnlocks.Unlock unlock in TowerUnlocks.NewOn(CampaignSave.Campaign[i])) StringAssert.Contains(unlock.label, line);
            }
            Assert.That(TowerUnlocks.NextMapLine(CampaignSave.Campaign[CampaignSave.Campaign.Length - 1]), Is.Empty, "nothing after the last map");
            Assert.That(TowerUnlocks.IsNewOn("Machine Gun", "Outskirts"), Is.False, "the starting towers are not new");
        }
    }
}
