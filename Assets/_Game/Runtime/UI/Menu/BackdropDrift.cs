using UnityEngine;

namespace GuardianOfDawn.UI
{
    // Slowly drifts the menu backdrop back and forth so the title screen is never a frozen frame.
    // The backdrop must be scaled up enough that the drift never shows its edge.
    public class BackdropDrift : MonoBehaviour
    {
        [SerializeField] private Vector2 range = new Vector2(70f, 24f);
        [SerializeField, Min(1f)] private float secondsPerLoop = 80f;

        private RectTransform rect;
        private Vector2 rest;

        private void Awake()
        {
            this.rect = (RectTransform)this.transform;
            this.rest = this.rect.anchoredPosition;
        }

        private void Update()
        {
            float phase = Time.unscaledTime / this.secondsPerLoop * Mathf.PI * 2f;
            this.rect.anchoredPosition = this.rest + new Vector2(Mathf.Sin(phase) * this.range.x, Mathf.Sin(phase * 2f) * this.range.y);
        }
    }
}
