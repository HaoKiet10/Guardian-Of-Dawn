using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The win or lose screen at the end of a map, with restart and main menu buttons. After a win with another
    // campaign map ahead, the restart button becomes "BẢN ĐỒ TIẾP THEO" (relabelled here, so the prefab is unchanged);
    // a cleared map can still be replayed from the campaign map.
    public class HudEndScreen : HudPart
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text body;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button menuButton;

        private TMP_Text restartLabel;
        private string restartText;
        private bool offerNextMap;

        private void Awake()
        {
            this.restartLabel = this.restartButton.GetComponentInChildren<TMP_Text>(true);
            this.restartText = this.restartLabel != null ? this.restartLabel.text : "";
            this.restartButton.onClick.AddListener(() =>
            {
                if (this.offerNextMap) this.Hud.NextMap();
                else this.Hud.Restart();
            });
            this.menuButton.onClick.AddListener(() => this.Hud.ToMenu());
            this.panel.SetActive(false);
        }

        public void Show(string titleText, string bodyText) => Show(titleText, bodyText, false);

        public void Show(string titleText, string bodyText, bool offerNextMap)
        {
            this.offerNextMap = offerNextMap;
            if (this.restartLabel != null) this.restartLabel.text = offerNextMap ? "BẢN ĐỒ TIẾP THEO" : this.restartText;
            this.title.text = titleText;
            this.body.text = bodyText;
            this.panel.SetActive(true);
        }
    }
}
