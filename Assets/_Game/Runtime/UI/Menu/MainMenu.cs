using System;
using System.Collections;
using System.Collections.Generic;
using GuardianOfDawn.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GuardianOfDawn.UI
{
    public enum MenuScreen
    {
        Main,
        Settings,
        CampaignMap,
        Collection,
    }

    // The main menu (GDD 9.2): Tiếp tục, Chiến dịch mới, Bộ sưu tập, Hướng dẫn, Cài đặt, Thoát. "Chiến dịch mới" opens the campaign map (UI-02).
    // "Tiếp tục" only shows when a campaign save exists (CampaignSave) and goes to the map the campaign is at.
    // On the campaign map, cleared maps read "ĐÃ QUA" and the next map is open; picking map 1 again while a
    // campaign is saved starts a new one (its card says so). Every screen change crosses a short fade,
    // and all timing runs on unscaled time so the menu still works when the game is paused.
    public class MainMenu : MonoBehaviour
    {
        // CampaignSave writes this key when a campaign map starts or is won.
        public const string SaveKey = CampaignSave.SaveKey;

        // One map pinned on the campaign map. The scene builder fills these from Assets/Art/Maps.
        [Serializable]
        public class LevelEntry
        {
            public int number;
            public string label = "";
            // Scene name to load; empty when the map has no scene built yet.
            public string scene = "";
            public UnityEngine.UI.Button button;
            // Line under the card: day count when playable, otherwise why it can't be opened.
            public TMP_Text status;
        }

        [Header("Main screen")]
        [SerializeField] private CanvasGroup mainGroup;
        [SerializeField] private UnityEngine.UI.Button continueButton;
        [SerializeField] private UnityEngine.UI.Button newCampaignButton;
        [SerializeField] private UnityEngine.UI.Button collectionButton;
        [SerializeField] private UnityEngine.UI.Button tutorialButton;
        [SerializeField] private UnityEngine.UI.Button settingsButton;
        [SerializeField] private UnityEngine.UI.Button quitButton;
        [SerializeField] private TMP_Text progressLabel;
        [SerializeField] private TMP_Text versionLabel;

        [Header("Settings screen")]
        [SerializeField] private CanvasGroup settingsGroup;
        // The volume sliders look after themselves (VolumeSlider).
        [SerializeField] private UnityEngine.UI.Toggle fullscreenToggle;
        [SerializeField] private UnityEngine.UI.Button backButton;

        [Header("Campaign map screen")]
        [SerializeField] private CanvasGroup campaignGroup;
        [SerializeField] private UnityEngine.UI.Button campaignBackButton;
        [SerializeField] private LevelEntry[] levels = new LevelEntry[0];
        // Development only: every built map is open. Off (the default, and the real build), the cleared maps and the
        // first map not cleared yet are open, in campaign order (CampaignSave). Was "unlockAllLevels" (on by default):
        // renamed so a menu still holding the old value starts locked.
        [SerializeField] private bool openEveryMap = false;

        [Header("Collection screen")]
        // Every structure and squad with its stats by level (CollectionScreen). Empty: the button is hidden.
        [SerializeField] private CanvasGroup collectionGroup;
        [SerializeField] private UnityEngine.UI.Button collectionBackButton;

        [Header("Transitions")]
        [SerializeField] private CanvasGroup fade;
        [SerializeField, Min(0f)] private float fadeSeconds = 0.3f;
        [SerializeField, Min(0f)] private float panelSeconds = 0.12f;

        [Header("Music")]
        // The menu theme. Leaving the menu fades it out; the scene changes once both fades are done.
        [SerializeField] private MusicPlayer music;
        [SerializeField, Min(0f)] private float musicFadeOutSeconds = 0.8f;

        [Header("Flow")]
        // Fallback only: the scene "Tiếp tục" and "Chiến dịch mới" open when the saved or first campaign map isn't in the build.
        [SerializeField] private string gameplayScene = "Harbor";

        private bool busy;
        // The campaign map's demo switch, made at load from the back button so the scene is unchanged.
        private TMP_Text demoLabel;
        private readonly Dictionary<LevelEntry, string> statusTexts = new Dictionary<LevelEntry, string>();

        // The photo of a map not reached yet: darkened and cooled toward the night, but not see-through.
        private static readonly Color LockedPhoto = new Color(0.36f, 0.37f, 0.44f, 1f);

        public MenuScreen Screen { get; private set; } = MenuScreen.Main;
        public static bool HasSave => CampaignSave.HasSave;

        private void Awake()
        {
            this.continueButton.gameObject.SetActive(HasSave);
            this.progressLabel.gameObject.SetActive(true);
            // Without a save the label keeps the builder's "no campaign saved" line; with one it shows how far it got.
            if (HasSave) this.progressLabel.text = "CHIẾN DỊCH ĐÃ LƯU · ĐÃ QUA " + this.ClearedInOrder() + " / " + this.CampaignOrder().Count + " BẢN ĐỒ";
            this.versionLabel.text = "v" + Application.version;
            this.AddPartsBadges();

            this.continueButton.onClick.AddListener(this.StartGame);
            if (this.campaignGroup != null) this.newCampaignButton.onClick.AddListener(this.OpenCampaignMap);
            else this.newCampaignButton.onClick.AddListener(this.StartNewCampaign);
            this.settingsButton.onClick.AddListener(this.OpenSettings);
            if (this.tutorialButton != null) this.tutorialButton.onClick.AddListener(this.PlayTutorial);
            if (this.collectionButton != null)
            {
                this.collectionButton.gameObject.SetActive(this.collectionGroup != null);
                this.collectionButton.onClick.AddListener(this.OpenCollection);
            }
            if (this.collectionBackButton != null) this.collectionBackButton.onClick.AddListener(this.CloseCollection);
            this.quitButton.onClick.AddListener(this.Quit);
            this.backButton.onClick.AddListener(this.CloseSettings);
            if (this.campaignBackButton != null) this.campaignBackButton.onClick.AddListener(this.CloseCampaignMap);
            DemoMode.End();
            this.SetUpLevels();
            this.AddDemoSwitch();

            this.fullscreenToggle.SetIsOnWithoutNotify(UnityEngine.Screen.fullScreen);
            this.fullscreenToggle.onValueChanged.AddListener(this.OnFullscreenChanged);

            SetGroup(this.mainGroup, 1f, true);
            SetGroup(this.settingsGroup, 0f, false);
            this.settingsGroup.gameObject.SetActive(false);
            if (this.campaignGroup != null)
            {
                SetGroup(this.campaignGroup, 0f, false);
                this.campaignGroup.gameObject.SetActive(false);
            }
            if (this.collectionGroup != null)
            {
                SetGroup(this.collectionGroup, 0f, false);
                this.collectionGroup.gameObject.SetActive(false);
            }
        }

        // A map is playable when it has a scene that is in the build list and the campaign has reached it: every
        // cleared map, plus the first built map not cleared yet (all of them with openEveryMap). Locked maps
        // stay visible but dimmed. A card that isn't cleared keeps the builder's day count as its status.
        private void SetUpLevels()
        {
            CampaignSave.Progress progress = CampaignSave.Load();
            bool hasSave = HasSave;
            string firstMap = this.FirstCampaignMap();
            bool reached = true;
            foreach (LevelEntry entry in this.levels)
            {
                if (entry.button == null) continue;
                bool built = !string.IsNullOrEmpty(entry.scene) && Application.CanStreamedLevelBeLoaded(entry.scene);
                bool cleared = progress.IsCleared(entry.scene);
                bool open = built && (this.openEveryMap || reached || cleared);
                if (built && !cleared) reached = false;

                SetCardOpen(entry, open);
                if (entry.status != null)
                {
                    if (!open) entry.status.text = built ? "CHƯA MỞ KHÓA" : "CHƯA DỰNG";
                    // Picking map 1 with a campaign saved wipes it (PickLevel), so the card warns before the click.
                    else if (hasSave && entry.scene == firstMap) entry.status.text = "BẮT ĐẦU LẠI";
                    else if (cleared) entry.status.text = "ĐÃ QUA";
                }

                string scene = entry.scene;
                entry.button.onClick.AddListener(() => this.PickLevel(scene));
                this.openCards[entry] = open;
                if (entry.status != null) this.statusTexts[entry] = entry.status.text;
            }
        }

        private readonly Dictionary<LevelEntry, bool> openCards = new Dictionary<LevelEntry, bool>();

        private static void SetCardOpen(LevelEntry entry, bool open)
        {
            entry.button.interactable = open;
            // Locked cards stay solid but go dark grey: a see-through card melts into the painted map behind.
            var group = entry.button.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = 1f;
            if (entry.button.targetGraphic != null) entry.button.targetGraphic.color = open ? Color.white : LockedPhoto;
        }

        // ---------- demo mode ----------

        // "CHẾ ĐỘ DEMO" on the campaign map: while it is on, each card opens that map's demo (DemoMode).
        private void AddDemoSwitch()
        {
            if (this.campaignBackButton == null || DemoLibrary.Instance == null) return;
            this.savedLine = this.progressLabel.text;
            this.demoLabel = CampaignButton("DemoSwitch", "", 60f, 380f, this.ToggleDemo).GetComponentInChildren<TMP_Text>(true);
            // What comes before map 1 in a new campaign, each on its own button.
            this.demoExtras.Add(CampaignButton("DemoTutorial", "HƯỚNG DẪN", 456f, 240f, this.PlayTutorial));
            this.demoExtras.Add(CampaignButton("DemoFilm", "PHIM MỞ ĐẦU", 712f, 260f, () => this.PlayOpeningThen(() => { })));
            this.ShowDemo();
        }

        private string savedLine;
        private readonly List<UnityEngine.UI.Button> demoExtras = new List<UnityEngine.UI.Button>();

        // A copy of the back button in the row under the campaign map's title, `right` from the screen's edge.
        private UnityEngine.UI.Button CampaignButton(string name, string label, float right, float width, UnityEngine.Events.UnityAction action)
        {
            UnityEngine.UI.Button button = Instantiate(this.campaignBackButton, this.campaignBackButton.transform.parent);
            button.name = name;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => { if (!this.busy) action(); });
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-right, -112f);
            rect.sizeDelta = new Vector2(width, 64f);
            button.GetComponentInChildren<TMP_Text>(true).text = label;
            return button;
        }

        public void ToggleDemo()
        {
            if (this.busy) return;
            DemoMode.Armed = !DemoMode.Armed;
            this.ShowDemo();
            TowerWorkshop.Refresh();
        }

        private void ShowDemo()
        {
            bool on = DemoMode.Armed;
            if (this.demoLabel != null) this.demoLabel.text = on ? "CHẾ ĐỘ DEMO: BẬT" : "CHẾ ĐỘ DEMO: TẮT";
            foreach (UnityEngine.UI.Button extra in this.demoExtras) extra.gameObject.SetActive(on);
            this.progressLabel.text = on ? "CHẾ ĐỘ DEMO ĐANG BẬT · KHÔNG LƯU TIẾN TRÌNH" : this.savedLine;
            foreach (KeyValuePair<LevelEntry, bool> card in this.openCards)
            {
                LevelEntry entry = card.Key;
                bool demo = on && HasDemo(entry.scene);
                SetCardOpen(entry, on ? demo : card.Value);
                if (entry.status != null) entry.status.text = demo ? "XEM DEMO" : this.statusTexts[entry];
            }
        }

        private static bool HasDemo(string scene) => DemoLibrary.Find(scene) != null && Application.CanStreamedLevelBeLoaded(scene);

        // A card on the campaign map was clicked. Map 1 starts a new campaign (progress and squads forgotten),
        // and always in the same order: the opening film (skippable), then the tutorial, then the real map.
        // Any other open map is played inside the saved campaign, so replaying a cleared map never wipes anything.
        private void PickLevel(string scene)
        {
            if (this.busy || string.IsNullOrEmpty(scene)) return;
            // A demo never touches the campaign: before the map 1 check, which would start a new one.
            if (DemoMode.Armed)
            {
                if (!HasDemo(scene)) return;
                DemoMode.Begin();
                this.StartLevel(scene);
                return;
            }
            if (scene == this.FirstCampaignMap())
            {
                this.StartFromTheOpening(scene);
                return;
            }
            this.StartLevel(scene);
        }

        // "HƯỚNG DẪN": the tutorial level on map 1, whether or not it was done before. The campaign save is not
        // touched; finishing it leads on to map 1's real level.
        public void PlayTutorial()
        {
            if (this.busy) return;
            string first = this.FirstCampaignMap();
            if (string.IsNullOrEmpty(first) || !Application.CanStreamedLevelBeLoaded(first)) return;
            if (DemoMode.Armed) DemoMode.BeginTutorial();
            else TutorialProgress.ResetTutorial();
            this.StartLevel(first);
        }

        // "Chiến dịch mới" when the scene has no campaign map screen: a fresh campaign from the first map.
        public void StartNewCampaign()
        {
            if (this.busy) return;
            DemoMode.Armed = false;
            this.StartFromTheOpening(Loadable(this.FirstCampaignMap(), this.gameplayScene));
        }

        // A new campaign on `first`: the save is wiped and the tutorial set to play again (map 1 loads its guided
        // version until the tutorial is done), then the opening film plays and the map loads.
        private void StartFromTheOpening(string first)
        {
            CampaignSave.StartNew();
            TutorialProgress.ResetTutorial();
            this.PlayOpeningThen(() => this.StartLevel(first));
        }

        // A new campaign opens on its story scene (GDD 7.6: the catastrophe, Dawnhold, the expedition), over
        // the whole menu; the menu takes no clicks meanwhile. Straight on if there is none.
        private void PlayOpeningThen(Action then)
        {
            StoryScene opening = StoryLibrary.OpeningScene;
            Canvas canvas = this.mainGroup != null ? this.mainGroup.GetComponentInParent<Canvas>(true) : null;
            if (opening == null || canvas == null)
            {
                then();
                return;
            }
            this.busy = true;
            StoryPlayer.Play(canvas.rootCanvas.transform, opening, this.mainGroup.transform, () =>
            {
                this.busy = false;
                then();
            });
        }

        // The campaign's scenes in order: the cards' scenes when the menu has them (the builder writes them
        // in campaign order), otherwise CampaignSave's list.
        private IReadOnlyList<string> CampaignOrder()
        {
            var order = new List<string>();
            foreach (LevelEntry entry in this.levels)
            {
                if (entry != null && !string.IsNullOrEmpty(entry.scene)) order.Add(entry.scene);
            }
            return order.Count > 0 ? order : CampaignSave.Campaign;
        }

        private string FirstCampaignMap()
        {
            IReadOnlyList<string> order = this.CampaignOrder();
            return order.Count > 0 ? order[0] : "";
        }

        private int ClearedInOrder()
        {
            CampaignSave.Progress progress = CampaignSave.Load();
            int count = 0;
            foreach (string scene in this.CampaignOrder())
            {
                if (progress.IsCleared(scene)) count++;
            }
            return count;
        }

        private static string Loadable(string scene, string fallback) =>
            !string.IsNullOrEmpty(scene) && Application.CanStreamedLevelBeLoaded(scene) ? scene : fallback;

        private IEnumerator Start()
        {
            this.busy = true;
            // Coming back from a map, the gates that brought the player here are still opening: the menu waits
            // for them, no fade. The game starting up just fades in (no loading gates).
            if (GateTransition.Busy)
            {
                SetGroup(this.fade, 0f, false);
                while (GateTransition.Busy) yield return null;
                this.busy = false;
                yield break;
            }
            this.fade.gameObject.SetActive(true);
            SetGroup(this.fade, 1f, true);
            yield return this.Tween(this.fade, 1f, 0f, this.fadeSeconds);
            SetGroup(this.fade, 0f, false);
            this.busy = false;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
            // A story scene takes Escape for nothing (it has its own skip).
            if (StoryPlayer.Showing != null) return;
            // The ending replayed from the collection screen closes first.
            if (CampaignEnding.Showing != null)
            {
                CampaignEnding.Showing.Close();
                return;
            }
            if (this.Screen == MenuScreen.Settings) this.CloseSettings();
            else if (this.Screen == MenuScreen.CampaignMap) this.CloseCampaignMap();
            else if (this.Screen == MenuScreen.Collection) this.CloseCollection();
        }

        // "Tiếp tục": the map the saved campaign is at (CampaignSave.ContinueScene).
        public void StartGame()
        {
            if (this.busy) return;
            // The real campaign: what it earns is saved.
            DemoMode.Armed = false;
            this.StartLevel(Loadable(CampaignSave.ContinueScene(this.CampaignOrder()), this.gameplayScene));
        }

        public void StartLevel(string scene)
        {
            if (this.busy || string.IsNullOrEmpty(scene))
            {
                return;
            }
            // Into a map through Dawnhold's gates (GateTransition); the menu theme fades out under the slam.
            this.busy = true;
            if (this.music != null && this.music.IsPlaying) this.music.FadeOut(this.musicFadeOutSeconds);
            GateTransition.LoadScene(scene);
        }

        public void OpenCampaignMap()
        {
            if (this.busy || this.Screen != MenuScreen.Main || this.campaignGroup == null)
            {
                return;
            }
            this.Screen = MenuScreen.CampaignMap;
            // Through the war room's iris (IrisTransition): the map is swapped in behind the shut blades and
            // settles in from a slight zoom as they open. A plain fade when the iris cannot run.
            this.busy = true;
            bool covered = IrisTransition.Cover(
                onClosed: () =>
                {
                    SetGroup(this.mainGroup, 0f, false);
                    this.mainGroup.gameObject.SetActive(false);
                    this.campaignGroup.gameObject.SetActive(true);
                    SetGroup(this.campaignGroup, 1f, false);
                },
                onOpening: () => this.StartCoroutine(this.SettleIn(this.campaignGroup.transform)),
                onOpened: () =>
                {
                    SetGroup(this.campaignGroup, 1f, true);
                    this.busy = false;
                });
            if (!covered)
            {
                this.busy = false;
                this.StartCoroutine(this.Swap(this.mainGroup, this.campaignGroup));
            }
        }

        // A screen settling into place from a slight zoom (the campaign map as the iris opens on it).
        private IEnumerator SettleIn(Transform screen)
        {
            const float from = 1.05f;
            const float seconds = 1.3f;
            float elapsed = 0f;
            while (elapsed < seconds && screen != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / seconds);
                screen.localScale = Vector3.one * Mathf.Lerp(from, 1f, 1f - (1f - t) * (1f - t) * (1f - t));
                yield return null;
            }
            if (screen != null) screen.localScale = Vector3.one;
        }

        public void CloseCampaignMap()
        {
            if (this.busy || this.Screen != MenuScreen.CampaignMap)
            {
                return;
            }
            this.Screen = MenuScreen.Main;
            this.StartCoroutine(this.Swap(this.campaignGroup, this.mainGroup));
        }

        public void OpenCollection()
        {
            if (this.busy || this.Screen != MenuScreen.Main || this.collectionGroup == null)
            {
                return;
            }
            this.Screen = MenuScreen.Collection;
            this.StartCoroutine(this.Swap(this.mainGroup, this.collectionGroup));
        }

        public void CloseCollection()
        {
            if (this.busy || this.Screen != MenuScreen.Collection)
            {
                return;
            }
            this.Screen = MenuScreen.Main;
            this.StartCoroutine(this.Swap(this.collectionGroup, this.mainGroup));
        }

        // The linh kiện total (TowerWorkshop) in the top-right corner of the main screen and of the collection,
        // where they are spent; each badge fades with its screen and updates itself.
        private void AddPartsBadges()
        {
            TMP_Text buttonText = this.collectionButton != null ? this.collectionButton.GetComponentInChildren<TMP_Text>(true) : null;
            TMP_FontAsset font = buttonText != null ? buttonText.font : this.progressLabel.font;
            PartsBadge.Create(this.mainGroup.transform, font);
            if (this.collectionGroup != null) PartsBadge.Create(this.collectionGroup.transform, font);
        }

        public void OpenSettings()
        {
            if (this.busy || this.Screen != MenuScreen.Main)
            {
                return;
            }
            this.Screen = MenuScreen.Settings;
            this.StartCoroutine(this.Swap(this.mainGroup, this.settingsGroup));
        }

        public void CloseSettings()
        {
            if (this.busy || this.Screen != MenuScreen.Settings)
            {
                return;
            }
            PlayerPrefs.Save();
            this.Screen = MenuScreen.Main;
            this.StartCoroutine(this.Swap(this.settingsGroup, this.mainGroup));
        }

        public void Quit()
        {
            if (this.busy)
            {
                return;
            }
            this.StartCoroutine(this.FadeOutThen(QuitNow));
        }

        private static void QuitNow()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnFullscreenChanged(bool fullscreen)
        {
            UnityEngine.Screen.fullScreen = fullscreen;
        }

        private IEnumerator FadeOutThen(Action action)
        {
            this.busy = true;
            SetGroup(this.fade, 0f, true);
            float musicSeconds = 0f;
            if (this.music != null && this.music.IsPlaying)
            {
                musicSeconds = this.musicFadeOutSeconds;
                this.music.FadeOut(musicSeconds);
            }
            yield return this.Tween(this.fade, 0f, 1f, this.fadeSeconds);
            float wait = musicSeconds - this.fadeSeconds;
            if (wait > 0f) yield return new WaitForSecondsRealtime(wait);
            action();
        }

        private IEnumerator Swap(CanvasGroup from, CanvasGroup to)
        {
            this.busy = true;
            from.interactable = false;
            from.blocksRaycasts = false;
            yield return this.Tween(from, 1f, 0f, this.panelSeconds);
            from.gameObject.SetActive(false);

            to.gameObject.SetActive(true);
            SetGroup(to, 0f, false);
            yield return this.Tween(to, 0f, 1f, this.panelSeconds);
            SetGroup(to, 1f, true);
            this.busy = false;
        }

        private IEnumerator Tween(CanvasGroup group, float from, float to, float seconds)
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

        private static void SetGroup(CanvasGroup group, float alpha, bool interactive)
        {
            group.alpha = alpha;
            group.interactable = interactive;
            group.blocksRaycasts = interactive;
        }
    }
}
