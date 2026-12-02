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
        [SerializeField, Min(1)] private int resourceDrop = 5;
        [SerializeField] private bool isLarge = false;
        // Dị Thể Sáp nguồn: gets its own health bar on the HUD (GDD 5.3).
        [SerializeField] private bool isBoss = false;
        // Research sample (M1-M5) dropped on death; 0 = none. GDD 4.8: each wax type drops its own sample.
        [SerializeField, Range(0, 5)] private int sampleTier = 0;

        [Header("Placeholder look")]
        [SerializeField, Min(0.1f)] private float scale = 1f;
        [SerializeField] private Color tint = Color.red;

        [Header("Special abilities")]
        [SerializeField] private WaxTrait[] traits = new WaxTrait[0];

        public string DisplayName => displayName;
        public float MaxHp => maxHp;
        public float Speed => speed;
        public float WallDamagePerSecond => wallDamagePerSecond;
        public int ResourceDrop => resourceDrop;
        public bool IsLarge => isLarge;
        public bool IsBoss => isBoss;
        public int SampleTier => sampleTier;
        public float Scale => scale;
        public Color Tint => tint;
        public IReadOnlyList<WaxTrait> Traits => traits;
    }
}
