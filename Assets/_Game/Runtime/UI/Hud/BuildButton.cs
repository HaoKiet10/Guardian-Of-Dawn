using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // One button on the build bar: the structure's picture, name and price. HudBuildBar copies a template
    // of it for each structure the level allows. The slot under the pointer (or selected with keys or a
    // pad) lights up: its outline glows brighter and it grows a little, so the player always sees which
    // structure the hint above the bar is about, even one that is locked or too expensive.
    public class BuildButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text label;
        [SerializeField] private Image icon;
        [SerializeField] private Image head;
        [SerializeField] private HoverHint hover;

        [Header("Highlight")]
        [SerializeField] private Color glowColor = new Color32(0xff, 0xe2, 0x9e, 0xff);
        [SerializeField, Min(1f)] private float hoverScale = 1.07f;
        [SerializeField, Min(0f)] private float glowPixels = 3f;
        [SerializeField, Min(0.01f)] private float seconds = 0.08f;

        private string text = "";
        private string shortText = "";

        private Image outline;
        private Outline glow;
        private Color outlineNormal;
        private bool hovered;
        private bool selected;
        private bool pressed;
        private bool shownPressed;
        private float lit;

        public Button Button => this.button;

        private void Awake()
        {
            // The amber frame line every menu-style button has (UiKit.MenuButton).
            Transform line = this.transform.Find("Outline");
            this.outline = line != null ? line.GetComponent<Image>() : null;
            if (this.outline == null) return;
            this.outlineNormal = this.outline.color;
            this.glow = this.outline.GetComponent<Outline>();
            if (this.glow == null) this.glow = this.outline.gameObject.AddComponent<Outline>();
            this.glow.effectDistance = new Vector2(this.glowPixels, -this.glowPixels);
            this.glow.useGraphicAlpha = false;
            ApplyHighlight(0f);
        }

        private void OnDisable()
        {
            this.hovered = false;
            this.selected = false;
            this.pressed = false;
            this.shownPressed = false;
            this.lit = 0f;
            ApplyHighlight(0f);
        }

        public void OnPointerEnter(PointerEventData eventData) => this.hovered = true;
        public void OnPointerExit(PointerEventData eventData) => this.hovered = false;
        public void OnSelect(BaseEventData eventData) => this.selected = true;
        public void OnDeselect(BaseEventData eventData) => this.selected = false;
        public void OnPointerDown(PointerEventData eventData) => this.pressed = true;
        public void OnPointerUp(PointerEventData eventData) => this.pressed = false;

        private void Update()
        {
            float target = this.hovered || this.selected ? 1f : 0f;
            if (Mathf.Approximately(this.lit, target) && this.pressed == this.shownPressed) return;
            this.lit = Mathf.MoveTowards(this.lit, target, Time.unscaledDeltaTime / this.seconds);
            this.shownPressed = this.pressed;
            ApplyHighlight(1f - (1f - this.lit) * (1f - this.lit));
        }

        private void ApplyHighlight(float amount)
        {
            float scale = Mathf.Lerp(1f, this.hoverScale, amount) * (this.pressed ? 0.96f : 1f);
            this.transform.localScale = new Vector3(scale, scale, 1f);
            if (this.outline == null) return;
            this.outline.color = Color.Lerp(this.outlineNormal, this.glowColor, amount);
            Color halo = this.glowColor;
            halo.a = 0.55f * amount;
            this.glow.effectColor = halo;
        }

        public void Show(LevelDefinition.BuildOption option, int index, HudBuildBar bar)
        {
            StructureDefinition definition = option.prefab.Definition;
            this.gameObject.name = "Build " + option.prefab.name;
            this.text = option.label.ToUpperInvariant() + "\n<size=135%>" + definition.BuildCost + "</size>";
            // Too expensive: the price turns red.
            this.shortText = this.text.Replace("<size=135%>", "<size=135%><color=#ff6a4a>");
            this.label.text = this.text;

            this.icon.sprite = definition.Icon;
            this.icon.enabled = definition.Icon != null;
            this.head.sprite = definition.IconHead;
            this.head.gameObject.SetActive(definition.IconHead != null);
            RectTransform iconRect = this.icon.rectTransform;
            ((RectTransform)this.head.transform).anchoredPosition = new Vector2(0f, (definition.IconHeadHeight - 0.5f) * iconRect.rect.height);

            this.hover.Bind(bar, index);
            this.button.onClick.AddListener(() => bar.Build(index));
        }

        // Not researched yet: faded further (its hint says which node unlocks it). Too expensive: still
        // clearly visible so the player can tell what it is, price in red.
        public void Refresh(bool unlocked, bool affordable)
        {
            this.button.interactable = affordable && unlocked;
            this.group.alpha = !unlocked ? 0.35f : affordable ? 1f : 0.7f;
            string shown = affordable ? this.text : this.shortText;
            if (this.label.text != shown) this.label.text = shown;
        }
    }
}
