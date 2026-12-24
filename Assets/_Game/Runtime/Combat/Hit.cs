using UnityEngine;

namespace GuardianOfDawn {
    public readonly struct Hit
    {
        public readonly float amount;
        public readonly DamageType damageType;
        public readonly Vector2 direction;

        // From a soldier or a squad skill: the only thing that hurts Khối Sáp Vạn Người's last heart.
        public readonly bool bySquad;

        public Hit (float amount, DamageType damageType, Vector2 direction, bool bySquad = false)
        {
            this.amount = amount;
            this.damageType = damageType;
            this.direction = direction;
            this.bySquad = bySquad;
        }

        public Hit WithAmount(float newAmount)
        {
            return new Hit(newAmount, this.damageType, this.direction, this.bySquad);
        }
    }
}