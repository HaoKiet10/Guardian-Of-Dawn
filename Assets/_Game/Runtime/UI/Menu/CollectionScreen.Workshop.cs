using GuardianOfDawn.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The workshop on the collection's tower cards: the linh kiện the player has, and under the level 2 and
    // level 3 cards of a tower the campaign has given, a button that opens that level for good (TowerWorkshop).
    // Levels open in order: level 3's button waits until level 2 is open.
    public partial class CollectionScreen
    {
        private static readonly Color BuyReady = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        private static readonly Color BuyOff = new Color32(0x3a, 0x38, 0x36, 0xff);
        private static readonly Color BuyDone = new Color32(0x2f, 0x7d, 0x32, 0xff);
        private static readonly Color InkDark = new Color32(0x14, 0x12, 0x10, 0xff);
        private static readonly Color InkLight = new Color32(0xe9, 0xe4, 0xda, 0xff);

        private void ShowWorkshop(Entry entry)
        {
            TowerWorkshop.State state = TowerWorkshop.Load();
            string structure = entry.structure.name;
            int maxTier = entry.structure.MaxTier;
            this.metaLabel.text += "   ·   <color=#f2a33a>LINH KIỆN " + state.parts + "</color>";

            for (int i = 0; i < this.cards.Length; i++)
            {
                Card card = this.cards[i];
                Button buy = BuyButton(card);
                bool shown = i >= 1 && i <= maxTier;
                buy.gameObject.SetActive(shown);
                if (!shown) continue;

                int tier = i;
                int price = TowerWorkshop.PriceOf(tier);
                TowerWorkshop.Refusal refusal = state.Check(structure, tier, maxTier, true);
                TMP_Text label = buy.GetComponentInChildren<TMP_Text>(true);
                Image back = buy.GetComponent<Image>();
                string text;
                Color fill, ink;
                switch (refusal)
                {
                    case TowerWorkshop.Refusal.Ok:
                        text = "MỞ CẤP " + (tier + 1) + "  ·  " + price + " LINH KIỆN";
                        fill = BuyReady; ink = InkDark;
                        break;
                    case TowerWorkshop.Refusal.AlreadyOpen:
                        text = "ĐÃ MỞ · DÙNG ĐƯỢC TRONG TRẬN";
                        fill = BuyDone; ink = InkLight;
                        break;
                    case TowerWorkshop.Refusal.NeedsLowerTier:
                        text = "MỞ CẤP " + tier + " TRƯỚC";
                        fill = BuyOff; ink = new Color(InkLight.r, InkLight.g, InkLight.b, 0.6f);
                        break;
                    default:
                        text = "THIẾU LINH KIỆN · CẦN " + price;
                        fill = BuyOff; ink = new Color(InkLight.r, InkLight.g, InkLight.b, 0.6f);
                        break;
                }
                label.text = text;
                label.color = ink;
                back.color = fill;
                buy.interactable = refusal == TowerWorkshop.Refusal.Ok;
                buy.onClick.RemoveAllListeners();
                buy.onClick.AddListener(() => this.Buy(entry, tier));

                // A level not opened yet shows its numbers, but dimmed: it can't be reached in a map.
                if (refusal != TowerWorkshop.Refusal.AlreadyOpen)
                {
                    card.picture.color = new Color(1f, 1f, 1f, 0.55f);
                    card.head.color = new Color(1f, 1f, 1f, 0.55f);
                }
            }
        }

        // The same buttons on a squad's rank 2 and rank 3 cards: every squad of the type trained in a campaign map
        // starts at the rank opened here (they earn no experience there).
        private void ShowSquadWorkshop(Entry entry, SquadDefinition definition)
        {
            TowerWorkshop.State state = TowerWorkshop.Load();
            for (int i = 0; i < this.cards.Length; i++)
            {
                Card card = this.cards[i];
                Button buy = BuyButton(card);
                int rank = i + 1;
                bool shown = rank >= 2 && rank <= TowerWorkshop.MaxSquadRank;
                buy.gameObject.SetActive(shown);
                if (!shown) continue;

                int price = TowerWorkshop.SquadPriceOf(rank);
                TowerWorkshop.Refusal refusal = state.CheckSquad(definition.name, rank);
                PaintBuy(buy, refusal, rank, price);
                buy.onClick.RemoveAllListeners();
                buy.onClick.AddListener(() => this.BuySquad(entry, definition, rank));
                if (refusal != TowerWorkshop.Refusal.AlreadyOpen) card.picture.color = new Color(1f, 1f, 1f, 0.55f);
            }
        }

        private static void PaintBuy(Button buy, TowerWorkshop.Refusal refusal, int level, int price)
        {
            TMP_Text label = buy.GetComponentInChildren<TMP_Text>(true);
            Image back = buy.GetComponent<Image>();
            Color dim = new Color(InkLight.r, InkLight.g, InkLight.b, 0.6f);
            switch (refusal)
            {
                case TowerWorkshop.Refusal.Ok:
                    label.text = "MỞ CẤP " + level + "  ·  " + price + " LINH KIỆN";
                    back.color = BuyReady; label.color = InkDark;
                    break;
                case TowerWorkshop.Refusal.AlreadyOpen:
                    label.text = "ĐÃ MỞ · VÀO TRẬN Ở CẤP NÀY";
                    back.color = BuyDone; label.color = InkLight;
                    break;
                case TowerWorkshop.Refusal.NeedsLowerTier:
                    label.text = "MỞ CẤP " + (level - 1) + " TRƯỚC";
                    back.color = BuyOff; label.color = dim;
                    break;
                default:
                    label.text = "THIẾU LINH KIỆN · CẦN " + price;
                    back.color = BuyOff; label.color = dim;
                    break;
            }
            buy.interactable = refusal == TowerWorkshop.Refusal.Ok;
        }

        private void BuySquad(Entry entry, SquadDefinition definition, int rank)
        {
            TowerWorkshop.State state = TowerWorkshop.Load();
            if (!state.BuySquad(definition.name, rank)) return;
            TowerWorkshop.Save(state);
            UiAudio.Play(UiCue.Click);
            this.Select(entry);
        }

        private void Buy(Entry entry, int tier)
        {
            TowerWorkshop.State state = TowerWorkshop.Load();
            if (!state.Buy(entry.structure.name, tier, entry.structure.MaxTier, !this.IsLocked(entry))) return;
            TowerWorkshop.Save(state);
            UiAudio.Play(UiCue.Click);
            this.Select(entry);
        }

        private void HideBuyButtons()
        {
            foreach (Card card in this.cards)
            {
                Transform found = card.root.transform.Find("Buy");
                if (found != null) found.gameObject.SetActive(false);
            }
        }

        // A full-width button along the card's bottom edge, made once per card.
        private static Button BuyButton(Card card)
        {
            Transform found = card.root.transform.Find("Buy");
            if (found != null) return found.GetComponent<Button>();

            var back = new GameObject("Buy", typeof(RectTransform)).AddComponent<Image>();
            back.transform.SetParent(card.root.transform, false);
            RectTransform rect = back.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.offsetMin = new Vector2(18f, 12f);
            rect.offsetMax = new Vector2(-18f, 52f);
            Button button = back.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.selectedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.disabledColor = Color.white;
            button.colors = colors;

            var label = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(rect, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(8f, 0f);
            label.rectTransform.offsetMax = new Vector2(-8f, 0f);
            label.font = card.title.font;
            label.fontSize = 20f;
            label.enableAutoSizing = true;
            label.fontSizeMax = 20f;
            label.fontSizeMin = 13f;
            label.characterSpacing = 2f;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return button;
        }
    }
}
