using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static GuardianOfDawn.UI.HudWaxIntro;

namespace GuardianOfDawn.UI
{
    // After a campaign map is won, a "PHẦN THƯỞNG" card over the end screen: what the map gave (its cure
    // ingredient, the wax taken down, the next map opened) and a card for each tower the next map adds
    // (TowerUnlocks) with its picture, the wax it is for, what it does and its price, read from the next map's
    // own level data (CampaignLevels). After the last map it says the campaign is done instead. "TIẾP TỤC"
    // closes it onto the end screen and its buttons.
    //
    // LevelHud adds it at load and it builds its own widgets like HudWaxIntro (frame and button copied from the
    // pause menu), so the HUD prefab is unchanged. Motion runs on unscaled time.
    public class HudVictoryRewards : HudPart
    {
        private static readonly Color Amber = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        private static readonly Color NightColor = new Color32(0x07, 0x07, 0x0d, 0xff);
        private static readonly Color Steel = new Color32(0x55, 0x52, 0x4f, 0xff);
        private static readonly Color TextLight = new Color32(0xe9, 0xe4, 0xda, 0xff);
        private static readonly Color TextDim = new Color32(0xb4, 0xad, 0xa0, 0xff);
        private static readonly Color Green = new Color32(0x8f, 0xf0, 0x7a, 0xff);

        private const float BoxWidth = 1180f, BoxHeight = 690f, Margin = 56f;
        private const float FadeSeconds = 0.3f;

        private GameObject overlay;
        private CanvasGroup group;
        private RectTransform box;
        private TMP_Text kicker;
        private TMP_Text title;
        private RectTransform tiles;
        private TMP_Text sectionLabel;
        private RectTransform cards;
        private TMP_Text closing;
        private TMP_FontAsset titleFont;
        private TMP_FontAsset labelFont;
        private TMP_FontAsset bodyFont;
        private readonly List<(RectTransform card, CanvasGroup fade, Image glow)> shownCards = new List<(RectTransform, CanvasGroup, Image)>();
        private Button continueButton;
        private float clock;
        private bool leaving;

        public bool IsOpen => this.overlay != null && this.overlay.activeSelf;
        // The towers on the card now, by StructureDefinition name (tests read it).
        public List<string> ShownTowers { get; } = new List<string>();

        private void Awake() => Build();

        // Fills the card for the map just won and opens it. Does nothing outside the campaign.
        public void Show()
        {
            LevelRun run = this.Run;
            string scene = SceneManager.GetActiveScene().name;
            if (this.overlay == null || run == null || run.IsTutorial || !CampaignSave.IsCampaignMap(scene)) return;

            CampaignLevels campaign = CampaignLevels.Load();
            string nextScene = CampaignSave.NextAfter(scene);
            LevelDefinition next = campaign != null ? campaign.For(nextScene) : null;
            LevelDefinition level = run.Definition;

            SetText(this.kicker, "PHẦN THƯỞNG · " + level.DisplayName.ToUpperInvariant() + " ĐỨNG VỮNG " + run.DayCount + " NGÀY");
            SetText(this.title, "BÌNH MINH ĐÃ QUA");

            ClearChildren(this.tiles);
            var rewards = new List<(string label, string value)>();
            if (!string.IsNullOrEmpty(level.Reward)) rewards.Add(("NGUYÊN LIỆU CHỮA TRỊ", level.Reward));
            rewards.Add(("ĐÃ HẠ", run.Kills + " Dị Thể Sáp"));
            if (run.PartsEarned > 0) rewards.Add(("LINH KIỆN", "+" + run.PartsEarned));
            rewards.Add(string.IsNullOrEmpty(nextScene) ? ("CHIẾN DỊCH", "Hoàn tất") : ("MỞ BẢN ĐỒ", next != null ? next.DisplayName : nextScene));
            float tileWidth = (BoxWidth - 2f * Margin - 16f * (rewards.Count - 1)) / rewards.Count;
            for (int i = 0; i < rewards.Count; i++) Tile(rewards[i].label, rewards[i].value, i, tileWidth);

            ClearChildren(this.cards);
            this.shownCards.Clear();
            this.ShownTowers.Clear();
            List<TowerUnlocks.Unlock> towers = string.IsNullOrEmpty(nextScene) ? new List<TowerUnlocks.Unlock>() : TowerUnlocks.NewOn(nextScene);
            bool any = towers.Count > 0;
            SetText(this.sectionLabel, any
                ? "THÁP MỚI · DÙNG TỪ " + (next != null ? next.DisplayName.ToUpperInvariant() : "BẢN ĐỒ TIẾP THEO")
                : string.IsNullOrEmpty(nextScene) ? "CHIẾN DỊCH HOÀN TẤT" : "");
            SetText(this.closing, any ? "" : string.IsNullOrEmpty(nextScene)
                ? "Dawnhold đã đứng vững qua cả năm bản đồ. Bình minh đã trở lại."
                : "Bản đồ tiếp theo không thêm tháp mới: hãy nâng cấp những tháp đã có.");
            float cardWidth = towers.Count == 0 ? 0f : Mathf.Min(540f, (BoxWidth - 2f * Margin - 20f * (towers.Count - 1)) / towers.Count);
            for (int i = 0; i < towers.Count; i++)
            {
                LevelDefinition.BuildOption option = CampaignLevels.OptionFor(next, towers[i].structure);
                Card(towers[i], option, i, cardWidth);
                this.ShownTowers.Add(towers[i].structure);
            }

            this.clock = 0f;
            this.leaving = false;
            this.overlay.SetActive(true);
            // Selected, so a pad's confirm button presses it.
            if (EventSystem.current != null && this.continueButton != null) EventSystem.current.SetSelectedGameObject(this.continueButton.gameObject);
            StartCoroutine(Open());
        }

