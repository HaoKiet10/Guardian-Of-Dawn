using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The collection's third tab, "THUỐC GIẢI": how far the cure has come. The list holds the serum and the five
    // cure materials (CureMaterials), each marked found or locked, and under them a bar of five pieces. A material
    // is found once its campaign map is cleared (CampaignSave). On the right, in place of the level cards:
    //   the serum    the five materials over the vial, which stands as full as the materials found; the found
    //                ones send their light into it. With all five it is the finished serum's picture.
    //   a material   its picture as on the reward screen (CureItemScreen), floating in its halo, or its dark
    //                shape under a padlock with the map that gives it.
    // Like the ending button, everything here is made at runtime from parts of the scene, which is unchanged.
    public partial class CollectionScreen
    {
        private const float CureTabGap = 14f;
        private const float CureRowHeight = 62f;
        // The picture area, in the detail panel where the level cards are.
        private const float CureWidth = 998f, CureHeight = 448f, CureInset = 4f;
        // The vial on the serum's page, from the bottom middle of the picture area.
        private const float BrewVialY = 108f, BrewVialHeight = 190f;
        private const string CureSubtitle = "Năm nguyên liệu chữa trị và tiến trình điều chế Huyết thanh Bình Minh.";

        private static readonly Color CureGreen = new Color32(0x8f, 0xf0, 0x7a, 0xff);
        private static readonly Color CureAmber = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        private static readonly Color CureNight = new Color32(0x10, 0x0d, 0x1c, 0xff);
        private static readonly Color CureLight = new Color32(0xe9, 0xe4, 0xda, 0xff);
        private static readonly Color CureDim = new Color32(0xb4, 0xad, 0xa0, 0xff);
        private static readonly Color CureOff = new Color32(0x2c, 0x22, 0x40, 0xff);
        // A material not found yet: its shape only.
        private static readonly Color Silhouette = new Color(0.1f, 0.085f, 0.17f, 0.96f);
        private static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 BottomMiddle = new Vector2(0.5f, 0f);

        private Button cureTab;
        private GameObject cureTabMark, cureList, cureView, itemView, brewView, serumView;
        private readonly List<Button> cureRows = new List<Button>();
        private TMP_Text cureProgress, subtitle;
        private string towerSubtitle;
        private readonly List<Image> cureSegments = new List<Image>();
        private bool showingCure;
        private int cureIndex;
        private float cureClock, cureOwed;

        // A material's page.
        private Image itemMap, itemPicture, itemRays, itemGlow;
        private UiSparks itemSparks;
        private GameObject itemLock;
        private TMP_Text itemCaption;
        private readonly List<Image> itemDots = new List<Image>();
        // The serum's page.
        private readonly List<Image> brewItems = new List<Image>(), brewHalos = new List<Image>();
        private readonly List<TMP_Text> brewNames = new List<TMP_Text>(), brewMaps = new List<TMP_Text>();
        private Image brewFill, brewGlow, serumGlow;
        private TMP_Text brewCount, brewNext;
        private UiSparks brewSparks, serumSparks;
        private RectTransform serumPicture;

        public bool ShowingCure => this.showingCure;
        // 0 is the serum, 1 to 5 the materials.
        public int CureIndex => this.cureIndex;
        public IReadOnlyList<Button> CureRows => this.cureRows;
        public bool SerumShown => this.serumView != null && this.serumView.activeInHierarchy;

        public bool IsCureFound(int material) =>
            this.progress != null && material >= 0 && material < CureMaterials.All.Count && this.progress.IsCleared(CureMaterials.All[material].Scene);

        public int CureCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < CureMaterials.All.Count; i++)
                {
                    if (IsCureFound(i)) count++;
                }
                return count;
            }
        }

        // ---------- the tab and its list ----------

        // The two tabs of the scene narrow to make room for a third, a copy of them; the list is a copy of the
        // towers' rows, one for the serum and one a material, a little taller.
        private void AddCureTab()
        {
            if (this.towerTab == null || this.squadTab == null || this.towers.Length == 0 || this.towers[0].button == null) return;
            var listRect = (RectTransform)this.towerList.transform;
            float width = (listRect.sizeDelta.x - 2f * CureTabGap) / 3f;
            float left = ((RectTransform)this.towerTab.transform).anchoredPosition.x;

            this.cureTab = Instantiate(this.squadTab, this.squadTab.transform.parent);
            this.cureTab.name = "CureTab";
            this.cureTab.transform.SetSiblingIndex(this.squadTab.transform.GetSiblingIndex() + 1);
            // Listeners added at runtime are not copied, and the copy's own click sound is already listening.
            this.cureTab.onClick.AddListener(this.ShowCureTab);
            Transform mark = this.cureTab.transform.Find(this.squadTabMark.name);
            this.cureTabMark = mark != null ? mark.gameObject : null;
            Button[] tabs = { this.towerTab, this.squadTab, this.cureTab };
            for (int i = 0; i < tabs.Length; i++)
            {
                var rect = (RectTransform)tabs[i].transform;
                rect.anchoredPosition = new Vector2(left + i * (width + CureTabGap), rect.anchoredPosition.y);
                rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
                Transform bar = rect.Find(this.squadTabMark.name);
                if (bar != null) ((RectTransform)bar).sizeDelta = new Vector2(width, ((RectTransform)bar).sizeDelta.y);
                TMP_Text label = tabs[i].GetComponentInChildren<TMP_Text>(true);
                if (label == null) continue;
                if (i == 2) label.text = "THUỐC GIẢI";
                label.characterSpacing = 2f;
                label.enableAutoSizing = true;
                label.fontSizeMin = 14f;
                label.fontSizeMax = label.fontSize;
            }

            var list = new GameObject("CureList", typeof(RectTransform));
            list.transform.SetParent(listRect.parent, false);
            list.transform.SetSiblingIndex(this.squadList.transform.GetSiblingIndex() + 1);
            Spot.Of(listRect).Put((RectTransform)list.transform);
            var layout = list.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 4f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            this.cureList = list;

            for (int i = 0; i <= CureMaterials.All.Count; i++)
            {
                int index = i;
                GameObject row = Instantiate(this.towers[0].button.gameObject, list.transform);
                row.name = i == 0 ? "Cure Serum" : "Cure " + CureMaterials.All[i - 1].Code;
                var element = row.GetComponent<LayoutElement>();
                if (element != null) element.preferredHeight = element.minHeight = CureRowHeight;
                Transform icon = row.transform.Find("Icon");
                if (icon != null)
                {
                    for (int c = icon.childCount - 1; c >= 0; c--) icon.GetChild(c).gameObject.SetActive(false);
                    ((RectTransform)icon).sizeDelta = new Vector2(54f, 54f);
                    Image image = icon.GetComponent<Image>();
                    image.sprite = CureItemScreen.Picture(i == 0 ? "Vial" : CureMaterials.All[i - 1].Code + "_item");
                    image.preserveAspect = true;
                    image.enabled = image.sprite != null;
                }
                Button button = row.GetComponent<Button>();
                button.onClick.AddListener(() => this.SelectCure(index));
                this.cureRows.Add(button);
            }

            // The bar under the rows: one piece a material, lit in its colour once it is found.
            var bar2 = new GameObject("Progress", typeof(RectTransform));
            bar2.transform.SetParent(list.transform, false);
            var barElement = bar2.AddComponent<LayoutElement>();
            barElement.preferredHeight = barElement.minHeight = 84f;
            this.cureProgress = CureLabel("Label", bar2.transform, this.metaLabel, 20f, CureLight, TextAlignmentOptions.BottomLeft);
            this.cureProgress.characterSpacing = 3f;
            RectTransform text = this.cureProgress.rectTransform;
            text.anchorMin = new Vector2(0f, 0f);
            text.anchorMax = new Vector2(1f, 1f);
            text.offsetMin = new Vector2(4f, 30f);
            text.offsetMax = new Vector2(-4f, -8f);
            for (int i = 0; i < CureMaterials.All.Count; i++)
            {
                Image piece = NewImage("Piece" + (i + 1), bar2.transform, CureOff);
                RectTransform rect = piece.rectTransform;
                rect.anchorMin = new Vector2(i / (float)CureMaterials.All.Count, 0f);
                rect.anchorMax = new Vector2((i + 1) / (float)CureMaterials.All.Count, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.offsetMin = new Vector2(i == 0 ? 0f : 3f, 8f);
                rect.offsetMax = new Vector2(i == CureMaterials.All.Count - 1 ? 0f : -3f, 22f);
                this.cureSegments.Add(piece);
            }

            Transform sub = this.transform.Find("Subtitle");
            this.subtitle = sub != null ? sub.GetComponent<TMP_Text>() : null;
            if (this.subtitle != null) this.towerSubtitle = this.subtitle.text;
            list.SetActive(false);
            if (this.cureTabMark != null) this.cureTabMark.SetActive(false);
        }

        // What the rows and the bar say, from the campaign's progress.
        private void RefreshCure()
        {
            if (this.cureTab == null) return;
            int count = this.CureCount, all = CureMaterials.All.Count;
            string red = ColorUtility.ToHtmlStringRGB(LockColor), green = ColorUtility.ToHtmlStringRGB(CureGreen), amber = ColorUtility.ToHtmlStringRGB(CureAmber);
            for (int i = 0; i < this.cureRows.Count; i++)
            {
                bool found = i == 0 || IsCureFound(i - 1);
                string name = i == 0 ? "HUYẾT THANH BÌNH MINH" : CureMaterials.All[i - 1].Name.ToUpperInvariant();
                string state = i == 0
                    ? "<color=#" + (count == all ? green : amber) + ">" + count + " / " + all + "</color>"
                    : found ? "<color=#" + green + ">ĐÃ CÓ</color>" : "<color=#" + red + ">KHÓA</color>";
                TMP_Text label = this.cureRows[i].GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = (found ? name : "<color=#e9e4da80>" + name + "</color>") + "<pos=80%><size=85%>" + state + "</size>";
                Transform icon = this.cureRows[i].transform.Find("Icon");
                if (icon != null) icon.GetComponent<Image>().color = found ? Color.white : this.lockedTint;
            }
            for (int i = 0; i < this.cureSegments.Count; i++)
            {
                this.cureSegments[i].color = IsCureFound(i) ? CureMaterials.All[i].Color : CureOff;
            }
            this.cureProgress.text = "<color=#" + ColorUtility.ToHtmlStringRGB(CureDim) + ">TIẾN TRÌNH ĐIỀU CHẾ</color><pos=80%><color=#"
                + (count == all ? green : amber) + ">" + count + " / " + all + "</color>";
        }

        public void ShowCureTab()
        {
            if (this.cureTab == null) return;
            this.showingCure = true;
            this.towerList.SetActive(false);
            this.squadList.SetActive(false);
            this.towerTabMark.SetActive(false);
            this.squadTabMark.SetActive(false);
            this.cureList.SetActive(true);
            if (this.cureTabMark != null) this.cureTabMark.SetActive(true);
            if (this.subtitle != null) this.subtitle.text = CureSubtitle;
            this.RefreshCure();
            this.SelectCure(0);
        }

        // Back to the towers or the squads: the list and the picture area go, the level cards return with the entry shown.
        private void HideCure()
        {
            this.showingCure = false;
            if (this.cureTab == null) return;
            this.cureList.SetActive(false);
            if (this.cureTabMark != null) this.cureTabMark.SetActive(false);
            if (this.cureView != null) this.cureView.SetActive(false);
            if (this.subtitle != null) this.subtitle.text = this.towerSubtitle;
        }

        // 0 shows the serum, 1 to 5 a material.
        public void SelectCure(int index)
        {
            if (this.cureTab == null) return;
            this.cureIndex = index = Mathf.Clamp(index, 0, CureMaterials.All.Count);
            this.selected = null;
            for (int i = 0; i < this.cureRows.Count; i++)
            {
                Transform outline = this.cureRows[i].transform.Find("Outline");
                if (outline != null) outline.GetComponent<Image>().color = i == index ? this.outlineSelected : this.outlineNormal;
            }
            this.LayOut(false);
            if (this.cureView == null) BuildCureView();
            this.HideBuyButtons();
            foreach (Card card in this.cards) card.root.SetActive(false);
            this.cureView.SetActive(true);
            this.cureClock = this.cureOwed = 0f;

            bool whole = this.CureCount == CureMaterials.All.Count;
            this.itemView.SetActive(index > 0);
            this.brewView.SetActive(index == 0 && !whole);
            this.serumView.SetActive(index == 0 && whole);
            if (index > 0) ShowCureItem(index - 1);
            else ShowSerum(whole);
        }

        // ---------- what the detail panel says ----------

        private void ShowCureItem(int i)
        {
            CureMaterials.Material material = CureMaterials.All[i];
            bool found = IsCureFound(i);
            string map = "BẢN ĐỒ " + (i + 1) + " · " + material.MapName.ToUpperInvariant();
            this.nameLabel.text = material.Name.ToUpperInvariant();
            this.metaLabel.text = "NGUYÊN LIỆU " + (i + 1) + " / " + CureMaterials.All.Count + "   ·   " + map + "   ·   "
                + (found ? "<color=#" + ColorUtility.ToHtmlStringRGB(CureGreen) + ">ĐÃ THU ĐƯỢC</color>"
                    : "<color=#" + ColorUtility.ToHtmlStringRGB(LockColor) + ">CHƯA THU ĐƯỢC</color>");
            string note = !found ? "Giữ vững " + material.MapName + " tới ngày cuối để mang mẫu " + material.Code + " về Dawnhold."
                : this.CureCount == CureMaterials.All.Count ? "Mẫu " + material.Code + ", đã hòa vào Huyết thanh Bình Minh cùng bốn nguyên liệu còn lại."
                : "Mẫu " + material.Code + ", đã cất trong phòng nghiên cứu Dawnhold, chờ đủ năm nguyên liệu để điều chế huyết thanh.";
            this.descriptionLabel.text = material.About + "\n<color=#e9e4da99>" + note + "</color>";

            Sprite picture = CureItemScreen.Picture(material.Code);
            this.itemMap.sprite = picture;
            this.itemMap.enabled = picture != null;
            this.itemMap.color = found ? Color.white : new Color(0.3f, 0.3f, 0.42f, 1f);
            Sprite cut = CureItemScreen.Picture(material.Code + "_item");
            this.itemPicture.sprite = cut;
            this.itemPicture.enabled = cut != null;
            this.itemPicture.color = found ? Color.white : Silhouette;
            this.itemRays.gameObject.SetActive(found);
            this.itemGlow.gameObject.SetActive(found);
            this.itemLock.SetActive(!found);
            this.itemSparks.Clear();
            this.itemSparks.Rate = found ? 9f : 0f;
            this.itemSparks.Colors = new[] { material.Color, Color.Lerp(material.Color, Color.white, 0.6f) };
            if (found) this.itemSparks.Burst(Vector2.zero, 26, 300f, 0.9f, 16f, Color.Lerp(material.Color, Color.white, 0.4f));
            this.itemCaption.text = found ? "PHẦN THƯỞNG CỦA " + map : "GIỮ VỮNG " + material.MapName.ToUpperInvariant() + " ĐỂ NHẬN";
            for (int d = 0; d < this.itemDots.Count; d++)
            {
                this.itemDots[d].color = IsCureFound(d) ? CureMaterials.All[d].Color : CureOff;
                this.itemDots[d].rectTransform.localScale = new Vector3(1f, d == i ? 2f : 1f, 1f);
            }
            AnimateCure(0f);
        }

        private void ShowSerum(bool whole)
        {
            int count = this.CureCount, all = CureMaterials.All.Count;
            this.nameLabel.text = "HUYẾT THANH BÌNH MINH";
            if (whole)
            {
                this.metaLabel.text = "<color=#" + ColorUtility.ToHtmlStringRGB(CureGreen) + ">ĐÃ ĐIỀU CHẾ</color>   ·   " + all + " / " + all + " NGUYÊN LIỆU   ·   CHIẾN DỊCH HOÀN TẤT";
                this.descriptionLabel.text = "Năm nguyên liệu, một liều thuốc: mang bình minh trở lại cho loài người.\n<color=#e9e4da99>"
                    + "Huyết thanh lan ra từ Dawnhold, lớp sáp nứt vỡ và những người đã mất vào ánh sáng lần lượt mở mắt. Bấm XEM LẠI MÀN KẾT để xem lại.</color>";
                this.serumSparks.Clear();
                this.serumSparks.Burst(SerumPoint(CampaignEnding.SerumVial), 36, 380f, 1.2f, 22f, new Color32(0xff, 0xf4, 0xd6, 0xff));
                AnimateCure(0f);
                return;
            }

            int next = -1;
            for (int i = 0; i < all && next < 0; i++)
            {
                if (!IsCureFound(i)) next = i;
            }
            this.metaLabel.text = "TIẾN TRÌNH ĐIỀU CHẾ   ·   <color=#" + ColorUtility.ToHtmlStringRGB(CureAmber) + ">" + count + " / " + all
                + " NGUYÊN LIỆU</color>   ·   CÒN THIẾU " + (all - count);
            this.descriptionLabel.text = "Liều thuốc đưa những người đã hóa sáp trở lại làm người. Mỗi bản đồ giữ vững cho một nguyên liệu; đủ năm nguyên liệu thì "
                + "phòng nghiên cứu Dawnhold điều chế được huyết thanh.\n<color=#e9e4da99>Bấm từng nguyên liệu ở danh sách bên trái để xem nó là gì và lấy ở đâu.</color>";

            Color mix = CureLight;
            int poured = 0;
            for (int i = 0; i < all; i++)
            {
                CureMaterials.Material material = CureMaterials.All[i];
                bool found = IsCureFound(i);
                if (found) mix = Color.Lerp(material.Color, CureAmber, ++poured / (float)all);
                this.brewItems[i].color = found ? Color.white : Silhouette;
                this.brewHalos[i].color = found ? new Color(material.Color.r, material.Color.g, material.Color.b, 0.4f) : Color.clear;
                this.brewNames[i].color = found ? CureLight : new Color(CureLight.r, CureLight.g, CureLight.b, 0.5f);
                this.brewMaps[i].text = found ? material.MapName : "CHƯA CÓ";
                this.brewMaps[i].color = found ? CureDim : LockColor;
            }
            this.brewFill.fillAmount = count / (float)all;
            this.brewFill.color = mix;
            this.brewGlow.color = new Color(mix.r, mix.g, mix.b, count == 0 ? 0.08f : Mathf.Lerp(0.2f, 0.5f, count / (float)all));
            this.brewCount.text = count + "<size=45%> / " + all + "</size>";
            this.brewNext.text = next < 0 ? "" : "<size=75%><color=#" + ColorUtility.ToHtmlStringRGB(CureDim) + ">TIẾP THEO</color></size>\n<color=#"
                + ColorUtility.ToHtmlStringRGB(CureMaterials.All[next].Color) + ">" + CureMaterials.All[next].Name.ToUpperInvariant()
                + "</color>\n<size=75%>Giữ vững " + CureMaterials.All[next].MapName + "</size>";
            this.brewSparks.Clear();
            AnimateCure(0f);
        }

        // ---------- movement ----------

        private void Update()
        {
            if (this.cureView == null || !this.cureView.activeInHierarchy) return;
            AnimateCure(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        }

        private void AnimateCure(float dt)
        {
            this.cureClock += dt;
            float t = this.cureClock;
            if (this.itemView.activeSelf)
            {
                bool found = this.cureIndex > 0 && IsCureFound(this.cureIndex - 1);
                Color color = CureMaterials.All[Mathf.Max(0, this.cureIndex - 1)].Color;
                // Found, it springs out and floats as on the reward screen; locked, its shape stands still.
                float s = found ? UiSparks.OutBack(Mathf.Clamp01(t / 0.5f)) * (1f + 0.018f * Mathf.Sin(t * 2.6f)) : 1f;
                this.itemPicture.rectTransform.localScale = new Vector3(s, s, 1f);
                this.itemPicture.rectTransform.anchoredPosition = found ? new Vector2(0f, 5f * Mathf.Sin(t * 1.7f)) : Vector2.zero;
                this.itemPicture.rectTransform.localRotation = Quaternion.Euler(0f, 0f, found ? 1.3f * Mathf.Sin(t * 1.1f) : 0f);
                this.itemRays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -9f * t);
                this.itemRays.color = UiSparks.Fade(Color.Lerp(color, Color.white, 0.35f), 0.42f + 0.1f * Mathf.Sin(t * 2.2f));
                this.itemGlow.color = UiSparks.Fade(Color.Lerp(color, Color.white, 0.5f), 0.4f + 0.18f * Mathf.Sin(t * 2.6f));
            }
            else if (this.brewView.activeSelf)
            {
                for (int i = 0; i < this.brewItems.Count; i++)
                {
                    bool found = IsCureFound(i);
                    this.brewItems[i].rectTransform.anchoredPosition = BrewSlot(i) + new Vector2(0f, found ? 5f * Mathf.Sin(t * 1.8f + i * 1.1f) : 0f);
                    if (found) this.brewHalos[i].rectTransform.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(t * 2.4f + i));
                }
                float glow = 1f + 0.06f * Mathf.Sin(t * 2.8f);
                this.brewGlow.rectTransform.localScale = new Vector3(glow, glow, 1f);

                // Light runs from each found material down into the vial, and bubbles rise in what is in it.
                this.cureOwed += dt;
                while (this.cureOwed >= 0.07f)
                {
                    this.cureOwed -= 0.07f;
                    int i = Random.Range(0, CureMaterials.All.Count);
                    if (!IsCureFound(i)) continue;
                    Vector2 from = BrewSlot(i) + Random.insideUnitCircle * 14f;
                    var mouth = new Vector2(0f, BrewVialY + BrewVialHeight * CampaignEnding.VialMouth);
                    this.brewSparks.Flow(from, new Vector2(from.x * 0.45f, mouth.y + 70f), mouth, Random.Range(1f, 1.5f), Random.Range(14f, 24f),
                        Color.Lerp(CureMaterials.All[i].Color, Color.white, 0.35f));
                    float depth = this.brewFill.fillAmount * (CampaignEnding.GlassTop - CampaignEnding.GlassBottom) * BrewVialHeight;
                    if (depth < 10f) continue;
                    float speed = Random.Range(26f, 48f);
                    this.brewSparks.Emit(new Vector2(Random.Range(-30f, 30f), BrewVialY + (CampaignEnding.GlassBottom - 0.5f) * BrewVialHeight + 5f),
                        new Vector2(0f, speed), depth / speed, Random.Range(7f, 13f), new Color(1f, 1f, 1f, 0.7f), Random.Range(-8f, 8f));
                }
            }
            else if (this.serumView.activeSelf)
            {
                this.serumGlow.color = UiSparks.Fade(new Color32(0xff, 0xf4, 0xd6, 0xff), 0.3f + 0.18f * Mathf.Sin(t * 3.4f));
                this.cureOwed += dt;
                while (this.cureOwed >= 0.06f)
                {
                    this.cureOwed -= 0.06f;
                    int i = Random.Range(0, CampaignEnding.Ribbons.GetLength(0));
                    Vector2 spread = Random.insideUnitCircle * 4f;
                    this.serumSparks.Flow(SerumPoint(CampaignEnding.Ribbons[i, 0]) + spread, SerumPoint(CampaignEnding.Ribbons[i, 1]) + spread,
                        SerumPoint(CampaignEnding.Ribbons[i, 2]), Random.Range(0.9f, 1.4f), Random.Range(14f, 24f), Color.Lerp(CureMaterials.All[i].Color, Color.white, 0.5f));
                }
            }
        }

        // Where a material stands on the serum's page, from the bottom middle: an arc over the vial.
        private static Vector2 BrewSlot(int i) => new Vector2((i - 2) * 186f, 334f + 22f * (1f - Mathf.Abs(i - 2f) / 2f));

        // A point given in shares of the serum's picture, from its middle.
        private Vector2 SerumPoint(Vector2 share) => Vector2.Scale(share - Middle, this.serumPicture.sizeDelta);

        // ---------- widgets ----------

        // The picture area: a level card's frame, emptied and stretched over where the three cards are.
        private void BuildCureView()
        {
            Transform panel = this.nameLabel.transform.parent;
            GameObject frame = Instantiate(this.cards[0].root, panel);
            frame.name = "Cure";
            frame.SetActive(true);
            Transform outline = null;
            for (int i = frame.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = frame.transform.GetChild(i);
                if (child.name == "Outline")
                {
                    outline = child;
                    continue;
                }
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            Spot.At(36f, 270f, CureWidth, CureHeight).Put((RectTransform)frame.transform);
            this.cureView = frame;

            RectTransform stage = Part("Stage", frame.transform);
            stage.anchorMin = Vector2.zero;
            stage.anchorMax = Vector2.one;
            stage.offsetMin = new Vector2(CureInset, CureInset);
            stage.offsetMax = new Vector2(-CureInset, -CureInset);
            stage.gameObject.AddComponent<RectMask2D>();
            if (outline != null) outline.SetAsLastSibling();

            BuildItemView(stage);
            BuildBrewView(stage);
            BuildSerumView(stage);
        }

        // A reward picture, as wide as the area, its plain dark band left below the area's bottom edge.
        private static Image WidePicture(string name, Transform parent)
        {
            Image image = NewImage(name, parent, Color.white);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = Vector2.zero;
            float width = CureWidth - 2f * CureInset;
            rect.sizeDelta = new Vector2(width, width * 940f / 1672f);
            return image;
        }

        private void BuildItemView(RectTransform stage)
        {
            RectTransform view = Fill("Item", stage);
            this.itemView = view.gameObject;
            this.itemMap = WidePicture("Map", view);
            Transform map = this.itemMap.transform;

            this.itemRays = NewImage("Rays", map, Color.clear);
            this.itemRays.sprite = UiSparks.Rays;
            Put(this.itemRays.rectTransform, CureItemScreen.HaloCenter, Vector2.zero, new Vector2(980f, 980f));
            this.itemGlow = NewImage("Glow", map, Color.clear);
            this.itemGlow.sprite = HudWaxIntro.GlowSprite;
            Put(this.itemGlow.rectTransform, CureItemScreen.HaloCenter, Vector2.zero, new Vector2(600f, 600f));

            this.itemPicture = NewImage("Picture", map, Color.white);
            this.itemPicture.rectTransform.anchorMin = CureItemScreen.ItemMin;
            this.itemPicture.rectTransform.anchorMax = CureItemScreen.ItemMax;
            this.itemPicture.rectTransform.offsetMin = this.itemPicture.rectTransform.offsetMax = Vector2.zero;

            this.itemSparks = UiSparks.Create("Sparks", map);
            Put(this.itemSparks.rectTransform, CureItemScreen.HaloCenter, Vector2.zero, Vector2.zero);
            this.itemSparks.Area = new Rect(-320f, -200f, 640f, 200f);
            this.itemSparks.Rise = 50f;
            this.itemSparks.Size = new Vector2(6f, 15f);

            this.itemLock = MakePadlock(map, CureItemScreen.HaloCenter, 104f);

            // Along the bottom: where it comes from, and one dot a material.
            Image band = NewImage("Band", view, new Color(0.03f, 0.02f, 0.07f, 0.82f));
            band.rectTransform.anchorMin = Vector2.zero;
            band.rectTransform.anchorMax = new Vector2(1f, 0f);
            band.rectTransform.pivot = BottomMiddle;
            band.rectTransform.offsetMin = Vector2.zero;
            band.rectTransform.offsetMax = new Vector2(0f, 48f);
            this.itemCaption = CureLabel("Caption", band.transform, this.metaLabel, 20f, CureLight, TextAlignmentOptions.MidlineLeft);
            this.itemCaption.characterSpacing = 3f;
            RectTransform caption = this.itemCaption.rectTransform;
            caption.anchorMin = Vector2.zero;
            caption.anchorMax = Vector2.one;
            caption.offsetMin = new Vector2(20f, 0f);
            caption.offsetMax = new Vector2(-300f, 0f);
            for (int i = 0; i < CureMaterials.All.Count; i++)
            {
                Image dot = NewImage("Dot" + (i + 1), band.transform, CureOff);
                Put(dot.rectTransform, new Vector2(1f, 0.5f), new Vector2(-44f - 50f * (CureMaterials.All.Count - 1 - i), 0f), new Vector2(42f, 7f));
                this.itemDots.Add(dot);
            }
        }

        private void BuildBrewView(RectTransform stage)
        {
            RectTransform view = Fill("Brew", stage);
            this.brewView = view.gameObject;
            Image back = NewImage("Back", view, CureNight);
            Fill(back.rectTransform);
            Image haze = NewImage("Haze", view, new Color(0.27f, 0.2f, 0.5f, 0.45f));
            haze.sprite = HudWaxIntro.GlowSprite;
            Put(haze.rectTransform, BottomMiddle, new Vector2(0f, 150f), new Vector2(1500f, 760f));

            this.brewGlow = NewImage("VialGlow", view, Color.clear);
            this.brewGlow.sprite = HudWaxIntro.GlowSprite;
            Put(this.brewGlow.rectTransform, BottomMiddle, new Vector2(0f, BrewVialY), new Vector2(380f, 380f));

            for (int i = 0; i < CureMaterials.All.Count; i++)
            {
                CureMaterials.Material material = CureMaterials.All[i];
                Vector2 at = BrewSlot(i);
                Image halo = NewImage("Halo" + material.Code, view, Color.clear);
                halo.sprite = HudWaxIntro.GlowSprite;
                Put(halo.rectTransform, BottomMiddle, at, new Vector2(210f, 210f));
                Image item = NewImage("Item" + material.Code, view, Color.white);
                item.sprite = CureItemScreen.Picture(material.Code + "_item");
                item.preserveAspect = true;
                item.enabled = item.sprite != null;
                Put(item.rectTransform, BottomMiddle, at, new Vector2(118f, 118f));
                TMP_Text name = CureLabel("Name" + material.Code, view, this.metaLabel, 19f, CureLight, TextAlignmentOptions.Center);
                name.text = material.Name.ToUpperInvariant();
                name.characterSpacing = 1f;
                name.enableAutoSizing = true;
                name.fontSizeMin = 13f;
                name.fontSizeMax = 19f;
                Put(name.rectTransform, BottomMiddle, at + new Vector2(0f, -76f), new Vector2(180f, 24f));
                TMP_Text map = CureLabel("Map" + material.Code, view, this.descriptionLabel, 17f, CureDim, TextAlignmentOptions.Center);
                Put(map.rectTransform, BottomMiddle, at + new Vector2(0f, -98f), new Vector2(180f, 22f));
                this.brewHalos.Add(halo);
                this.brewItems.Add(item);
                this.brewNames.Add(name);
                this.brewMaps.Add(map);
            }

            // The ending's vial: the dark inside of the glass, the serum standing in it, the steel frame over both.
            RectTransform vial = Part("Vial", view);
            Put(vial, BottomMiddle, new Vector2(0f, BrewVialY), new Vector2(BrewVialHeight * CampaignEnding.VialAspect, BrewVialHeight));
            Sprite liquid = CureItemScreen.Picture("VialLiquid");
            Image glass = NewImage("Glass", vial, new Color32(0x1c, 0x1a, 0x30, 0xff));
            glass.sprite = liquid;
            Fill(glass.rectTransform);
            this.brewFill = NewImage("Serum", vial, CureLight);
            this.brewFill.sprite = CampaignEnding.GlassPart(liquid);
            this.brewFill.type = Image.Type.Filled;
            this.brewFill.fillMethod = Image.FillMethod.Vertical;
            this.brewFill.fillOrigin = (int)Image.OriginVertical.Bottom;
            this.brewFill.rectTransform.anchorMin = new Vector2(0f, CampaignEnding.GlassBottom);
            this.brewFill.rectTransform.anchorMax = new Vector2(1f, CampaignEnding.GlassTop);
            this.brewFill.rectTransform.offsetMin = this.brewFill.rectTransform.offsetMax = Vector2.zero;
            Image steel = NewImage("Frame", vial, Color.white);
            steel.sprite = CureItemScreen.Picture("Vial");
            steel.enabled = steel.sprite != null;
            Fill(steel.rectTransform);

            this.brewSparks = UiSparks.Create("Sparks", view);
            Put(this.brewSparks.rectTransform, BottomMiddle, Vector2.zero, Vector2.zero);

            // Left of the vial how many are in, right of it the one to fetch next.
            this.brewCount = CureLabel("Count", view, this.nameLabel, 104f, CureAmber, TextAlignmentOptions.Center);
            Put(this.brewCount.rectTransform, BottomMiddle, new Vector2(-262f, 122f), new Vector2(300f, 110f));
            TMP_Text under = CureLabel("CountLabel", view, this.metaLabel, 18f, CureDim, TextAlignmentOptions.Center);
            under.text = "NGUYÊN LIỆU ĐÃ THU ĐƯỢC";
            under.characterSpacing = 3f;
            Put(under.rectTransform, BottomMiddle, new Vector2(-262f, 52f), new Vector2(320f, 24f));
            this.brewNext = CureLabel("Next", view, this.metaLabel, 26f, CureLight, TextAlignmentOptions.Center);
            this.brewNext.lineSpacing = 4f;
            Put(this.brewNext.rectTransform, BottomMiddle, new Vector2(262f, 100f), new Vector2(320f, 130f));
        }

        private void BuildSerumView(RectTransform stage)
        {
            RectTransform view = Fill("Serum", stage);
            this.serumView = view.gameObject;
            Image picture = WidePicture("Picture", view);
            picture.sprite = CureItemScreen.Picture("Serum");
            picture.enabled = picture.sprite != null;
            this.serumPicture = picture.rectTransform;
            this.serumGlow = NewImage("Glow", picture.transform, Color.clear);
            this.serumGlow.sprite = HudWaxIntro.GlowSprite;
            Put(this.serumGlow.rectTransform, CampaignEnding.SerumVial, Vector2.zero, new Vector2(270f, 270f));
            this.serumSparks = UiSparks.Create("Sparks", picture.transform);
            Put(this.serumSparks.rectTransform, Middle, Vector2.zero, Vector2.zero);
        }

        // A padlock on a dark disc, as on a locked tower's cards.
        private static GameObject MakePadlock(Transform parent, Vector2 anchor, float size)
        {
            Image disc = NewImage("Padlock", parent, new Color(0.04f, 0.04f, 0.07f, 0.82f));
            disc.sprite = LockArt.Disc;
            Put(disc.rectTransform, anchor, Vector2.zero, new Vector2(size, size));
            Image ring = NewImage("Ring", disc.transform, new Color(LockColor.r, LockColor.g, LockColor.b, 0.9f));
            ring.sprite = LockArt.Ring;
            Fill(ring.rectTransform);
            Image glyph = NewImage("Glyph", disc.transform, new Color32(0xf2, 0xe6, 0xd2, 0xff));
            glyph.sprite = LockArt.Lock;
            Put(glyph.rectTransform, Middle, new Vector2(0f, 2f), new Vector2(size * 0.5f, size * 0.615f));
            return disc.gameObject;
        }

        private static TMP_Text CureLabel(string name, Transform parent, TMP_Text like, float size, Color color, TextAlignmentOptions alignment)
        {
            var label = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            if (like != null && like.font != null) label.font = like.font;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        private static RectTransform Part(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static RectTransform Fill(string name, Transform parent) => Fill(Part(name, parent));

        private static RectTransform Fill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        // Its middle at `position` from the point `anchor` of its parent.
        private static void Put(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = Middle;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
