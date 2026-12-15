using UnityEngine;
using UnityEngine.EventSystems;

namespace GuardianOfDawn.UI
{
    // Tells the build bar which build button the pointer is on, so it can explain that structure.
    public class HoverHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private HudBuildBar bar;
        private int index = -1;

        public void Bind(HudBuildBar buildBar, int buttonIndex)
        {
            this.bar = buildBar;
            this.index = buttonIndex;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (this.bar != null) this.bar.ShowHint(this.index);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (this.bar != null) this.bar.HideHint(this.index);
        }

        private void OnDisable()
        {
            if (this.bar != null) this.bar.HideHint(this.index);
        }
    }
}
