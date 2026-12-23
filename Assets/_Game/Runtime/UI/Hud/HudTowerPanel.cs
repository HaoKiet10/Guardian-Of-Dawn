using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // Bottom centre when a built foundation is selected: the structure's name, tier and stats, and the
    // upgrade (or rebuild, on rubble) and sell buttons.
    public class HudTowerPanel : HudPart
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text statsLabel;
        [SerializeField] private Button upgradeButton;
        [SerializeField] private TMP_Text upgradeLabel;
        [SerializeField] private CanvasGroup upgradeGroup;
        [SerializeField] private Button sellButton;
        [SerializeField] private TMP_Text sellLabel;
        [SerializeField] private CanvasGroup sellGroup;

        // The upgrade button, for the tutorial to point at (TutorialDirector).
        public RectTransform UpgradeRect => this.upgradeButton != null ? this.upgradeButton.transform as RectTransform : null;
        public RectTransform NameRect => this.nameLabel != null ? this.nameLabel.rectTransform : null;
        public RectTransform StatsRect => this.statsLabel != null ? this.statsLabel.rectTransform : null;

        private void Awake()
        {
            // On rubble the same button rebuilds it (GDD 4.4).
            this.upgradeButton.onClick.AddListener(UpgradeOrRebuild);
            this.sellButton.onClick.AddListener(Sell);
            this.panel.SetActive(false);
            // One line: stats plus, when the next level isn't opened yet, where to open it. Shrinks to fit.
            this.statsLabel.enableAutoSizing = true;
            this.statsLabel.fontSizeMax = this.statsLabel.fontSize;
            this.statsLabel.fontSizeMin = Mathf.Min(this.statsLabel.fontSize, 14f);
            this.statsLabel.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private void Update()
        {
            LevelRun run = this.Run;
            BuildPlot plot = this.Selector.Selected;
            bool onTower = plot != null && !plot.IsEmpty;
            SetActive(this.panel, onTower && !run.IsOver);
            if (!onTower) return;

            bool night = this.Night;
            Structure structure = plot.Occupant;
            SetText(this.nameLabel, plot.Label.ToUpperInvariant() + "  ·  CẤP " + structure.Tier + " / " + structure.Definition.MaxTier);
            if (structure.State == StructureState.Rubble)
            {
                int rebuild = run.RebuildCost(plot);
                SetText(this.statsLabel, "<color=#ff8a6a>Đổ nát vì ánh sáng</color> · xây lại về cấp 0");
                SetText(this.upgradeLabel, "XÂY LẠI  ·  " + rebuild);
                SetUsable(this.upgradeButton, this.upgradeGroup, night && run.CanAfford(rebuild));
                SetText(this.sellLabel, "DỌN ĐỔ NÁT");
            }
            else
            {
                SetText(this.statsLabel, structure.State == StructureState.Overheated
                    ? "<color=#ffb060>Quá nhiệt · bắn lại sau " + Mathf.CeilToInt(structure.OverheatLeft) + " giây, giữ nguyên cấp</color>"
                    : StructureText.Describe(structure));
                bool canUpgrade = structure.CanUpgrade;
                // The next level not opened yet with linh kiện (TowerWorkshop): the button says so and stays off.
                bool open = run.IsUpgradeOpen(structure);
                if (canUpgrade && !open)
                {
                    SetText(this.upgradeLabel, "CẤP " + (structure.Tier + 2) + " CHƯA MỞ");
                    SetText(this.statsLabel, this.statsLabel.text + "   ·   <color=#f2a33a>Mở cấp " + (structure.Tier + 2)
                        + " bằng linh kiện ở Bộ sưu tập</color>");
                }
                else SetText(this.upgradeLabel, canUpgrade ? "NÂNG CẤP  ·  " + structure.NextUpgradeCost : "CẤP TỐI ĐA");
                SetUsable(this.upgradeButton, this.upgradeGroup, night && canUpgrade && open && run.CanAfford(structure.NextUpgradeCost));
                SetText(this.sellLabel, "DỠ BỎ  ·  +" + run.SellValue(plot));
            }
            SetUsable(this.sellButton, this.sellGroup, night);
        }

        private void UpgradeOrRebuild()
        {
            BuildPlot plot = this.Selector.Selected;
            if (plot == null || plot.Occupant == null) return;
            if (plot.Occupant.State == StructureState.Rubble) this.Run.Rebuild(plot);
            else this.Run.Upgrade(plot);
        }

        private void Sell()
        {
            if (this.Run.Sell(this.Selector.Selected)) this.Selector.Select(null);
        }
    }

    // A structure's stats in one line, for the tower panel and the build hint.
    public static class StructureText
    {
        public static string Describe(Structure structure)
        {
            WallFortify fortify = structure.GetComponent<WallFortify>();
            if (fortify != null)
            {
                return "Ban ngày: hồi " + fortify.HealPerSecond.ToString("0.#") + " máu tường mỗi giây, tường nhận ít hơn "
                    + Mathf.RoundToInt(fortify.DamageReduction * 100f) + "% sát thương · Không cần đứng gần tường";
            }
            if (structure.Damage <= 0f)
            {
                return "Tầm " + structure.Range.ToString("0.#") + "   ·   Nhịp " + structure.TBA.ToString("0.##") + " giây   ·   Không gây sát thương";
            }
            return "Tầm " + structure.Range.ToString("0.#") + "   ·   Sát thương " + structure.Damage.ToString("0.#")
                + "   ·   Nhịp " + structure.TBA.ToString("0.##") + " giây";
        }
    }
}
