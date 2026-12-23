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
    // A tower the campaign has not given yet (TowerUnlocks) shows locked: a dark silhouette marked KHÓA in the
    // list, and on the right which map gives it, what it is for and how to get it, with its numbers hidden.
    // A tower it has given shows the linh kiện workshop on its level cards (CollectionScreen.Workshop.cs).
    public partial class CollectionScreen : MonoBehaviour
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
        // A locked tower's picture: greyed and faded but still readable on the dark cards, under a padlock.
        [SerializeField] private Color lockedTint = new Color(0.62f, 0.62f, 0.68f, 0.5f);

        private static readonly Color LockColor = new Color32(0xe2, 0x41, 0x2f, 0xff);

        // Each list line's own text, before a lock relabels it.
        private readonly System.Collections.Generic.Dictionary<Entry, string> rowText = new System.Collections.Generic.Dictionary<Entry, string>();
        private CampaignSave.Progress progress;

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
            this.progress = CampaignSave.Load();
            foreach (Entry entry in this.towers) this.ShowLock(entry);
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
            if (this.IsLocked(entry)) this.ShowLocked(entry);
            else if (entry.structure != null) this.ShowStructure(entry, entry.structure);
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
            this.ShowWorkshop(entry);
        }

        private void ShowSquad(Entry entry, SquadDefinition definition)
        {
            this.metaLabel.text = "GIÁ HUẤN LUYỆN " + definition.TrainCost + "   ·   " + definition.MemberCount + " LÍNH   ·   "
                + PostName(definition.PostKind).ToUpperInvariant();
            this.descriptionLabel.text = entry.description + "\n<color=#f2a33a>" + RoleLine(definition) + "</color>";
            this.HideBuyButtons();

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

        // ---------- towers not given yet ----------

        public bool IsLocked(Entry entry) =>
            entry != null && entry.structure != null && !TowerUnlocks.IsOwned(entry.structure.name, this.progress);

        public System.Collections.Generic.IReadOnlyList<Entry> Towers => this.towers;

        // The list line: its picture darkened to a silhouette and its price swapped for KHÓA, or back as built.
        private void ShowLock(Entry entry)
        {
            if (entry.button == null) return;
            bool locked = this.IsLocked(entry);
            TMP_Text label = entry.button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                if (!this.rowText.ContainsKey(entry)) this.rowText[entry] = label.text;
                string own = this.rowText[entry];
                int price = own.IndexOf("<pos=", StringComparison.Ordinal);
                string name = price >= 0 ? own.Substring(0, price) : own;
                label.text = locked
                    ? "<color=#e9e4da80>" + name + "</color><pos=80%><size=85%><color=#" + ColorUtility.ToHtmlStringRGB(LockColor) + ">KHÓA</color></size>"
                    : own;
            }
            Transform icon = entry.button.transform.Find("Icon");
            if (icon == null) return;
            foreach (Image image in icon.GetComponentsInChildren<Image>(true)) image.color = locked ? this.lockedTint : Color.white;
        }

        // Which map gives it and what for; the level cards show its silhouette with the numbers hidden.
        private void ShowLocked(Entry entry)
        {
            this.HideBuyButtons();
            string structure = entry.structure.name;
            int map = TowerUnlocks.MapOf(structure);
            string gives = MapName(map), before = MapName(map - 1);
            TowerUnlocks.TryGet(structure, out TowerUnlocks.Unlock unlock);
            string red = ColorUtility.ToHtmlStringRGB(LockColor);
            this.metaLabel.text = "<color=#" + red + ">CHƯA MỞ KHÓA</color>   ·   VƯỢT QUA " + before.ToUpperInvariant() + " ĐỂ NHẬN";
            this.descriptionLabel.text = "Tháp mới của bản đồ " + map + " · " + gives + "."
                + (string.IsNullOrEmpty(unlock.answers) ? "" : " Khắc chế " + unlock.answers + ".")
                + "\n<color=#e9e4da99>Giữ vững " + before + " để mở khóa và xem chỉ số từng cấp.</color>";

            int tiers = entry.structure.MaxTier;
            for (int i = 0; i < this.cards.Length; i++)
            {
                Card card = this.cards[i];
                bool shown = i <= tiers;
                card.root.SetActive(shown);
                if (!shown) continue;
                card.title.text = "CẤP " + (i + 1);
                ShowPicture(card, entry, i);
                card.picture.color = this.lockedTint;
                card.head.color = this.lockedTint;
                card.stats.text = "<color=#e9e4da80>Chưa mở khóa</color>";
                // In the middle of the stats area (the box sits 24 px from the left and 16 from the right).
                card.stats.alignment = TextAlignmentOptions.Center;
                card.stats.margin = new Vector4(-4f, 0f, 4f, 0f);
                Padlock(card).SetActive(true);
            }
        }

        // A padlock on a dark disc over the card's picture, made once per card.
        private static GameObject Padlock(Card card)
        {
            Transform parent = card.picture.transform.parent;
            Transform found = parent.Find("Padlock");
            if (found != null) return found.gameObject;

            var disc = new GameObject("Padlock", typeof(RectTransform)).AddComponent<Image>();
            disc.transform.SetParent(parent, false);
            disc.sprite = LockArt.Disc;
            disc.color = new Color(0.04f, 0.04f, 0.07f, 0.82f);
            disc.raycastTarget = false;
            RectTransform rect = disc.rectTransform;
            RectTransform picture = card.picture.rectTransform;
            rect.anchorMin = picture.anchorMin;
            rect.anchorMax = picture.anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = picture.anchoredPosition + new Vector2((0.5f - picture.pivot.x) * picture.rect.width, (0.5f - picture.pivot.y) * picture.rect.height);
            rect.sizeDelta = new Vector2(104f, 104f);

            var ring = new GameObject("Ring", typeof(RectTransform)).AddComponent<Image>();
            ring.transform.SetParent(rect, false);
            ring.sprite = LockArt.Ring;
            ring.color = new Color(LockColor.r, LockColor.g, LockColor.b, 0.9f);
            ring.raycastTarget = false;
            ring.rectTransform.anchorMin = Vector2.zero;
            ring.rectTransform.anchorMax = Vector2.one;
            ring.rectTransform.offsetMin = ring.rectTransform.offsetMax = Vector2.zero;

            var glyph = new GameObject("Glyph", typeof(RectTransform)).AddComponent<Image>();
            glyph.transform.SetParent(rect, false);
            glyph.sprite = LockArt.Lock;
            glyph.color = new Color32(0xf2, 0xe6, 0xd2, 0xff);
            glyph.raycastTarget = false;
            glyph.rectTransform.sizeDelta = new Vector2(52f, 64f);
            glyph.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            return disc.gameObject;
        }

        private static void HidePadlock(Card card)
        {
            Transform found = card.picture.transform.parent.Find("Padlock");
            if (found != null) found.gameObject.SetActive(false);
        }

        // The padlock art, drawn once in code (white, tinted by the Images): a filled disc, a ring, and the lock.
        private static class LockArt
        {
            private static Sprite disc, ring, glyph;

            public static Sprite Disc => disc != null ? disc : disc = Draw(128, 128, (x, y) => Circle(x, y, 64f, 64f, 62f));
            public static Sprite Ring => ring != null ? ring : ring = Draw(128, 128, (x, y) =>
                Mathf.Min(Circle(x, y, 64f, 64f, 62f), 1f - Circle(x, y, 64f, 64f, 57f)));
            public static Sprite Lock => glyph != null ? glyph : glyph = Draw(64, 80, LockShape);

            // Body: a rounded block with a keyhole cut out; shackle: a thick arch on top.
            private static float LockShape(float x, float y)
            {
                float body = RoundedBox(x, y, 32f, 22f, 26f, 20f, 6f);
                float keyhole = Mathf.Max(Circle(x, y, 32f, 26f, 5f), Box(x, y, 32f, 18f, 2.2f, 7f));
                body = Mathf.Min(body, 1f - keyhole);
                float arch = 0f;
                float d = new Vector2(x - 32f, y - 46f).magnitude;
                if (y >= 46f) arch = Mathf.Clamp01(5f - Mathf.Abs(d - 17f));
                else if (y > 38f) arch = Mathf.Max(Box(x, y, 15f, 44f, 4.5f, 6f), Box(x, y, 49f, 44f, 4.5f, 6f));
                return Mathf.Clamp01(Mathf.Max(body, arch));
            }

            private static float Circle(float x, float y, float cx, float cy, float r) =>
                Mathf.Clamp01(r - new Vector2(x - cx, y - cy).magnitude + 0.5f);

            private static float Box(float x, float y, float cx, float cy, float hw, float hh) =>
                Mathf.Clamp01(Mathf.Min(hw - Mathf.Abs(x - cx), hh - Mathf.Abs(y - cy)) + 0.5f);

            private static float RoundedBox(float x, float y, float cx, float cy, float hw, float hh, float r)
            {
                float qx = Mathf.Max(Mathf.Abs(x - cx) - (hw - r), 0f), qy = Mathf.Max(Mathf.Abs(y - cy) - (hh - r), 0f);
                float outside = new Vector2(qx, qy).magnitude - r;
                float inside = Mathf.Min(Mathf.Max(Mathf.Abs(x - cx) - (hw - r), Mathf.Abs(y - cy) - (hh - r)), 0f);
                return Mathf.Clamp01(0.5f - (outside + inside));
            }

            private static Sprite Draw(int width, int height, System.Func<float, float, float> alpha)
            {
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[width * height];
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(alpha(x + 0.5f, y + 0.5f) * 255f));
                texture.SetPixels32(pixels);
                texture.Apply();
                return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        // A campaign map's name from its level data (CampaignLevels), or its number.
        private static string MapName(int map)
        {
            if (map < 1 || map > CampaignSave.Campaign.Length) return "bản đồ trước";
            CampaignLevels campaign = CampaignLevels.Load();
            LevelDefinition level = campaign != null ? campaign.For(CampaignSave.Campaign[map - 1]) : null;
            return level != null ? level.DisplayName : "bản đồ " + map;
        }

        // The level's own picture, or the last one there is (squads have one look for every rank).
        private static void ShowPicture(Card card, Entry entry, int level)
        {
            Sprite picture = Pick(entry.pictures, level);
            Sprite head = Pick(entry.heads, level);
            card.picture.rectTransform.localScale = new Vector3(entry.pictureScale, entry.pictureScale, 1f);
            card.picture.color = Color.white;
            card.head.color = Color.white;
            HidePadlock(card);
            // Stats read from the top left, as built (a locked card centres its line).
            card.stats.alignment = TextAlignmentOptions.TopLeft;
            card.stats.margin = Vector4.zero;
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
