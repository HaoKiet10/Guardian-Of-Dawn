using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The airstrike button at the bottom right of the HUD in the day (where the dawn button sits at night): a
    // square tile with the plane's portrait (the Cá Voi sprite, heading SE) and its R key in the corner. A click
    // or R starts aiming (AirstrikeAim), again cancels; the frame turns red while aiming and a line above tells
    // how to aim. While the plane recharges, a dark sweep covers the portrait with the seconds left; while it
    // flies, the portrait dims.
    //
    // Airstrike adds this part to the Level HUD at load and it builds its own widgets, so the HUD prefab is
    // unchanged; the fonts are taken from the HUD's own labels.
    public class HudAirstrike : HudPart
    {
        private static readonly Color Amber = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        private static readonly Color NightColor = new Color32(0x07, 0x07, 0x0d, 0xff);
        private static readonly Color Steel = new Color32(0x55, 0x52, 0x4f, 0xff);
        private static readonly Color TextLight = new Color32(0xe9, 0xe4, 0xda, 0xff);
        private static readonly Color Danger = new Color32(0xe2, 0x41, 0x2f, 0xff);

        private static readonly Color CostRed = new Color32(0xe2, 0x41, 0x2f, 0xff);

        private const float TileSize = 132f;
        // East sheet: 9 rows top to bottom S SSE SE ESE E ENE NE NNE N, 4 frames a row; the portrait is SE.
        private const int SheetRows = 9, SheetFrames = 4, PortraitRow = 2;

        private static Sprite white;

        private GameObject panel;
        private Button button;
        private Image frame;
        private Image portrait;
        private Image sweep;
        private TMP_Text seconds;
        private TMP_Text help;
        private TMP_Text cost;

        private Airstrike strike;
        private AirstrikeAim aim;

        private void Awake()
        {
            var rect = (RectTransform)this.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Build();
        }

        private static Sprite White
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

        // The plane's portrait: frame 0 of the SE row of the east flight sheet, sliced by row and column count.
        private static Sprite Portrait()
        {
            Texture2D sheet = Resources.Load<Texture2D>("Airstrike/air_ca_voi_fly_e");
            if (sheet == null) return null;
            float w = sheet.width / (float)SheetFrames, h = sheet.height / (float)SheetRows;
            return Sprite.Create(sheet, new Rect(0f, sheet.height - (PortraitRow + 1) * h, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private void Build()
        {
            TMP_FontAsset titleFont = FindFont("BigShoulders"), labelFont = FindFont("BarlowCondensed-SemiBold"), bodyFont = FindFont("BarlowCondensed-Medium");
            var bottomRight = new Vector2(1f, 0f);

            this.panel = new GameObject("Tile", typeof(RectTransform));
            this.panel.transform.SetParent(this.transform, false);
            Place((RectTransform)this.panel.transform, bottomRight, new Vector2(-60f, 44f), new Vector2(TileSize, TileSize));

            var back = this.panel.AddComponent<Image>();
            back.color = new Color(NightColor.r, NightColor.g, NightColor.b, 0.85f);
            this.button = this.panel.AddComponent<Button>();
            this.button.targetGraphic = back;
            this.button.onClick.AddListener(() => { if (this.aim != null) this.aim.Toggle(); });
            if (this.panel.GetComponent<Audio.ButtonSound>() == null) this.panel.AddComponent<Audio.ButtonSound>();

            // Frame (amber, red while aiming) round a dark well that clips the portrait.
            this.frame = NewImage("Frame", this.panel.transform, Amber);
            Stretch(this.frame.rectTransform, 0f);
            Image well = NewImage("Well", this.panel.transform, new Color(NightColor.r, NightColor.g, NightColor.b, 0.92f));
            Stretch(well.rectTransform, 3f);
            well.gameObject.AddComponent<RectMask2D>();

            // The portrait sits a little larger than the well: the sprite's cell has room round the plane.
            this.portrait = NewImage("Portrait", well.transform, Color.white);
            this.portrait.sprite = Portrait();
            this.portrait.preserveAspect = true;
            Stretch(this.portrait.rectTransform, -16f);
            this.portrait.enabled = this.portrait.sprite != null;

            // The recharge: a dark radial sweep over the portrait with the seconds left.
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

            // The shortcut key, a small tile in the top right corner.
            Image keyBack = NewImage("Key", this.panel.transform, new Color(Steel.r, Steel.g, Steel.b, 0.95f));
            Place(keyBack.rectTransform, new Vector2(1f, 1f), new Vector2(-7f, -7f), new Vector2(30f, 28f), new Vector2(1f, 1f));
            TMP_Text key = NewText("Label", keyBack.transform, "R", labelFont, 20f, TextLight);
            key.alignment = TextAlignmentOptions.Center;
            Stretch(key.rectTransform, 0f);

            // The price of one call, a small tag in the bottom left corner: red when it can't be paid.
            Image costBack = NewImage("Cost", this.panel.transform, new Color(NightColor.r, NightColor.g, NightColor.b, 0.9f));
            Place(costBack.rectTransform, new Vector2(0f, 0f), new Vector2(7f, 7f), new Vector2(54f, 28f), new Vector2(0f, 0f));
            this.cost = NewText("Label", costBack.transform, "", labelFont, 22f, Amber);
            this.cost.alignment = TextAlignmentOptions.Center;
            Stretch(this.cost.rectTransform, 0f);

            this.help = NewText("Help", this.transform, "Không kích · nhấn giữ trên bản đồ, kéo để chọn hướng bay, thả tay để gọi · Chuột phải: huỷ", bodyFont, 24f, TextLight);
            this.help.alignment = TextAlignmentOptions.BottomRight;
            Place(this.help.rectTransform, bottomRight, new Vector2(-60f, 210f), new Vector2(900f, 32f), bottomRight);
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

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot ?? anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect, float inset)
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

        private void Update()
        {
            if (this.strike == null)
            {
                this.strike = Airstrike.Current;
                this.aim = this.strike != null ? this.strike.GetComponent<AirstrikeAim>() : null;
            }
            bool show = this.strike != null && this.Day && !this.Run.IsOver;
            SetActive(this.panel, show);
            SetActive(this.help.gameObject, show && this.aim != null && this.aim.Aiming);
            if (!show) return;

            SetText(this.cost, this.strike.Cost.ToString());
            SetText(this.help, string.Format("Không kích ({0} tài nguyên) · nhấn giữ trên bản đồ, kéo để chọn hướng bay, thả tay để gọi · Chuột phải: huỷ", this.strike.Cost));
            this.cost.color = this.strike.CanAfford ? Amber : CostRed;

            bool aiming = this.aim != null && this.aim.Aiming;
            bool recharging = !this.strike.InFlight && this.strike.CooldownLeft > 0f;
            this.frame.color = aiming ? Danger : this.strike.IsReady ? Amber : Steel;
            this.button.interactable = this.strike.IsReady || aiming;
            this.portrait.color = this.strike.InFlight || !this.strike.CanAfford ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
            this.sweep.enabled = recharging;
            this.sweep.fillAmount = this.strike.CooldownShare;
            SetText(this.seconds, recharging ? Mathf.CeilToInt(this.strike.CooldownLeft).ToString() : "");
        }
    }
}