        // "TIẾP TỤC": fades away onto the end screen.
        public void Close()
        {
            if (!this.IsOpen || this.leaving) return;
            this.leaving = true;
            StartCoroutine(CloseRoutine());
        }

        private IEnumerator Open()
        {
            this.group.alpha = 0f;
            float elapsed = 0f;
            while (elapsed < FadeSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float eased = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / FadeSeconds), 2f);
                this.group.alpha = eased;
                float s = Mathf.Lerp(0.94f, 1f, eased);
                this.box.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            this.group.alpha = 1f;
            this.box.localScale = Vector3.one;
        }

        private IEnumerator CloseRoutine()
        {
            yield return Tween(this.group, 1f, 0f, FadeSeconds);
            this.overlay.SetActive(false);
            this.leaving = false;
        }

        // The tower cards come up one after another, and their glows breathe.
        private void Update()
        {
            if (!this.IsOpen) return;
            this.clock += Time.unscaledDeltaTime;
            // Enter, Space or Escape close it too (after a moment, so the key that won the day doesn't).
            Keyboard keyboard = Keyboard.current;
            if (this.clock > 0.6f && keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame)) Close();
            for (int i = 0; i < this.shownCards.Count; i++)
            {
                float t = Mathf.Clamp01((this.clock - 0.25f - 0.15f * i) / 0.35f);
                float eased = 1f - (1f - t) * (1f - t);
                var (card, fade, glow) = this.shownCards[i];
                fade.alpha = eased;
                card.anchoredPosition = new Vector2(card.anchoredPosition.x, -24f * (1f - eased));
                if (glow != null)
                {
                    float pulse = 0.22f + 0.1f * Mathf.Sin(this.clock * 2.4f + i);
                    glow.color = new Color(Green.r, Green.g, Green.b, pulse);
                }
            }
        }

        // ---------- the card's contents ----------

        private void Tile(string label, string value, int index, float width)
        {
            Image back = NewImage("Reward", this.tiles, new Color(Steel.r, Steel.g, Steel.b, 0.35f));
            back.sprite = White;
            Place(back.rectTransform, new Vector2(0f, 1f), new Vector2(index * (width + 16f), 0f), new Vector2(width, 78f), new Vector2(0f, 1f));
            TMP_Text small = NewText("Label", back.transform, label, this.labelFont, 18f, TextDim);
            small.characterSpacing = 3f;
            Place(small.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -10f), new Vector2(width - 36f, 24f), new Vector2(0f, 1f));
            TMP_Text big = NewText("Value", back.transform, value, this.labelFont, 30f, TextLight);
            big.enableAutoSizing = true;
            big.fontSizeMin = 18f;
            big.fontSizeMax = 30f;
            Place(big.rectTransform, new Vector2(0f, 0f), new Vector2(18f, 8f), new Vector2(width - 36f, 38f), new Vector2(0f, 0f));
        }

        private void Card(TowerUnlocks.Unlock unlock, LevelDefinition.BuildOption option, int index, float width)
        {
            const float height = 268f, well = 150f;
            Image back = NewImage("Tower", this.cards, new Color(Steel.r, Steel.g, Steel.b, 0.3f));
            back.sprite = White;
            RectTransform card = back.rectTransform;
            Place(card, new Vector2(0f, 1f), new Vector2(index * (width + 20f), 0f), new Vector2(width, height), new Vector2(0f, 1f));
            CanvasGroup fade = back.gameObject.AddComponent<CanvasGroup>();
            fade.alpha = 0f;
            Image edge = NewImage("Edge", card, new Color(Green.r, Green.g, Green.b, 0.85f));
            edge.sprite = White;
            Place(edge.rectTransform, new Vector2(0f, 1f), Vector2.zero, new Vector2(width, 4f), new Vector2(0f, 1f));

            // The tower on a dark well with a green glow behind it.
            Image plate = NewImage("Well", card, new Color32(0x13, 0x12, 0x1b, 0xff));
            plate.sprite = White;
            Place(plate.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -20f), new Vector2(well, well + 20f), new Vector2(0f, 1f));
            plate.gameObject.AddComponent<RectMask2D>();
            Image glow = NewImage("Glow", plate.transform, new Color(Green.r, Green.g, Green.b, 0.25f));
            glow.sprite = GlowSprite;
            Place(glow.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(well * 1.3f, well * 1.3f));
            StructureDefinition structure = option != null && option.prefab != null ? option.prefab.Definition : null;
            if (structure != null && structure.Icon != null)
            {
                Image icon = NewImage("Icon", plate.transform, Color.white);
                Place(icon.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(well - 10f, well - 10f), new Vector2(0.5f, 0f));
                icon.sprite = structure.Icon;
                icon.preserveAspect = true;
                if (structure.IconHead != null)
                {
                    Image head = NewImage("Head", icon.transform, Color.white);
                    Place(head.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, (structure.IconHeadHeight - 0.5f) * (well - 10f)), new Vector2(well - 10f, well - 10f));
                    head.sprite = structure.IconHead;
                    head.preserveAspect = true;
                }
            }
            TMP_Text tag = NewText("New", plate.transform, "MỚI", this.labelFont, 18f, Green);
            tag.characterSpacing = 3f;
            Place(tag.rectTransform, new Vector2(0f, 1f), new Vector2(8f, -6f), new Vector2(80f, 22f), new Vector2(0f, 1f));

            // Name, what it is for, what it does, price and numbers.
            float left = 16f + well + 18f, column = width - left - 16f;
            string name = option != null && !string.IsNullOrEmpty(option.label) ? option.label : unlock.label;
            TMP_Text title = NewText("Name", card, name.ToUpperInvariant(), this.titleFont, 34f, Amber);
            title.enableAutoSizing = true;
            title.fontSizeMin = 22f;
            title.fontSizeMax = 34f;
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(left, -16f), new Vector2(column, 42f), new Vector2(0f, 1f));

            TMP_Text answers = NewText("Counters", card, "KHẮC CHẾ: " + unlock.answers, this.labelFont, 20f, Green);
            answers.textWrappingMode = TextWrappingModes.Normal;
            answers.enableAutoSizing = true;
            answers.fontSizeMin = 15f;
            answers.fontSizeMax = 20f;
            Place(answers.rectTransform, new Vector2(0f, 1f), new Vector2(left, -60f), new Vector2(column, 48f), new Vector2(0f, 1f));

            TMP_Text body = NewText("About", card, option != null ? option.description : "", this.bodyFont, 19f, TextLight);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.alignment = TextAlignmentOptions.TopLeft;
            body.enableAutoSizing = true;
            body.fontSizeMin = 13f;
            body.fontSizeMax = 19f;
            body.overflowMode = TextOverflowModes.Truncate;
            Place(body.rectTransform, new Vector2(0f, 1f), new Vector2(left, -112f), new Vector2(column, 112f), new Vector2(0f, 1f));

            string numbers = option != null && option.prefab != null
                ? "Giá " + option.prefab.Definition.BuildCost + "   ·   " + StructureText.Describe(option.prefab)
                : "";
            TMP_Text stats = NewText("Stats", card, numbers, this.bodyFont, 17f, TextDim);
            stats.enableAutoSizing = true;
            stats.fontSizeMin = 12f;
            stats.fontSizeMax = 17f;
            Place(stats.rectTransform, new Vector2(0f, 0f), new Vector2(16f, 12f), new Vector2(width - 32f, 24f), new Vector2(0f, 0f));

            this.shownCards.Add((card, fade, glow));
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--) Destroy(parent.GetChild(i).gameObject);
        }

        // ---------- widgets ----------

        private void Build()
        {
            this.titleFont = FindFont("BigShoulders");
            this.labelFont = FindFont("BarlowCondensed-SemiBold");
            this.bodyFont = FindFont("BarlowCondensed-Medium");

            RectTransform root = (RectTransform)this.transform;
            Stretch(root);
            // Over the end screen (it waits underneath), under the fade.
            HudEndScreen end = this.Hud.GetComponentInChildren<HudEndScreen>(true);
            if (end != null) this.transform.SetSiblingIndex(end.transform.GetSiblingIndex() + 1);

            Image dim = NewImage("Panel", this.transform, new Color(NightColor.r, NightColor.g, NightColor.b, 0.82f));
            dim.raycastTarget = true;
            Stretch(dim.rectTransform);
            this.overlay = dim.gameObject;
            this.group = this.overlay.AddComponent<CanvasGroup>();

            HudPauseMenu pause = this.Hud.GetComponentInChildren<HudPauseMenu>(true);
            Transform pauseBox = pause != null ? pause.transform.Find("Panel/Box") : null;
            Image boxImage = pauseBox != null ? Instantiate(pauseBox.GetComponent<Image>().gameObject, this.overlay.transform).GetComponent<Image>()
                                              : NewImage("Box", this.overlay.transform, new Color(0.11f, 0.11f, 0.16f, 0.97f));
            boxImage.name = "Box";
            this.box = boxImage.rectTransform;
            Button template = null;
            for (int i = this.box.childCount - 1; i >= 0; i--)
            {
                Transform child = this.box.GetChild(i);
                if (child.name == "Outline") continue;
                if (child.name == "ResumeButton") template = child.GetComponent<Button>();
                else DestroyImmediate(child.gameObject);
            }
            Place(this.box, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(BoxWidth, BoxHeight));

            var topLeft = new Vector2(0f, 1f);
            float inner = BoxWidth - 2f * Margin;
            this.kicker = NewText("Kicker", this.box, "", this.labelFont, 22f, TextDim);
            this.kicker.characterSpacing = 4f;
            this.kicker.enableAutoSizing = true;
            this.kicker.fontSizeMin = 14f;
            this.kicker.fontSizeMax = 22f;
            Place(this.kicker.rectTransform, topLeft, new Vector2(Margin, -30f), new Vector2(inner, 28f), topLeft);

            this.title = NewText("Title", this.box, "", this.titleFont, 64f, Amber);
            Place(this.title.rectTransform, topLeft, new Vector2(Margin, -60f), new Vector2(inner, 76f), topLeft);

            this.tiles = Child("Rewards", this.box);
            Place(this.tiles, topLeft, new Vector2(Margin, -146f), new Vector2(inner, 78f), topLeft);

            this.sectionLabel = NewText("Section", this.box, "", this.labelFont, 24f, Green);
            this.sectionLabel.characterSpacing = 3f;
            Place(this.sectionLabel.rectTransform, topLeft, new Vector2(Margin, -246f), new Vector2(inner, 30f), topLeft);

            this.cards = Child("Towers", this.box);
            Place(this.cards, topLeft, new Vector2(Margin, -284f), new Vector2(inner, 268f), topLeft);

            this.closing = NewText("Closing", this.box, "", this.bodyFont, 26f, TextLight);
            this.closing.textWrappingMode = TextWrappingModes.Normal;
            Place(this.closing.rectTransform, topLeft, new Vector2(Margin, -290f), new Vector2(inner, 120f), topLeft);

            Button button = template != null ? template : MakeButton();
            button.name = "ContinueButton";
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(Close);
            this.continueButton = button;
            Place((RectTransform)button.transform, new Vector2(1f, 0f), new Vector2(-Margin, 34f), new Vector2(320f, 66f), new Vector2(1f, 0f));
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = "TIẾP TỤC";

            this.overlay.SetActive(false);
        }

        // Only if the HUD has no pause menu to copy from.
        private Button MakeButton()
        {
            Image back = NewImage("ContinueButton", this.box, new Color(Amber.r, Amber.g, Amber.b, 0.9f));
            back.raycastTarget = true;
            var button = back.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            back.gameObject.AddComponent<Audio.ButtonSound>();
            TMP_Text label = NewText("Label", back.transform, "TIẾP TỤC", this.labelFont, 28f, NightColor);
            label.alignment = TextAlignmentOptions.Center;
            Stretch(label.rectTransform);
            return button;
        }

        private TMP_FontAsset FindFont(string name)
        {
            TMP_FontAsset any = null;
            foreach (TMP_Text text in this.Hud.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.font == null) continue;
                if (any == null) any = text.font;
                if (text.font.name.Contains(name)) return text.font;
            }
            return any;
        }
    }
}
