using UnityEngine;
using UnityEngine.EventSystems;

namespace GuardianOfDawn.UI
{
    // Tells the HUD which build button the pointer is on, so it can explain that structure.
    public class HoverHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private LevelHud hud;
        [SerializeField] private int index;

        public void OnPointerEnter(PointerEventData eventData)
        {
            this.hud.ShowBuildHint(this.index);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            this.hud.HideBuildHint(this.index);
        }

        private void OnDisable()
        {
            if (this.hud != null) this.hud.HideBuildHint(this.index);
        }
    }
}
