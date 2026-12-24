using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // Bottom right at night: the button that starts the day, and tomorrow's forecast above it.
    public class HudDawn : HudPart
    {
        [SerializeField] private Button dawnButton;
        [SerializeField] private TMP_Text forecastLabel;

        private bool warnedUndefended;

        // The dawn button, for the tutorial to point at (TutorialDirector).
        public RectTransform ButtonRect => this.dawnButton != null ? this.dawnButton.transform as RectTransform : null;
        public RectTransform ForecastRect => this.forecastLabel != null ? this.forecastLabel.rectTransform : null;
        public TMP_Text ForecastLabel => this.forecastLabel;

        private void Awake()
        {
            this.dawnButton.onClick.AddListener(TryBeginDay);
        }

        private void Update()
        {
            bool night = this.Night;
            SetActive(this.dawnButton.gameObject, night);
            SetActive(this.forecastLabel.gameObject, night);
            if (!night) return;

            LevelRun run = this.Run;
            string forecast = run.Definition.Days[run.Day - 1].forecast;
            // GDD 5.3: the night before the boss warns that it is coming.
            // The tutorial's last day has no boss.
            if (run.Day == run.DayCount && !run.IsTutorial && !run.IsDemo) forecast += "\n<color=#ff8a6a>TRÙM xuất hiện vào ngày mai</color>";
            SetText(this.forecastLabel, forecast);
        }

        // Structures can only be built at night, so starting a day with none is almost always a mistake.
        // The first press warns; pressing again goes ahead.
        private HudWaxIntro intro;

        public void TryBeginDay()
        {
            // A new wax is introduced tonight: its card comes first.
            if (this.intro == null) this.intro = this.Hud.GetComponentInChildren<HudWaxIntro>(true);
            if (this.intro != null && this.intro.HoldsDawn) return;
            if (!this.Run.HasStructures && !this.warnedUndefended)
            {
                this.warnedUndefended = true;
                this.Hud.ShowBanner("CHƯA CÓ CÔNG TRÌNH", "Bấm vào một nền móng có cắm cờ để xây · Ban ngày không xây được");
                return;
            }
            this.Run.BeginDay();
        }
    }
}
