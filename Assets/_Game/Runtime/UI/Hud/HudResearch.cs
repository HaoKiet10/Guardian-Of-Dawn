using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // Research (GDD 4.9), on maps that have research nodes: the samples counter, the research button
    // (dimmed by day), and the panel listing the nodes (one row per node, made from the template when the level
    // starts). Hidden on maps without research.
    public class HudResearch : HudPart
    {
        [SerializeField] private TMP_Text samplesLabel;
        [SerializeField] private Button openButton;
        [SerializeField] private TMP_Text openLabel;
        [SerializeField] private CanvasGroup openGroup;
        [SerializeField] private GameObject panel;
        [SerializeField] private RectTransform box;
        [SerializeField] private Button closeButton;
        [SerializeField] private ResearchRow template;
        [Header("Rows: the box grows by rowStep per node")]
        [SerializeField] private float firstRowY = -140f;
        [SerializeField] private float rowStep = 130f;
        [SerializeField] private float boxPadding = 200f;

        private readonly List<ResearchRow> rows = new List<ResearchRow>();
        private ResearchNode[] nodes = new ResearchNode[0];

        private void Awake()
        {
            this.nodes = this.Run.Definition.ResearchNodes ?? new ResearchNode[0];
            this.template.gameObject.SetActive(false);
            for (int i = 0; i < this.nodes.Length; i++)
            {
                ResearchRow row = Instantiate(this.template, this.template.transform.parent);
                row.gameObject.SetActive(true);
                row.gameObject.name = "Node " + this.nodes[i].Id;
                ((RectTransform)row.transform).anchoredPosition = new Vector2(0f, this.firstRowY - this.rowStep * i);
                int index = i;
                row.Show(this.nodes[i], () => Research(index));
                this.rows.Add(row);
            }
            this.box.sizeDelta = new Vector2(this.box.sizeDelta.x, this.boxPadding + this.rowStep * this.nodes.Length);

            this.openButton.onClick.AddListener(() => SetActive(this.panel, !this.panel.activeSelf));
            this.closeButton.onClick.AddListener(() => SetActive(this.panel, false));
            this.panel.SetActive(false);
        }

        private void Update()
        {
            LevelRun run = this.Run;
            bool hasResearch = this.nodes.Length > 0;
            bool night = this.Night;

            SetActive(this.samplesLabel.gameObject, hasResearch);
            if (hasResearch)
            {
                int tier = this.nodes[0].SampleTier;
                SetText(this.samplesLabel, "MẪU VẬT M" + tier + "  " + run.Samples(tier));
            }

            SetActive(this.openButton.gameObject, hasResearch);
            if (!night && this.panel.activeSelf) this.panel.SetActive(false);
            SetText(this.openLabel, !night || run.CanResearchTonight ? "NGHIÊN CỨU" : "ĐÃ NGHIÊN CỨU ĐÊM NAY");
            SetUsable(this.openButton, this.openGroup, night);

            if (!this.panel.activeSelf) return;
            for (int i = 0; i < this.rows.Count; i++)
            {
                ResearchNode node = this.nodes[i];
                bool done = run.Research.Has(node.Id);
                this.rows[i].Refresh(done, !done && run.CanResearch(node));
            }
        }

        private void Research(int index)
        {
            if (index < 0 || index >= this.nodes.Length) return;
            if (this.Run.TryResearch(this.nodes[index])) this.Hud.ShowBanner("NGHIÊN CỨU XONG", this.nodes[index].DisplayName);
        }
    }
}
