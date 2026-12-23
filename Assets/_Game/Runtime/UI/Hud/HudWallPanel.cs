using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // Bottom left: repair the wall and upgrade it, at night. By day the buttons stay in sight, dimmed.
    public class HudWallPanel : HudPart
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private Button repairButton;
        [SerializeField] private TMP_Text repairLabel;
        [SerializeField] private CanvasGroup repairGroup;
        [SerializeField] private Button upgradeButton;
        [SerializeField] private TMP_Text upgradeLabel;
        [SerializeField] private CanvasGroup upgradeGroup;

        // The repair and upgrade panel, for the tutorial to point at (TutorialDirector).
        public RectTransform PanelRect => this.panel != null ? this.panel.transform as RectTransform : null;

        private void Awake()
        {
            this.repairButton.onClick.AddListener(() => this.Run.RepairWall());
            this.upgradeButton.onClick.AddListener(() => this.Run.UpgradeWall());
        }

        private void Update()
        {
            bool night = this.Night;
            SetActive(this.panel, true);

            LevelRun run = this.Run;
            int repair = run.RepairCost;
            SetText(this.repairLabel, repair > 0 ? "SỬA TƯỜNG  ·  " + repair : "TƯỜNG NGUYÊN VẸN");
            SetUsable(this.repairButton, this.repairGroup, night && repair > 0 && run.CanAfford(repair));

            bool canUpgrade = run.CanUpgradeWall;
            SetText(this.upgradeLabel, canUpgrade ? "NÂNG TƯỜNG  ·  " + run.WallUpgradeCost : "TƯỜNG CẤP TỐI ĐA");
            SetUsable(this.upgradeButton, this.upgradeGroup, night && canUpgrade && run.CanAfford(run.WallUpgradeCost));
        }
    }
}
