using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The pause menu: resume, restart the map, or go back to the main menu.
    public class HudPauseMenu : HudPart
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button menuButton;

        private void Awake()
        {
            this.resumeButton.onClick.AddListener(() => this.Hud.SetPaused(false));
            this.restartButton.onClick.AddListener(() => this.Hud.Restart());
            this.menuButton.onClick.AddListener(() => this.Hud.ToMenu());
            this.panel.SetActive(false);
        }

        public void Show(bool on) => SetActive(this.panel, on);
    }
}
