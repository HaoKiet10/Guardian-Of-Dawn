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
        // Health lent by the squads standing on the wall (Lính trấn thủ), on top of the wall's own.
        private readonly Dictionary<Object, float> guards = new Dictionary<Object, float>();
        private float heldUntil = -1f;

        // Structures such as the fortifier only repair the wall while this is on. A level turns it off
        // at night (GDD 3.2: structures fight during the day) so repairs at night are paid for.
        public bool StructureRepairAllowed { get; set; } = true;
        // Demo mode: wax still strike the wall, but it loses no health.
        public bool Invincible { get; set; }
        public float Hp => hp;
        public float MaxHp => this.maxHp + this.GuardHp;
        // The part of the maximum that comes from the squads on the wall.
        public float GuardHp
        {
            get
            {
                float total = 0f;
                foreach (float amount in this.guards.Values) total += amount;
                return total;
            }
        }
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
            if (IsDestroyed || IsHeld || this.Invincible) return;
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
            this.hp = Mathf.Min(this.MaxHp, this.hp + amount);
        }

        // Wall upgrade: raises the maximum and gives the wall the extra health right away.
        public void Reinforce(float newMaxHp)
        {
            if (IsDestroyed || newMaxHp <= this.maxHp) return;
            this.hp += newMaxHp - this.maxHp;
            this.maxHp = newMaxHp;
        }

        // `guard` (one squad on the wall) lends the wall this much health; setting again replaces it, 0 takes it
        // back. The wall gains the extra health right away, and never loses more than what is above its new maximum.
        public void SetGuard(Object guard, float amount)
        {
            if (IsDestroyed) return;
            float before = this.MaxHp;
            if (amount > 0f) this.guards[guard] = amount;
            else this.guards.Remove(guard);
            this.hp = Mathf.Min(this.hp + Mathf.Max(0f, this.MaxHp - before), this.MaxHp);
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
