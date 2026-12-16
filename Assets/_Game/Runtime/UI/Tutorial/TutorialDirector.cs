using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GuardianOfDawn.UI
{
    // The tutorial level (GDD 5.2, 9.5; Level Flow - Map 1): a short guided version of Ngoại ô, played before the
    // real map until it is finished or skipped (TutorialProgress; LevelRun picks the guided LevelDefinition).
    // Two nights and two days teach the whole loop: the goal, resources, picking a foundation, building,
    // building more, upgrading, the forecast, dawn, the day's fight, x2 speed, pause, the reward at night, the
    // wall, and the last day. Winning it leads straight into the real map (LevelHud's end screen).
    //
    // Steps move on when the player really does the thing (selects a foundation, builds, upgrades, presses x2,
    // starts the day); only the purely informational steps have a button. Doing a later thing early skips ahead,
    // so the tutorial never asks for something already done. "BỎ QUA" asks once, then goes to the real map.
    //
    // Nothing in a scene or prefab refers to it: on every scene load it looks for a LevelRun playing a guided
    // definition and adds itself under the HUD canvas. It only reads the level and the HUD; Esc/Space pause,
    // Enter and every click keep working as before.
    public class TutorialDirector : MonoBehaviour
    {
        // Waits for the HUD's fade-in and the map's name banner before the first panel slides in.
        private const float StartDelay = 2.4f;
        private const float CloseSeconds = 0.3f;

        private enum Step
        {
            Welcome,
            Resources,
            PickPlot,
            PickStructure,
            SecondTower,
            Upgrade,
            Forecast,
            Dawn,
            Day,
            Speed,
            Pause,
            NightAgain,
            Wall,
            FinalDawn,
            // Not counted: the last day runs with the panel out of the way, then the win screen takes over.
            Fight,
            ConfirmSkip,
        }

        // Steps shown as "n / StepCount": Welcome .. FinalDawn.
        private const int StepCount = (int)Step.FinalDawn + 1;
        private const string Hi = "<color=#f2a33a>";
        private const string End = "</color>";

        private LevelHud hud;
        private LevelRun run;
        private TutorialOverlay overlay;
        private RectTransform buildBar;
        private RectTransform dawnButton;
        private TMPro.TMP_Text forecastText;
        private RectTransform wallBar;
        private RectTransform wallPanel;
        private RectTransform resources;
        private RectTransform speedButton;
        private RectTransform pauseButton;
        private RectTransform towerUpgrade;
        private RectTransform towerName;
        private RectTransform towerStats;
        private RectTransform buildHint;
        private Camera mapCamera;
        private Step step;
        private Step beforeSkip;
        private bool started;
        private bool finished;
        private bool panelClosed;
        private bool panelOnRight;
        // True while the tutorial itself has paused the day (HoldTime).
        private bool holding;

        // ---------- replay ----------

        // Forgets that the tutorial was done: map 1 plays the tutorial level again the next time it loads.
        public static void ResetTutorial() => TutorialProgress.ResetTutorial();

        // ---------- bootstrap ----------

        // With domain reload off, statics survive between play sessions; start each one clean.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            HudHint.Suppressed = false;
        }

        // Hooked before the first scene loads, so sceneLoaded also fires for the scene play starts in.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            HudHint.Suppressed = false;
            if (mode != LoadSceneMode.Single) return;

            LevelRun level = FindAnyObjectByType<LevelRun>();
            if (level == null || !level.IsTutorial) return;
            LevelHud levelHud = FindAnyObjectByType<LevelHud>();
            if (levelHud == null || levelHud.GetComponentInParent<Canvas>() == null) return;

            var go = new GameObject("Tutorial", typeof(RectTransform));
            go.layer = levelHud.gameObject.layer;
            go.transform.SetParent(levelHud.transform, false);
            // Under the banner, pause menu, end screen and screen fade (all later siblings), above the rest:
            // those must always read over the tutorial.
            HudBanner banner = levelHud.GetComponentInChildren<HudBanner>(true);
            if (banner != null && banner.transform.parent == levelHud.transform) go.transform.SetSiblingIndex(banner.transform.GetSiblingIndex());
            go.AddComponent<TutorialDirector>().Init(levelHud, level);
        }

        private void Init(LevelHud levelHud, LevelRun level)
        {
            this.hud = levelHud;
            this.run = level;
            this.overlay = this.gameObject.AddComponent<TutorialOverlay>();
            this.overlay.Build(levelHud);
            this.overlay.NextPressed += OnNext;
            this.overlay.SkipPressed += OnSkip;

            // Any of these may be missing in a hand-made scene; the step then shows its text without a pointer.
            HudBuildBar bar = levelHud.GetComponentInChildren<HudBuildBar>(true);
            this.buildBar = bar != null ? bar.PanelRect : null;
            this.buildHint = bar != null ? bar.HintRect : null;
            HudDawn dawn = levelHud.GetComponentInChildren<HudDawn>(true);
            this.dawnButton = dawn != null ? dawn.ButtonRect : null;
            this.forecastText = dawn != null ? dawn.ForecastLabel : null;
            HudTopBar topBar = levelHud.GetComponentInChildren<HudTopBar>(true);
            if (topBar != null)
            {
                this.wallBar = topBar.WallBarRect;
                this.resources = topBar.ResourcesRect;
                this.speedButton = topBar.SpeedRect;
                this.pauseButton = topBar.PauseRect;
            }
            HudWallPanel wall = levelHud.GetComponentInChildren<HudWallPanel>(true);
            this.wallPanel = wall != null ? wall.PanelRect : null;
            HudTowerPanel tower = levelHud.GetComponentInChildren<HudTowerPanel>(true);
            this.towerUpgrade = tower != null ? tower.UpgradeRect : null;
            this.towerName = tower != null ? tower.NameRect : null;
            this.towerStats = tower != null ? tower.StatsRect : null;
            this.mapCamera = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        }

        private IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(StartDelay);
            if (this.finished) yield break;
            this.panelOnRight = PlotsCrowdLeft();
            this.started = true;
            // The player may already have built or started the day during the banner: begin where they are.
            Enter(Advance(Step.Welcome));
        }

        private void OnDestroy()
        {
            HudHint.Suppressed = false;
            if (this.hud != null) this.hud.DawnKeyLocked = false;
        }

        // ---------- steps ----------

        private void Update()
        {
            if (this.finished || this.overlay == null) return;
            if (this.run == null || this.hud == null)
            {
                Destroy(this.gameObject);
                return;
            }
            // Won or lost: the end screen takes over (a win marks the tutorial done there, a loss replays it).
            if (this.run.IsOver)
            {
                Close();
                return;
            }

            // Shown unless the player paused (the pause menu reads on its own); the tutorial's own hold keeps it.
            this.overlay.SetVisible(this.started && (!this.run.IsPaused || this.holding) && !this.hud.IsLeaving);
            if (!this.started) return;

            Step next = Advance(this.step);
            if (next != this.step) Enter(next);
            UpdatePointers();
        }

        private int Built
        {
            get
            {
                int count = 0;
                foreach (BuildPlot plot in this.run.Plots)
                {
                    if (plot != null && !plot.IsEmpty) count++;
                }
                return count;
            }
        }

        private bool AnyUpgraded
        {
            get
            {
                foreach (BuildPlot plot in this.run.Plots)
                {
                    if (plot != null && plot.Occupant != null && plot.Occupant.Tier > 0) return true;
                }
                return false;
            }
        }

        private bool FirstNight => this.run.Day == 1 && this.run.Phase == LevelPhase.Night;
        private bool FirstDay => this.run.Day == 1 && this.run.Phase == LevelPhase.Day;
        private bool LaterNight => this.run.Day > 1 && this.run.Phase == LevelPhase.Night;
        private bool LaterDay => this.run.Day > 1 && this.run.Phase == LevelPhase.Day;

        // The cheapest structure the level offers: whether the player can still afford a second one.
        private bool CanAffordAnother
        {
            get
            {
                foreach (LevelDefinition.BuildOption option in this.run.Definition.BuildOptions)
                {
                    if (option != null && option.prefab != null && this.run.IsUnlocked(option) && this.run.CanAfford(option.prefab.Definition.BuildCost)) return true;
                }
                return false;
            }
        }

        // Where the player's own actions have taken the lesson.
        private Step Advance(Step current)
        {
            if (current == Step.ConfirmSkip) return current;

            // The phase the player is in decides the part of the lesson; each part starts where they are.
            if (current < Step.Day && !this.FirstNight) return this.FirstDay ? Step.Day : NightTwo(Step.NightAgain);
            if (current >= Step.Day && current <= Step.Pause && !this.FirstDay) return this.LaterNight ? Step.NightAgain : current;
            if (current >= Step.NightAgain && current <= Step.FinalDawn && this.LaterDay) return Step.Fight;

            switch (current)
            {
                case Step.Welcome:
                case Step.Resources:
                    return this.Built > 0 ? FromBuilt() : current;
                case Step.PickPlot:
                    if (this.Built > 0) return FromBuilt();
                    // Without a build bar to point at, this step's text covers picking the structure too.
                    return EmptyPlotSelected() && this.buildBar != null ? Step.PickStructure : current;
                case Step.PickStructure:
                    if (this.Built > 0) return FromBuilt();
                    // Right click or a click on open ground closed the bar: back to choosing a foundation.
                    return EmptyPlotSelected() ? current : Step.PickPlot;
                case Step.SecondTower:
                    return this.Built >= 2 || !this.CanAffordAnother ? FromBuilt() : current;
                case Step.Upgrade:
                    return this.AnyUpgraded ? Step.Forecast : current;
                case Step.Speed:
                    return this.run.Speed > 1f ? Step.Pause : current;
                case Step.Wall:
                    return this.run.WallLevel > 0 ? Step.FinalDawn : current;
                default:
                    return current;
            }
        }

        // After the first structure: build a second while it is affordable, then upgrade, then read the forecast.
        private Step FromBuilt()
        {
            if (this.Built < 2 && this.CanAffordAnother) return Step.SecondTower;
            return this.AnyUpgraded ? Step.Forecast : Step.Upgrade;
        }

        private Step NightTwo(Step wanted) => this.LaterNight ? wanted : (this.LaterDay ? Step.Fight : wanted);

        private void OnNext()
        {
            switch (this.step)
            {
                case Step.Welcome:
                    Enter(Step.Resources);
                    break;
                case Step.Resources:
                    Enter(Advance(Step.PickPlot));
                    break;
                case Step.Upgrade:
                    // "ĐỂ SAU": upgrading is taught, not forced.
                    Enter(Step.Forecast);
                    break;
                case Step.Forecast:
                    Enter(Step.Dawn);
                    break;
                case Step.Day:
                    Enter(Step.Speed);
                    break;
                case Step.Pause:
                case Step.Fight:
                    // The fight is the lesson now: the panel steps aside until the next part.
                    this.panelClosed = true;
                    this.overlay.HidePanel();
                    break;
                case Step.NightAgain:
                    Enter(Advance(Step.Wall));
                    break;
                case Step.Wall:
                    Enter(Step.FinalDawn);
                    break;
                case Step.ConfirmSkip:
                    // "VÀO TRẬN THẬT": the tutorial is done, the same map loads as the real level.
                    Close();
                    this.hud.PlayRealMap();
                    break;
            }
        }

        private void OnSkip()
        {
            if (this.step == Step.ConfirmSkip)
            {
                // "Ở LẠI": back to where the lesson was, or further if the player moved on meanwhile.
                Enter(Advance(this.beforeSkip));
                return;
            }
            this.beforeSkip = this.step;
            Enter(Step.ConfirmSkip);
        }

        private void Enter(Step next)
        {
            this.step = next;
            this.panelClosed = false;
            HudHint.Suppressed = true;
            string counter = "HƯỚNG DẪN  ·  " + ((int)next + 1) + " / " + StepCount;
            LevelRun level = this.run;
            bool right = this.panelOnRight;

            switch (next)
            {
                case Step.Welcome:
                    this.overlay.Show(counter, "BẢO VỆ DAWNHOLD",
                        "Dị Thể Sáp sẽ kéo tới " + Hi + "tường thành" + End + " (thanh máu trên cùng). Giữ tường đứng vững hết "
                        + level.DayCount + " ngày là thắng; tường sụp là thua.\n\n"
                        + Hi + "Ban đêm" + End + ": xây và nâng cấp công trình.\n" + Hi + "Ban ngày" + End + ": công trình tự chiến đấu.",
                        "TIẾP", right);
                    break;
                case Step.Resources:
                    this.overlay.Show(counter, "TÀI NGUYÊN",
                        "Góc trên trái là " + Hi + "tài nguyên" + End + " (đang có " + level.Resources + "). Xây, nâng cấp và sửa tường đều tốn tài nguyên.\n"
                        + "Hạ Dị Thể Sáp và giữ được mỗi ngày sẽ nhận thêm.",
                        "TIẾP", right);
                    break;
                case Step.PickPlot:
                    this.overlay.Show(counter, "CHỌN NỀN MÓNG",
                        "Bấm chuột trái vào một " + Hi + "nền móng" + End + " có cắm cờ (vòng sáng trên bản đồ).\n"
                        + "Nên chọn nền sát đường đi của Dị Thể Sáp. Chuột phải để bỏ chọn.",
                        null, right);
                    break;
                case Step.PickStructure:
                    this.overlay.Show(counter, "XÂY CÔNG TRÌNH",
                        "Chọn " + Hi + "Súng máy" + End + " trên thanh xây: rẻ, bắn nhanh, hợp để mở đầu.\n"
                        + "Số dưới tên là giá. Rê chuột lên nút để xem công trình làm gì.",
                        null, right);
                    break;
                case Step.SecondTower:
                    this.overlay.Show(counter, "XÂY THÊM",
                        "Tốt lắm! Một công trình chưa đủ. Xây thêm " + Hi + "một công trình nữa" + End + " ở nền móng khác, "
                        + "nhất là gần khúc cua nơi Dị Thể Sáp đi chậm lại.",
                        null, right);
                    break;
                case Step.Upgrade:
                    this.overlay.Show(counter, "NÂNG CẤP",
                        "Bấm vào công trình đã xây rồi bấm " + Hi + "NÂNG CẤP" + End + ": bắn mạnh hơn, xa hơn.\n"
                        + "Nút DỠ BỎ bên cạnh trả lại một phần tài nguyên, sẽ mở sau bài học.",
                        "ĐỂ SAU", right);
                    break;
                case Step.Forecast:
                    this.overlay.Show(counter, "DỰ BÁO",
                        "Dòng chữ ở góc dưới phải và huy hiệu trên bản đồ cho biết " + Hi + "ngày mai Dị Thể Sáp tới từ đâu" + End
                        + ". Đặt công trình chặn đúng hướng đó.",
                        "TIẾP", right);
                    break;
                case Step.Dawn:
                    this.overlay.Show(counter, "ĐÓN BÌNH MINH",
                        "Sẵn sàng rồi thì bấm " + Hi + "ĐÓN BÌNH MINH" + End + " (hoặc phím " + Hi + "Enter" + End + ") để bắt đầu ngày.\n"
                        + "Ban ngày không xây được, nên chuẩn bị xong hẵng bấm.",
                        null, right);
                    break;
                case Step.Day:
                    this.overlay.Show(counter, "BAN NGÀY: PHÒNG THỦ",
                        "Công trình tự bắn Dị Thể Sáp trong tầm. Theo dõi máu " + Hi + "tường thành" + End + " ở trên cùng.\n"
                        + "Hạ hết Dị Thể Sáp là qua ngày.",
                        "TIẾP", right);
                    break;
                case Step.Speed:
                    this.overlay.Show(counter, "TUA NHANH",
                        "Trận đánh ổn định thì bấm nút " + Hi + "×1" + End + " trên cùng để chuyển sang " + Hi + "×2" + End + ".\n"
                        + "Bấm lần nữa để về tốc độ thường. Đêm luôn chạy ×1.",
                        null, right);
                    break;
                case Step.Pause:
                    this.overlay.Show(counter, "TẠM DỪNG",
                        "Cần nghĩ thêm? Bấm nút " + Hi + "II" + End + " hoặc phím " + Hi + "Esc" + End + " / " + Hi + "Space" + End
                        + " để tạm dừng. Trong bảng tạm dừng có chơi lại và về menu.",
                        "ĐÃ HIỂU", right);
                    break;
                case Step.NightAgain:
                    this.overlay.Show(counter, "ĐÊM XUỐNG",
                        "Giữ được một ngày, bạn nhận " + Hi + "thưởng tài nguyên" + End + " (đang có " + level.Resources + ").\n"
                        + "Mỗi đêm: xây thêm, nâng cấp, sửa tường rồi lại đón bình minh.",
                        "TIẾP", right);
                    break;
                case Step.Wall:
                    this.overlay.Show(counter, "TƯỜNG THÀNH",
                        "Góc dưới trái: " + Hi + "SỬA TƯỜNG" + End + " hồi máu đã mất, " + Hi + "NÂNG TƯỜNG" + End + " tăng máu tối đa.\n"
                        + "Thử nâng tường một cấp trước ngày cuối.",
                        "ĐỂ SAU", right);
                    break;
                case Step.FinalDawn:
                    this.overlay.Show(counter, "NGÀY CUỐI",
                        "Ngày " + level.Day + " / " + level.DayCount + " đông Dị Thể Sáp hơn. Củng cố phòng tuyến rồi bấm "
                        + Hi + "ĐÓN BÌNH MINH" + End + ". Nhớ dùng " + Hi + "×2" + End + " khi thấy ổn.",
                        null, right);
                    break;
                case Step.Fight:
                    this.overlay.Show("HƯỚNG DẪN  ·  TRẬN CUỐI", "GIỮ VỮNG",
                        "Hạ hết Dị Thể Sáp hôm nay để hoàn tất huấn luyện. Sau đó là " + Hi + "trận thật" + End + " ở Ngoại ô.",
                        "ĐÃ HIỂU", right);
                    break;
                case Step.ConfirmSkip:
                    string preview = level.Definition.RealMapPreview;
                    this.overlay.Show("HƯỚNG DẪN", "BỎ QUA HUẤN LUYỆN?",
                        "Bạn sẽ vào thẳng " + Hi + "trận thật" + End + " ở Ngoại ô"
                        + (string.IsNullOrEmpty(preview) ? "." : ": " + preview)
                        + "\n\nCó thể xem lại hướng dẫn bằng nút " + Hi + "HƯỚNG DẪN" + End + " ở menu chính.",
                        "VÀO TRẬN THẬT", right, "Ở LẠI");
                    break;
            }
        }

        // How dark the screen goes around what a step points at.
        private const float Dim = 0.82f;
        private const float DimConfirm = 0.88f;

        // Each frame: the frame and arrow, the lit (and, where the step asks for a click, clickable) spots, and
        // the veil over the rest. A step the player finishes by acting always leaves its control clickable: if
        // that control is missing from the HUD, the veil is lifted rather than leave the player stuck.
        private void UpdatePointers()
        {
            RectTransform target = null;
            float dim = Dim;
            bool needsClick = false;
            this.overlay.BeginRings();
            this.overlay.BeginSpots();
            if (this.panelClosed)
            {
                dim = 0f;
            }
            else
            {
                switch (this.step)
                {
                    case Step.Welcome:
                    case Step.Day:
                        target = this.wallBar;
                        this.overlay.SpotElement(this.wallBar, false, 14f, 10f);
                        break;
                    case Step.Resources:
                    case Step.NightAgain:
                        target = this.resources;
                        this.overlay.SpotElement(this.resources, false, 20f);
                        break;
                    case Step.PickPlot:
                        needsClick = true;
                        SpotPlots(empty: true);
                        break;
                    case Step.PickStructure:
                        needsClick = true;
                        target = this.buildBar;
                        SpotBuildBar();
                        break;
                    case Step.SecondTower:
                        needsClick = true;
                        if (EmptyPlotSelected())
                        {
                            target = this.buildBar;
                            SpotBuildBar();
                        }
                        else
                        {
                            SpotPlots(empty: true);
                        }
                        break;
                    case Step.Upgrade:
                        if (BuiltPlotSelected())
                        {
                            target = this.towerUpgrade;
                            // The structure's name and stats, and only the upgrade button: selling stays dark.
                            this.overlay.SpotElement(this.towerName, false, 8f);
                            this.overlay.SpotElement(this.towerStats, false, 8f);
                            this.overlay.SpotElement(this.towerUpgrade, true, 6f, 10f);
                            SpotSelected();
                        }
                        SpotPlots(empty: false);
                        break;
                    case Step.Forecast:
                        // Lit: the printed forecast only, not the label's whole (wide) box.
                        this.overlay.SpotText(this.forecastText, false, 14f);
                        foreach (RouteMarker marker in FindObjectsByType<RouteMarker>())
                        {
                            if (marker.isActiveAndEnabled) this.overlay.SpotRound(marker.Badge != null ? marker.Badge : (RectTransform)marker.transform, 58f, false);
                        }
                        break;
                    case Step.Dawn:
                        needsClick = true;
                        target = this.dawnButton;
                        this.overlay.SpotElement(this.dawnButton, true);
                        this.overlay.SpotText(this.forecastText, false, 10f);
                        break;
                    case Step.Speed:
                        needsClick = true;
                        target = this.speedButton;
                        this.overlay.SpotElement(this.speedButton, true, 10f, 12f);
                        break;
                    case Step.Pause:
                        target = this.pauseButton;
                        this.overlay.SpotElement(this.pauseButton, true, 10f, 12f);
                        break;
                    case Step.Wall:
                        target = this.wallPanel;
                        this.overlay.SpotElement(this.wallPanel, true);
                        break;
                    case Step.FinalDawn:
                        // The last night is the player's own: everything works, the dawn button is only pointed at.
                        target = this.dawnButton;
                        dim = 0f;
                        break;
                    case Step.Fight:
                        break;
                    case Step.ConfirmSkip:
                        dim = DimConfirm;
                        break;
                }
            }
            if (needsClick && !this.overlay.HasUsableSpot) dim = 0f;
            this.overlay.EndSpots(dim);
            this.overlay.EndRings();
            this.overlay.Point(target);

            // Enter starts the day only where the lesson is about starting it (or the panel is out of the way).
            this.hud.DawnKeyLocked = dim > 0f && this.step != Step.Dawn;
            HoldTime();
        }

        // In the day, time stands still while a panel explains something, so the fight does not run on unseen
        // under the veil; it runs again when the panel steps aside. A pause the player made is left alone.
        private void HoldTime()
        {
            bool explaining = !this.panelClosed && this.run.Phase == LevelPhase.Day
                && (this.step == Step.Day || this.step == Step.Speed || this.step == Step.Pause || this.step == Step.Fight || this.step == Step.ConfirmSkip);
            if (explaining && !this.holding)
            {
                if (this.run.IsPaused) return;
                this.run.SetPaused(true);
                this.holding = true;
            }
            else if (!explaining && this.holding)
            {
                ReleaseTime();
            }
            else if (this.holding && !this.run.IsPaused)
            {
                // The pause menu's "resume" (or Esc) let time go: hold it again next frame.
                this.holding = false;
            }
        }

        private void ReleaseTime()
        {
            if (!this.holding) return;
            this.holding = false;
            if (this.run != null && this.run.IsPaused && !this.run.IsOver) this.run.SetPaused(false);
        }

        private void SpotPlots(bool empty)
        {
            foreach (BuildPlot plot in this.run.Plots)
            {
                if (plot == null || plot.IsEmpty != empty) continue;
                this.overlay.Ring(plot.transform.position, this.mapCamera);
                this.overlay.SpotWorld(plot.transform.position, this.mapCamera, TutorialOverlay.FoundationSpot, true);
            }
        }

        // The foundation the open panel is about, lit for context (clicks go to the panel, not to it).
        private void SpotSelected()
        {
            PlotSelector selector = this.hud.Selector;
            if (selector != null && selector.Selected != null)
            {
                this.overlay.SpotWorld(selector.Selected.transform.position, this.mapCamera, TutorialOverlay.FoundationSpot, false);
            }
        }

        private void SpotBuildBar()
        {
            SpotSelected();
            this.overlay.SpotElement(this.buildBar, true);
            // The hint above the bar says what the hovered structure does: lit, so it can be read.
            this.overlay.SpotElement(this.buildHint, false, 8f);
        }

        private bool EmptyPlotSelected()
        {
            PlotSelector selector = this.hud.Selector;
            return selector != null && selector.Selected != null && selector.Selected.IsEmpty;
        }

        private bool BuiltPlotSelected()
        {
            PlotSelector selector = this.hud.Selector;
            return selector != null && selector.Selected != null && !selector.Selected.IsEmpty;
        }

        // The panel sits on the side of the screen with fewer foundations, so it does not cover the ones it
        // asks the player to click.
        private bool PlotsCrowdLeft()
        {
            if (this.mapCamera == null) return false;
            int left = 0;
            int right = 0;
            float width = Screen.width;
            foreach (BuildPlot plot in this.run.Plots)
            {
                if (plot == null) continue;
                float x = this.mapCamera.WorldToScreenPoint(plot.transform.position).x;
                if (x < width * 0.36f) left++;
                else if (x > width * 0.64f) right++;
            }
            return left > right;
        }

        // ---------- end ----------

        // Takes the overlay away. Whether the tutorial counts as done is decided by whoever ends it (a win or
        // "VÀO TRẬN THẬT" mark it, a loss does not).
        private void Close()
        {
            if (this.finished) return;
            this.finished = true;
            HudHint.Suppressed = false;
            ReleaseTime();
            if (this.hud != null) this.hud.DawnKeyLocked = false;
            if (this.overlay != null)
            {
                this.overlay.HidePanel();
                this.overlay.Point(null);
                this.overlay.BeginRings();
                this.overlay.EndRings();
                this.overlay.BeginSpots();
                this.overlay.EndSpots(0f);
                this.overlay.SetVisible(false);
            }
            StartCoroutine(CloseAfterFade());
        }

        private IEnumerator CloseAfterFade()
        {
            yield return new WaitForSecondsRealtime(CloseSeconds);
            Destroy(this.gameObject);
        }
    }
}
