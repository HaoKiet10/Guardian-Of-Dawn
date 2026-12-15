using TMPro;
using UnityEngine;

namespace GuardianOfDawn.UI
{
    // The one-line hint at the bottom: how to start building at night, or why nothing can be built by day.
    public class HudHint : HudPart
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text label;

        private void Update()
        {
            BuildPlot plot = this.Selector.Selected;
            bool dayOnEmpty = this.Day && plot != null && plot.IsEmpty;
            SetActive(this.panel, (this.Night && plot == null) || dayOnEmpty);
            SetText(this.label, dayOnEmpty
                ? "Chỉ xây được vào ban đêm · Hạ hết Dị Thể Sáp để qua ngày"
                : "Bấm vào một nền móng có cắm cờ để xây công trình");
        }
    }
}
