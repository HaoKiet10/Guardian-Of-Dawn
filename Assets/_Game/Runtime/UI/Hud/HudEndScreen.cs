using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The win or lose screen at the end of a map, with restart and main menu buttons.
    public class HudEndScreen : HudPart
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text body;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button menuButton;

        private void Awake()
        {
            this.restartButton.onClick.AddListener(() => this.Hud.Restart());
            this.menuButton.onClick.AddListener(() => this.Hud.ToMenu());
            this.panel.SetActive(false);
        }

        public void Show(string titleText, string bodyText)
        {
            this.title.text = titleText;
            this.body.text = bodyText;
            this.panel.SetActive(true);
        }
    }
}
