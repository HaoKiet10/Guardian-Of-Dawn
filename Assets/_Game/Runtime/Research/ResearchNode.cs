using System;
using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // One research node the player can buy during a night (GDD 4.9), paid with research samples.
    [Serializable]
    public class ResearchNode
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField, TextArea(2, 4)] private string effect;
        // Sample tier paid with (M1-M5) and how many.
        [SerializeField, Range(1, 5)] private int sampleTier = 1;
        [SerializeField, Min(0)] private int sampleCost = 5;
        // Nodes that must be finished first.
        [SerializeField] private string[] requires = new string[0];

        public ResearchNode(string id, string displayName, string effect, int sampleTier, int sampleCost, params string[] requires)
        {
            this.id = id;
            this.displayName = displayName;
            this.effect = effect;
            this.sampleTier = sampleTier;
            this.sampleCost = sampleCost;
            this.requires = requires ?? new string[0];
        }

        public string Id => this.id;
        public string DisplayName => this.displayName;
        public string Effect => this.effect;
        public int SampleTier => this.sampleTier;
        public int SampleCost => this.sampleCost;
        public IReadOnlyList<string> Requires => this.requires;
    }
}
