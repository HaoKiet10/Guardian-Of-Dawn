using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    public class Wall : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float maxHp = 100f;
        [SerializeField] private float hp;
        // Fortifiers (and later Lính trấn thủ) stack their reduction up to this cap.
        [SerializeField, Range(0f, 1f)] private float maxDamageReduction = 0.6f;

        private readonly Dictionary<Object, float> damageReductions = new Dictionary<Object, float>();
        private float heldUntil = -1f;

        // Structures such as the fortifier only repair the wall while this is on. A level turns it off
        // at night (GDD 3.2: structures fight during the day) so repairs at night are paid for.
        public bool StructureRepairAllowed { get; set; } = true;
        public float Hp => hp;
        public float MaxHp => maxHp;
        public bool IsDestroyed => this.Hp <= 0f ? true : false;
        public event System.Action<Wall> Destroyed;
        // True while Giữ vững (the Warden's Hold) keeps every hit off the wall.
        public bool IsHeld => Time.time < this.heldUntil;

        public float DamageReduction
        {
            get
            {
                float total = 0f;
                foreach (float reduction in this.damageReductions.Values)
                {
                    total += reduction;
                }
                return Mathf.Min(total, this.maxDamageReduction);
            }
        }

        private void Awake()
        {
            this.hp = this.maxHp;
        }

        // Giữ vững (GDD 4.6): the wall takes no damage for `seconds`. Unlike the reductions, not capped.
        public void HoldFor(float seconds)
        {
            this.heldUntil = Mathf.Max(this.heldUntil, Time.time + seconds);
        }

        public void TakeDamage(float amount)
        {
            if (IsDestroyed || IsHeld) return;
            this.hp -= amount * (1f - this.DamageReduction);
            if (this.hp <= 0)
            {
                this.hp = 0f;
                Collapse();
                Debug.Log("The wall has fallen!!!");
            }
        }

        public void Heal(float amount)
        {
            if (IsDestroyed) return;
            this.hp = Mathf.Min(this.maxHp, this.hp + amount);
        }

        // Wall upgrade: raises the maximum and gives the wall the extra health right away.
        public void Reinforce(float newMaxHp)
        {
            if (IsDestroyed || newMaxHp <= this.maxHp) return;
            this.hp += newMaxHp - this.maxHp;
            this.maxHp = newMaxHp;
        }

        // Each source (one fortifier) sets its own share; setting again replaces it.
        public void SetDamageReduction(Object source, float reduction)
        {
            this.damageReductions[source] = reduction;
        }

        public void ClearDamageReduction(Object source)
        {
            this.damageReductions.Remove(source);
        }

        private void Collapse()
        {
            Destroyed?.Invoke(this);
        }
    }
}
