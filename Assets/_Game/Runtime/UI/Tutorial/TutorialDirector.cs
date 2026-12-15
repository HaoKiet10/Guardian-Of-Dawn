using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GuardianOfDawn.UI
{
    // The guided tutorial on the first campaign map (GDD 5.2, 9.5; Level Flow - Map 1, wave 1: "place towers,
    // the day/night loop"). Runs once, the first time Ngoại ô (scene Outskirts) is played, and walks the first
    // night and day. Steps move on when the player really does the thing (selects a foundation, builds, starts
    // the day, clears it); only the purely informational steps have "Tiếp". Every panel has "Bỏ qua".
    //
    // Nothing in a scene or prefab refers to it: on every scene load it looks for a LevelRun and the LevelHud
    // and, on map 1 with the tutorial not yet seen, adds itself under the HUD canvas. It only reads the level
    // and the HUD; Esc/Space pause, Enter and every click keep working as before.
    public class TutorialDirector : MonoBehaviour
    {
        // The first campaign node in MainMenu loads this scene; its LevelDefinition asset has the same name.
        public const string FirstMapScene = "Outskirts";

        // Waits for the HUD's fade-in and the map's name banner before the first panel slides in.
        private const float StartDelay = 2.4f;
        private const float CloseSeconds = 0.3f;

        private enum Step
        {
            Welcome,
            PickPlot,
            PickStructure,
            Upgrade,
            Dawn,
            Day,
            NightAgain,
        }

        private const int StepCount = 7;

        private LevelHud hud;
        private LevelRun run;
        private TutorialOverlay overlay;
        private RectTransform buildBar;
        private RectTransform dawnButton;
        private RectTransform wallBar;
        private RectTransform resources;
        private Camera mapCamera;
        private Step step;
        private bool started;
        private bool finished;
        private bool dayPanelClosed;
        private bool panelOnRight;

        // ---------- replay ----------

        // Forgets that the tutorial was seen: it runs again the next time map 1 loads. For a future
        // "Xem hướng dẫn" toggle in the main menu (same as TutorialProgress.ResetTutorial()).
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
            if (mode != LoadSceneMode.Single || TutorialProgress.IsDone) return;

            LevelRun level = FindAnyObjectByType<LevelRun>();
            if (level == null || !IsFirstMap(level, scene)) return;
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

        private static bool IsFirstMap(LevelRun level, Scene scene) =>
            scene.name == FirstMapScene || (level.Definition != null && level.Definition.name == FirstMapScene);

        private void Init(LevelHud levelHud, LevelRun level)
        {
            this.hud = levelHud;
            this.run = level;
            this.overlay = this.gameObject.AddComponent<TutorialOverlay>();
            this.overlay.Build(levelHud);
            this.overlay.NextPressed += OnNext;
            this.overlay.SkipPressed += Finish;

            // Any of these may be missing in a hand-made scene; the step then shows its text without a pointer.
            HudBuildBar bar = levelHud.GetComponentInChildren<HudBuildBar>(true);
            this.buildBar = bar != null ? bar.PanelRect : null;
            HudDawn dawn = levelHud.GetComponentInChildren<HudDawn>(true);
            this.dawnButton = dawn != null ? dawn.ButtonRect : null;
            HudTopBar topBar = levelHud.GetComponentInChildren<HudTopBar>(true);
            Transform topRoot = topBar != null ? topBar.transform : levelHud.transform;
            this.wallBar = FindNamed(topRoot, "WallBar") ?? FindNamed(topRoot, "WallLabel");
            this.resources = FindNamed(topRoot, "Resources");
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
            // Won or lost: the end screen takes over, and the player has seen the loop.
            if (this.run.IsOver)
            {
                Finish();
                return;
            }

            this.overlay.SetVisible(this.started && !this.run.IsPaused && !this.hud.IsLeaving);
            if (!this.started) return;

            Step next = Advance(this.step);
            if (next != this.step) Enter(next);
            UpdatePointers();
        }

        // Where the player's own actions have taken the lesson. Doing a later thing early skips ahead, so
        // the tutorial never asks for something already done.
        private Step Advance(Step current)
        {
            bool day = this.run.Phase == LevelPhase.Day;
            switch (current)
            {
                case Step.Welcome:
                case Step.Upgrade:
                case Step.Dawn:
                    if (day) return Step.Day;
                    if (current == Step.Welcome && this.run.HasStructures) return Step.Upgrade;
                    return current;
                case Step.PickPlot:
                    if (day) return Step.Day;
                    if (this.run.HasStructures) return Step.Upgrade;
                    // Without a build bar to point at, this step's text covers picking the structure too.
                    if (EmptyPlotSelected() && this.buildBar != null) return Step.PickStructure;
                    return current;
                case Step.PickStructure:
                    if (day) return Step.Day;
                    if (this.run.HasStructures) return Step.Upgrade;
                    // Right click or a click on open ground closed the bar: back to choosing a foundation.
                    if (!EmptyPlotSelected()) return Step.PickPlot;
                    return current;
                case Step.Day:
                    return this.run.Phase == LevelPhase.Night ? Step.NightAgain : current;
                default:
                    return current;
            }
        }

        private void OnNext()
        {
            switch (this.step)
            {
                case Step.Welcome:
                    Enter(Advance(Step.PickPlot));
                    break;
                case Step.Upgrade:
                    Enter(Step.Dawn);
                    break;
                case Step.Day:
                    // The fight is the lesson now: the panel steps aside, the tutorial waits for the night.
                    this.dayPanelClosed = true;
                    this.overlay.HidePanel();
                    break;
                case Step.NightAgain:
                    Finish();
                    break;
            }
        }

        private void Enter(Step next)
        {
            this.step = next;
            HudHint.Suppressed = true;
            string counter = "HƯỚNG DẪN  ·  " + ((int)next + 1) + " / " + StepCount;
            LevelRun level = this.run;

            switch (next)
            {
                case Step.Welcome:
                    this.overlay.Show(counter, "BẢO VỆ DAWNHOLD",
                        "Dị Thể Sáp sẽ kéo tới <color=#f2a33a>tường thành</color>. Giữ tường đứng vững tới hết ngày "
                        + level.DayCount + " là thắng; tường sụp là thua.\n\n"
                        + "<color=#f2a33a>Ban đêm</color>: xây công trình.\n<color=#f2a33a>Ban ngày</color>: công trình tự chiến đấu.",
                        "TIẾP", this.panelOnRight);
                    break;
                case Step.PickPlot:
                    this.overlay.Show(counter, "CHỌN NỀN MÓNG",
                        "Bấm chuột trái vào một <color=#f2a33a>nền móng</color> có cắm cờ (vòng sáng trên bản đồ).\n"
                        + "Chuột phải để bỏ chọn.",
                        null, this.panelOnRight);
                    break;
                case Step.PickStructure:
                    this.overlay.Show(counter, "XÂY CÔNG TRÌNH",
                        "Chọn một công trình trên thanh xây. Số dưới tên là giá bằng <color=#f2a33a>tài nguyên</color> "
                        + "(đang có " + level.Resources + ", góc trên trái).\nRê chuột lên nút để xem công trình làm gì.",
                        null, this.panelOnRight);
                    break;
                case Step.Upgrade:
                    string research = level.Definition.ResearchNodes != null && level.Definition.ResearchNodes.Length > 0
                        ? "\nNút <color=#f2a33a>NGHIÊN CỨU</color> mở công trình mới bằng mẫu vật."
                        : "";
                    this.overlay.Show(counter, "NÂNG CẤP VÀ TƯỜNG THÀNH",
                        "Bấm vào công trình đã xây để <color=#f2a33a>nâng cấp</color> hoặc dỡ bỏ.\n"
                        + "Góc dưới trái: sửa và nâng tường thành.\nTất cả chỉ làm được vào ban đêm." + research,
                        "TIẾP", this.panelOnRight);
                    break;
                case Step.Dawn:
                    this.overlay.Show(counter, "ĐÓN BÌNH MINH",
                        "Xây thêm nếu còn tài nguyên. Sẵn sàng thì bấm <color=#f2a33a>ĐÓN BÌNH MINH</color> hoặc phím "
                        + "<color=#f2a33a>Enter</color> để bắt đầu ngày.\nDòng phía trên nút báo Dị Thể Sáp nào sẽ tới.",
                        null, this.panelOnRight);
                    break;
                case Step.Day:
                    this.dayPanelClosed = false;
                    this.overlay.Show(counter, "BAN NGÀY: PHÒNG THỦ",
                        "Công trình tự bắn Dị Thể Sáp trong tầm. Theo dõi máu <color=#f2a33a>tường thành</color> ở trên cùng.\n"
                        + "Hạ hết Dị Thể Sáp để qua ngày. Ban ngày không xây được.\n"
                        + "Nút ×2 tua nhanh, Esc hoặc Space để tạm dừng.",
                        "TIẾP", this.panelOnRight);
                    break;
                case Step.NightAgain:
                    this.overlay.Show(counter, "ĐÊM XUỐNG",
                        "Giữ được một ngày, bạn nhận thêm <color=#f2a33a>tài nguyên</color>. Mỗi đêm: xây thêm, nâng cấp, "
                        + "sửa tường rồi lại Đón bình minh.\n\nTrụ vững tới hết ngày " + level.DayCount + ". Chúc may mắn!",
                        "XONG", this.panelOnRight);
                    break;
            }
        }

        private void UpdatePointers()
        {
            RectTransform target = null;
            this.overlay.BeginRings();
            switch (this.step)
            {
                case Step.PickPlot:
                    RingPlots(empty: true);
                    break;
                case Step.PickStructure:
                    target = this.buildBar;
                    break;
                case Step.Upgrade:
                    RingPlots(empty: false);
                    break;
                case Step.Dawn:
                    target = this.dawnButton;
                    break;
                case Step.Day:
                    if (!this.dayPanelClosed) target = this.wallBar;
                    break;
                case Step.NightAgain:
                    target = this.resources;
                    break;
            }
            this.overlay.EndRings();
            this.overlay.Point(target);
        }

        private void RingPlots(bool empty)
        {
            foreach (BuildPlot plot in this.run.Plots)
            {
                if (plot != null && plot.IsEmpty == empty) this.overlay.Ring(plot.transform.position, this.mapCamera);
            }
        }

        private bool EmptyPlotSelected()
        {
            PlotSelector selector = this.hud.Selector;
            return selector != null && selector.Selected != null && selector.Selected.IsEmpty;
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

        private void Finish()
        {
            if (this.finished) return;
            this.finished = true;
            TutorialProgress.MarkDone();
            HudHint.Suppressed = false;
            if (this.overlay != null)
            {
                this.overlay.HidePanel();
                this.overlay.Point(null);
                this.overlay.BeginRings();
                this.overlay.EndRings();
                this.overlay.SetVisible(false);
            }
            StartCoroutine(Close());
        }

        private IEnumerator Close()
        {
            yield return new WaitForSecondsRealtime(CloseSeconds);
            Destroy(this.gameObject);
        }

        private static RectTransform FindNamed(Transform root, string name)
        {
            if (root == null) return null;
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name) return child as RectTransform;
            }
            return null;
        }
    }
}
