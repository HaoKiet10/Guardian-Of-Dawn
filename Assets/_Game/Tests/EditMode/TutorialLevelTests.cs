using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace GuardianOfDawn.Tests
{
    // The tutorial level on map 1 (TutorialDirector): it plays in Outskirts' scene in the real map's place, so it
    // must be the same map, marked guided, and clearly easier than the real level it leads into.
    public class TutorialLevelTests
    {
        private const string RealPath = "Assets/_Game/Data/Levels/Outskirts.asset";

        private static LevelDefinition Real => AssetDatabase.LoadAssetAtPath<LevelDefinition>(RealPath);

        private static int WaxCount(LevelDefinition.Day day) => day.entries.Where(e => e.wax != null).Sum(e => e.count);

        [Test]
        public void MapOne_HasAGuidedTutorial_OnTheSameMap()
        {
            LevelDefinition real = Real;
            Assert.That(real, Is.Not.Null);
            Assert.That(real.IsGuided, Is.False);
            LevelDefinition tutorial = real.TutorialLevel;
            Assert.That(tutorial, Is.Not.Null, "Outskirts should name its tutorial level");
            Assert.That(tutorial.IsGuided, Is.True);
            Assert.That(tutorial.TutorialLevel, Is.Null, "a tutorial must not chain to another tutorial");
            Assert.That(tutorial.MapFolder, Is.EqualTo(real.MapFolder));
            Assert.That(tutorial.RealMapPreview, Is.Not.Empty);
        }

        [Test]
        public void Tutorial_IsShorterRicherAndLighter_ThanTheRealMap()
        {
            LevelDefinition real = Real;
            LevelDefinition tutorial = real.TutorialLevel;

            Assert.That(tutorial.Days.Length, Is.GreaterThanOrEqualTo(2), "the lesson needs a second night");
            Assert.That(tutorial.Days.Length, Is.LessThan(real.Days.Length));
            Assert.That(tutorial.StartResources, Is.GreaterThan(real.StartResources));
            Assert.That(WaxCount(tutorial.Days[0]), Is.LessThan(WaxCount(real.Days[0])));
            Assert.That(tutorial.Days.Sum(WaxCount), Is.LessThan(real.Days.Sum(WaxCount)));
        }

        [Test]
        public void Tutorial_OffersOnlyStructuresTheRealMapHas_StartingWithAnUnlockedOne()
        {
            LevelDefinition real = Real;
            LevelDefinition tutorial = real.TutorialLevel;

            Assert.That(tutorial.BuildOptions, Is.Not.Empty);
            Assert.That(tutorial.BuildOptions[0].research, Is.Empty, "the first structure the lesson names must be buildable");
            foreach (LevelDefinition.BuildOption option in tutorial.BuildOptions)
            {
                Assert.That(option.prefab, Is.Not.Null, option.label);
                Assert.That(real.BuildOptions.Any(o => o.prefab == option.prefab), Is.True, option.label);
            }
            Assert.That(tutorial.WallLevels.Length, Is.GreaterThanOrEqualTo(2), "the lesson asks for a wall upgrade");
        }
    }
}
