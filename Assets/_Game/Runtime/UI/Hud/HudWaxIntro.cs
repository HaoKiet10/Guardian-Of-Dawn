using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The night before a wax type first comes in the campaign, a card in the middle of the screen introduces
    // it: its picture moving, its name, what it does, the structures that beat it (only those the map offers;
    // ones not researched yet are dimmed) and the ones wasted on it. Each type is shown once in the whole
    // campaign (WaxCodex); the tutorial shows none. While the card is open the day cannot start.
    //
    // LevelHud adds it at load and it builds its own widgets, like the ability tiles, so the HUD prefab is
    // unchanged: the frame and the button are copied from the pause menu, the fonts from the HUD's labels.
    // Motion runs on unscaled time.
    public class HudWaxIntro : HudPart
    {
        private static readonly Color Amber = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        private static readonly Color NightColor = new Color32(0x07, 0x07, 0x0d, 0xff);
        private static readonly Color Steel = new Color32(0x55, 0x52, 0x4f, 0xff);
        private static readonly Color TextLight = new Color32(0xe9, 0xe4, 0xda, 0xff);
        private static readonly Color TextDim = new Color32(0xb4, 0xad, 0xa0, 0xff);
        private static readonly Color Danger = new Color32(0xe2, 0x41, 0x2f, 0xff);

        // After the level's fade in and its first banner, and after the nightfall banner.
        private const float FirstNightDelay = 3.2f;
        private const float NightfallDelay = 2.8f;
        private const float FadeSeconds = 0.3f;
        private const float BoxWidth = 1060f, BoxHeight = 580f;
        private const int MaxCounters = 4;

        private static Sprite white;
        private static Sprite glowSprite;
        // Each portrait strip cut into its frames once.
        private static readonly Dictionary<Texture2D, Sprite[]> strips = new Dictionary<Texture2D, Sprite[]>();

        private GameObject overlay;
        private CanvasGroup group;
        private RectTransform box;
        private TMP_Text kicker;
        private TMP_Text title;
        private TMP_Text trait;
        private TMP_Text countersLabel;
        private RectTransform counterRow;
        private TMP_Text avoid;
        private TMP_Text page;
        private TMP_Text buttonLabel;
        private Image portrait;
        private Image portraitPlate;
        private Image portraitGlow;
        private TMP_FontAsset labelFont;
        private TMP_FontAsset bodyFont;

        private readonly List<WaxDefinition> queue = new List<WaxDefinition>();
        private int shown;
        private Sprite[] frames;
        private float fps = 8f;
        private float clock;
        private bool lockedDawn;
        private bool closing;

        public bool IsOpen => this.overlay != null && this.overlay.activeSelf;
        // True from nightfall until the card has been read: a card is due tonight, so the day may not start
        // (HudDawn asks), or a quick dawn would skip the card for good.
        public bool HoldsDawn => this.IsOpen || this.due;
        private bool due;
        public WaxDefinition Current => this.IsOpen && this.shown < this.queue.Count ? this.queue[this.shown] : null;

        private LevelRun listening;

        private void OnDestroy()
        {
            if (this.listening != null) this.listening.PhaseChanged -= OnPhaseChanged;
        }

        private IEnumerator Start()
        {
            Build();
            this.listening = this.Run;
            if (this.listening != null) this.listening.PhaseChanged += OnPhaseChanged;
            this.due = CardDue();
            yield return new WaitForSecondsRealtime(FirstNightDelay);
            TryShow();
            this.due = false;
        }

        private void OnPhaseChanged(LevelPhase phase)
        {
            if (phase == LevelPhase.Night && this.isActiveAndEnabled)
            {
                this.due = CardDue();
                StartCoroutine(ShowAfter(NightfallDelay));
            }
            // The day started before the card came up (dawn pressed quickly): they are here now, so they
            // count as met and the card is not shown late, on a later night.
            if (phase == LevelPhase.Day && !this.Run.IsTutorial && !this.Run.IsDemo)
            {
                foreach (WaxDefinition wax in WaxCodex.NewOn(this.Run.Definition, this.Run.Day)) WaxCodex.MarkSeen(wax);
            }
        }

        private IEnumerator ShowAfter(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            TryShow();
            this.due = false;
        }

        private bool CardDue()
        {
            LevelRun run = this.Run;
            return run != null && !run.IsTutorial && !run.IsDemo && !run.IsOver && WaxCodex.NewOn(run.Definition, run.Day).Count > 0;
        }

        // Shows the cards for tomorrow's wax types that have not been introduced yet, if any.
        public void TryShow()
        {
            LevelRun run = this.Run;
            if (run == null || run.IsTutorial || run.IsDemo || run.IsOver || run.Phase != LevelPhase.Night) return;
            Show(WaxCodex.NewOn(run.Definition, run.Day));
        }

        // Demo only, at night: the cards of every wax of the map, whether met or not.
        public void ShowAll()
        {
            if (!this.Run.IsDemo || this.Run.Phase != LevelPhase.Night) return;
            var all = new List<WaxDefinition>();
            foreach (LevelDefinition.WaveEntry entry in this.Run.Definition.Days[this.Run.Day - 1].entries)
            {
                if (entry.wax != null && !all.Contains(entry.wax)) all.Add(entry.wax);
            }
            all.Sort((a, b) => a.IsBoss.CompareTo(b.IsBoss));
            Show(all);
        }

        private void Show(List<WaxDefinition> fresh)
        {
            if (this.overlay == null || this.IsOpen || fresh.Count == 0) return;

            this.queue.Clear();
            this.queue.AddRange(fresh);
            this.shown = 0;
            this.lockedDawn = this.Hud.DawnKeyLocked;
            this.Hud.DawnKeyLocked = true;
            Fill(this.queue[0]);
            this.overlay.SetActive(true);
            StartCoroutine(Open());
        }

        // "ĐÃ HIỂU" / "TIẾP": this one is seen; on to the next card or close.
        public void Next()
        {
            if (!this.IsOpen || this.closing) return;
            if (!this.Run.IsDemo) WaxCodex.MarkSeen(this.queue[this.shown]);
            this.shown++;
            StartCoroutine(this.shown < this.queue.Count ? Swap() : Close());
        }

        private IEnumerator Open()
        {
            this.group.alpha = 0f;
            float elapsed = 0f;
            while (elapsed < FadeSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / FadeSeconds);
                float eased = 1f - (1f - t) * (1f - t);
                this.group.alpha = eased;
                float s = Mathf.Lerp(0.94f, 1f, eased);
                this.box.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            this.group.alpha = 1f;
            this.box.localScale = Vector3.one;
        }

        private IEnumerator Swap()
        {
            this.closing = true;
            yield return Tween(this.group, 1f, 0.35f, FadeSeconds * 0.5f);
            Fill(this.queue[this.shown]);
            yield return Tween(this.group, 0.35f, 1f, FadeSeconds * 0.5f);
            this.closing = false;
        }

        private IEnumerator Close()
        {
            this.closing = true;
            yield return Tween(this.group, 1f, 0f, FadeSeconds);
            this.overlay.SetActive(false);
            this.Hud.DawnKeyLocked = this.lockedDawn;
            this.closing = false;
        }

        private void Update()
        {
            if (!this.IsOpen || this.frames == null || this.frames.Length == 0) return;
            this.clock += Time.unscaledDeltaTime;
            this.portrait.sprite = this.frames[Mathf.FloorToInt(this.clock * this.fps) % this.frames.Length];
        }

        // ---------- the card's contents ----------

        private void Fill(WaxDefinition wax)
        {
            bool boss = wax.IsBoss;
            // The bounty is the same on every map, so the card can name it.
            SetText(this.kicker, (boss ? "TRÙM · XUẤT HIỆN NGÀY MAI" : "DỊ THỂ SÁP MỚI · XUẤT HIỆN NGÀY MAI")
                                 + "  ·  <color=#f2a33a>HẠ: +" + wax.ResourceDrop + " TÀI NGUYÊN</color>");
            this.kicker.color = boss ? Danger : TextDim;
            SetText(this.title, wax.DisplayName.ToUpperInvariant());
            SetText(this.trait, wax.IntroTrait);
            this.portraitGlow.color = boss ? new Color(Danger.r, Danger.g, Danger.b, 0.45f) : new Color(Amber.r, Amber.g, Amber.b, 0.22f);

            if (wax.IntroPortrait != null)
            {
                this.frames = Strip(wax.IntroPortrait);
                this.fps = 8f;
            }
            else
            {
                WaxArtLibrary library = this.Hud.GetComponentInChildren<RouteForecast>(true)?.Library;
                WaxArtLibrary.Entry entry = library != null ? library.Find(wax) : null;
                this.frames = FirstRow(entry);
                this.fps = entry == null ? 8f : entry.idle.Length > 0 ? entry.idleFps : entry.walkFps;
            }
            this.clock = 0f;
            this.portrait.sprite = this.frames.Length > 0 ? this.frames[0] : null;
            this.portrait.enabled = this.portrait.sprite != null;

            FillCounters(wax);

            var names = new List<string>();
            foreach (LevelDefinition.BuildOption option in Offered(wax.WeakAgainst)) names.Add(option.label);
            SetText(this.avoid, names.Count == 0 ? "" : "TRÁNH: " + string.Join(", ", names));

            bool more = this.shown + 1 < this.queue.Count;
            SetText(this.buttonLabel, more ? "TIẾP" : "ĐÃ HIỂU");
            SetText(this.page, this.queue.Count > 1 ? (this.shown + 1) + " / " + this.queue.Count : "");
        }

        // A portrait strip: square frames side by side.
        private static Sprite[] Strip(Texture2D texture)
        {
            if (strips.TryGetValue(texture, out Sprite[] cut) && cut.Length > 0 && cut[0] != null) return cut;
            int size = texture.height, count = Mathf.Max(1, texture.width / size);
            cut = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                cut[i] = Sprite.Create(texture, new Rect(i * size, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                cut[i].name = texture.name + "_" + i;
            }
            return strips[texture] = cut;
        }

        // The S row (toward the camera): the idle loop if the wax has one, else its walk.
        private static Sprite[] FirstRow(WaxArtLibrary.Entry entry)
        {
            if (entry == null) return new Sprite[0];
            Sprite[] sheet = entry.idle.Length > 0 ? entry.idle : entry.walk;
            int columns = entry.idle.Length > 0 ? entry.idleColumns : entry.walkColumns;
            int count = Mathf.Min(columns, sheet.Length);
            var row = new Sprite[count];
            System.Array.Copy(sheet, row, count);
            return row;
        }

        // The map's build options for these structures, in the order the wax lists them.
        private List<LevelDefinition.BuildOption> Offered(IReadOnlyList<StructureDefinition> structures)
        {
            var result = new List<LevelDefinition.BuildOption>();
            if (structures == null) return result;
            foreach (StructureDefinition structure in structures)
            {
                if (structure == null) continue;
                foreach (LevelDefinition.BuildOption option in this.Run.Definition.BuildOptions)
                {
                    if (option.prefab != null && option.prefab.Definition == structure && !result.Contains(option))
                    {
                        result.Add(option);
                        break;
                    }
                }
            }
            return result;
        }

        private void FillCounters(WaxDefinition wax)
        {
            for (int i = this.counterRow.childCount - 1; i >= 0; i--) Destroy(this.counterRow.GetChild(i).gameObject);
            List<LevelDefinition.BuildOption> options = Offered(wax.Counters);
            this.countersLabel.gameObject.SetActive(options.Count > 0);
            int count = Mathf.Min(options.Count, MaxCounters);
            for (int i = 0; i < count; i++) Chip(options[i], i);
        }

        // One counter: the structure's tier 0 picture and name; dimmed with "CHƯA MỞ" until researched.
        private void Chip(LevelDefinition.BuildOption option, int index)
        {
            const float width = 138f, height = 112f, gap = 10f;
            Image back = NewImage("Counter", this.counterRow, new Color(Steel.r, Steel.g, Steel.b, 0.45f));
            Place(back.rectTransform, new Vector2(0f, 1f), new Vector2(index * (width + gap), 0f), new Vector2(width, height), new Vector2(0f, 1f));
            var chipGroup = back.gameObject.AddComponent<CanvasGroup>();
            bool unlocked = this.Run.IsUnlocked(option);
            chipGroup.alpha = unlocked ? 1f : 0.45f;

            StructureDefinition structure = option.prefab.Definition;
            Image icon = NewImage("Icon", back.transform, Color.white);
            Place(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(76f, 76f), new Vector2(0.5f, 1f));
            icon.sprite = structure.Icon;
            icon.preserveAspect = true;
            icon.enabled = structure.Icon != null;
            if (structure.IconHead != null)
            {
                Image head = NewImage("Head", icon.transform, Color.white);
                Place(head.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, (structure.IconHeadHeight - 0.5f) * 76f), new Vector2(76f, 76f));
                head.sprite = structure.IconHead;
                head.preserveAspect = true;
            }

            TMP_Text name = NewText("Name", back.transform, option.label, this.labelFont, 20f, TextLight);
            Place(name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(width - 8f, 28f), new Vector2(0.5f, 0f));
            name.alignment = TextAlignmentOptions.Center;
            name.enableAutoSizing = true;
            name.fontSizeMin = 14f;
            name.fontSizeMax = 20f;

            if (!unlocked)
            {
                TMP_Text locked = NewText("Locked", back.transform, "CHƯA MỞ", this.labelFont, 15f, Amber);
                Place(locked.rectTransform, new Vector2(1f, 1f), new Vector2(-6f, -4f), new Vector2(90f, 20f), new Vector2(1f, 1f));
                locked.alignment = TextAlignmentOptions.TopRight;
                var lockedGroup = locked.gameObject.AddComponent<CanvasGroup>();
                lockedGroup.ignoreParentGroups = true;
            }
        }

        // ---------- widgets ----------

        private void Build()
        {
            TMP_FontAsset titleFont = FindFont("BigShoulders");
            this.labelFont = FindFont("BarlowCondensed-SemiBold");
            this.bodyFont = FindFont("BarlowCondensed-Medium");

            RectTransform root = (RectTransform)this.transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            // Under the pause menu, the end screen and the fade, so those still draw over the card.
            HudPauseMenu pause = this.Hud.GetComponentInChildren<HudPauseMenu>(true);
            if (pause != null) this.transform.SetSiblingIndex(pause.transform.GetSiblingIndex());

            Image dim = NewImage("Panel", this.transform, new Color(NightColor.r, NightColor.g, NightColor.b, 0.78f));
            dim.raycastTarget = true;
            Stretch(dim.rectTransform);
            this.overlay = dim.gameObject;
            this.group = this.overlay.AddComponent<CanvasGroup>();

            // The frame of the pause menu's box, so the card looks like the HUD's other panels.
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
            this.kicker = NewText("Kicker", this.box, "", this.labelFont, 24f, TextDim);
            this.kicker.characterSpacing = 4f;
            Place(this.kicker.rectTransform, topLeft, new Vector2(56f, -34f), new Vector2(BoxWidth - 112f, 30f), topLeft);
            // Kicker plus bounty: shrinks rather than wrap if a long name and bounty don't fit on one line.
            this.kicker.enableAutoSizing = true;
            this.kicker.fontSizeMax = 24f;
            this.kicker.fontSizeMin = 16f;
            this.kicker.textWrappingMode = TextWrappingModes.NoWrap;

            // Left: the wax on a soft plate.
            // A dark well a shade lighter than the card, a soft glow behind the wax (amber, red for a boss)
            // and a thin steel rim; the wax stands on it whole, never cropped.
            Image rim = NewImage("Rim", this.box, new Color(Steel.r, Steel.g, Steel.b, 0.7f));
            rim.sprite = White;
            Place(rim.rectTransform, topLeft, new Vector2(54f, -82f), new Vector2(344f, 384f), topLeft);
            this.portraitPlate = NewImage("Plate", this.box, new Color32(0x13, 0x12, 0x1b, 0xff));
            this.portraitPlate.sprite = White;
            Place(this.portraitPlate.rectTransform, topLeft, new Vector2(56f, -84f), new Vector2(340f, 380f), topLeft);
            this.portraitPlate.gameObject.AddComponent<RectMask2D>();
            this.portraitGlow = NewImage("Glow", this.portraitPlate.transform, new Color(Amber.r, Amber.g, Amber.b, 0.22f));
            this.portraitGlow.sprite = GlowSprite;
            Place(this.portraitGlow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(420f, 420f));
            this.portrait = NewImage("Portrait", this.portraitPlate.transform, Color.white);
            this.portrait.preserveAspect = true;
            Place(this.portrait.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(336f, 336f), new Vector2(0.5f, 0f));

            // Right: name, what it does, what beats it.
            const float right = 430f, column = BoxWidth - right - 56f;
            this.title = NewText("Title", this.box, "", titleFont, 62f, Amber);
            this.title.enableAutoSizing = true;
            this.title.fontSizeMin = 36f;
            this.title.fontSizeMax = 62f;
            Place(this.title.rectTransform, topLeft, new Vector2(right, -78f), new Vector2(column, 76f), topLeft);

            this.trait = NewText("Trait", this.box, "", this.bodyFont, 28f, TextLight);
            this.trait.textWrappingMode = TextWrappingModes.Normal;
            this.trait.alignment = TextAlignmentOptions.TopLeft;
            Place(this.trait.rectTransform, topLeft, new Vector2(right, -162f), new Vector2(column, 100f), topLeft);

            this.countersLabel = NewText("CountersLabel", this.box, "KHẮC CHẾ", this.labelFont, 24f, Amber);
            this.countersLabel.characterSpacing = 3f;
            Place(this.countersLabel.rectTransform, topLeft, new Vector2(right, -272f), new Vector2(column, 30f), topLeft);
            this.counterRow = Child("Counters", this.box);
            Place(this.counterRow, topLeft, new Vector2(right, -308f), new Vector2(column, 112f), topLeft);

            this.avoid = NewText("Avoid", this.box, "", this.labelFont, 22f, Danger);
            this.avoid.characterSpacing = 1f;
            Place(this.avoid.rectTransform, topLeft, new Vector2(right, -432f), new Vector2(column, 30f), topLeft);

            // Bottom: which card of how many, and the button.
            this.page = NewText("Page", this.box, "", this.labelFont, 24f, TextDim);
            Place(this.page.rectTransform, Vector2.zero, new Vector2(56f, 44f), new Vector2(200f, 30f), Vector2.zero);

            Button button = template != null ? template : MakeButton();
            button.name = "OkButton";
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(Next);
            Place((RectTransform)button.transform, new Vector2(1f, 0f), new Vector2(-56f, 36f), new Vector2(320f, 66f), new Vector2(1f, 0f));
            this.buttonLabel = button.GetComponentInChildren<TMP_Text>(true);

            this.overlay.SetActive(false);
        }

        // Only if the HUD has no pause menu to copy from.
        private Button MakeButton()
        {
            Image back = NewImage("OkButton", this.box, new Color(Amber.r, Amber.g, Amber.b, 0.9f));
            back.raycastTarget = true;
            var button = back.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            back.gameObject.AddComponent<Audio.ButtonSound>();
            TMP_Text label = NewText("Label", back.transform, "ĐÃ HIỂU", this.labelFont, 28f, NightColor);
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

        internal static Sprite White
        {
            get
            {
                if (white != null) return white;
                var texture = new Texture2D(4, 4) { hideFlags = HideFlags.DontSave };
                var pixels = new Color32[16];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
                texture.SetPixels32(pixels);
                texture.Apply();
                return white = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        // A round glow, white in the middle fading to nothing at the edge.
        internal static Sprite GlowSprite
        {
            get
            {
                if (glowSprite != null) return glowSprite;
                const int size = 128;
                var texture = new Texture2D(size, size) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x - size / 2f + 0.5f, y - size / 2f + 0.5f).magnitude / (size / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                return glowSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        internal static RectTransform Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        internal static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot ?? anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        internal static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        internal static Image NewImage(string name, Transform parent, Color color)
        {
            RectTransform rect = Child(name, parent);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static TMP_Text NewText(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color)
        {
            RectTransform rect = Child(name, parent);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }
    }
}
