using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // One button on the build bar: the structure's picture, name and price. HudBuildBar copies a template
    // of it for each structure the level allows.
    public class BuildButton : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text label;
        [SerializeField] private Image icon;
        [SerializeField] private Image head;
        [SerializeField] private HoverHint hover;

        private string text = "";
        private string shortText = "";

        public Button Button => this.button;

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
