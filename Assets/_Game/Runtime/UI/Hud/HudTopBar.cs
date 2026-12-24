using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // Top of the HUD (GDD 9.1): resources, the day and phase, the wall's health bar, and the speed and pause
    // buttons.
    public class HudTopBar : HudPart
    {
        [SerializeField] private TMP_Text resourcesLabel;
        [SerializeField] private TMP_Text dayLabel;
        [SerializeField] private TMP_Text phaseLabel;
        [SerializeField] private RectTransform wallFill;
        [SerializeField] private Image wallFillImage;
        [SerializeField] private TMP_Text wallLabel;
        [SerializeField] private Button speedButton;
        [SerializeField] private TMP_Text speedLabel;
        [SerializeField] private Button pauseButton;
        [SerializeField] private Color wallHealthy = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        [SerializeField] private Color wallDanger = new Color32(0xff, 0x4a, 0x2e, 0xff);
        // Below this share of its health the wall bar flashes (GDD 9.1).
        [SerializeField, Range(0f, 1f)] private float wallWarning = 0.25f;

        private int shownResources = -1;
        private int shownDay = -1;
        private int shownWallHp = -1;
        private int shownWallMax = -1;

        // For the tutorial to point at (TutorialDirector).
        public RectTransform SpeedRect => this.speedButton != null ? this.speedButton.transform as RectTransform : null;
        public RectTransform PauseRect => this.pauseButton != null ? this.pauseButton.transform as RectTransform : null;
        public RectTransform ResourcesRect => this.resourcesLabel != null ? this.resourcesLabel.rectTransform : null;
        public RectTransform WallBarRect => this.wallFill != null ? this.wallFill.parent as RectTransform : null;

        private void Awake()
        {
            this.speedButton.onClick.AddListener(ToggleSpeed);
            this.pauseButton.onClick.AddListener(() => this.Hud.SetPaused(true));
        }

        private void Update()
        {
            LevelRun run = this.Run;
            if (run.Resources != this.shownResources)
            {
                this.shownResources = run.Resources;
                this.resourcesLabel.text = this.shownResources.ToString();
            }
            if (run.Day != this.shownDay)
            {
                this.shownDay = run.Day;
                this.dayLabel.text = run.IsDemo ? "DEMO" : "NGÀY " + this.shownDay + " / " + run.DayCount;
            }
            string waves = run.IsDemo ? (this.Day ? run.IsIntroducing ? "  ·  GIỚI THIỆU" : "  ·  TỔNG LỰC" : "")
                : this.Day && run.WaveCount > 1 ? "  ·  ĐỢT " + Mathf.Max(1, run.CurrentWave) + " / " + run.WaveCount : "";
            SetText(this.phaseLabel, this.Night ? "ĐÊM · CHUẨN BỊ" : (this.Day ? "NGÀY · PHÒNG THỦ" + waves : ""));

            Wall wall = run.Wall;
            int hp = Mathf.CeilToInt(wall.Hp);
            int max = Mathf.RoundToInt(wall.MaxHp);
            if (hp != this.shownWallHp || max != this.shownWallMax)
            {
                this.shownWallHp = hp;
                this.shownWallMax = max;
                this.wallLabel.text = "TƯỜNG THÀNH  " + hp + " / " + max;
            }
            float health = Mathf.Clamp01(wall.Hp / wall.MaxHp);
            this.wallFill.anchorMax = new Vector2(health, 1f);
            bool low = health < this.wallWarning;
            bool flash = Mathf.FloorToInt(Time.unscaledTime * 2.5f) % 2 == 0;
            this.wallFillImage.color = !low ? this.wallHealthy : (flash ? Color.white : this.wallDanger);

            // Speed is only for the day's fight; the night always runs at ×1.
            SetActive(this.speedButton.gameObject, this.Day);
            SetText(this.speedLabel, "×" + Mathf.RoundToInt(run.Speed));
        }

        private void ToggleSpeed()
        {
            // ×4 is for demo mode only.
            float top = this.Run.IsDemo ? 4f : 2f;
            this.Run.SetSpeed(this.Run.Speed >= top ? 1f : this.Run.Speed * 2f);
        }
    }
}
