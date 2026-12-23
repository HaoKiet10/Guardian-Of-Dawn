using UnityEngine;

namespace GuardianOfDawn
{
    // The flag planted where a squad was sent: it drops in when the order is given, waves while the squad walks,
    // and fades once everyone is there. Presentation only; Squad adds it when its look has a flag drawn.
    [RequireComponent(typeof(Squad))]
    public class SquadFlag : MonoBehaviour
    {
        private const float DropTime = 0.18f, DropHeight = 0.45f, FadeTime = 0.25f, Fps = 10f;

        private Squad squad;
        private SpriteRenderer flag;
        private Sprite[] frames;
        private SquadPost post;
        private Vector2 spot;
        private float age;
        private float alpha;

        public bool IsShown => this.flag != null && this.flag.enabled;
        public Vector2 Position => this.spot;

        private void Awake()
        {
            this.squad = GetComponent<Squad>();
            this.frames = this.squad.Definition.LookAt(1).Effects.Flag;
            var go = new GameObject("Flag");
            go.transform.SetParent(this.transform, false);
            this.flag = go.AddComponent<SpriteRenderer>();
            this.flag.enabled = false;
        }

        // After Squad.Update, which moves the squad this hangs on.
        private void LateUpdate()
        {
            bool going = this.squad.IsMoving && this.squad.Post != null;
            if (going && (!this.flag.enabled || this.post != this.squad.Post))
            {
                this.post = this.squad.Post;
                this.spot = this.post.Position;
                this.age = 0f;
                this.alpha = 1f;
                this.flag.enabled = true;
            }
            if (!this.flag.enabled) return;

            this.age += Time.deltaTime;
            if (!going)
            {
                this.post = null;
                this.alpha -= Time.deltaTime / FadeTime;
                if (this.alpha <= 0f)
                {
                    this.flag.enabled = false;
                    return;
                }
            }
            float left = 1f - Mathf.Clamp01(this.age / DropTime);
            this.flag.transform.position = this.spot + Vector2.up * (DropHeight * left * left);
            this.flag.sprite = this.frames[Mathf.FloorToInt(this.age * Fps) % this.frames.Length];
            this.flag.color = new Color(1f, 1f, 1f, this.alpha);
            this.flag.sortingOrder = SortOrder.ForY(this.spot.y);
        }
    }
}
