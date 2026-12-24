using TMPro;
using UnityEngine;

namespace GuardianOfDawn.UI
{
    // The one-line hint at the bottom: how to start building at night, or why nothing can be built by day.
    public class HudHint : HudPart
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text label;

        // True while the tutorial (UI/Tutorial/TutorialDirector) runs: its panel already says what to click, and
        // two voices giving the same instruction read as noise.
        public static bool Suppressed { get; set; }

        private void Update()
        {
            BuildPlot plot = this.Selector.Selected;
            bool dayOnEmpty = this.Day && plot != null && plot.IsEmpty;
            SetActive(this.panel, !Suppressed && ((this.Night && plot == null && !this.Run.IsDemo) || dayOnEmpty));
            SetText(this.label, dayOnEmpty
                ? "Chỉ xây được vào ban đêm · Hạ hết Dị Thể Sáp để qua ngày"
                : "Bấm vào một nền móng có cắm cờ để xây công trình");
        }
    }
}
