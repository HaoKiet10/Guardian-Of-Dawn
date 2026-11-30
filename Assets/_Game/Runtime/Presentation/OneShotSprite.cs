using UnityEngine;

namespace GuardianOfDawn
{
    // Plays a list of sprites once at a point, then removes itself. Used for what a unit leaves behind.
    public class OneShotSprite : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        private Sprite[] frames;
        private float fps;
        private float age;

        public static void Play(Sprite[] frames, float fps, Vector3 position, bool flipX, int sortingOrder, float scale = 1f, float angle = 0f)
        {
            if (frames == null || frames.Length == 0) return;

            var go = new GameObject("OneShotSprite");
            go.transform.position = position;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            var player = go.AddComponent<OneShotSprite>();
            player.frames = frames;
            player.fps = fps;
            player.spriteRenderer = go.AddComponent<SpriteRenderer>();
            player.spriteRenderer.sprite = frames[0];
            player.spriteRenderer.flipX = flipX;
            player.spriteRenderer.sortingOrder = sortingOrder;
        }

        private void Update()
        {
            this.age += Time.deltaTime;
            int frame = Mathf.FloorToInt(this.age * this.fps);
            if (frame >= this.frames.Length)
            {
                Destroy(this.gameObject);
                return;
            }
            this.spriteRenderer.sprite = this.frames[frame];
        }
    }
}
