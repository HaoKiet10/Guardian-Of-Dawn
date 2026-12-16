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
        public const string VolumeKey = "GuardianOfDawn.MasterVolume";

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
        [SerializeField] private UnityEngine.UI.Button settingsButton;
        [SerializeField] private UnityEngine.UI.Button quitButton;
        [SerializeField] private TMP_Text progressLabel;
        [SerializeField] private TMP_Text versionLabel;

        [Header("Settings screen")]
        [SerializeField] private CanvasGroup settingsGroup;
        [SerializeField] private UnityEngine.UI.Slider volumeSlider;
        [SerializeField] private TMP_Text volumeValueLabel;
        [SerializeField] private UnityEngine.UI.Toggle fullscreenToggle;
        [SerializeField] private UnityEngine.UI.Button backButton;

        [Header("Campaign map screen")]
        [SerializeField] private CanvasGroup campaignGroup;
        [SerializeField] private UnityEngine.UI.Button campaignBackButton;
        [SerializeField] private LevelEntry[] levels = new LevelEntry[0];
        // Development: every built map is open. Off (the real build), the cleared maps and the first map not
        // cleared yet are open, in campaign order (CampaignSave).
        [SerializeField] private bool unlockAllLevels = true;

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

        public MenuScreen Screen { get; private set; } = MenuScreen.Main;
        public static bool HasSave => CampaignSave.HasSave;

        private void Awake()
        {
            this.continueButton.gameObject.SetActive(HasSave);
            this.progressLabel.gameObject.SetActive(true);
            // Without a save the label keeps the builder's "no campaign saved" line; with one it shows how far it got.
            if (HasSave) this.progressLabel.text = "CHIẾN DỊCH ĐÃ LƯU · ĐÃ QUA " + this.ClearedInOrder() + " / " + this.CampaignOrder().Count + " BẢN ĐỒ";
            this.versionLabel.text = "v" + Application.version;

            this.continueButton.onClick.AddListener(this.StartGame);
            if (this.campaignGroup != null) this.newCampaignButton.onClick.AddListener(this.OpenCampaignMap);
            else this.newCampaignButton.onClick.AddListener(this.StartNewCampaign);
            this.settingsButton.onClick.AddListener(this.OpenSettings);
            this.AddTutorialButton();
            if (this.collectionButton != null)
            {
                this.collectionButton.gameObject.SetActive(this.collectionGroup != null);
                this.collectionButton.onClick.AddListener(this.OpenCollection);
            }
            if (this.collectionBackButton != null) this.collectionBackButton.onClick.AddListener(this.CloseCollection);
            this.quitButton.onClick.AddListener(this.Quit);
            this.backButton.onClick.AddListener(this.CloseSettings);
            if (this.campaignBackButton != null) this.campaignBackButton.onClick.AddListener(this.CloseCampaignMap);
            this.SetUpLevels();

            float volume = PlayerPrefs.GetFloat(VolumeKey, 0.8f);
            this.volumeSlider.SetValueWithoutNotify(volume);
            this.ApplyVolume(volume);
            this.volumeSlider.onValueChanged.AddListener(this.OnVolumeChanged);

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
        // cleared map, plus the first built map not cleared yet (all of them with unlockAllLevels). Locked maps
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
                bool open = built && (this.unlockAllLevels || reached || cleared);
                if (built && !cleared) reached = false;

                entry.button.interactable = open;
                var group = entry.button.GetComponent<CanvasGroup>();
                if (group != null) group.alpha = open ? 1f : 0.45f;
                if (entry.status != null)
                {
                    if (!open) entry.status.text = built ? "CHƯA MỞ KHÓA" : "CHƯA DỰNG";
                    // Picking map 1 with a campaign saved wipes it (PickLevel), so the card warns before the click.
                    else if (hasSave && entry.scene == firstMap) entry.status.text = "BẮT ĐẦU LẠI";
                    else if (cleared) entry.status.text = "ĐÃ QUA";
                }

                string scene = entry.scene;
                entry.button.onClick.AddListener(() => this.PickLevel(scene));
            }
        }

        // A card on the campaign map was clicked. Map 1 starts a new campaign (progress and squads forgotten);
        // any other open map is played inside the saved campaign, so replaying a cleared map never wipes anything.
        private void PickLevel(string scene)
        {
            if (this.busy || string.IsNullOrEmpty(scene)) return;
            if (scene == this.FirstCampaignMap()) CampaignSave.StartNew();
            this.StartLevel(scene);
        }

        // "HƯỚNG DẪN" just above "Cài đặt": a copy of the settings button made here, so the menu scene needs no
        // rebuild. The column it sits in grows by one row.
        private void AddTutorialButton()
        {
            Transform column = this.settingsButton.transform.parent;
            UnityEngine.UI.Button tutorial = Instantiate(this.settingsButton, column);
            tutorial.name = "TutorialButton";
            tutorial.onClick.RemoveAllListeners();
            tutorial.transform.SetSiblingIndex(this.settingsButton.transform.GetSiblingIndex());
            TMP_Text label = tutorial.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = "HƯỚNG DẪN";
            tutorial.onClick.AddListener(this.PlayTutorial);

            if (column is RectTransform columnRect && column.TryGetComponent(out UnityEngine.UI.VerticalLayoutGroup layout))
            {
                float row = ((RectTransform)this.settingsButton.transform).rect.height;
                var element = this.settingsButton.GetComponent<UnityEngine.UI.LayoutElement>();
                if (element != null && element.preferredHeight > 0f) row = element.preferredHeight;
                columnRect.sizeDelta += new Vector2(0f, row + layout.spacing);
            }
        }

        // "HƯỚNG DẪN": the tutorial level on map 1, whether or not it was done before. The campaign save is not
        // touched; finishing it leads on to map 1's real level.
        public void PlayTutorial()
        {
            if (this.busy) return;
            string first = this.FirstCampaignMap();
            if (string.IsNullOrEmpty(first) || !Application.CanStreamedLevelBeLoaded(first)) return;
            TutorialProgress.ResetTutorial();
            this.StartLevel(first);
        }

        // "Chiến dịch mới" when the scene has no campaign map screen: a fresh campaign from the first map.
        public void StartNewCampaign()
        {
            if (this.busy) return;
            CampaignSave.StartNew();
            this.StartLevel(Loadable(this.FirstCampaignMap(), this.gameplayScene));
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
            if (this.Screen == MenuScreen.Settings) this.CloseSettings();
            else if (this.Screen == MenuScreen.CampaignMap) this.CloseCampaignMap();
            else if (this.Screen == MenuScreen.Collection) this.CloseCollection();
        }

        // "Tiếp tục": the map the saved campaign is at (CampaignSave.ContinueScene).
        public void StartGame()
        {
            this.StartLevel(Loadable(CampaignSave.ContinueScene(this.CampaignOrder()), this.gameplayScene));
        }

        public void StartLevel(string scene)
        {
            if (this.busy || string.IsNullOrEmpty(scene))
            {
                return;
            }
            this.StartCoroutine(this.FadeOutThen(() => SceneManager.LoadScene(scene)));
        }

        public void OpenCampaignMap()
        {
            if (this.busy || this.Screen != MenuScreen.Main || this.campaignGroup == null)
            {
                return;
            }
            this.Screen = MenuScreen.CampaignMap;
            this.StartCoroutine(this.Swap(this.mainGroup, this.campaignGroup));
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

        private void OnVolumeChanged(float volume)
        {
            PlayerPrefs.SetFloat(VolumeKey, volume);
            this.ApplyVolume(volume);
        }

        private void ApplyVolume(float volume)
        {
            AudioListener.volume = volume;
            this.volumeValueLabel.text = Mathf.RoundToInt(volume * 100f) + "%";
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
