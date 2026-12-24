using System.Collections;
using GuardianOfDawn.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GuardianOfDawn.UI
{
    // The root of the in-level HUD (GDD 9.1, 9.2), the Level HUD prefab. Each part of the HUD is its own
    // component on a child (HudTopBar, HudBuildBar, HudTowerPanel, HudWallPanel, HudDawn, HudResearch,
    // HudBanner, HudPauseMenu, HudEndScreen, ScreenFade...); this one finds the level for them, handles the
    // keyboard, and tells the player when the phase changes. Left empty, the level links are found in the
    // scene when it starts.
    public class LevelHud : MonoBehaviour
    {
        [SerializeField] private LevelRun run;
        [SerializeField] private PlotSelector selector;
        [SerializeField] private SquadCommand squads;
        [SerializeField] private string menuScene = "MainMenu";

        private HudBanner banner;
        private HudPauseMenu pauseMenu;
        private HudEndScreen endScreen;
        private HudVictoryRewards rewards;
        private HudDawn dawn;
        private ScreenFade fade;
        private LevelMusic music;
        private CampaignEnding ending;
        private bool leaving;

        public LevelRun Run => this.run != null ? this.run : (this.run = FindAnyObjectByType<LevelRun>());
        public PlotSelector Selector => this.selector != null ? this.selector : (this.selector = FindAnyObjectByType<PlotSelector>());
        public SquadCommand Squads => this.squads != null ? this.squads : (this.squads = FindAnyObjectByType<SquadCommand>());
        public bool IsLeaving => this.leaving;
        // Set by the tutorial while a step asks for something else: Enter does not start the day.
        public bool DawnKeyLocked { get; set; }

        private void Awake()
        {
            this.banner = GetComponentInChildren<HudBanner>(true);
            this.pauseMenu = GetComponentInChildren<HudPauseMenu>(true);
            this.endScreen = GetComponentInChildren<HudEndScreen>(true);
            this.dawn = GetComponentInChildren<HudDawn>(true);
            this.fade = GetComponentInChildren<ScreenFade>(true);

            // Every HUD button clicks. Buttons copied from a template later (build bar, research rows)
            // carry the component over from it.
            foreach (UnityEngine.UI.Button button in GetComponentsInChildren<UnityEngine.UI.Button>(true))
            {
                if (button.GetComponent<ButtonSound>() == null) button.gameObject.AddComponent<ButtonSound>();
            }

            this.music = GetComponentInChildren<LevelMusic>(true);
            if (this.music == null)
            {
                var holder = new GameObject("Music");
                holder.transform.SetParent(this.transform, false);
                this.music = holder.AddComponent<LevelMusic>();
            }

            // The new-wax card builds itself (copying the pause menu's frame and button), so the prefab is unchanged.
            // A demo opens it from its own list only (HudDemo).
            if (GetComponentInChildren<HudWaxIntro>(true) == null)
            {
                var intro = new GameObject("WaxIntro", typeof(RectTransform));
                intro.transform.SetParent(this.transform, false);
                intro.AddComponent<HudWaxIntro>();
            }
            // So is the reward card a won campaign map shows over the end screen.
            this.rewards = GetComponentInChildren<HudVictoryRewards>(true);
            if (this.rewards == null)
            {
                var part = new GameObject("VictoryRewards", typeof(RectTransform));
                part.transform.SetParent(this.transform, false);
                this.rewards = part.AddComponent<HudVictoryRewards>();
            }
            // So does the campaign's ending, played when the last map is won.
            if (CampaignSave.IsFinalMap(SceneManager.GetActiveScene().name)) this.ending = AddEnding();
            if (this.Run.IsDemo)
            {
                var demo = new GameObject("Demo", typeof(RectTransform));
                demo.transform.SetParent(this.transform, false);
                demo.AddComponent<HudDemo>();
            }
        }

        private void OnEnable()
        {
            this.Run.PhaseChanged += OnPhaseChanged;
            this.Run.WaveStarted += OnWaveStarted;
            if (this.Run.Storm != null) this.Run.Storm.Marked += OnStormMarked;
        }

        private void OnDisable()
        {
            if (this.run == null) return;
            this.run.PhaseChanged -= OnPhaseChanged;
            this.run.WaveStarted -= OnWaveStarted;
            if (this.run.Storm != null) this.run.Storm.Marked -= OnStormMarked;
        }

        private IEnumerator Start()
        {
            if (this.fade != null) yield return this.fade.FadeIn();
            ShowBanner(this.Run.Definition.DisplayName.ToUpperInvariant(), this.Run.IsTutorial
                ? "Huấn luyện · Làm theo bảng hướng dẫn"
                : this.Run.IsDemo ? "Demo · Phòng tuyến đã sẵn sàng, bấm đón bình minh"
                : "Đêm đầu tiên · Xây phòng tuyến rồi đón bình minh");
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && !this.Run.IsOver && !this.leaving)
            {
                if (keyboard.escapeKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
                {
                    SetPaused(!this.Run.IsPaused);
                }
                else if (keyboard.enterKey.wasPressedThisFrame && !this.DawnKeyLocked && this.Run.CanBuild && !this.Run.IsPaused && this.dawn != null)
                {
                    this.dawn.TryBeginDay();
                }
            }
            // Mouse-only UI (GDD 9.3): a clicked button must not stay selected, or Enter and Space would press it again.
            EventSystem current = EventSystem.current;
            if (current != null && current.currentSelectedGameObject != null) current.SetSelectedGameObject(null);
        }

        public void ShowBanner(string title, string subtitle)
        {
            if (this.banner != null) this.banner.Show(title, subtitle);
        }

        public void SetPaused(bool paused)
        {
            if (this.Run.IsOver || this.leaving) return;
            this.Run.SetPaused(paused);
            if (this.pauseMenu != null) this.pauseMenu.Show(paused);
        }

        public void Restart() => Leave(SceneManager.GetActiveScene().name);

        public void ToMenu() => Leave(this.menuScene);

        // Ends the tutorial (finished or skipped) and loads the same map again: LevelRun now plays the real level.
        public void PlayRealMap()
        {
            if (this.leaving) return;
            if (DemoMode.IsTutorial) DemoMode.Begin();
            else TutorialProgress.MarkDone();
            Restart();
        }

        // The campaign map after this one, if it is in the build; empty on the last map and outside the campaign.
        public string NextMapScene
        {
            get
            {
                string next = CampaignSave.NextAfter(SceneManager.GetActiveScene().name);
                return !string.IsNullOrEmpty(next) && Application.CanStreamedLevelBeLoaded(next) ? next : "";
            }
        }

        // After a win: straight on to the next campaign map (LevelRun already saved the progress and the squads).
        public void NextMap()
        {
            string next = this.NextMapScene;
            if (string.IsNullOrEmpty(next)) Restart();
            else Leave(next);
        }

        private void Leave(string scene)
        {
            if (this.leaving) return;
            this.leaving = true;
            this.music.Stop();
            if (this.ending != null) this.ending.StopMusic();
            StartCoroutine(LeaveRoutine(scene));
        }

        private IEnumerator LeaveRoutine(string scene)
        {
            if (this.fade != null) yield return this.fade.FadeOut();
            SceneManager.LoadScene(scene);
        }

        // ---------- what the player is told when the level moves on ----------

        private void OnPhaseChanged(LevelPhase phase)
        {
            LevelRun level = this.Run;
            switch (phase)
            {
                case LevelPhase.Day:
                    UiAudio.Play(UiCue.Dawn);
                    string title = level.Definition.Days[level.Day - 1].title;
                    string subtitle = string.IsNullOrEmpty(title)
                        ? "Ngày " + level.Day + " / " + level.DayCount + " · Dị Thể Sáp đang tới"
                        : title;
                    // GDD 4.4: the dawn siren warns of today's storm (which structures is not known yet).
                    if (level.StormToday) subtitle += " · Cảnh báo: bão mặt trời hôm nay";
                    ShowBanner("BÌNH MINH", subtitle);
                    break;
                case LevelPhase.Night:
                    UiAudio.Play(UiCue.DayCleared);
                    ShowBanner("ĐÊM XUỐNG", "Đã giữ được ngày " + (level.Day - 1) + " · Thưởng " + level.Definition.ClearBonus(level.Day - 1) + " tài nguyên"
                        + (level.LastWallHeal > 0 ? " · Tường hồi " + level.LastWallHeal + " máu" : ""));
                    break;
                case LevelPhase.Won when level.IsDemo:
                    UiAudio.Play(UiCue.Victory);
                    // Straight to the cure item (no story scene in a demo), then as in a real win: the reward card over
                    // the end screen, or the ending. NextMap stays in demo mode, so it leads to the next map's demo.
                    this.Selector.Select(null);
                    int demoKills = level.Kills;
                    string demoBody = level.Definition.DisplayName + ": hạ " + level.Kills + " Dị Thể Sáp.\nChế độ demo không lưu tiến trình.";
                    ShowCureItem(() =>
                    {
                        if (this.ending != null)
                        {
                            this.ending.Play("DEMO KẾT THÚC  ·  TRẬN CUỐI: HẠ " + demoKills + " DỊ THỂ SÁP  ·  KHÔNG LƯU TIẾN TRÌNH");
                            return;
                        }
                        ShowEnd("DEMO KẾT THÚC", demoBody, DemoLibrary.Find(this.NextMapScene) != null);
                        if (this.rewards != null) this.rewards.Show();
                    });
                    break;
                case LevelPhase.Won when level.IsTutorial:
                    // The tutorial counts as seen once won, even if the player leaves from here for the menu.
                    if (!DemoMode.IsTutorial) TutorialProgress.MarkDone();
                    string preview = level.Definition.RealMapPreview;
                    ShowEnd("HUẤN LUYỆN HOÀN TẤT", "Bạn đã giữ vững " + level.DayCount + " ngày huấn luyện và hạ " + level.Kills + " Dị Thể Sáp.\n"
                        + (string.IsNullOrEmpty(preview) ? "Trận thật bắt đầu ngay sau đây." : "Trận thật: " + preview),
                        DemoMode.IsTutorial ? "XEM DEMO BẢN ĐỒ 1" : "VÀO TRẬN THẬT", PlayRealMap);
                    break;
                case LevelPhase.Won when this.ending != null:
                    // The last map won: the campaign ends with "Bình Minh Trở Lại" (it plays its own sounds).
                    this.Selector.Select(null);
                    if (this.pauseMenu != null) this.pauseMenu.Show(false);
                    int finalKills = level.Kills;
                    int finalParts = level.PartsEarned;
                    // The map's story scene first (GDD 7.6), then the ending.
                    AfterStory(() => this.ending.Play("CHIẾN DỊCH HOÀN TẤT  ·  TRẬN CUỐI: HẠ " + finalKills + " DỊ THỂ SÁP"
                        + (finalParts > 0 ? "  ·  +" + finalParts + " LINH KIỆN" : "") + "  ·  ĐÃ LƯU TIẾN TRÌNH"));
                    break;
                case LevelPhase.Won:
                    UiAudio.Play(UiCue.Victory);
                    string reward = level.Definition.Reward;
                    bool campaign = CampaignSave.IsCampaignMap(SceneManager.GetActiveScene().name);
                    string next = this.NextMapScene;
                    // The win is the checkpoint (LevelRun wrote it before this event), so the player is told it is safe.
                    string saved = !campaign ? "" : string.IsNullOrEmpty(next) ? "\nĐã lưu tiến trình · Chiến dịch hoàn tất." : "\nĐã lưu tiến trình · Bản đồ tiếp theo đã mở.";
                    // The towers the next map adds, and what they are for, so the player can plan before going on.
                    string towers = campaign ? TowerUnlocks.NextMapLine(SceneManager.GetActiveScene().name) : "";
                    string wonBody = level.Definition.DisplayName + " đứng vững sau " + level.DayCount + " ngày.\nĐã hạ " + level.Kills + " Dị Thể Sáp."
                        + (string.IsNullOrEmpty(reward) ? "" : "\nNhận nguyên liệu: " + reward)
                        + (string.IsNullOrEmpty(towers) ? "" : "\n<color=#8ff07a>Mở khóa tháp mới: " + towers + "</color>")
                        + (campaign ? AbilityLine(SceneManager.GetActiveScene().name) : "")
                        + PartsLine(level) + saved;
                    bool offerNext = !string.IsNullOrEmpty(next);
                    // The map's story scene first (GDD 7.6), if it has one, then the end screen, with the reward card
                    // of the next map's new towers over it ("TIẾP TỤC" leaves the end screen).
                    this.Selector.Select(null);
                    AfterStory(() =>
                    {
                        ShowEnd("BÌNH MINH ĐÃ QUA", wonBody, offerNext);
                        if (campaign && this.rewards != null) this.rewards.Show();
                    });
                    break;
                case LevelPhase.Lost:
                    UiAudio.Play(UiCue.Defeat);
                    ShowEnd("DAWNHOLD ĐÃ THẤT THỦ", "Tường thành sụp đổ ở ngày " + level.Day + " / " + level.DayCount + ".\nĐã hạ " + level.Kills + " Dị Thể Sáp."
                        + (level.IsTutorial ? "\nChơi lại để hoàn tất huấn luyện." : "") + PartsLine(level));
                    break;
            }
        }

        // The linh kiện the run paid (TowerWorkshop), won or lost, and what they are for.
        private static string PartsLine(LevelRun level) =>
            level.PartsEarned <= 0 ? "" : "\n<color=#f2a33a>+" + level.PartsEarned + " linh kiện (có " + TowerWorkshop.Load().parts
                + ") · mở cấp tháp và lính ở Bộ sưu tập</color>";

        // The support ability this map's win opens (AbilityUnlocks), if any.
        private static string AbilityLine(string scene)
        {
            int map = TowerUnlocks.MapNumber(scene);
            if (map == AbilityUnlocks.MassHealAfterMap)
                return "\n<color=#6df08a>Mở khóa kỹ năng: Hồi máu toàn quân (U) · hồi đầy máu mọi đội lính, 3 phút một lần</color>";
            if (map == AbilityUnlocks.TowerShieldAfterMap)
                return "\n<color=#7cd4ff>Mở khóa kỹ năng: Khiên cầu (I) · mọi công trình miễn sát thương 60 giây, 3 phút một lần</color>";
            return "";
        }

        // Plays the story scene of this map (StoryLibrary) over the HUD, under the screen fade, then shows the
        // cure item the map gives, then `then`; a map without one of them goes straight on.
        private void AfterStory(System.Action then)
        {
            StoryScene story = StoryLibrary.AfterMap(SceneManager.GetActiveScene().name);
            StoryPlayer player = StoryPlayer.Play(this.transform, story, this.transform, () => ShowCureItem(then));
            if (player != null && this.fade != null && this.fade.transform.parent == this.transform)
            {
                player.transform.SetSiblingIndex(this.fade.transform.GetSiblingIndex());
            }
        }

        // The cure item this map gives (CureMaterials), full screen over the HUD and under the screen fade, then `then`.
        public void ShowCureItem(System.Action then)
        {
            CureItemScreen item = CureItemScreen.Play(this.transform, CureMaterials.ForScene(SceneManager.GetActiveScene().name),
                this.transform, ButtonTemplate(), then);
            if (item != null && this.fade != null && this.fade.transform.parent == this.transform)
            {
                item.transform.SetSiblingIndex(this.fade.transform.GetSiblingIndex());
            }
        }

        // The pause menu's button, which the screens built at runtime copy.
        private UnityEngine.UI.Button ButtonTemplate()
        {
            Transform resume = this.pauseMenu != null ? this.pauseMenu.transform.Find("Panel/Box/ResumeButton") : null;
            return resume != null ? resume.GetComponent<UnityEngine.UI.Button>() : null;
        }

        // The ending, over every other panel and under the screen fade (so leaving still fades to black), its
        // buttons copied from the pause menu's.
        private CampaignEnding AddEnding()
        {
            var go = new GameObject("Ending", typeof(RectTransform));
            go.transform.SetParent(this.transform, false);
            if (this.fade != null && this.fade.transform.parent == this.transform) go.transform.SetSiblingIndex(this.fade.transform.GetSiblingIndex());
            var created = go.AddComponent<CampaignEnding>();
            created.Setup(this.transform, ButtonTemplate(),
                new CampaignEnding.Choice("ReplayButton", "CHƠI LẠI BẢN ĐỒ", Restart),
                new CampaignEnding.Choice("MenuButton", "VỀ MENU", ToMenu));
            return created;
        }

        private void ShowEnd(string title, string body, bool offerNextMap = false)
        {
            this.Selector.Select(null);
            if (this.pauseMenu != null) this.pauseMenu.Show(false);
            if (this.endScreen != null) this.endScreen.Show(title, body, offerNextMap);
        }

        private void ShowEnd(string title, string body, string actionLabel, System.Action action)
        {
            this.Selector.Select(null);
            if (this.pauseMenu != null) this.pauseMenu.Show(false);
            if (this.endScreen != null) this.endScreen.ShowWithAction(title, body, actionLabel, action);
        }

        // Each wave after the first is announced (the first comes with the dawn banner).
        private void OnWaveStarted(int wave)
        {
            if (wave < 2) return;
            if (this.Run.IsDemo)
            {
                UiAudio.Play(UiCue.Dawn);
                ShowBanner("TỔNG LỰC", "Tất cả Dị Thể Sáp cùng tràn tới");
                return;
            }
            ShowBanner("ĐỢT " + wave + " / " + this.Run.WaveCount, wave == this.Run.WaveCount ? "Đợt cuối của ngày · Dị Thể Sáp đang tới" : "Dị Thể Sáp đang tới");
        }

        private void OnStormMarked(System.Collections.Generic.IReadOnlyList<Structure> targets)
        {
            if (targets.Count == 0) return;
            UiAudio.Play(UiCue.StormWarning);
            ShowBanner("BÃO MẶT TRỜI", "Sét đánh xuống công trình có vòng đỏ sau "
                + Mathf.RoundToInt(this.Run.Definition.StormWarningSeconds) + " giây · Trúng 2 lần thì nổ · Cột thu sáng hút được tia");
        }
    }
}
