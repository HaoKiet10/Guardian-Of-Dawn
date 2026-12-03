using UnityEngine;

namespace GuardianOfDawn
{
    // Animates the ring under the selected foundation: it pops in when a foundation is picked, three light arcs
    // turn around it, a thin ripple grows out and fades, and the soft light inside breathes. The ring's
    // transform is squashed into an ellipse (size) that fits the painted clearing; the children are circles.
    // Runs on unscaled time so the ring keeps moving while the game is paused.
    public class SelectionRingFx : MonoBehaviour
    {
        [SerializeField] private Vector2 size = new Vector2(2.45f, 1.5f);
        [SerializeField] private Transform arcs;
        [SerializeField] private SpriteRenderer fill;
        [SerializeField] private SpriteRenderer ripple;
        [SerializeField] private float arcDegreesPerSecond = 45f;
        [SerializeField, Min(0.1f)] private float rippleSeconds = 1.4f;
        [SerializeField, Min(0.01f)] private float popSeconds = 0.22f;

        private float shownAt;

        private void OnEnable()
        {
            Restart();
        }

        // Plays the pop-in again, for a new foundation picked while the ring is already showing.
        public void Restart()
        {
            this.shownAt = Time.unscaledTime;
            Update();
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            float age = now - this.shownAt;

            // Ease out with a small overshoot, from 80% to full size.
            float p = Mathf.Clamp01(age / this.popSeconds) - 1f;
            float pop = 1f + 2.2f * p * p * p + 1.2f * p * p;
            float scale = Mathf.LerpUnclamped(0.8f, 1f, pop);
            this.transform.localScale = new Vector3(this.size.x * scale, this.size.y * scale, 1f);

            if (this.arcs != null) this.arcs.localRotation = Quaternion.Euler(0f, 0f, -now * this.arcDegreesPerSecond);

            if (this.fill != null)
            {
                Color color = this.fill.color;
                color.a = 0.75f + 0.25f * Mathf.Sin(now * 3f);
                this.fill.color = color;
            }

            if (this.ripple != null)
            {
                float phase = Mathf.Repeat(age, this.rippleSeconds) / this.rippleSeconds;
                this.ripple.transform.localScale = Vector3.one * (1f + 0.22f * phase);
                Color color = this.ripple.color;
                color.a = 0.8f * (1f - phase) * (1f - phase);
                this.ripple.color = color;
            }
        }
    }
}
