using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // Hover look for the tutorial panel's buttons, the same idea as MenuButtonStyle (the fill lights up,
    // ease-out, no bounce). A separate class because MenuButtonStyle reads its links in Awake, which runs
    // before code that builds the button at runtime could fill them in.
    public class TutorialButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const float Seconds = 0.1f;

        private Image fill;
        private TMP_Text label;
        private Color fillNormal;
        private Color fillHover;
        private Color labelNormal;
        private Color labelHover;
        private float current;
        private float target;

        public Button Button { get; private set; }

        public void Setup(Image fillImage, TMP_Text text, Color fillNormalColor, Color fillHoverColor, Color labelNormalColor, Color labelHoverColor)
        {
            this.fill = fillImage;
            this.label = text;
            this.fillNormal = fillNormalColor;
            this.fillHover = fillHoverColor;
            this.labelNormal = labelNormalColor;
            this.labelHover = labelHoverColor;
            this.Button = GetComponent<Button>();
            Apply(0f);
        }

        public void OnPointerEnter(PointerEventData eventData) => this.target = 1f;

        public void OnPointerExit(PointerEventData eventData) => this.target = 0f;

        private void OnDisable()
        {
            this.target = 0f;
            this.current = 0f;
            Apply(0f);
        }

        private void Update()
        {
            if (Mathf.Approximately(this.current, this.target)) return;
            // Unscaled: the panel can be hovered while the game runs at x2 or right after a pause.
            this.current = Mathf.MoveTowards(this.current, this.target, Time.unscaledDeltaTime / Seconds);
            Apply(1f - (1f - this.current) * (1f - this.current));
        }

        private void Apply(float t)
        {
            if (this.fill != null) this.fill.color = Color.Lerp(this.fillNormal, this.fillHover, t);
            if (this.label != null) this.label.color = Color.Lerp(this.labelNormal, this.labelHover, t);
        }
    }
}
