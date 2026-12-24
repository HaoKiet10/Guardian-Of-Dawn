using UnityEngine;

namespace GuardianOfDawn.UI
{
    // On "Chiến dịch mới": with no campaign saved, "Tiếp tục" is hidden, so this becomes the menu's main action and
    // takes the look and height of the primary button (the red sun banner). With a save it stays a wooden sign.
    public class MenuPrimaryIfNoSave : MonoBehaviour
    {
        [SerializeField] private MenuButtonStyle style;
        [SerializeField] private UnityEngine.UI.LayoutElement element;
        // The amber marker plain rows carry; the solid button doesn't need it.
        [SerializeField] private GameObject marker;
        [SerializeField, Min(0f)] private float primaryHeight = 76f;
        [SerializeField] private Color fillNormal = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        [SerializeField] private Color fillHover = new Color32(0xff, 0xc4, 0x6b, 0xff);
        [SerializeField] private Color label = new Color32(0x0b, 0x0a, 0x12, 0xff);
        // Optional: the primary button's art, and where its label starts (clear of the emblem on the art).
        [SerializeField] private Sprite primarySprite;
        [SerializeField, Min(0f)] private float primaryLabelInset = 0f;

        // Start, not Awake: MenuButtonStyle records where its label rests in its own Awake.
        private void Start()
        {
            if (MainMenu.HasSave) return;
            if (this.style != null)
            {
                this.style.SetLook(this.fillNormal, this.fillHover, this.label, this.label);
                if (this.primarySprite != null)
                {
                    this.style.SetSprite(this.primarySprite);
                    this.style.SetLabelInset(this.primaryLabelInset);
                }
            }
            if (this.marker != null) this.marker.SetActive(false);
            if (this.element != null)
            {
                this.element.preferredHeight = this.primaryHeight;
                this.element.minHeight = this.primaryHeight;
            }
        }
    }
}
