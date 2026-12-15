using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // One research node in the research panel: its button (name and price, or "done") and what it does.
    public class ResearchRow : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private TMP_Text label;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text effect;

        private ResearchNode node;

        public void Show(ResearchNode researchNode, UnityEngine.Events.UnityAction onClick)
        {
            this.node = researchNode;
            this.effect.text = researchNode.Effect;
            this.button.onClick.AddListener(onClick);
        }

        public void Refresh(bool done, bool affordable)
        {
            string name = this.node.DisplayName.ToUpperInvariant();
            string text = done ? name + "  ·  XONG" : name + "  ·  " + this.node.SampleCost + " M" + this.node.SampleTier;
            if (this.label.text != text) this.label.text = text;
            this.button.interactable = affordable;
            this.group.alpha = affordable ? 1f : 0.4f;
        }
    }
}
