using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // A squad on the collection screen: its bust beside its name, what it does, when to use its skill, and on
    // every rank's card a scene of the skill at that rank, what it does then, and the rank's stats. The scene was
    // built for towers, so the shared parts are moved here and put back when a tower is shown.
    public partial class CollectionScreen
    {
        // One thing's place in the panel; the squad layout is measured from the panel's or card's top left.
        private struct Spot
        {
            public Vector2 anchorMin, anchorMax, pivot, position, size;

            public static Spot Of(RectTransform rect) => new Spot
            {
                anchorMin = rect.anchorMin, anchorMax = rect.anchorMax, pivot = rect.pivot, position = rect.anchoredPosition, size = rect.sizeDelta,
            };

            public static Spot At(float x, float y, float width, float height) => new Spot
            {
                anchorMin = Vector2.up, anchorMax = Vector2.up, pivot = Vector2.up, position = new Vector2(x, -y), size = new Vector2(width, height),
            };

            public void Put(RectTransform rect)
            {
                rect.anchorMin = this.anchorMin;
                rect.anchorMax = this.anchorMax;
                rect.pivot = this.pivot;
                rect.anchoredPosition = this.position;
                rect.sizeDelta = this.size;
            }
        }

        private static readonly Color BustPlate = new Color32(0x1c, 0x17, 0x26, 0xff);

        private readonly System.Collections.Generic.Dictionary<RectTransform, Spot> towerSpots = new System.Collections.Generic.Dictionary<RectTransform, Spot>();
        private readonly System.Collections.Generic.Dictionary<TMP_Text, float> towerSizes = new System.Collections.Generic.Dictionary<TMP_Text, float>();
        private bool squadLayout;
        private Image bust;
        private TMP_Text skillLabel;
        private TMP_Text[] guideLabels;

        private void LayOut(bool squad)
        {
            if (this.squadLayout == squad) return;
            this.squadLayout = squad;
            if (squad && this.bust == null) BuildSquadParts();
            if (this.bust != null)
            {
                this.bust.transform.parent.gameObject.SetActive(squad);
                this.skillLabel.gameObject.SetActive(squad);
                foreach (TMP_Text label in this.guideLabels) label.gameObject.SetActive(squad);
            }

            Place(this.nameLabel, squad, Spot.At(188f, 22f, 846f, 62f), 50f);
            Place(this.metaLabel, squad, Spot.At(190f, 84f, 846f, 30f), 20f);
            Place(this.descriptionLabel, squad, Spot.At(190f, 116f, 846f, 88f), 19f);
            for (int i = 0; i < this.cards.Length; i++)
            {
                Card card = this.cards[i];
                var root = (RectTransform)card.root.transform;
                Place(root, squad, Spot.At(36f + i * 341f, 268f, 316f, 466f));
                Place(card.title, squad, Spot.At(0f, 8f, 316f, 34f), 24f);
                Place(card.picture.rectTransform, squad, Spot.At(12f, 46f, 292f, 180f));
                // Stops above the workshop's buy button along the card's bottom edge.
                Place(card.stats, squad, Spot.At(20f, 306f, 284f, 104f), 18f);
            }
        }

        private void Place(TMP_Text label, bool squad, Spot spot, float size)
        {
            if (!this.towerSizes.ContainsKey(label)) this.towerSizes[label] = label.fontSize;
            label.fontSize = squad ? size : this.towerSizes[label];
            Place(label.rectTransform, squad, spot);
        }

        private void Place(RectTransform rect, bool squad, Spot spot)
        {
            if (!this.towerSpots.ContainsKey(rect)) this.towerSpots[rect] = Spot.Of(rect);
            (squad ? spot : this.towerSpots[rect]).Put(rect);
        }

        private void BuildSquadParts()
        {
            Transform panel = this.nameLabel.transform.parent;
            Image plate = NewImage("Bust", panel, BustPlate);
            Spot.At(36f, 26f, 134f, 134f).Put(plate.rectTransform);
            Image inside = NewImage("Picture", plate.transform, Color.white);
            inside.preserveAspect = true;
            Spot.At(3f, 3f, 128f, 128f).Put(inside.rectTransform);
            this.bust = inside;

            this.skillLabel = Instantiate(this.descriptionLabel, panel);
            this.skillLabel.name = "Skill";
            this.skillLabel.fontSize = 19f;
            Spot.At(38f, 206f, 998f, 58f).Put(this.skillLabel.rectTransform);

            this.guideLabels = new TMP_Text[this.cards.Length];
            for (int i = 0; i < this.cards.Length; i++)
            {
                TMP_Text label = this.guideLabels[i] = Instantiate(this.cards[i].stats, this.cards[i].root.transform);
                label.name = "Guide";
                label.fontSize = 18f;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.alignment = TextAlignmentOptions.TopLeft;
                label.lineSpacing = -4f;
                Spot.At(20f, 232f, 284f, 76f).Put(label.rectTransform);
            }
        }

        private static Image NewImage(string name, Transform parent, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private void ShowSquad(Entry entry, SquadDefinition definition)
        {
            SquadSkill skill = definition.Skill;
            this.metaLabel.text = "GIÁ HUẤN LUYỆN " + definition.TrainCost + "   ·   " + definition.MemberCount + " LÍNH   ·   "
                + PostName(definition.PostKind).ToUpperInvariant() + "   ·   <color=#f2a33a>LINH KIỆN " + TowerWorkshop.Load().parts + "</color>";
            this.descriptionLabel.text = entry.description + "\n<color=#f2a33a>" + RoleLine(definition) + "</color>";
            this.bust.sprite = definition.Portrait;
            this.skillLabel.text = skill == null ? "" : "<size=125%><color=#f2a33a>Kỹ năng: " + skill.DisplayName + "</color></size>   <color=#e9e4dab3>Hồi chiêu "
                + Number(skill.Cooldown) + " giây.</color> " + skill.GuideText;
            this.HideBuyButtons();

            for (int i = 0; i < this.cards.Length; i++)
            {
                Card card = this.cards[i];
                int rank = i + 1;
                bool shown = rank <= SquadDefinition.MaxRank;
                card.root.SetActive(shown);
                if (!shown) continue;

                card.title.text = "CẤP " + rank;
                ShowPicture(card, entry, i);
                Sprite scene = definition.SkillPicture(rank);
                if (scene != null) card.picture.sprite = scene;
                this.guideLabels[i].text = skill == null ? "" : "<size=120%><color=#ffffff>" + skill.GuideTitle(definition, rank) + "</color></size>\n"
                    + skill.GuideLine(definition, rank);

                var stats = new StringBuilder();
                Line(stats, "Máu cả đội", Number(definition.MaxHpAt(rank)));
                Line(stats, "Sát thương", Number(definition.DamageAt(rank)));
                Line(stats, "ST mỗi giây", Number(definition.DamageAt(rank) / definition.TBA));
                Line(stats, "Tầm bắn", Number(definition.Range));
                Line(stats, "Nhịp đánh", Number(definition.TBA) + " giây");
                card.stats.text = stats.ToString().TrimEnd('\n');
            }
            ShowSquadWorkshop(entry, definition);
        }
    }
}
