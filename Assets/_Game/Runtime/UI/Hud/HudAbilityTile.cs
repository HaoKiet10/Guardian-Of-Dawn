using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // One ability button in the column on the right of the HUD in the day (above where the dawn button sits at
    // night), across from the squad cards, slot 0 on top: a square tile with the ability's picture, its key in the top right corner and
    // its price in the bottom left. A click or the key starts aiming, again cancels.
    //
    // It moves so the player feels what it does:
    //   hover     the tile grows a little and a card beside the column says what the ability does and its price;
    //   press     it squashes and springs back;
    //   aiming    it stays lifted and enlarged, a glow in the ability's colour breathes round it, a shine runs
    //             across the picture, the picture itself moves (subclasses choose how), and the card turns
    //             into the aiming guide: how to aim, and a HUỶ button (right click works too);
    //   used      a white flash and a pop when the call goes out;
    //   refused   a click it can't take (no money, wrong map) shakes the tile and flashes the price red.
    // The price turns red and the picture dims when it can't be paid, or while the ability plays out; an
    // optional cooldown shows as a dark sweep with the seconds left.
    //
    // Each ability adds its tile to the Level HUD at load and the tile builds its own widgets, so the HUD
    // prefab is unchanged; the fonts are taken from the HUD's own labels. Motion runs on unscaled time.
    public abstract class HudAbilityTile : HudPart
    {
        protected static readonly Color Amber = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        protected static readonly Color NightColor = new Color32(0x07, 0x07, 0x0d, 0xff);
        protected static readonly Color Steel = new Color32(0x55, 0x52, 0x4f, 0xff);
        protected static readonly Color TextLight = new Color32(0xe9, 0xe4, 0xda, 0xff);
        protected static readonly Color TextDim = new Color32(0xb4, 0xad, 0xa0, 0xff);
        protected static readonly Color Danger = new Color32(0xe2, 0x41, 0x2f, 0xff);

        private const float TileSize = 112f, Gap = 12f, RightMargin = 60f;
        // The column stands a little more than one button up from the bottom margin (44).
        private const float Bottom = 44f + TileSize + Gap + 40f;
        private const int Slots = 5;
        // From the right edge to the card, which stands left of the column.
        private const float CardRight = RightMargin + TileSize + 20f;
        private const float CardWidth = 600f, CardHover = 176f, CardAiming = 200f;

        private static Sprite white;
        private static Sprite glowSprite;

        private RectTransform tile;
        private Button button;
        private Image frame;
        private Image glow;
        private Image picture;
        private Image backdrop;
        private Image shine;
        private Image whiteFlash;
        private Image sweep;
        private TMP_Text seconds;
        private TMP_Text price;

        private RectTransform card;
        private CanvasGroup cardGroup;
        private Image cardAccent;
        private TMP_Text cardTitle;
        private TMP_Text cardPrice;
        private TMP_Text cardBody;
        private TMP_Text cardNote;
        private GameObject cancel;
        private CanvasGroup cancelGroup;

        private PlayerAbility ability;
        private IAbilityAim aim;
        private bool hovered;
        private bool wasAiming;
        private bool wasBusy;
        private bool wasRecharging;
        private float hover;
        private float aimed;
        private float cardShown;
        private float pressAge = 99f;
        private float flashAge = 99f;
        private float shakeAge = 99f;

        // 0 = top.
        protected abstract int Slot { get; }
        protected abstract string Key { get; }
        protected abstract Sprite Picture { get; }
        // Fills the well behind the picture and stays still while it moves; null = the dark well.
        protected virtual Sprite Backdrop => null;
        // How far the picture sits inside the well (negative = larger than it, for art with room round it).
        protected virtual float PictureInset => 14f;
        protected virtual Color AimColor => Danger;
        protected abstract PlayerAbility FindAbility();
        // Shown on the card: the name, what it does (on hover) and how to aim (while aiming).
        protected abstract string Title { get; }
        protected abstract string Description { get; }
        protected abstract string Instructions { get; }

        // Moves the picture while aiming (`aimed` 0..1 eases in and out, `t` is unscaled seconds): a gentle
        // breathing bob by default.
        protected virtual void AnimatePicture(RectTransform picture, float aimed, float t)
        {
            float s = 1f + 0.06f * aimed * Mathf.Sin(t * 5f);
            picture.localScale = new Vector3(s, s, 1f);
            picture.localRotation = Quaternion.Euler(0f, 0f, 3f * aimed * Mathf.Sin(t * 3.1f));
            picture.anchoredPosition = new Vector2(0f, 4f * aimed * Mathf.Sin(t * 2.6f));
        }

        private void Awake()
        {
            var rect = (RectTransform)this.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Build();
        }

        protected static Sprite White
        {
            get
            {
                if (white != null) return white;
                var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var pixels = new Color32[16];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
                texture.SetPixels32(pixels);
                texture.Apply();
                return white = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        // A soft square: opaque in the middle, fading out toward every edge. The glow round an aiming tile.
        private static Sprite GlowSprite
        {
            get
            {
                if (glowSprite != null) return glowSprite;
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) / size * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
                    float a = Mathf.Clamp01((1f - Mathf.Max(dx, dy)) / 0.4f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * (3f - 2f * a) * 255f));
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                return glowSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        private void Build()
        {
            TMP_FontAsset titleFont = FindFont("BigShoulders"), labelFont = FindFont("BarlowCondensed-SemiBold"), bodyFont = FindFont("BarlowCondensed-Medium");
            var bottomRight = new Vector2(1f, 0f);

            // The tile's slot holds still; the tile inside it moves.
            var slot = new GameObject("Slot", typeof(RectTransform));
            slot.transform.SetParent(this.transform, false);
            Place((RectTransform)slot.transform, bottomRight, new Vector2(-RightMargin, Bottom + (Slots - 1 - Slot) * (TileSize + Gap)), new Vector2(TileSize, TileSize));

            this.glow = NewImage("Glow", slot.transform, AimColor);
            this.glow.sprite = GlowSprite;
            Stretch(this.glow.rectTransform, -26f);

            this.tile = (RectTransform)new GameObject("Tile", typeof(RectTransform)).transform;
            this.tile.SetParent(slot.transform, false);
            Stretch(this.tile, 0f);
            var back = this.tile.gameObject.AddComponent<Image>();
            back.color = new Color(NightColor.r, NightColor.g, NightColor.b, 0.85f);
            this.button = this.tile.gameObject.AddComponent<Button>();
            this.button.targetGraphic = back;
            this.button.transition = Selectable.Transition.None;
            this.button.onClick.AddListener(() => { if (this.aim != null) this.aim.Toggle(); });
            if (this.tile.GetComponent<Audio.ButtonSound>() == null) this.tile.gameObject.AddComponent<Audio.ButtonSound>();
            var events = this.tile.gameObject.AddComponent<EventTrigger>();
            On(events, EventTriggerType.PointerEnter, _ => this.hovered = true);
            On(events, EventTriggerType.PointerExit, _ => this.hovered = false);
            On(events, EventTriggerType.PointerDown, _ => this.pressAge = 0f);
            On(events, EventTriggerType.PointerClick, _ => { if (!this.button.interactable) this.shakeAge = 0f; });

            this.frame = NewImage("Frame", this.tile, Amber);
            Stretch(this.frame.rectTransform, 0f);
            Image well = NewImage("Well", this.tile, new Color(NightColor.r, NightColor.g, NightColor.b, 0.92f));
            Stretch(well.rectTransform, 3f);
            well.gameObject.AddComponent<RectMask2D>();

            this.backdrop = NewImage("Backdrop", well.transform, Color.white);
            this.backdrop.sprite = Backdrop;
            Stretch(this.backdrop.rectTransform, 0f);
            this.backdrop.enabled = this.backdrop.sprite != null;

            this.picture = NewImage("Picture", well.transform, Color.white);
            this.picture.sprite = Picture;
            this.picture.preserveAspect = true;
            Stretch(this.picture.rectTransform, PictureInset);
            this.picture.enabled = this.picture.sprite != null;

            // A slanted band of light that runs across the picture while aiming.
            this.shine = NewImage("Shine", well.transform, new Color(1f, 1f, 1f, 0.3f));
            this.shine.sprite = White;
            Place(this.shine.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 260f));
            this.shine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -24f);

            this.sweep = NewImage("Recharge", well.transform, new Color(NightColor.r, NightColor.g, NightColor.b, 0.72f));
            this.sweep.sprite = White;
            this.sweep.type = Image.Type.Filled;
            this.sweep.fillMethod = Image.FillMethod.Radial360;
            this.sweep.fillOrigin = (int)Image.Origin360.Top;
            this.sweep.fillClockwise = false;
            Stretch(this.sweep.rectTransform, 0f);
            this.seconds = NewText("Seconds", well.transform, "", titleFont, 44f, TextLight);
            this.seconds.alignment = TextAlignmentOptions.Center;
            Stretch(this.seconds.rectTransform, 0f);

            this.whiteFlash = NewImage("Flash", this.tile, new Color(1f, 1f, 1f, 0f));
            Stretch(this.whiteFlash.rectTransform, 0f);

            Image keyBack = NewImage("Key", this.tile, new Color(Steel.r, Steel.g, Steel.b, 0.95f));
            Place(keyBack.rectTransform, new Vector2(1f, 1f), new Vector2(-7f, -7f), new Vector2(30f, 28f), new Vector2(1f, 1f));
            TMP_Text key = NewText("Label", keyBack.transform, Key, labelFont, 20f, TextLight);
            key.alignment = TextAlignmentOptions.Center;
            Stretch(key.rectTransform, 0f);

            Image priceBack = NewImage("Cost", this.tile, new Color(NightColor.r, NightColor.g, NightColor.b, 0.9f));
            Place(priceBack.rectTransform, Vector2.zero, new Vector2(7f, 7f), new Vector2(54f, 28f), Vector2.zero);
            this.price = NewText("Label", priceBack.transform, "", labelFont, 22f, Amber);
            this.price.alignment = TextAlignmentOptions.Center;
            Stretch(this.price.rectTransform, 0f);

            BuildCard(titleFont, labelFont, bodyFont);
        }

        // The card beside the tiles: what the ability does on hover, the aiming guide and HUỶ while aiming.
        private void BuildCard(TMP_FontAsset titleFont, TMP_FontAsset labelFont, TMP_FontAsset bodyFont)
        {
            Image back = NewImage("Card", this.transform, new Color(NightColor.r, NightColor.g, NightColor.b, 0.92f));
            this.card = back.rectTransform;
            Place(this.card, new Vector2(1f, 0f), new Vector2(-CardRight, Bottom), new Vector2(CardWidth, CardHover));
            this.cardGroup = back.gameObject.AddComponent<CanvasGroup>();
            this.cardGroup.blocksRaycasts = false;

            this.cardAccent = NewImage("Accent", this.card, AimColor);
            Place(this.cardAccent.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 0f), new Vector2(0f, 0.5f));
            this.cardAccent.rectTransform.anchorMin = new Vector2(0f, 0f);
            this.cardAccent.rectTransform.anchorMax = new Vector2(0f, 1f);

            this.cardTitle = NewText("Title", this.card, Title.ToUpperInvariant(), titleFont, 34f, TextLight);
            Place(this.cardTitle.rectTransform, new Vector2(0f, 1f), new Vector2(26f, -12f), new Vector2(380f, 42f), new Vector2(0f, 1f));
            this.cardTitle.alignment = TextAlignmentOptions.TopLeft;

            this.cardPrice = NewText("Price", this.card, "", labelFont, 24f, Amber);
            Place(this.cardPrice.rectTransform, new Vector2(1f, 1f), new Vector2(-20f, -16f), new Vector2(200f, 32f), new Vector2(1f, 1f));
            this.cardPrice.alignment = TextAlignmentOptions.TopRight;

            this.cardBody = NewText("Body", this.card, "", bodyFont, 24f, TextLight);
            this.cardBody.textWrappingMode = TextWrappingModes.Normal;
            this.cardBody.alignment = TextAlignmentOptions.TopLeft;
            this.cardBody.rectTransform.anchorMin = new Vector2(0f, 0f);
            this.cardBody.rectTransform.anchorMax = new Vector2(1f, 1f);
            this.cardBody.rectTransform.offsetMin = new Vector2(26f, 14f);
            this.cardBody.rectTransform.offsetMax = new Vector2(-20f, -58f);

            this.cardNote = NewText("Note", this.card, "chuột phải cũng huỷ", bodyFont, 20f, TextDim);
            Place(this.cardNote.rectTransform, Vector2.zero, new Vector2(26f, 22f), new Vector2(300f, 30f), Vector2.zero);
            this.cardNote.alignment = TextAlignmentOptions.BottomLeft;

            // HUỶ: drops the aim without using the ability.
            Image cancelBack = NewImage("Cancel", this.card, new Color(Danger.r, Danger.g, Danger.b, 0.9f));
            cancelBack.raycastTarget = true;
            Place(cancelBack.rectTransform, new Vector2(1f, 0f), new Vector2(-18f, 16f), new Vector2(150f, 44f), new Vector2(1f, 0f));
            var cancelButton = cancelBack.gameObject.AddComponent<Button>();
            cancelButton.targetGraphic = cancelBack;
            var colors = cancelButton.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cancelButton.colors = colors;
            cancelButton.onClick.AddListener(() => { if (this.aim != null && this.aim.Aiming) this.aim.Toggle(); });
            cancelBack.gameObject.AddComponent<Audio.ButtonSound>();
            // It takes clicks even though the card around it lets them through to the map.
            var ownGroup = cancelBack.gameObject.AddComponent<CanvasGroup>();
            ownGroup.ignoreParentGroups = true;
            this.cancelGroup = ownGroup;
            TMP_Text cancelLabel = NewText("Label", cancelBack.transform, "HUỶ CHIÊU", labelFont, 24f, Color.white);
            cancelLabel.alignment = TextAlignmentOptions.Center;
            Stretch(cancelLabel.rectTransform, 0f);
            this.cancel = cancelBack.gameObject;

            this.card.gameObject.SetActive(false);
        }

        // A whole picture out of a Resources folder, or null.
        protected static Sprite LoadPicture(string path)
        {
            Texture2D texture = Resources.Load<Texture2D>(path);
            return texture != null ? Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f) : null;
        }

        private static void On(EventTrigger trigger, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(action);
            trigger.triggers.Add(entry);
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

        protected static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot ?? anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        protected static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        private static Image NewImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text NewText(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI label = go.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        // "3 phút", "45 giây".
        private static string CooldownText(float seconds) =>
            seconds >= 60f && Mathf.Approximately(seconds % 60f, 0f) ? (seconds / 60f).ToString("0") + " phút" : seconds.ToString("0") + " giây";

        // Frame-rate independent approach toward a target.
        private static float Approach(float value, float target, float rate) =>
            Mathf.Lerp(value, target, 1f - Mathf.Exp(-rate * Time.unscaledDeltaTime));

        private void Update()
        {
            if (this.ability == null)
            {
                this.ability = FindAbility();
                this.aim = this.ability != null ? this.ability.GetComponent<IAbilityAim>() : null;
            }
            bool show = this.ability != null && this.Day && !this.Run.IsOver;
            SetActive(this.tile.parent.gameObject, show);
            if (!show)
            {
                this.hovered = false;
                this.cardShown = 0f;
                SetActive(this.card.gameObject, false);
                return;
            }

            bool aiming = this.aim != null && this.aim.Aiming;
            bool busy = this.ability.Busy;
            string unavailable = this.ability.Unavailable;
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;

            // Edges: starting or dropping the aim (click or key) presses the tile; the call going out flashes it.
            if (aiming != this.wasAiming) this.pressAge = 0f;
            if (busy && !this.wasBusy) this.flashAge = 0f;
            // An ability used at once (no aiming, nothing to play out) flashes as its cooldown starts.
            bool recharging = !busy && this.ability.CooldownLeft > 0f;
            if (recharging && !this.wasRecharging && this.Day) this.flashAge = 0f;
            this.wasRecharging = recharging;
            this.wasAiming = aiming;
            this.wasBusy = busy;
            this.pressAge += dt;
            this.flashAge += dt;
            this.shakeAge += dt;

            // A free ability (its cooldown is the limit) shows no price.
            SetActive(this.price.transform.parent.gameObject, this.ability.Cost > 0);
            SetText(this.price, this.ability.Cost.ToString());
            bool refused = this.shakeAge < 0.6f;
            this.price.color = !this.ability.CanAfford || refused ? Danger : Amber;

            this.frame.color = aiming ? AimColor : this.ability.IsReady ? Amber : Steel;
            this.button.interactable = this.ability.IsReady || aiming;
            bool dim = busy || !this.ability.CanAfford || unavailable != null;
            this.backdrop.color = dim ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
            this.picture.color = dim ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
            this.sweep.enabled = recharging;
            this.sweep.fillAmount = this.ability.CooldownShare;
            SetText(this.seconds, recharging ? Mathf.CeilToInt(this.ability.CooldownLeft).ToString() : "");

            // ---- motion ----
            this.hover = Approach(this.hover, this.hovered && this.button.interactable ? 1f : 0f, 14f);
            this.aimed = Approach(this.aimed, aiming ? 1f : 0f, 10f);
            // Press: a quick squash that springs back past 1 and settles.
            float press = this.pressAge < 0.45f ? -0.1f * Mathf.Exp(-this.pressAge * 9f) * Mathf.Cos(this.pressAge * 22f) : 0f;
            // Used: a pop.
            float pop = this.flashAge < 0.4f ? 0.14f * Mathf.Sin(this.flashAge / 0.4f * Mathf.PI) * (1f - this.flashAge / 0.4f) : 0f;
            float scale = 1f + 0.05f * this.hover + 0.07f * this.aimed + press + pop;
            this.tile.localScale = new Vector3(scale, scale, 1f);
            float shake = this.shakeAge < 0.35f ? 9f * Mathf.Sin(this.shakeAge * 60f) * (1f - this.shakeAge / 0.35f) : 0f;
            this.tile.anchoredPosition = new Vector2(shake, 5f * this.hover + 14f * this.aimed);

            this.glow.enabled = this.aimed > 0.01f;
            if (this.glow.enabled)
            {
                float breathe = 0.5f + 0.5f * Mathf.Sin(t * 5.5f);
                Color g = AimColor;
                g.a = this.aimed * (0.45f + 0.4f * breathe);
                this.glow.color = g;
                float gs = scale * (1f + 0.05f * breathe);
                this.glow.rectTransform.localScale = new Vector3(gs, gs, 1f);
                this.glow.rectTransform.anchoredPosition = this.tile.anchoredPosition;
            }

            // The shine crosses the picture in 0.5 s, once every 1.4 s.
            float lap = (t % 1.4f) / 0.5f;
            this.shine.enabled = this.aimed > 0.05f && lap < 1f;
            if (this.shine.enabled) this.shine.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-120f, 120f, lap), 0f);

            AnimatePicture(this.picture.rectTransform, this.aimed, t);

            this.whiteFlash.color = new Color(1f, 1f, 1f, this.flashAge < 0.35f ? 0.75f * (1f - this.flashAge / 0.35f) : 0f);

            UpdateCard(aiming, unavailable, refused);
        }

        private void UpdateCard(bool aiming, string unavailable, bool refused)
        {
            // Hover explains (unless another ability is being aimed); aiming guides. A refused click explains too.
            bool explain = !aiming && (this.hovered || refused) && !AbilityAiming.Any;
            bool want = aiming || explain;
            this.cardShown = Approach(this.cardShown, want ? 1f : 0f, want ? 16f : 22f);
            bool visible = this.cardShown > 0.01f;
            SetActive(this.card.gameObject, visible);
            if (!visible) return;

            this.cardGroup.alpha = this.cardShown;
            // Rises into place as it fades in.
            this.card.anchoredPosition = new Vector2(-CardRight, Bottom - 18f * (1f - this.cardShown));
            this.card.sizeDelta = new Vector2(CardWidth, aiming ? CardAiming : CardHover);
            this.cardAccent.color = AimColor;
            SetActive(this.cancel, aiming);
            SetActive(this.cardNote.gameObject, aiming);
            this.cancelGroup.alpha = this.cardShown;
            // While aiming the body stops above the HUỶ row.
            this.cardBody.rectTransform.offsetMin = new Vector2(26f, aiming ? 68f : 14f);

            int cost = this.ability.Cost;
            SetText(this.cardPrice, cost > 0 ? $"{cost} tài nguyên" : "Miễn phí · hồi " + CooldownText(this.ability.Cooldown));
            this.cardPrice.color = this.ability.CanAfford ? Amber : Danger;
            string body;
            if (aiming) body = Instructions;
            else if (unavailable != null) body = $"<color=#e2412f>{unavailable}</color>";
            else if (!this.ability.CanAfford) body = $"{Description}\n<color=#e2412f>Không đủ tài nguyên: cần {cost}.</color>";
            else if (this.ability.Busy) body = $"{Description}\n<color=#b4ada0>Đang hoạt động...</color>";
            else if (this.ability.CooldownLeft > 0f) body = $"{Description}\n<color=#b4ada0>Dùng lại sau {Mathf.CeilToInt(this.ability.CooldownLeft)} giây.</color>";
            else if (this.ability.NotNow != null) body = $"{Description}\n<color=#b4ada0>{this.ability.NotNow}</color>";
            // Ready: just what it does (the key is already on the tile's corner).
            else body = Description;
            SetText(this.cardBody, body);
        }
    }
}
