using UnityEngine;
using UnityEngine.InputSystem;

namespace GuardianOfDawn.UI
{
    // The squad cards at the bottom left of the HUD (GDD 9.1, item 6): one card per squad in the level, in
    // the order they joined, up to three. Keys 1/2/3 or a click on a card select its squad (SquadCommand);
    // Q fires the selected squad's skill (GDD 9.3), and so does a click on a card whose skill is ready.
    public class SquadCardPanel : MonoBehaviour
    {
        [SerializeField] private SquadCard[] cards = new SquadCard[0];
        [SerializeField] private LevelRun run;
        [SerializeField] private SquadCommand command;

        public SquadCard Card(int index) => this.cards[index];
        public int CardCount => this.cards.Length;

        private void Awake()
        {
            // In the Level HUD prefab the level comes from the HUD.
            LevelHud hud = GetComponentInParent<LevelHud>(true);
            if (this.run == null && hud != null) this.run = hud.Run;
            if (this.command == null && hud != null) this.command = hud.Squads;
            for (int i = 0; i < this.cards.Length; i++)
            {
                int index = i;
                this.cards[i].Run = this.run;
                this.cards[i].Clicked += () => Select(index);
            }
        }

        private void Update()
        {
            for (int i = 0; i < this.cards.Length; i++)
            {
                Squad squad = SquadAt(i);
                if (this.cards[i].Squad != squad || this.cards[i].gameObject.activeSelf != (squad != null)) this.cards[i].Bind(squad);
                Squad selected = this.command != null ? this.command.Selected : null;
                bool on = squad != null && squad == selected;
                if (this.cards[i].Selected != on) this.cards[i].SetSelected(on);
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.digit1Key.wasPressedThisFrame) Select(0);
            if (keyboard.digit2Key.wasPressedThisFrame) Select(1);
            if (keyboard.digit3Key.wasPressedThisFrame) Select(2);
            if (keyboard.qKey.wasPressedThisFrame)
            {
                foreach (SquadCard card in this.cards)
                {
                    if (card.Selected) card.UseSkill();
                }
            }
        }

        // The level's squads when there is a level; otherwise every squad in the scene (tests).
        private Squad SquadAt(int index)
        {
            if (this.run != null) return index < this.run.Squads.Count ? this.run.Squads[index] : null;
            return index < Squad.All.Count ? Squad.All[index] : null;
        }

        public void Select(int index)
        {
            Squad squad = index >= 0 && index < this.cards.Length && this.cards[index].gameObject.activeSelf ? this.cards[index].Squad : null;
            if (this.command != null)
            {
                this.command.Select(squad);
                return;
            }
            // No SquadCommand (tests): the cards keep the selection themselves.
            for (int i = 0; i < this.cards.Length; i++) this.cards[i].SetSelected(i == index && squad != null);
        }
    }
}
