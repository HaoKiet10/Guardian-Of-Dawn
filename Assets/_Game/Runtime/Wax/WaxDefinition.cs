using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn {
    [CreateAssetMenu(menuName = "Guardian Of Dawn/Wax Definition")]
    public class WaxDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Wax";
        [SerializeField, Min(1f)] private float maxHp = 20f;
        [SerializeField, Min(.1f)] private float speed = 2f;
        [SerializeField, Min(0f)] private float wallDamagePerSecond = 1f;
        // Resources paid for killing one, exactly, on every map. A map sets its pace with its start and day bonuses.
        [SerializeField, Min(1)] private int resourceDrop = 2;
        [SerializeField] private bool isLarge = false;
        // Dị Thể Sáp nguồn: gets its own health bar on the HUD (GDD 5.3).
        [SerializeField] private bool isBoss = false;
        // Research sample (M1-M5) dropped on death; 0 = none. GDD 4.8: each wax type drops its own sample.
        [SerializeField, Range(0, 5)] private int sampleTier = 0;

        [Header("Special abilities")]
        [SerializeField] private WaxTrait[] traits = new WaxTrait[0];

        // The card shown the night before this wax first comes (HudWaxIntro, WaxCodex): one line on what it
        // does, the structures that beat it and those wasted on it. The card leaves out structures the map
        // does not offer.
        [Header("First sighting card")]
        [SerializeField, TextArea(2, 4)] private string introTrait = "";
        // Its idle loop facing the camera, drawn at 384 px for the card: a strip of square frames
        // (Tools/ArtGen/build_wax_portraits.py). Without it the card shows the map sprite.
        [SerializeField] private Texture2D introPortrait;
        [SerializeField] private StructureDefinition[] counters = new StructureDefinition[0];
        [SerializeField] private StructureDefinition[] weakAgainst = new StructureDefinition[0];

        public string DisplayName => displayName;
        public float MaxHp => maxHp;
        public float Speed => speed;
        public float WallDamagePerSecond => wallDamagePerSecond;
        public int ResourceDrop => resourceDrop;
        public bool IsLarge => isLarge;
        public bool IsBoss => isBoss;
        public int SampleTier => sampleTier;
        public IReadOnlyList<WaxTrait> Traits => traits;
        public string IntroTrait => introTrait;
        public Texture2D IntroPortrait => introPortrait;
        public IReadOnlyList<StructureDefinition> Counters => counters;
        public IReadOnlyList<StructureDefinition> WeakAgainst => weakAgainst;
    }
}
