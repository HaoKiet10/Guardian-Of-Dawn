using UnityEngine;

namespace GuardianOfDawn
{
    // A soldier's bullet: flies to the wax it was fired at and does its damage on arrival. If the wax is gone
    // by then it is spent for nothing.
    public class SoldierBullet : MonoBehaviour
    {
        // Bullets are aimed at the body, not the feet.
        private const float BodyHeight = 0.32f;

        private SoldierLook look;
        private Wax target;
        private Vector2 from;
        private float age;
        private float seconds;
        private System.Action<Vector2> landed;

        public static void Fire(SoldierLook look, Vector2 from, Wax target, float speed, System.Action<Vector2> landed)
        {
            var go = new GameObject("Soldier Bullet");
            go.transform.position = from;
            var bullet = go.AddComponent<SoldierBullet>();
            bullet.look = look;
            bullet.target = target;
            bullet.from = from;
            bullet.landed = landed;
            bullet.seconds = Mathf.Max(0.05f, Vector2.Distance(from, Goal(target)) / speed);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = look.Effects != null ? look.Effects.Bullet : FxShapes.SoftDot;
            renderer.color = look.ShotColor;
            renderer.sortingOrder = SortOrder.Tracer;
            bullet.Turn(Goal(target) - from);
        }

        private static Vector2 Goal(Wax wax) => (Vector2)wax.transform.position + Vector2.up * BodyHeight;

        private void Turn(Vector2 way) =>
            this.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);

        private void Update()
        {
            if (this.target == null || this.target.State == WaxState.Dead)
            {
                Destroy(this.gameObject);
                return;
            }
            this.age += Time.deltaTime;
            Vector2 goal = Goal(this.target);
            Vector2 way = (goal - this.from).normalized;
            Turn(way);
            if (this.age < this.seconds)
            {
                this.transform.position = Vector2.Lerp(this.from, goal, this.age / this.seconds);
                return;
            }
            Destroy(this.gameObject);
            this.landed?.Invoke(way);
            if (this.look.Effects != null) this.look.Effects.Hit(this.look, goal, way, 0.6f);
        }
    }
}
