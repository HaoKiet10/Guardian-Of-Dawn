using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GuardianOfDawn.UI
{
    // The in-level HUD (GDD 9.1, 9.2): resources, day counter and wall health on top; the build bar,
    // the selected structure and the wall actions at the bottom during the night; the dawn button;
    // the pause menu; and the win and lose screens. It only reads LevelRun and calls its actions.
    public class LevelHud : MonoBehaviour
    {
        [SerializeField] private LevelRun run;
        [SerializeField] private PlotSelector selector;
        [SerializeField] private string menuScene = "MainMenu";

        [Header("Top bar")]
        [SerializeField] private TMP_Text resourcesLabel;
        [SerializeField] private TMP_Text dayLabel;
        [SerializeField] private TMP_Text phaseLabel;
        [SerializeField] private RectTransform wallFill;
        [SerializeField] private UnityEngine.UI.Image wallFillImage;
        [SerializeField] private TMP_Text wallLabel;
        [SerializeField] private UnityEngine.UI.Button speedButton;
        [SerializeField] private TMP_Text speedLabel;
        [SerializeField] private UnityEngine.UI.Button pauseButton;

        [Header("Night: build and wall")]
        [SerializeField] private GameObject hintPanel;
        [SerializeField] private TMP_Text hintLabel;
        [SerializeField] private GameObject buildPanel;
        [SerializeField] private UnityEngine.UI.Button[] buildButtons = new UnityEngine.UI.Button[0];
        [SerializeField] private CanvasGroup[] buildGroups = new CanvasGroup[0];
        [SerializeField] private GameObject buildHint;
        [SerializeField] private TMP_Text buildHintTitle;
        [SerializeField] private TMP_Text buildHintBody;
        [SerializeField] private GameObject towerPanel;
        [SerializeField] private TMP_Text towerNameLabel;
        [SerializeField] private TMP_Text towerStatsLabel;
        [SerializeField] private UnityEngine.UI.Button upgradeButton;
        [SerializeField] private TMP_Text upgradeLabel;
        [SerializeField] private CanvasGroup upgradeGroup;
        [SerializeField] private UnityEngine.UI.Button sellButton;
        [SerializeField] private TMP_Text sellLabel;
        [SerializeField] private CanvasGroup sellGroup;
        [SerializeField] private GameObject wallPanel;
        [SerializeField] private UnityEngine.UI.Button repairButton;
        [SerializeField] private TMP_Text repairLabel;
        [SerializeField] private CanvasGroup repairGroup;
        [SerializeField] private UnityEngine.UI.Button wallUpgradeButton;
        [SerializeField] private TMP_Text wallUpgradeLabel;
        [SerializeField] private CanvasGroup wallUpgradeGroup;
        [SerializeField] private UnityEngine.UI.Button dawnButton;
        [SerializeField] private TMP_Text forecastLabel;

        [Header("Banner")]
        [SerializeField] private CanvasGroup banner;
        [SerializeField] private TMP_Text bannerTitle;
        [SerializeField] private TMP_Text bannerSubtitle;
        [SerializeField, Min(0.1f)] private float bannerSeconds = 2.2f;

        [Header("Pause and end screens")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private UnityEngine.UI.Button resumeButton;
        [SerializeField] private UnityEngine.UI.Button pauseRestartButton;
        [SerializeField] private UnityEngine.UI.Button pauseMenuButton;
        [SerializeField] private GameObject endPanel;
        [SerializeField] private TMP_Text endTitle;
        [SerializeField] private TMP_Text endBody;
        [SerializeField] private UnityEngine.UI.Button endRestartButton;
        [SerializeField] private UnityEngine.UI.Button endMenuButton;
        [SerializeField] private CanvasGroup fade;
        [SerializeField, Min(0f)] private float fadeSeconds = 0.3f;

        [Header("Build bar pages (optional): one page of structures between ‹ and › arrows")]
        [SerializeField] private UnityEngine.UI.Button buildPrevButton;
        [SerializeField] private CanvasGroup buildPrevGroup;
        [SerializeField] private UnityEngine.UI.Button buildNextButton;
        [SerializeField] private CanvasGroup buildNextGroup;
        [SerializeField, Min(1)] private int buildPerPage = 6;

        [Header("Map extras (optional): samples, research, boss health")]
        [SerializeField] private TMP_Text samplesLabel;
        [SerializeField] private UnityEngine.UI.Button researchButton;
        [SerializeField] private TMP_Text researchLabel;
        [SerializeField] private CanvasGroup researchGroup;
        [SerializeField] private GameObject researchPanel;
        [SerializeField] private UnityEngine.UI.Button researchCloseButton;
        [SerializeField] private UnityEngine.UI.Button[] researchNodeButtons = new UnityEngine.UI.Button[0];
        [SerializeField] private TMP_Text[] researchNodeLabels = new TMP_Text[0];
        [SerializeField] private CanvasGroup[] researchNodeGroups = new CanvasGroup[0];
        [SerializeField] private TMP_Text[] researchNodeBodies = new TMP_Text[0];
        [SerializeField] private GameObject bossBar;
        [SerializeField] private RectTransform bossFill;
        [SerializeField] private TMP_Text bossLabel;

        [Header("Colors")]
        [SerializeField] private Color wallHealthy = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        [SerializeField] private Color wallDanger = new Color32(0xff, 0x4a, 0x2e, 0xff);

        private bool leaving;
        private bool warnedUndefended;
        private int buildPage;
        private TMP_Text[] buildLabels = new TMP_Text[0];
        private string[] buildTexts = new string[0];
        private int hintIndex = -1;
        private Coroutine bannerRoutine;
        private int shownResources = -1;
        private int shownWallHp = -1;
        private int shownWallMax = -1;
        private int shownDay = -1;

        private void Awake()
        {
            this.buildLabels = new TMP_Text[this.buildButtons.Length];
            this.buildTexts = new string[this.buildButtons.Length];
            for (int i = 0; i < this.buildButtons.Length; i++)
            {
                int index = i;
                this.buildButtons[i].onClick.AddListener(() => Build(index));
                this.buildLabels[i] = this.buildButtons[i].GetComponentInChildren<TMP_Text>(true);
                this.buildTexts[i] = this.buildLabels[i] != null ? this.buildLabels[i].text : "";
            }
            if (this.buildPrevButton != null) this.buildPrevButton.onClick.AddListener(() => TurnBuildPage(-1));
            if (this.buildNextButton != null) this.buildNextButton.onClick.AddListener(() => TurnBuildPage(1));
            // On rubble the same button rebuilds it (GDD 4.4).
            this.upgradeButton.onClick.AddListener(UpgradeOrRebuild);
            if (this.researchButton != null) this.researchButton.onClick.AddListener(() => SetActive(this.researchPanel, !this.researchPanel.activeSelf));
            if (this.researchCloseButton != null) this.researchCloseButton.onClick.AddListener(() => SetActive(this.researchPanel, false));
            for (int i = 0; i < this.researchNodeButtons.Length; i++)
            {
                int index = i;
                this.researchNodeButtons[i].onClick.AddListener(() => Research(index));
            }
            if (this.researchPanel != null) this.researchPanel.SetActive(false);
            if (this.bossBar != null) this.bossBar.SetActive(false);
            this.sellButton.onClick.AddListener(Sell);
            this.repairButton.onClick.AddListener(() => this.run.RepairWall());
            this.wallUpgradeButton.onClick.AddListener(() => this.run.UpgradeWall());
            this.dawnButton.onClick.AddListener(TryBeginDay);
            this.speedButton.onClick.AddListener(ToggleSpeed);
            this.pauseButton.onClick.AddListener(() => SetPaused(true));
            this.resumeButton.onClick.AddListener(() => SetPaused(false));
            this.pauseRestartButton.onClick.AddListener(Restart);
            this.pauseMenuButton.onClick.AddListener(ToMenu);
            this.endRestartButton.onClick.AddListener(Restart);
            this.endMenuButton.onClick.AddListener(ToMenu);

            this.pausePanel.SetActive(false);
            this.endPanel.SetActive(false);
            this.banner.alpha = 0f;
        }

        private void OnEnable()
        {
            this.run.PhaseChanged += OnPhaseChanged;
            if (this.run.Storm != null) this.run.Storm.Marked += OnStormMarked;
        }

        private void OnDisable()
        {
            this.run.PhaseChanged -= OnPhaseChanged;
            if (this.run.Storm != null) this.run.Storm.Marked -= OnStormMarked;
        }

        private IEnumerator Start()
        {
            this.fade.gameObject.SetActive(true);
            this.fade.blocksRaycasts = true;
            yield return Tween(this.fade, 1f, 0f, this.fadeSeconds);
            this.fade.blocksRaycasts = false;
            ShowBanner(this.run.Definition.DisplayName.ToUpperInvariant(), "Đêm đầu tiên · Xây phòng tuyến rồi đón bình minh");
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && !this.run.IsOver && !this.leaving)
            {
                if (keyboard.escapeKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
                {
                    SetPaused(!this.run.IsPaused);
                }
                else if (keyboard.enterKey.wasPressedThisFrame && this.run.CanBuild && !this.run.IsPaused)
                {
                    TryBeginDay();
                }
            }
            // Mouse-only UI (GDD 9.3): a clicked button must not stay selected, or Enter and Space would press it again.
            EventSystem current = EventSystem.current;
            if (current != null && current.currentSelectedGameObject != null) current.SetSelectedGameObject(null);

            RefreshTopBar();
            RefreshBottom();
            RefreshExtras();
        }

        // ---------- top bar ----------

        private void RefreshTopBar()
        {
            if (this.run.Resources != this.shownResources)
            {
                this.shownResources = this.run.Resources;
                this.resourcesLabel.text = this.shownResources.ToString();
            }
            if (this.run.Day != this.shownDay)
            {
                this.shownDay = this.run.Day;
                this.dayLabel.text = "NGÀY " + this.shownDay + " / " + this.run.DayCount;
            }

            Wall wall = this.run.Wall;
            int hp = Mathf.CeilToInt(wall.Hp);
            int max = Mathf.RoundToInt(wall.MaxHp);
            if (hp != this.shownWallHp || max != this.shownWallMax)
            {
                this.shownWallHp = hp;
                this.shownWallMax = max;
                this.wallLabel.text = "TƯỜNG THÀNH  " + hp + " / " + max;
            }
            float health = Mathf.Clamp01(wall.Hp / wall.MaxHp);
            this.wallFill.anchorMax = new Vector2(health, 1f);
            // GDD 9.1: the wall bar flashes below 25%.
            bool low = health < 0.25f;
            bool flash = Mathf.FloorToInt(Time.unscaledTime * 2.5f) % 2 == 0;
            this.wallFillImage.color = !low ? this.wallHealthy : (flash ? Color.white : this.wallDanger);
        }

        private void ToggleSpeed()
        {
            this.run.SetSpeed(this.run.Speed > 1f ? 1f : 2f);
            this.speedLabel.text = this.run.Speed > 1f ? "×2" : "×1";
        }

        // ---------- bottom: build, structure, wall ----------

        private void RefreshBottom()
        {
            bool night = this.run.Phase == LevelPhase.Night;
            bool day = this.run.Phase == LevelPhase.Day;
            BuildPlot plot = this.selector.Selected;
            bool onEmpty = plot != null && plot.IsEmpty;
            bool onTower = plot != null && !plot.IsEmpty;

            SetActive(this.dawnButton.gameObject, night);
            SetActive(this.forecastLabel.gameObject, night);
            if (night)
            {
                string forecast = this.run.Definition.Days[this.run.Day - 1].forecast;
                // GDD 5.3: the night before the boss warns that it is coming.
                if (this.run.Day == this.run.DayCount) forecast += "\n<color=#ff8a6a>TRÙM xuất hiện vào ngày mai</color>";
                this.forecastLabel.text = forecast;
            }
            SetActive(this.wallPanel, night);
            SetActive(this.speedButton.gameObject, day);
            SetActive(this.buildPanel, night && onEmpty);
            SetActive(this.buildHint, night && onEmpty && this.hintIndex >= 0);
            SetActive(this.towerPanel, onTower && !this.run.IsOver);
            bool dayOnEmpty = day && onEmpty;
            SetActive(this.hintPanel, (night && plot == null) || dayOnEmpty);
            this.hintLabel.text = dayOnEmpty
                ? "Chỉ xây được vào ban đêm · Hạ hết Dị Thể Sáp để qua ngày"
                : "Bấm vào một nền móng có cắm cờ để xây công trình";

            this.phaseLabel.text = night ? "ĐÊM · CHUẨN BỊ" : (day ? "NGÀY · PHÒNG THỦ" : "");

            if (night && onEmpty)
            {
                LevelDefinition.BuildOption[] options = this.run.Definition.BuildOptions;
                RefreshBuildPage();
                for (int i = 0; i < this.buildButtons.Length; i++)
                {
                    bool unlocked = i < options.Length && this.run.IsUnlocked(options[i]);
                    bool affordable = i < options.Length && this.run.CanAfford(options[i].prefab.Definition.BuildCost);
                    // Too expensive: still clearly visible so the player can tell what it is, price in red.
                    // Not researched yet: faded further; its hint says which node unlocks it.
                    this.buildButtons[i].interactable = affordable && unlocked;
                    this.buildGroups[i].alpha = !unlocked ? 0.35f : affordable ? 1f : 0.7f;
                    if (this.buildLabels[i] != null)
                    {
                        string text = affordable ? this.buildTexts[i] : this.buildTexts[i].Replace("<size=135%>", "<size=135%><color=#ff6a4a>");
                        if (this.buildLabels[i].text != text) this.buildLabels[i].text = text;
                    }
                }
            }

            if (onTower)
            {
                Structure structure = plot.Occupant;
                this.towerNameLabel.text = plot.Label.ToUpperInvariant() + "  ·  CẤP " + structure.Tier + " / " + structure.Definition.MaxTier;
                this.towerStatsLabel.text = Describe(structure);

                if (structure.State == StructureState.Rubble)
                {
                    int rebuild = this.run.RebuildCost(plot);
                    this.towerStatsLabel.text = "<color=#ff8a6a>Đổ nát vì ánh sáng</color> · xây lại về cấp 0";
                    this.upgradeLabel.text = "XÂY LẠI  ·  " + rebuild;
                    SetUsable(this.upgradeButton, this.upgradeGroup, night && this.run.CanAfford(rebuild));
                    this.sellLabel.text = "DỌN ĐỔ NÁT";
                }
                else
                {
                    if (structure.State == StructureState.Overheated)
                    {
                        this.towerStatsLabel.text = "<color=#ffb060>Quá nhiệt · nghỉ tới đêm, giữ nguyên cấp</color>";
                    }
                    bool canUpgrade = structure.CanUpgrade;
                    this.upgradeLabel.text = canUpgrade ? "NÂNG CẤP  ·  " + structure.NextUpgradeCost : "CẤP TỐI ĐA";
                    SetUsable(this.upgradeButton, this.upgradeGroup, night && canUpgrade && this.run.CanAfford(structure.NextUpgradeCost));
                    this.sellLabel.text = "DỠ BỎ  ·  +" + this.run.SellValue(plot);
                }
                SetUsable(this.sellButton, this.sellGroup, night);
            }

            if (night)
            {
                int repair = this.run.RepairCost;
                this.repairLabel.text = repair > 0 ? "SỬA TƯỜNG  ·  " + repair : "TƯỜNG NGUYÊN VẸN";
                SetUsable(this.repairButton, this.repairGroup, repair > 0 && this.run.CanAfford(repair));

                bool canUpgradeWall = this.run.CanUpgradeWall;
                this.wallUpgradeLabel.text = canUpgradeWall ? "NÂNG TƯỜNG  ·  " + this.run.WallUpgradeCost : "TƯỜNG CẤP TỐI ĐA";
                SetUsable(this.wallUpgradeButton, this.wallUpgradeGroup, canUpgradeWall && this.run.CanAfford(this.run.WallUpgradeCost));
            }
        }

        // Structures can only be built at night, so starting a day with none is almost always a mistake.
        // The first press warns; pressing again goes ahead.
        private void TryBeginDay()
        {
            bool undefended = !this.run.HasStructures;
            if (undefended && !this.warnedUndefended)
            {
                this.warnedUndefended = true;
                ShowBanner("CHƯA CÓ CÔNG TRÌNH", "Bấm vào một nền móng có cắm cờ để xây · Ban ngày không xây được");
                return;
            }
            this.run.BeginDay();
        }

        public void ShowBuildHint(int index)
        {
            LevelDefinition.BuildOption[] options = this.run.Definition.BuildOptions;
            if (index < 0 || index >= options.Length) return;
            this.hintIndex = index;
            LevelDefinition.BuildOption option = options[index];
            StructureDefinition definition = option.prefab.Definition;
            this.buildHintTitle.text = option.label.ToUpperInvariant() + "  ·  " + definition.BuildCost + " TÀI NGUYÊN";
            this.buildHintBody.text = option.description + "\n<color=#8d8a86>" + Describe(option.prefab) + "</color>";
            if (!this.run.IsUnlocked(option))
            {
                this.buildHintTitle.text += "  ·  <color=#ff8a6a>CẦN NGHIÊN CỨU " + ResearchName(option.research).ToUpperInvariant() + "</color>";
            }
        }

        public void HideBuildHint(int index)
        {
            if (this.hintIndex == index) this.hintIndex = -1;
        }

        private string ResearchName(string id)
        {
            foreach (ResearchNode node in this.run.Definition.ResearchNodes)
            {
                if (node != null && node.Id == id) return node.DisplayName + " (" + id + ")";
            }
            return id;
        }

        private static string Describe(Structure structure)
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

        private void Build(int index)
        {
            BuildPlot plot = this.selector.Selected;
            LevelDefinition.BuildOption[] options = this.run.Definition.BuildOptions;
            if (plot == null || index >= options.Length) return;
            this.run.Build(plot, options[index]);
        }

        private void Sell()
        {
            if (this.run.Sell(this.selector.Selected)) this.selector.Select(null);
        }

        // Shows one page of build buttons; the arrows move between pages and hide when everything fits.
        private void RefreshBuildPage()
        {
            int count = this.buildButtons.Length;
            int perPage = Mathf.Max(1, this.buildPerPage);
            int pages = Mathf.Max(1, Mathf.CeilToInt(count / (float)perPage));
            this.buildPage = Mathf.Clamp(this.buildPage, 0, pages - 1);
            for (int i = 0; i < count; i++)
            {
                SetActive(this.buildButtons[i].gameObject, i / perPage == this.buildPage);
            }
            if (this.buildPrevButton == null || this.buildNextButton == null) return;

            bool paged = pages > 1;
            SetActive(this.buildPrevButton.gameObject, paged);
            SetActive(this.buildNextButton.gameObject, paged);
            if (!paged) return;
            SetUsable(this.buildPrevButton, this.buildPrevGroup, this.buildPage > 0);
            SetUsable(this.buildNextButton, this.buildNextGroup, this.buildPage < pages - 1);
        }

        private void TurnBuildPage(int step)
        {
            this.buildPage += step;
            this.hintIndex = -1;
            RefreshBuildPage();
        }

        private void UpgradeOrRebuild()
        {
            BuildPlot plot = this.selector.Selected;
            if (plot == null || plot.Occupant == null) return;
            if (plot.Occupant.State == StructureState.Rubble) this.run.Rebuild(plot);
            else this.run.Upgrade(plot);
        }

        // ---------- map extras: samples, research, boss ----------

        private void RefreshExtras()
        {
            ResearchNode[] nodes = this.run.Definition.ResearchNodes ?? new ResearchNode[0];
            bool hasResearch = nodes.Length > 0 && this.researchButton != null;
            bool night = this.run.Phase == LevelPhase.Night;

            if (this.samplesLabel != null)
            {
                SetActive(this.samplesLabel.gameObject, hasResearch);
                if (hasResearch)
                {
                    int tier = nodes[0].SampleTier;
                    this.samplesLabel.text = "MẪU VẬT M" + tier + "  " + this.run.Samples(tier);
                }
            }
            if (this.researchButton != null)
            {
                SetActive(this.researchButton.gameObject, hasResearch && night);
                if (!night && this.researchPanel.activeSelf) this.researchPanel.SetActive(false);
                this.researchLabel.text = this.run.CanResearchTonight ? "NGHIÊN CỨU" : "ĐÃ NGHIÊN CỨU ĐÊM NAY";
                SetUsable(this.researchButton, this.researchGroup, true);
            }
            if (this.researchPanel != null && this.researchPanel.activeSelf)
            {
                for (int i = 0; i < this.researchNodeButtons.Length && i < nodes.Length; i++)
                {
                    ResearchNode node = nodes[i];
                    bool done = this.run.Research.Has(node.Id);
                    this.researchNodeLabels[i].text = done
                        ? node.DisplayName.ToUpperInvariant() + "  ·  XONG"
                        : node.DisplayName.ToUpperInvariant() + "  ·  " + node.SampleCost + " M" + node.SampleTier;
                    SetUsable(this.researchNodeButtons[i], this.researchNodeGroups[i], !done && this.run.CanResearch(node));
                }
            }

            if (this.bossBar != null)
            {
                Wax boss = null;
                foreach (Wax wax in WaxRegistry.Waxes)
                {
                    if (wax != null && wax.State != WaxState.Dead && wax.Definition != null && wax.Definition.IsBoss) boss = wax;
                }
                SetActive(this.bossBar, boss != null);
                if (boss != null)
                {
                    this.bossFill.anchorMax = new Vector2(Mathf.Clamp01(boss.Hp / boss.MaxHp), 1f);
                    // GDD 5.3, "Mở lõi": tell the player when the core takes double damage.
                    this.bossLabel.text = boss.Definition.DisplayName.ToUpperInvariant()
                        + (boss.IsChannelingLight ? "  <color=#ffe070>· LÕI ĐANG MỞ: DỒN SÁT THƯƠNG</color>" : "");
                }
            }
        }

        private void Research(int index)
        {
            ResearchNode[] nodes = this.run.Definition.ResearchNodes;
            if (nodes == null || index >= nodes.Length) return;
            if (this.run.TryResearch(nodes[index])) ShowBanner("NGHIÊN CỨU XONG", nodes[index].DisplayName);
        }

        private void OnStormMarked(System.Collections.Generic.IReadOnlyList<Structure> targets)
        {
            if (targets.Count == 0) return;
            ShowBanner("BÃO MẶT TRỜI", "Tia sáng đánh xuống công trình có vòng đỏ sau "
                + Mathf.RoundToInt(this.run.Definition.StormWarningSeconds) + " giây · Cột thu sáng hút được tia");
        }

        private static void SetUsable(UnityEngine.UI.Button button, CanvasGroup group, bool usable)
        {
            button.interactable = usable;
            group.alpha = usable ? 1f : 0.4f;
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target.activeSelf != active) target.SetActive(active);
        }

        // ---------- phases ----------

        private void OnPhaseChanged(LevelPhase phase)
        {
            this.speedLabel.text = "×1";
            switch (phase)
            {
                case LevelPhase.Day:
                    string title = this.run.Definition.Days[this.run.Day - 1].title;
                    string subtitle = string.IsNullOrEmpty(title)
                        ? "Ngày " + this.run.Day + " / " + this.run.DayCount + " · Dị Thể Sáp đang tới"
                        : title;
                    // GDD 4.4: the dawn siren warns of today's storm (which structures is not known yet).
                    if (this.run.StormToday) subtitle += " · Cảnh báo: bão mặt trời hôm nay";
                    ShowBanner("BÌNH MINH", subtitle);
                    break;
                case LevelPhase.Night:
                    this.run.SetSpeed(1f);
                    ShowBanner("ĐÊM XUỐNG", "Đã giữ được ngày " + (this.run.Day - 1) + " · Thưởng " + this.run.Definition.ClearBonus(this.run.Day - 1) + " tài nguyên");
                    break;
                case LevelPhase.Won:
                    string reward = this.run.Definition.Reward;
                    ShowEnd("BÌNH MINH ĐÃ QUA", this.run.Definition.DisplayName + " đứng vững sau " + this.run.DayCount + " ngày.\nĐã hạ " + this.run.Kills + " Dị Thể Sáp."
                        + (string.IsNullOrEmpty(reward) ? "" : "\nNhận nguyên liệu: " + reward));
                    break;
                case LevelPhase.Lost:
                    ShowEnd("DAWNHOLD ĐÃ THẤT THỦ", "Tường thành sụp đổ ở ngày " + this.run.Day + " / " + this.run.DayCount + ".\nĐã hạ " + this.run.Kills + " Dị Thể Sáp.");
                    break;
            }
        }

        private void ShowEnd(string title, string body)
        {
            this.selector.Select(null);
            this.endTitle.text = title;
            this.endBody.text = body;
            this.endPanel.SetActive(true);
            this.pausePanel.SetActive(false);
        }

        private void ShowBanner(string title, string subtitle)
        {
            this.bannerTitle.text = title;
            this.bannerSubtitle.text = subtitle;
            if (this.bannerRoutine != null) StopCoroutine(this.bannerRoutine);
            this.bannerRoutine = StartCoroutine(BannerRoutine());
        }

        private IEnumerator BannerRoutine()
        {
            yield return Tween(this.banner, this.banner.alpha, 1f, 0.15f);
            yield return new WaitForSecondsRealtime(this.bannerSeconds);
            yield return Tween(this.banner, 1f, 0f, 0.4f);
            this.bannerRoutine = null;
        }

        // ---------- pause and leaving ----------

        private void SetPaused(bool paused)
        {
            if (this.run.IsOver || this.leaving) return;
            this.run.SetPaused(paused);
            this.pausePanel.SetActive(paused);
        }

        private void Restart()
        {
            Leave(SceneManager.GetActiveScene().name);
        }

        private void ToMenu()
        {
            Leave(this.menuScene);
        }

        private void Leave(string scene)
        {
            if (this.leaving) return;
            this.leaving = true;
            StartCoroutine(LeaveRoutine(scene));
        }

        private IEnumerator LeaveRoutine(string scene)
        {
            this.fade.blocksRaycasts = true;
            yield return Tween(this.fade, 0f, 1f, this.fadeSeconds);
            SceneManager.LoadScene(scene);
        }

        private static IEnumerator Tween(CanvasGroup group, float from, float to, float seconds)
        {
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / seconds);
                group.alpha = Mathf.Lerp(from, to, 1f - (1f - t) * (1f - t));
                yield return null;
            }
            group.alpha = to;
        }
    }
}
