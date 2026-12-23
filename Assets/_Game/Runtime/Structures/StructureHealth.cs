using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // The health of a structure. Wax passing by wear it down (TowerSiege), Công binh mend it (RepairCrew), and at
    // nothing left it is destroyed like by a storm. Storms, lenses and bosses keep their own rules and ignore it;
    // StructureHealthBar shows the worse of the two.
    // Added to a structure the first time it is hit, so prefabs need nothing.
    [RequireComponent(typeof(Structure))]
    public class StructureHealth : MonoBehaviour
    {
        // Each upgrade makes the structure this much tougher (a share of its first health).
        private const float TierBonus = 0.3f;

        private static readonly Dictionary<Structure, StructureHealth> known = new Dictionary<Structure, StructureHealth>();

        private Structure structure;
        private float mendedUntil = float.NegativeInfinity;

        public float Hp { get; private set; }
        public float MaxHp => this.structure.Definition.MaxHp * (1f + TierBonus * this.structure.Tier);
        public float Share => this.structure.State == StructureState.Rubble ? 0f : Mathf.Clamp01(Hp / MaxHp);
        public bool IsHurt => Share < 1f;
        public bool IsMending => Time.time < this.mendedUntil;

        public static StructureHealth Of(Structure structure)
        {
            if (structure == null) return null;
            if (known.TryGetValue(structure, out StructureHealth health) && health != null) return health;
            health = structure.GetComponent<StructureHealth>();
            return health != null ? health : structure.gameObject.AddComponent<StructureHealth>();
        }

        // How whole `structure` is, 0..1, without giving health to one that was never hit.
        public static float ShareOf(Structure structure)
        {
            if (structure == null || structure.State == StructureState.Rubble) return 0f;
            return known.TryGetValue(structure, out StructureHealth health) && health != null ? health.Share : 1f;
        }

        public static bool IsBeingMended(Structure structure) =>
            structure != null && known.TryGetValue(structure, out StructureHealth health) && health != null && health.IsMending;

        private void Awake()
        {
            this.structure = GetComponent<Structure>();
            known[this.structure] = this;
            Hp = MaxHp;
            this.structure.Shattered += OnShattered;
            this.structure.Upgraded += OnUpgraded;
            this.structure.Built += OnBuilt;
        }

        private void OnDestroy()
        {
            known.Remove(this.structure);
            this.structure.Shattered -= OnShattered;
            this.structure.Upgraded -= OnUpgraded;
            this.structure.Built -= OnBuilt;
        }

        public void TakeDamage(float amount)
        {
            if (amount <= 0f || this.structure.State == StructureState.Rubble) return;
            // Khiên cầu takes it.
            if (this.structure.BlockedByShield()) return;
            Hp = Mathf.Max(0f, Hp - amount);
            if (Hp <= 0f) this.structure.Shatter();
        }

        // Returns how much was mended.
        public float Heal(float amount)
        {
            if (amount <= 0f || this.structure.State == StructureState.Rubble) return 0f;
            float before = Hp;
            Hp = Mathf.Min(MaxHp, Hp + amount);
            this.mendedUntil = Time.time + 0.2f;
            return Hp - before;
        }

        private void OnShattered(Structure _) => Hp = 0f;
        private void OnUpgraded(Structure _) => Hp = Mathf.Min(MaxHp, Hp + this.structure.Definition.MaxHp * TierBonus);

        // Newly built or rebuilt (not an upgrade going up): whole again.
        private void OnBuilt(Structure _)
        {
            if (Hp <= 0f) Hp = MaxHp;
        }

        private void LateUpdate()
        {
            // Rebuilt without construction time (Dựng khẩn cấp).
            if (Hp <= 0f && this.structure.State != StructureState.Rubble && !this.structure.IsBuilding) Hp = MaxHp;
        }
    }
}
