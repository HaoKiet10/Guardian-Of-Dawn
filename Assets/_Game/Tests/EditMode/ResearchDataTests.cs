using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace GuardianOfDawn.Tests
{
    // Every research node a map sells must do something, or the player spends samples on nothing.
    public class ResearchDataTests
    {
        // Nodes whose effect is in code (squads, passives). All others must unlock a structure.
        private static readonly string[] EffectInCode =
            {
                ResearchState.LightSurvival, ResearchState.HunterTraining, ResearchState.EngineerTraining,
                ResearchState.AntiWaxSolvent, ResearchState.ReflectivePlating, ResearchState.FieldWorkshop };

        private static IEnumerable<string> Levels() =>
            AssetDatabase.FindAssets("t:LevelDefinition", new[] { "Assets/_Game/Data/Levels" }).Select(AssetDatabase.GUIDToAssetPath);

        [TestCaseSource(nameof(Levels))]
        public void EveryResearchNode_DoesSomething(string path)
        {
            var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(path);
            foreach (ResearchNode node in level.ResearchNodes)
            {
                bool unlocks = level.BuildOptions.Any(option => option.research == node.Id);
                Assert.That(unlocks || EffectInCode.Contains(node.Id), Is.True, node.Id + " (" + node.DisplayName + ") does nothing on " + level.name);
            }
        }

        [TestCaseSource(nameof(Levels))]
        public void EveryLockedStructure_CanBeResearched(string path)
        {
            var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(path);
            foreach (LevelDefinition.BuildOption option in level.BuildOptions.Where(o => !string.IsNullOrEmpty(o.research)))
            {
                bool reachable = level.StartingResearch.Contains(option.research) || level.ResearchNodes.Any(n => n.Id == option.research);
                Assert.That(reachable, Is.True, option.label + " needs " + option.research + ", which " + level.name + " never offers");
            }
        }
    }
}
