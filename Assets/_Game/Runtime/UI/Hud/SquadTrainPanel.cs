using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // Training squads at night (GDD 4.5, 4.6, 9.4). On a map with squad posts, once a squad type is researched,
    // the squad bar shows its three slots: a slot without a squad holds a "+" tile, which at night opens a small
    // menu of the squad types with their cost (in the day the tiles are dimmed). A type is greyed out when it
    // isn't researched yet, the player can't pay for it or its kind of post is full, with a note saying which.
    // The new squad takes the first free card and is selected, so its posts light up and it can be moved
    // straight away.
    public class SquadTrainPanel : MonoBehaviour
    {
        [Serializable]
        public class Option
        {
            public Squad prefab;
            public Button button;
            public CanvasGroup group;
            public TMP_Text cost;
            public TMP_Text note;
        }

        [Serializable]
        public class Slot
        {
            public Button button;
            public CanvasGroup group;
        }

        [SerializeField] private LevelRun run;
        [SerializeField] private SquadCommand command;
        // One "+" tile per card slot, in slot order.
        [SerializeField] private Slot[] slots = new Slot[0];
        [SerializeField] private RectTransform chooser;
        [SerializeField] private Option[] options = new Option[0];
        // Distance between card slots, in canvas pixels: the menu opens above the slot that was clicked.
        [SerializeField] private float slotStep = 96f;
        [SerializeField, Range(0f, 1f)] private float dayAlpha = 0.35f;
        [SerializeField] private Color costOk = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        [SerializeField] private Color costShort = new Color32(0xff, 0x4a, 0x2e, 0xff);

        private bool open;

        public bool IsOpen => this.open;
        public Option[] Options => this.options;
        public int SlotCount => this.slots.Length;
        public bool SlotShown(int index) => this.slots[index].button.gameObject.activeSelf;

        private void Awake()
        {
            // In the Level HUD prefab the level comes from the HUD.
            LevelHud hud = GetComponentInParent<LevelHud>(true);
            if (this.run == null && hud != null) this.run = hud.Run;
            if (this.command == null && hud != null) this.command = hud.Squads;
            for (int i = 0; i < this.slots.Length; i++)
            {
                int index = i;
                this.slots[i].button.onClick.AddListener(() => Toggle(index));
            }
            foreach (Option option in this.options)
            {
                Option chosen = option;
                option.button.onClick.AddListener(() => Train(chosen));
            }
            this.chooser.gameObject.SetActive(false);
        }

        // Opens the menu above slot `index`, or closes it if it is already open.
        public void Toggle(int index)
        {
            this.open = !this.open && CanTrainNow();
            if (!this.open) return;
            Vector2 at = this.chooser.anchoredPosition;
            this.chooser.anchoredPosition = new Vector2(Mathf.Clamp(index, 0, this.slots.Length - 1) * this.slotStep, at.y);
        }

        private bool CanTrainNow() =>
            this.run.Phase == LevelPhase.Night && !this.run.IsOver && this.run.HasSquadRoom && this.run.HasSquads;

        private void Update()
        {
            bool night = CanTrainNow();
            int squads = this.run.Squads.Count;
            bool hasSquads = this.run.HasSquads;
            for (int i = 0; i < this.slots.Length; i++)
            {
                bool empty = hasSquads && i >= squads && i < this.run.MaxSquads && !this.run.IsOver;
                Slot slot = this.slots[i];
                if (slot.button.gameObject.activeSelf != empty) slot.button.gameObject.SetActive(empty);
                if (!empty) continue;
                slot.button.interactable = night;
                slot.group.alpha = night ? 1f : this.dayAlpha;
            }
            if (!night) this.open = false;

            Mouse mouse = Mouse.current;
            if (this.open && mouse != null && mouse.rightButton.wasPressedThisFrame) this.open = false;
            if (this.chooser.gameObject.activeSelf != this.open) this.chooser.gameObject.SetActive(this.open);
            if (!this.open) return;

            foreach (Option option in this.options)
            {
                SquadDefinition type = option.prefab.Definition;
                bool unlocked = this.run.IsUnlocked(type);
                bool usable = this.run.CanTrain(option.prefab);
                option.button.interactable = usable;
                option.group.alpha = !unlocked ? 0.35f : usable ? 1f : 0.5f;
                option.cost.color = this.run.CanAfford(type.TrainCost) ? this.costOk : this.costShort;
                option.note.text = !unlocked ? "CẦN NGHIÊN CỨU " + type.Research
                    : this.run.FreePostFor(type) == null ? "HẾT CHỖ ĐỨNG" : "";
            }
        }

        private void Train(Option option)
        {
            Squad squad = this.run.Train(option.prefab);
            if (squad == null) return;
            this.open = false;
            if (this.command != null) this.command.Select(squad);
        }
    }
}
