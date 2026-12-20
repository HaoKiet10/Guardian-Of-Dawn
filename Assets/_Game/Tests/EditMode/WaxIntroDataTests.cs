using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace GuardianOfDawn.Tests
{
    // Every wax type gets a card the night before it first comes (HudWaxIntro): each needs its line of text and
    // at least one structure that beats it, and every campaign map must offer one of those structures.
    public class WaxIntroDataTests
    {
        private static readonly string[] Campaign = { "Outskirts", "Harbor", "OldTown", "WhitePlains", "Observatory" };

        private static IEnumerable<WaxDefinition> AllWax() =>
            AssetDatabase.FindAssets("t:WaxDefinition", new[] { "Assets/_Game/Data/Wax" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<WaxDefinition>(AssetDatabase.GUIDToAssetPath(guid)));

        [Test]
        public void EveryWax_HasIntroTextAndCounters()
        {
            List<WaxDefinition> all = AllWax().ToList();
            Assert.That(all.Count, Is.GreaterThanOrEqualTo(15));
            foreach (WaxDefinition wax in all)
            {
                Assert.That(wax.IntroTrait, Is.Not.Empty, wax.name);
                Assert.That(wax.IntroPortrait, Is.Not.Null, wax.name);
                Assert.That(wax.IntroPortrait.width, Is.EqualTo(wax.IntroPortrait.height * 6), wax.name + ": six square frames");
                Assert.That(wax.Counters, Is.Not.Empty, wax.name);
                Assert.That(wax.Counters.All(c => c != null) && wax.WeakAgainst.All(c => c != null), Is.True, wax.name);
                Assert.That(wax.Counters.Intersect(wax.WeakAgainst), Is.Empty, wax.name);
            }
        }

        [Test]
        public void EveryCampaignMap_OffersACounterToEachWaxItSends()
        {
            foreach (string map in Campaign)
            {
                var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>("Assets/_Game/Data/Levels/" + map + ".asset");
                Assert.That(level, Is.Not.Null, map);
                var offered = new HashSet<StructureDefinition>(level.BuildOptions
                    .Where(o => o.prefab != null && o.prefab.Definition != null).Select(o => o.prefab.Definition));
                foreach (WaxDefinition wax in level.Days.SelectMany(d => d.entries).Select(e => e.wax).Where(w => w != null).Distinct())
                {
                    Assert.That(wax.Counters.Any(offered.Contains), Is.True, map + " has no counter to " + wax.name);
                }
            }
        }

        [Test]
        public void Codex_RemembersSeenWax_AndNewCampaignForgets()
        {
            string before = UnityEngine.PlayerPrefs.GetString(WaxCodex.SaveKey, null);
            try
            {
                var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>("Assets/_Game/Data/Levels/Outskirts.asset");
                WaxCodex.Clear();
                List<WaxDefinition> first = WaxCodex.NewOn(level, 1);
                Assert.That(first.Count, Is.EqualTo(1));
                Assert.That(first[0].name, Is.EqualTo("Standard Wax"));

                WaxCodex.MarkSeen(first[0]);
                Assert.That(WaxCodex.HasSeen(first[0]), Is.True);
                Assert.That(WaxCodex.NewOn(level, 1), Is.Empty);

                WaxCodex.Clear();
                Assert.That(WaxCodex.HasSeen(first[0]), Is.False);
            }
            finally
            {
                if (before != null) UnityEngine.PlayerPrefs.SetString(WaxCodex.SaveKey, before);
                else WaxCodex.Clear();
            }
        }
    }
}
