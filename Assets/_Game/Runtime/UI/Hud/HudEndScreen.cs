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
        // Set by ShowWithAction (the tutorial's "VÀO TRẬN THẬT"): what the first button does instead.
        private System.Action primaryAction;

        private void Awake()
        {
            this.restartLabel = this.restartButton.GetComponentInChildren<TMP_Text>(true);
            this.restartText = this.restartLabel != null ? this.restartLabel.text : "";
            this.restartButton.onClick.AddListener(() =>
            {
                if (this.primaryAction != null) this.primaryAction();
                else if (this.offerNextMap) this.Hud.NextMap();
                else this.Hud.Restart();
            });
            this.menuButton.onClick.AddListener(() => this.Hud.ToMenu());
            this.panel.SetActive(false);
            FitBody();
        }

        // A win can carry several lines (reward, the next map's new towers, the save note): the body reaches down
        // to just above the buttons and shrinks its type to fit rather than running over them.
        private void FitBody()
        {
            float size = this.body.fontSize;
            this.body.enableAutoSizing = true;
            this.body.fontSizeMax = size;
            this.body.fontSizeMin = Mathf.Min(size, 18f);
            this.body.overflowMode = TextOverflowModes.Truncate;
            RectTransform box = this.body.rectTransform;
            RectTransform button = (RectTransform)this.restartButton.transform;
            RectTransform parent = box.parent as RectTransform;
            if (parent == null || button.parent != parent) return;
            // Both live in the panel's box: stretch the body's bottom edge to a little above the buttons' top.
            Vector3[] b = new Vector3[4];
            Vector3[] r = new Vector3[4];
            box.GetWorldCorners(b);
            button.GetWorldCorners(r);
            float scale = parent.lossyScale.y > 1e-5f ? parent.lossyScale.y : 1f;
            float room = (b[0].y - r[1].y) / scale - 12f;
            if (room > 0f) box.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, box.rect.height + room);
        }

        public void Show(string titleText, string bodyText) => Show(titleText, bodyText, false);

        // The end screen with its first button relabelled and doing `action` (the menu button stays).
        public void ShowWithAction(string titleText, string bodyText, string actionLabel, System.Action action)
        {
            Show(titleText, bodyText, false);
            this.primaryAction = action;
            if (this.restartLabel != null) this.restartLabel.text = actionLabel;
        }

        public void Show(string titleText, string bodyText, bool offerNextMap)
        {
            this.offerNextMap = offerNextMap;
            this.primaryAction = null;
            if (this.restartLabel != null) this.restartLabel.text = offerNextMap ? "BẢN ĐỒ TIẾP THEO" : this.restartText;
            this.title.text = titleText;
            this.body.text = bodyText;
            this.panel.SetActive(true);
        }
    }
}
