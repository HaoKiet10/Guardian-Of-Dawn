using UnityEngine;
using UnityEngine.EventSystems;

namespace GuardianOfDawn.UI
{
    // One pinned map card on the campaign map. On hover it lifts a little and its frame turns
    // from dim amber to full amber; a card that can't be opened stays still. Unscaled time, ease-out.
    public class CampaignNode : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private RectTransform card;
        [SerializeField] private UnityEngine.UI.Graphic frame;
        [SerializeField] private Color frameNormal = new Color32(0xf2, 0xa3, 0x3a, 0x80);
        [SerializeField] private Color frameHover = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        [SerializeField, Min(1f)] private float hoverScale = 1.07f;
        [SerializeField, Min(0.01f)] private float seconds = 0.12f;

        private UnityEngine.UI.Button button;
        private float target;
        private float current;

        private void Awake()
        {
            this.button = GetComponent<UnityEngine.UI.Button>();
            this.Apply(0f);
        }

        private void OnDisable()
        {
            this.target = 0f;
            this.current = 0f;
            this.Apply(0f);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (this.button != null && !this.button.interactable) return;
            this.target = 1f;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            this.target = 0f;
        }

        private void Update()
        {
            if (this.button != null && !this.button.interactable) this.target = 0f;
            if (Mathf.Approximately(this.current, this.target)) return;
            this.current = Mathf.MoveTowards(this.current, this.target, Time.unscaledDeltaTime / this.seconds);
            this.Apply(1f - (1f - this.current) * (1f - this.current));
        }

        private void Apply(float t)
        {
            if (this.card != null) this.card.localScale = Vector3.one * Mathf.Lerp(1f, this.hoverScale, t);
            if (this.frame != null) this.frame.color = Color.Lerp(this.frameNormal, this.frameHover, t);
        }
    }
}
