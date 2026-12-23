using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // One squad on the HUD (GDD 9.1, item 6), as a small tile: the portrait is the skill button, with the rank
    // stars above it and the health (split by soldier) and XP below. The portrait sweeps while the skill
    // recharges, glows when it is ready and fires it on click. The name and XP numbers show in a tag beside the
    // tile while it is hovered or selected. At night a hurt squad has a button on its portrait that heals it for
    // its price. Display only, apart from the clicks: it reads the Squad and its SquadSkill.
    public class SquadCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        // The name and XP tag; hidden unless the tile is hovered or selected.
        [SerializeField] private CanvasGroup details;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Image selectedOutline;
        [SerializeField] private Image portrait;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private Image[] stars = new Image[0];
        [SerializeField] private Image[] healthFills = new Image[0];
        [SerializeField] private Image xpFill;
        [SerializeField] private TMP_Text xpLabel;
        [SerializeField] private Button skillButton;
        [SerializeField] private CanvasGroup skillGroup;
        [SerializeField] private Image skillIcon;
        [SerializeField] private Image cooldownSweep;
        [SerializeField] private TMP_Text cooldownLabel;
        [SerializeField] private TMP_Text skillLabel;
        [SerializeField] private Image readyGlow;
        // At night, on a hurt squad: heals it and replaces its fallen soldiers. On one bought this same night: gives it
        // back for its whole price.
        [SerializeField] private Button healButton;
        [SerializeField] private TMP_Text healLabel;

        [SerializeField] private Color starOff = new Color(1f, 1f, 1f, 0.18f);
        [SerializeField] private Color health = new Color(0.45f, 0.9f, 0.35f, 1f);
        [SerializeField] private Color costOk = new Color32(0xe9, 0xe4, 0xda, 0xff);
        [SerializeField] private Color costShort = new Color32(0xff, 0x4a, 0x2e, 0xff);
        [SerializeField] private Color healthLow = new Color(1f, 0.29f, 0.18f, 1f);

        private Squad squad;
        private SquadSkill skill;
        private bool selected;
        private bool hovered;
        private bool tagHidden;

        public Squad Squad => this.squad;
        public SquadSkill Skill => this.skill;
        public Button SkillButton => this.skillButton;
        public Button HealButton => this.healButton;
        // The level that pays for healing; set by the panel. Without one (tests) there is no heal button.
        public LevelRun Run { get; set; }
        public bool Selected => this.selected;
        public bool Hovered => this.hovered && this.gameObject.activeInHierarchy;
        // A click on the card that did not fire the skill (it is not ready, or it is night): select the squad.
        public event System.Action Clicked;

        private void Awake()
        {
            if (this.skillButton != null) this.skillButton.onClick.AddListener(OnPortraitClicked);
            if (this.healButton != null)
            {
                this.healButton.onClick.AddListener(HealOrUndo);
                this.healButton.gameObject.SetActive(false);
            }
            ShowDetails();
        }

        // The card comes up right where the squad was bought: a double click there must not give it straight back.
        private const float UndoAfter = 0.5f;
        private float boundAt;

        private void HealOrUndo()
        {
            if (this.Run == null) return;
            if (this.Run.CanUndoTrain(this.squad))
            {
                if (Time.unscaledTime - this.boundAt >= UndoAfter) this.Run.UndoTrain(this.squad);
            }
            else if (this.Run.HealSquad(this.squad)) RefreshHeal();
        }

        private void RefreshHeal()
        {
            if (this.healButton == null) return;
            if (this.Run != null && this.Run.CanUndoTrain(this.squad))
            {
                if (!this.healButton.gameObject.activeSelf) this.healButton.gameObject.SetActive(true);
                string undo = "HOÀN +" + this.squad.Definition.TrainCost;
                if (this.healLabel.text != undo) this.healLabel.text = undo;
                this.healLabel.color = this.costOk;
                this.healButton.interactable = true;
                return;
            }
            int cost = this.Run != null && this.Run.CanBuild ? this.Run.HealCost(this.squad) : 0;
            if (this.healButton.gameObject.activeSelf != cost > 0) this.healButton.gameObject.SetActive(cost > 0);
            if (cost <= 0) return;
            bool canPay = this.Run.CanAfford(cost);
            string label = "HỒI MÁU " + cost;
            if (this.healLabel.text != label) this.healLabel.text = label;
            this.healLabel.color = canPay ? this.costOk : this.costShort;
            this.healButton.interactable = canPay;
        }

        // Shows `squad` on this card, or hides the card when null.
        public void Bind(Squad squad)
        {
            this.squad = squad;
            this.boundAt = Time.unscaledTime;
            this.skill = squad != null ? squad.GetComponent<SquadSkill>() : null;
            gameObject.SetActive(squad != null);
            if (squad == null) return;

            SquadDefinition definition = squad.Definition;
            this.nameLabel.text = definition.DisplayName.ToUpperInvariant();
            this.portrait.sprite = definition.Portrait;
            if (this.skillIcon != null) this.skillIcon.sprite = definition.Poses.Get(SoldierPose.Skill, Facing.S, out _) ?? definition.Sprite;
            this.skillLabel.text = this.skill != null ? this.skill.DisplayName.ToUpperInvariant() : "";
            this.skillButton.gameObject.SetActive(true);
            Refresh();
        }

        public void SetSelected(bool on)
        {
            this.selected = on;
            if (this.selectedOutline != null) this.selectedOutline.enabled = on;
            ShowDetails();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            this.hovered = true;
            ShowDetails();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            this.hovered = false;
            ShowDetails();
        }

        // Another tile is hovered: a selected card's tag makes room for that one's.
        public void HideTag(bool hide)
        {
            if (this.tagHidden == hide) return;
            this.tagHidden = hide;
            ShowDetails();
        }

        public bool DetailsShown => this.details == null || this.details.alpha > 0f;

        private void ShowDetails()
        {
            if (this.details != null) this.details.alpha = this.hovered || (this.selected && !this.tagHidden) ? 1f : 0f;
        }

        public void UseSkill()
        {
            if (this.skill != null) this.skill.TryUse();
        }

        private void OnPortraitClicked()
        {
            if (this.skill != null && this.skill.CanUse) this.skill.TryUse();
            else Clicked?.Invoke();
        }

        private void LateUpdate()
        {
            if (this.squad != null) Refresh();
        }

        private void Refresh()
        {
            RefreshHeal();
            bool wiped = this.squad.IsWiped;
            this.group.alpha = wiped ? 0.45f : 1f;

            int rank = wiped ? 0 : this.squad.Rank;
            for (int i = 0; i < this.stars.Length; i++) this.stars[i].color = i < rank ? Color.white : this.starOff;

            // One segment per soldier: his own health.
            for (int i = 0; i < this.healthFills.Length; i++)
            {
                float share = this.squad.HealthShare(i);
                this.healthFills[i].fillAmount = share;
                this.healthFills[i].color = share <= 1f / 3f ? this.healthLow : this.health;
            }

            SquadDefinition definition = this.squad.Definition;
            int next = definition.XpFor(this.squad.Rank + 1);
            if (wiped)
            {
                this.xpFill.fillAmount = 0f;
                this.xpLabel.text = "ĐỘI ĐÃ NGÃ";
            }
            else if (this.squad.RankFixed)
            {
                // Campaign maps: the rank is the one opened in the menu's workshop; no experience is earned.
                this.xpFill.fillAmount = (float)this.squad.Rank / SquadDefinition.MaxRank;
                this.xpLabel.text = next < 0 ? "CẤP TỐI ĐA" : "CẤP " + this.squad.Rank + " · NÂNG Ở XƯỞNG";
            }
            else if (next < 0)
            {
                this.xpFill.fillAmount = 1f;
                this.xpLabel.text = "CẤP TỐI ĐA";
            }
            else
            {
                int from = definition.XpFor(this.squad.Rank);
                this.xpFill.fillAmount = Mathf.Clamp01((float)(this.squad.Xp - from) / Mathf.Max(1, next - from));
                this.xpLabel.text = $"XP {this.squad.Xp} / {next}";
            }

            if (this.skill == null) return;
            float left = this.skill.CooldownLeft;
            bool usable = this.skill.CanUse;
            this.cooldownSweep.fillAmount = this.skill.CooldownShare;
            this.cooldownLabel.text = left > 0f ? Mathf.CeilToInt(left).ToString() : "";
            // Ready but nothing to act on (no ruin to rebuild, no wax in range): say so.
            string blocker = this.skill.Blocker;
            string label = string.IsNullOrEmpty(blocker) ? this.skill.DisplayName.ToUpperInvariant() : blocker;
            if (this.skillLabel.text != label) this.skillLabel.text = label;
            // The portrait stays readable while the skill can't be used (all night long).
            this.skillGroup.alpha = usable ? 1f : 0.7f;
            // Always clickable: a click selects the squad when the skill can't fire.
            this.skillButton.interactable = true;
            // A soft pulse while the skill is ready to use.
            Color glow = this.readyGlow.color;
            glow.a = usable ? 0.55f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f) : 0f;
            this.readyGlow.color = glow;
        }
    }
}
