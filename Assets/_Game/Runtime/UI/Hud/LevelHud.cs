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

        [Header("Colors")]
        [SerializeField] private Color wallHealthy = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        [SerializeField] private Color wallDanger = new Color32(0xff, 0x4a, 0x2e, 0xff);

        private bool leaving;
        private bool warnedUndefended;
        private int hintIndex = -1;
        private Coroutine bannerRoutine;
        private int shownResources = -1;
        private int shownWallHp = -1;
        private int shownWallMax = -1;
        private int shownDay = -1;

        private void Awake()
        {
            for (int i = 0; i < this.buildButtons.Length; i++)
            {
                int index = i;
                this.buildButtons[i].onClick.AddListener(() => Build(index));
            }
            this.upgradeButton.onClick.AddListener(() => this.run.Upgrade(this.selector.Selected));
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
        }

        private void OnDisable()
        {
            this.run.PhaseChanged -= OnPhaseChanged;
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
            if (night) this.forecastLabel.text = this.run.Definition.Days[this.run.Day - 1].forecast;
            SetActive(this.wallPanel, night);
            SetActive(this.speedButton.gameObject, day);
            SetActive(this.buildPanel, night && onEmpty);
            SetActive(this.buildHint, night && onEmpty && this.hintIndex >= 0);
            SetActive(this.towerPanel, onTower && !this.run.IsOver);
            bool dayOnEmpty = day && onEmpty;
            SetActive(this.hintPanel, (night && plot == null) || dayOnEmpty);
            this.hintLabel.text = dayOnEmpty
                ? "Chỉ xây được vào ban đêm · Hạ hết Dị Thể Sáp để qua ngày"
                : "Bấm vào một nền móng viền sáng để xây công trình";

            this.phaseLabel.text = night ? "ĐÊM · CHUẨN BỊ" : (day ? "NGÀY · PHÒNG THỦ" : "");

            if (night && onEmpty)
            {
                LevelDefinition.BuildOption[] options = this.run.Definition.BuildOptions;
                for (int i = 0; i < this.buildButtons.Length; i++)
                {
                    bool affordable = i < options.Length && this.run.CanAfford(options[i].prefab.Definition.BuildCost);
                    SetUsable(this.buildButtons[i], this.buildGroups[i], affordable);
                }
            }

            if (onTower)
            {
                Structure structure = plot.Occupant;
                this.towerNameLabel.text = plot.Label.ToUpperInvariant() + "  ·  CẤP " + structure.Tier + " / " + structure.Definition.MaxTier;
                this.towerStatsLabel.text = Describe(structure);

                bool canUpgrade = structure.CanUpgrade;
                this.upgradeLabel.text = canUpgrade ? "NÂNG CẤP  ·  " + structure.NextUpgradeCost : "CẤP TỐI ĐA";
                SetUsable(this.upgradeButton, this.upgradeGroup, night && canUpgrade && this.run.CanAfford(structure.NextUpgradeCost));
                this.sellLabel.text = "DỠ BỎ  ·  +" + this.run.SellValue(plot);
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
                ShowBanner("CHƯA CÓ CÔNG TRÌNH", "Bấm vào một nền móng viền sáng để xây · Ban ngày không xây được");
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
        }

        public void HideBuildHint(int index)
        {
            if (this.hintIndex == index) this.hintIndex = -1;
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
                    ShowBanner("BÌNH MINH", string.IsNullOrEmpty(title)
                        ? "Ngày " + this.run.Day + " / " + this.run.DayCount + " · Dị Thể Sáp đang tới"
                        : title);
                    break;
                case LevelPhase.Night:
                    this.run.SetSpeed(1f);
                    ShowBanner("ĐÊM XUỐNG", "Đã giữ được ngày " + (this.run.Day - 1) + " · Thưởng " + this.run.Definition.ClearBonus(this.run.Day - 1) + " tài nguyên");
                    break;
                case LevelPhase.Won:
                    ShowEnd("BÌNH MINH ĐÃ QUA", this.run.Definition.DisplayName + " đứng vững sau " + this.run.DayCount + " ngày.\nĐã hạ " + this.run.Kills + " Dị Thể Sáp.");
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
