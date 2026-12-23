using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // Bottom centre at night when an empty foundation is selected: one button per structure the level
    // allows (made from the template when the level starts), a page of them at a time between ‹ and ›
    // arrows, and a hint above the bar for the button under the pointer.
    public class HudBuildBar : HudPart
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private RectTransform row;
        [SerializeField] private BuildButton template;
        [SerializeField, Min(1)] private int perPage = 6;
        [SerializeField] private Button prevButton;
        [SerializeField] private CanvasGroup prevGroup;
        [SerializeField] private Button nextButton;
        [SerializeField] private CanvasGroup nextGroup;

        [Header("Hint above the bar")]
        [SerializeField] private GameObject hint;
        [SerializeField] private TMP_Text hintTitle;
        [SerializeField] private TMP_Text hintBody;

        private readonly List<BuildButton> buttons = new List<BuildButton>();
        // The build option each button stands for.
        private readonly List<int> optionOf = new List<int>();
        private int page;
        private int hintIndex = -1;

        // The bar's panel, for the tutorial to point at (TutorialDirector).
        public RectTransform PanelRect => this.panel != null ? this.panel.transform as RectTransform : null;
        public RectTransform HintRect => this.hint != null ? this.hint.transform as RectTransform : null;

        private void Awake()
        {
            this.template.gameObject.SetActive(false);
            // A long hint (description and the numbers line) shrinks its type to stay inside the box.
            this.hintBody.enableAutoSizing = true;
            this.hintBody.fontSizeMax = this.hintBody.fontSize;
            this.hintBody.fontSizeMin = Mathf.Min(this.hintBody.fontSize, 15f);
            this.hintBody.overflowMode = TextOverflowModes.Truncate;
            LevelDefinition.BuildOption[] options = this.Run.Definition.BuildOptions;
            for (int i = 0; i < options.Length; i++)
            {
                if (options[i] == null || options[i].prefab == null) continue;
                BuildButton button = Instantiate(this.template, this.row);
                button.gameObject.SetActive(true);
                button.Show(options[i], i, this);
                this.buttons.Add(button);
                this.optionOf.Add(i);
            }
            this.prevButton.onClick.AddListener(() => TurnPage(-1));
            this.nextButton.onClick.AddListener(() => TurnPage(1));
            this.panel.SetActive(false);
            this.hint.SetActive(false);
        }

        private void Update()
        {
            BuildPlot plot = this.Selector.Selected;
            bool open = this.Night && plot != null && plot.IsEmpty;
            SetActive(this.panel, open);
            SetActive(this.hint, open && this.hintIndex >= 0);
            if (!open) return;

            RefreshPage();
            LevelRun run = this.Run;
            LevelDefinition.BuildOption[] options = run.Definition.BuildOptions;
            for (int i = 0; i < this.buttons.Count; i++)
            {
                LevelDefinition.BuildOption option = options[this.optionOf[i]];
                this.buttons[i].Refresh(run.IsUnlocked(option), run.CanAfford(option.prefab.Definition.BuildCost));
            }
        }

        public void Build(int index)
        {
            BuildPlot plot = this.Selector.Selected;
            LevelDefinition.BuildOption[] options = this.Run.Definition.BuildOptions;
            if (plot == null || index < 0 || index >= options.Length) return;
            this.Run.Build(plot, options[index]);
        }

        public void ShowHint(int index)
        {
            LevelDefinition.BuildOption[] options = this.Run.Definition.BuildOptions;
            if (index < 0 || index >= options.Length) return;
            this.hintIndex = index;
            LevelDefinition.BuildOption option = options[index];
            this.hintTitle.text = option.label.ToUpperInvariant() + "  ·  " + option.prefab.Definition.BuildCost + " TÀI NGUYÊN";
            this.hintBody.text = option.description + "\n<color=#8d8a86>" + StructureText.Describe(option.prefab) + "</color>";
            if (!this.Run.IsUnlocked(option))
            {
                this.hintTitle.text += "  ·  <color=#ff8a6a>CẦN NGHIÊN CỨU " + ResearchName(option.research).ToUpperInvariant() + "</color>";
            }
        }

        public void HideHint(int index)
        {
            if (this.hintIndex == index) this.hintIndex = -1;
        }

        private string ResearchName(string id)
        {
            foreach (ResearchNode node in this.Run.Definition.ResearchNodes)
            {
                if (node != null && node.Id == id) return node.DisplayName + " (" + id + ")";
            }
            return id;
        }

        // Shows one page of buttons; the arrows move between pages and hide when everything fits.
        private void RefreshPage()
        {
            int count = this.buttons.Count;
            int pages = Mathf.Max(1, Mathf.CeilToInt(count / (float)this.perPage));
            this.page = Mathf.Clamp(this.page, 0, pages - 1);
            for (int i = 0; i < count; i++) SetActive(this.buttons[i].gameObject, i / this.perPage == this.page);

            bool paged = pages > 1;
            SetActive(this.prevButton.gameObject, paged);
            SetActive(this.nextButton.gameObject, paged);
            if (!paged) return;
            SetUsable(this.prevButton, this.prevGroup, this.page > 0);
            SetUsable(this.nextButton, this.nextGroup, this.page < pages - 1);
        }

        private void TurnPage(int step)
        {
            this.page += step;
            this.hintIndex = -1;
            RefreshPage();
        }
    }
}
