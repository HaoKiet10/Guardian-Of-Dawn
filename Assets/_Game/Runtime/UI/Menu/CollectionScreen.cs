using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The "Bộ sưu tập" screen of the main menu: every structure and squad type, picked from a list on the
    // left, with one card a level on the right (tiers for structures, ranks for squads) showing its picture
    // and stats. The stats are read from the definitions when an entry is shown, so balance changes to the
    // data show up here without rebuilding the menu. The scene builder fills the entries and the pictures.
    public class CollectionScreen : MonoBehaviour
    {
        [Serializable]
        public class Entry
        {
            public string name = "";
            [TextArea(2, 5)] public string description = "";
            // One of the two is set.
            public StructureDefinition structure;
            public SquadDefinition squad;
            // The picture of each level: base, and the turning head drawn over it for towers that have one.
            public Sprite[] pictures = new Sprite[0];
            public Sprite[] heads = new Sprite[0];
            // Where the head sits, as a share of the picture height from the bottom (StructureDefinition.IconHeadHeight).
            public float headHeight = 0.375f;
            // How much bigger than the card's picture box to draw it (soldier art has wide margins).
            public float pictureScale = 1f;
            public Button button;
            public Image outline;
        }

        [Serializable]
        public class Card
        {
            public GameObject root;
            public TMP_Text title;
            public Image picture;
            public Image head;
            public TMP_Text stats;
        }

        [SerializeField] private Entry[] towers = new Entry[0];
        [SerializeField] private Entry[] squads = new Entry[0];

        [Header("Tabs")]
        [SerializeField] private Button towerTab;
        [SerializeField] private Button squadTab;
        [SerializeField] private GameObject towerTabMark;
        [SerializeField] private GameObject squadTabMark;
        [SerializeField] private GameObject towerList;
        [SerializeField] private GameObject squadList;

        [Header("Detail")]
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text metaLabel;
        [SerializeField] private TMP_Text descriptionLabel;
        [SerializeField] private Card[] cards = new Card[0];

        [Header("Look")]
        [SerializeField] private Color outlineNormal = new Color32(0x55, 0x52, 0x4f, 0xff);
        [SerializeField] private Color outlineSelected = new Color32(0xf2, 0xa3, 0x3a, 0xff);

        private bool showingSquads;
        private Entry selected;
        // "XEM LẠI MÀN KẾT": shown once the campaign's last map is cleared; plays the ending over the menu.
        private Button endingButton;
        private CampaignEnding ending;

        private void Awake()
        {
            this.towerTab.onClick.AddListener(() => this.ShowTab(false));
            this.squadTab.onClick.AddListener(() => this.ShowTab(true));
            foreach (Entry entry in this.towers) Hook(entry);
            foreach (Entry entry in this.squads) Hook(entry);
            AddEndingButton();
        }

        // A copy of the back button, next to it (the scene is unchanged).
        private void AddEndingButton()
        {
            Transform back = this.transform.Find("BackButton");
            if (back == null) return;
            GameObject copy = Instantiate(back.gameObject, this.transform);
            copy.name = "EndingButton";
            var rect = (RectTransform)copy.transform;
            var backRect = (RectTransform)back;
            rect.anchoredPosition = backRect.anchoredPosition + new Vector2(backRect.sizeDelta.x + 24f, 0f);
            // As wide as the room left under the list, so it stops short of the detail panel.
            rect.sizeDelta = new Vector2(236f, backRect.sizeDelta.y);
            TMP_Text label = copy.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = "XEM LẠI MÀN KẾT";
                label.enableAutoSizing = true;
                label.fontSizeMin = 16f;
                label.fontSizeMax = label.fontSize;
            }
            this.endingButton = copy.GetComponent<Button>();
            this.endingButton.onClick.RemoveAllListeners();
            this.endingButton.onClick.AddListener(this.PlayEnding);
        }

        public static bool CampaignDone => CampaignSave.IsCleared(CampaignSave.Campaign[CampaignSave.Campaign.Length - 1]);

        // Plays "Bình Minh Trở Lại" over the whole menu, with a close button; the menu music pauses meanwhile.
        public void PlayEnding()
        {
            if (this.ending == null)
            {
                Canvas canvas = this.GetComponentInParent<Canvas>(true);
                Transform root = canvas != null ? canvas.rootCanvas.transform : this.transform;
                var go = new GameObject("Ending", typeof(RectTransform));
                go.transform.SetParent(root, false);
                this.ending = go.AddComponent<CampaignEnding>();
                Transform back = this.transform.Find("BackButton");
                this.ending.Setup(this.transform, back != null ? back.GetComponent<Button>() : null,
                    new CampaignEnding.Choice("CloseButton", "ĐÓNG", () => this.ending.Close()));
                this.ending.Closed += () =>
                {
                    Audio.MusicPlayer music = FindAnyObjectByType<Audio.MusicPlayer>();
                    if (music != null) music.FadeIn(1.5f);
                };
            }
            this.ending.transform.SetAsLastSibling();
            this.ending.Play("CHIẾN DỊCH ĐÃ HOÀN TẤT  ·  CẢM ƠN BẠN ĐÃ BẢO VỆ DAWNHOLD");
        }

        private void Hook(Entry entry)
        {
            if (entry.button == null) return;
            entry.button.onClick.AddListener(() => this.Select(entry));
            // The price comes from the definition, so the list follows a retuned cost.
            TMP_Text label = entry.button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = RowText(entry);
        }

        // What an entry's row in the list says: its name and, to the right, its price.
        public static string RowText(Entry entry)
        {
            int cost = entry.structure != null ? entry.structure.BuildCost : entry.squad != null ? entry.squad.TrainCost : 0;
            return entry.name.ToUpperInvariant() + "<pos=80%><size=85%>" + cost + "</size>";
        }

        // Opening the screen starts on the towers tab, first tower.
        private void OnEnable()
        {
            this.selected = null;
            this.ShowTab(false);
            if (this.endingButton != null) this.endingButton.gameObject.SetActive(CampaignDone);
        }

        private void ShowTab(bool squadsTab)
        {
            this.showingSquads = squadsTab;
            this.towerList.SetActive(!squadsTab);
            this.squadList.SetActive(squadsTab);
            this.towerTabMark.SetActive(!squadsTab);
            this.squadTabMark.SetActive(squadsTab);
            Entry[] shown = squadsTab ? this.squads : this.towers;
            if (shown.Length > 0) this.Select(shown[0]);
        }

        private void Select(Entry entry)
        {
            this.selected = entry;
            foreach (Entry other in this.showingSquads ? this.squads : this.towers)
            {
                if (other.outline != null) other.outline.color = other == entry ? this.outlineSelected : this.outlineNormal;
            }

            this.nameLabel.text = entry.name.ToUpperInvariant();
            this.descriptionLabel.text = entry.description;
            if (entry.structure != null) this.ShowStructure(entry, entry.structure);
            else if (entry.squad != null) this.ShowSquad(entry, entry.squad);
        }

        private void ShowStructure(Entry entry, StructureDefinition definition)
        {
            this.metaLabel.text = "GIÁ XÂY " + definition.BuildCost + "   ·   "
                + (definition.Damage > 0f ? "SÁT THƯƠNG " + DamageName(definition.DamageType).ToUpperInvariant() : "HỖ TRỢ, KHÔNG GÂY SÁT THƯƠNG")
                + "   ·   " + (definition.MaxTier + 1) + " CẤP";

            for (int i = 0; i < this.cards.Length; i++)
            {
                Card card = this.cards[i];
                bool shown = i <= definition.MaxTier;
                card.root.SetActive(shown);
                if (!shown) continue;

                card.title.text = "CẤP " + (i + 1);
                ShowPicture(card, entry, i);

                var stats = new StringBuilder();
                Line(stats, "Tầm", Number(definition.RangeAt(i)));
                Line(stats, definition.DamageAt(i) > 0f ? "Nhịp bắn" : "Nhịp", Number(definition.TBAAt(i)) + " giây");
                if (definition.DamageAt(i) > 0f)
                {
                    Line(stats, "Sát thương", Number(definition.DamageAt(i)));
                    Line(stats, "ST mỗi giây", Number(definition.DamageAt(i) / definition.TBAAt(i)));
                }
                else
                {
                    stats.Append("<color=#e9e4da99>Không gây sát thương</color>\n");
                }
                if (i == 0) Line(stats, "Giá xây", definition.BuildCost.ToString());
                else Line(stats, "Giá nâng", definition.UpgradeCostFrom(i - 1).ToString());
                card.stats.text = stats.ToString().TrimEnd('\n');
            }
        }

        private void ShowSquad(Entry entry, SquadDefinition definition)
        {
            this.metaLabel.text = "GIÁ HUẤN LUYỆN " + definition.TrainCost + "   ·   " + definition.MemberCount + " LÍNH   ·   "
                + PostName(definition.PostKind).ToUpperInvariant();
            this.descriptionLabel.text = entry.description + "\n<color=#f2a33a>" + RoleLine(definition) + "</color>";

            for (int i = 0; i < this.cards.Length; i++)
            {
                Card card = this.cards[i];
                int rank = i + 1;
                bool shown = rank <= SquadDefinition.MaxRank;
                card.root.SetActive(shown);
                if (!shown) continue;

                card.title.text = "BẬC " + rank;
                ShowPicture(card, entry, i);

                var stats = new StringBuilder();
                Line(stats, definition.PostKind == SquadPostKind.Wall ? "Máu cho tường" : "Máu cả đội", Number(definition.MaxHpAt(rank)));
                Line(stats, "Sát thương", Number(definition.DamageAt(rank)));
                Line(stats, "ST mỗi giây", Number(definition.DamageAt(rank) / definition.TBA));
                Line(stats, "Tầm", Number(definition.Range));
                Line(stats, "Nhịp bắn", Number(definition.TBA) + " giây");
                int xp = definition.XpFor(rank);
                Line(stats, "Kinh nghiệm", rank == 1 ? "khởi đầu" : xp >= 0 ? xp + " XP" : "—");
                card.stats.text = stats.ToString().TrimEnd('\n');
            }
        }

        // The level's own picture, or the last one there is (squads have one look for every rank).
        private static void ShowPicture(Card card, Entry entry, int level)
        {
            Sprite picture = Pick(entry.pictures, level);
            Sprite head = Pick(entry.heads, level);
            card.picture.rectTransform.localScale = new Vector3(entry.pictureScale, entry.pictureScale, 1f);
            card.picture.sprite = picture;
            card.picture.enabled = picture != null;
            card.head.sprite = head;
            card.head.gameObject.SetActive(head != null);
            var headRect = (RectTransform)card.head.transform;
            headRect.anchoredPosition = new Vector2(0f, (entry.headHeight - 0.5f) * card.picture.rectTransform.rect.height);
        }

        private static Sprite Pick(Sprite[] sprites, int level)
        {
            if (sprites == null || sprites.Length == 0) return null;
            for (int i = Mathf.Min(level, sprites.Length - 1); i >= 0; i--)
            {
                if (sprites[i] != null) return sprites[i];
            }
            return null;
        }

        // One stat a line: the name on the left, the value lined up on the right half of the card.
        private static void Line(StringBuilder stats, string label, string value)
        {
            stats.Append("<color=#e9e4dab3>").Append(label).Append("</color><pos=56%>").Append(value).Append('\n');
        }

        private static string Number(float value) => value.ToString("0.##");

        private static string DamageName(DamageType type)
        {
            switch (type)
            {
                case DamageType.Bullet: return "Đạn";
                case DamageType.Fire: return "Lửa";
                case DamageType.Explosive: return "Nổ";
                case DamageType.Electric: return "Điện";
                case DamageType.Piercing: return "Xuyên giáp";
                case DamageType.Solvent: return "Dung môi";
                default: return type.ToString();
            }
        }

        private static string PostName(SquadPostKind kind)
        {
            switch (kind)
            {
                case SquadPostKind.Wall: return "Đứng trên tường";
                case SquadPostKind.Support: return "Đứng sát tường";
                default: return "Đứng dọc đường";
            }
        }

        // What the squad does besides shooting, and how it earns XP, read from its definition.
        private static string RoleLine(SquadDefinition definition)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (definition.HealBlockSeconds > 0f) parts.Add("Mỗi phát chặn hồi máu " + Number(definition.HealBlockSeconds) + " giây");
            if (definition.BlocksPerSoldier > 0) parts.Add("Chặn tối đa " + definition.BlocksPerSoldier * definition.MemberCount + " quái trên đường (trừ trùm)");
            if (definition.WallRepairPerSecond > 0f) parts.Add("Sửa tường " + Number(definition.WallRepairPerSecond) + " máu/giây");
            if (definition.RebuildSeconds > 0f) parts.Add("Dựng lại công trình " + Number(definition.RebuildSeconds) + " giây, làm nguội " + Number(definition.CoolSeconds) + " giây");

            var xp = new System.Collections.Generic.List<string>();
            if (definition.XpPerKill > 0) xp.Add(definition.XpPerKill + " XP mỗi con hạ được");
            if (definition.XpPerWave > 0) xp.Add(definition.XpPerWave + " XP mỗi đợt sống sót");
            if (definition.XpFlawlessWave > 0) xp.Add("+" + definition.XpFlawlessWave + " XP nếu không ai ngã");
            if (definition.WallHpPerXp > 0f && definition.WallRepairPerSecond > 0f) xp.Add("1 XP mỗi " + Number(definition.WallHpPerXp) + " máu tường sửa");
            if (definition.XpPerRebuild > 0) xp.Add(definition.XpPerRebuild + " XP mỗi công trình sửa xong");
            if (xp.Count > 0) parts.Add("Lên bậc: " + string.Join(", ", xp));
            return string.Join("   ·   ", parts);
        }
    }
}
