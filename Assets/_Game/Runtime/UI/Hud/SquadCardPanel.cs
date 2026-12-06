using UnityEngine;
using UnityEngine.InputSystem;

namespace GuardianOfDawn.UI
{
    // The squad cards at the bottom left of the HUD (GDD 9.1, item 6): one card per squad in the level, in
    // the order they appeared, up to three. Keys 1/2/3 select a card and Q fires the selected squad's skill
    // (GDD 9.3); clicking a card's skill button fires it directly.
    public class SquadCardPanel : MonoBehaviour
    {
        [SerializeField] private SquadCard[] cards = new SquadCard[0];

        private int selected = -1;

        public SquadCard Card(int index) => this.cards[index];

        private void Update()
        {
            for (int i = 0; i < this.cards.Length; i++)
            {
                Squad squad = i < Squad.All.Count ? Squad.All[i] : null;
                if (this.cards[i].Squad != squad || this.cards[i].gameObject.activeSelf != (squad != null)) this.cards[i].Bind(squad);
            }
            if (this.selected >= 0 && !this.cards[this.selected].gameObject.activeSelf) Select(-1);

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.digit1Key.wasPressedThisFrame) Select(0);
            if (keyboard.digit2Key.wasPressedThisFrame) Select(1);
            if (keyboard.digit3Key.wasPressedThisFrame) Select(2);
            if (keyboard.qKey.wasPressedThisFrame && this.selected >= 0) this.cards[this.selected].UseSkill();
        }

        public void Select(int index)
        {
            if (index >= this.cards.Length || (index >= 0 && !this.cards[index].gameObject.activeSelf)) index = -1;
            this.selected = index;
            for (int i = 0; i < this.cards.Length; i++) this.cards[i].SetSelected(i == index);
        }
    }
}
