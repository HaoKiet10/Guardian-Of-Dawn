using System;
using System.Collections;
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
    }

    // The main menu (GDD 9.2): Tiếp tục, Chiến dịch mới, Cài đặt, Thoát.
    // "Tiếp tục" only shows when a save exists. Every screen change crosses a short fade,
    // and all timing runs on unscaled time so the menu still works when the game is paused.
    public class MainMenu : MonoBehaviour
    {
        // A save system sets this key when it writes a campaign. Nothing writes it yet.
        public const string SaveKey = "GuardianOfDawn.Save";
        public const string VolumeKey = "GuardianOfDawn.MasterVolume";

        [Header("Main screen")]
        [SerializeField] private CanvasGroup mainGroup;
        [SerializeField] private UnityEngine.UI.Button continueButton;
        [SerializeField] private UnityEngine.UI.Button newCampaignButton;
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

        [Header("Transitions")]
        [SerializeField] private CanvasGroup fade;
        [SerializeField, Min(0f)] private float fadeSeconds = 0.3f;
        [SerializeField, Min(0f)] private float panelSeconds = 0.12f;

        [Header("Flow")]
        // The scene "Chiến dịch mới" and "Tiếp tục" open. Point it at the campaign map once that exists.
        [SerializeField] private string gameplayScene = "Harbor";

        private bool busy;

        public MenuScreen Screen { get; private set; } = MenuScreen.Main;
        public static bool HasSave => PlayerPrefs.HasKey(SaveKey);

        private void Awake()
        {
            this.continueButton.gameObject.SetActive(HasSave);
            this.progressLabel.gameObject.SetActive(!HasSave);
            this.versionLabel.text = "v" + Application.version;

            this.continueButton.onClick.AddListener(this.StartGame);
            this.newCampaignButton.onClick.AddListener(this.StartGame);
            this.settingsButton.onClick.AddListener(this.OpenSettings);
            this.quitButton.onClick.AddListener(this.Quit);
            this.backButton.onClick.AddListener(this.CloseSettings);

            float volume = PlayerPrefs.GetFloat(VolumeKey, 0.8f);
            this.volumeSlider.SetValueWithoutNotify(volume);
            this.ApplyVolume(volume);
            this.volumeSlider.onValueChanged.AddListener(this.OnVolumeChanged);

            this.fullscreenToggle.SetIsOnWithoutNotify(UnityEngine.Screen.fullScreen);
            this.fullscreenToggle.onValueChanged.AddListener(this.OnFullscreenChanged);

            SetGroup(this.mainGroup, 1f, true);
            SetGroup(this.settingsGroup, 0f, false);
            this.settingsGroup.gameObject.SetActive(false);
        }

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
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && this.Screen == MenuScreen.Settings)
            {
                this.CloseSettings();
            }
        }

        public void StartGame()
        {
            if (this.busy)
            {
                return;
            }
            this.StartCoroutine(this.FadeOutThen(() => SceneManager.LoadScene(this.gameplayScene)));
        }

        public void OpenSettings()
        {
            if (this.busy || this.Screen == MenuScreen.Settings)
            {
                return;
            }
            this.Screen = MenuScreen.Settings;
            this.StartCoroutine(this.Swap(this.mainGroup, this.settingsGroup));
        }

        public void CloseSettings()
        {
            if (this.busy || this.Screen == MenuScreen.Main)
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
            yield return this.Tween(this.fade, 0f, 1f, this.fadeSeconds);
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
