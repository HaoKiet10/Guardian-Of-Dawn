using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GuardianOfDawn.UI
{
    // Hover look for a menu button (art bible section 7): the dark panel fills with amber and the
    // label slides a few pixels, ease-out with no bounce. Set the Button's own transition to None.
    public class MenuButtonStyle : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private UnityEngine.UI.Image fill;
        [SerializeField] private TMP_Text label;
        [SerializeField] private Color fillNormal = new Color32(0x1a, 0x15, 0x28, 0xe6);
        [SerializeField] private Color fillHover = new Color32(0xff, 0x9f, 0x1c, 0xff);
        [SerializeField] private Color labelNormal = new Color32(0xec, 0xe8, 0xf4, 0xff);
        [SerializeField] private Color labelHover = new Color32(0x1a, 0x15, 0x28, 0xff);
        [SerializeField, Min(0f)] private float slidePixels = 10f;
        [SerializeField, Min(0.01f)] private float seconds = 0.1f;
        // Optional soft light behind the button that fades in on hover (the main menu's wooden signs).
        [SerializeField] private UnityEngine.UI.Graphic glow;
        [SerializeField, Range(0f, 1f)] private float glowAlpha = 0.5f;

        private UnityEngine.UI.Button button;
        private float target;
        private float current;
        private Vector2 labelRest;

        private void Awake()
        {
            this.button = GetComponent<UnityEngine.UI.Button>();
            this.labelRest = this.label.rectTransform.anchoredPosition;
            this.Apply(0f);
        }

        private void OnDisable()
        {
            this.target = 0f;
            this.current = 0f;
            this.Apply(0f);
        }

        // Swaps the button's look at runtime (MenuPrimaryIfNoSave turns a plain row into the main action).
        public void SetLook(Color fillNormal, Color fillHover, Color labelNormal, Color labelHover)
        {
            this.fillNormal = fillNormal;
            this.fillHover = fillHover;
            this.labelNormal = labelNormal;
            this.labelHover = labelHover;
            float eased = 1f - (1f - this.current) * (1f - this.current);
            this.Apply(eased);
        }

        // Swaps the button's art at runtime (MenuPrimaryIfNoSave turns a wooden sign into the red banner).
        public void SetSprite(Sprite sprite)
        {
            if (this.fill is UnityEngine.UI.Image image) image.sprite = sprite;
        }

        // Moves the label's left edge, e.g. to clear an emblem painted on the art.
        public void SetLabelInset(float left)
        {
            RectTransform rt = this.label.rectTransform;
            rt.offsetMin = new Vector2(left, rt.offsetMin.y);
            this.labelRest = rt.anchoredPosition;
            float eased = 1f - (1f - this.current) * (1f - this.current);
            this.Apply(eased);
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
            // A button that can't be pressed doesn't light up.
            if (this.button != null && !this.button.interactable) this.target = 0f;
            if (Mathf.Approximately(this.current, this.target))
            {
                return;
            }
            this.current = Mathf.MoveTowards(this.current, this.target, Time.unscaledDeltaTime / this.seconds);
            float eased = 1f - (1f - this.current) * (1f - this.current);
            this.Apply(eased);
        }

        private void Apply(float t)
        {
            this.fill.color = Color.Lerp(this.fillNormal, this.fillHover, t);
            this.label.color = Color.Lerp(this.labelNormal, this.labelHover, t);
            this.label.rectTransform.anchoredPosition = this.labelRest + new Vector2(this.slidePixels * t, 0f);
            if (this.glow != null)
            {
                Color c = this.glow.color;
                c.a = this.glowAlpha * t;
                this.glow.color = c;
            }
        }
    }
}
