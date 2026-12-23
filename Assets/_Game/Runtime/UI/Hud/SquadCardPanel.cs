using UnityEngine;
using UnityEngine.InputSystem;

namespace GuardianOfDawn.UI
{
    // The column of squad cards on the left of the HUD (GDD 9.1, item 6): one place per squad type, in the
    // level's order. A squad the player has shows its card there; one it doesn't have, the tile that buys it. Keys 1/2/3 or a click on a card select its squad (SquadCommand);
    // Q fires the selected squad's skill (GDD 9.3), and so does a click on a card whose skill is ready.
    public class SquadCardPanel : MonoBehaviour
    {
        [SerializeField] private SquadCard[] cards = new SquadCard[0];
        // One per card, in the same place.
        [SerializeField] private SquadBuyTile[] buyTiles = new SquadBuyTile[0];
        [SerializeField] private LevelRun run;
        [SerializeField] private SquadCommand command;

        public SquadCard Card(int index) => this.cards[index];
        public int CardCount => this.cards.Length;
        public SquadBuyTile BuyTile(int index) => this.buyTiles[index];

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
            for (int i = 0; i < this.buyTiles.Length; i++)
            {
                int index = i;
                this.buyTiles[i].Clicked += () => Buy(index);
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

            for (int i = 0; i < this.buyTiles.Length; i++) this.buyTiles[i].Show(this.run, ForSale(i));

            // One tag at a time: the hovered tile's, else the selected card's.
            bool anyHovered = false;
            foreach (SquadBuyTile tile in this.buyTiles) anyHovered |= tile.Hovered;
            foreach (SquadCard card in this.cards) anyHovered |= card.Hovered;
            foreach (SquadCard card in this.cards) card.HideTag(anyHovered);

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

        private Squad PrefabAt(int index) =>
            this.run != null && index < this.run.SquadPrefabs.Count ? this.run.SquadPrefabs[index] : null;

        // The squad place `index` offers, or null: the player has it, or there are no squads on this map yet.
        private Squad ForSale(int index)
        {
            Squad prefab = PrefabAt(index);
            return prefab != null && this.run.HasSquads && !this.run.IsOver && !this.run.HasSquadOf(prefab.Definition) ? prefab : null;
        }

        // Buys the squad and selects it, so the posts it can stand on light up straight away.
        private void Buy(int index)
        {
            Squad prefab = ForSale(index);
            Squad squad = prefab != null ? this.run.Train(prefab) : null;
            if (squad != null && this.command != null) this.command.Select(squad);
        }

        // The level's squad of that place when there is a level; otherwise every squad in the scene (tests).
        private Squad SquadAt(int index)
        {
            if (this.run != null)
            {
                Squad prefab = PrefabAt(index);
                return prefab != null ? this.run.SquadOf(prefab.Definition) : null;
            }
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
