using GuardianOfDawn.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // A slider for one of the player's volumes, in the main menu's settings and in the pause menu.
    [RequireComponent(typeof(Slider))]
    public class VolumeSlider : MonoBehaviour
    {
        [SerializeField] private AudioKind kind;
        [SerializeField] private TMP_Text valueLabel;

        private Slider slider;

        public AudioKind Kind => this.kind;

        private void Awake()
        {
            this.slider = GetComponent<Slider>();
            this.slider.onValueChanged.AddListener(OnChanged);
        }

        private void OnEnable()
        {
            float volume = AudioVolumes.Get(this.kind);
            this.slider.SetValueWithoutNotify(volume);
            ShowValue(volume);
        }

        // The screen was closed: written now, so the setting survives a crash or a closed browser tab.
        private void OnDisable() => PlayerPrefs.Save();

        private void OnChanged(float volume)
        {
            AudioVolumes.Set(this.kind, volume);
            ShowValue(volume);
        }

        private void ShowValue(float volume)
        {
            if (this.valueLabel != null) this.valueLabel.text = Mathf.RoundToInt(volume * 100f) + "%";
        }
    }
}
