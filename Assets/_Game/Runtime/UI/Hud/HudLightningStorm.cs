using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The lightning storm button, left of the airstrike tile at the bottom right of the HUD in the day: the
    // same square tile, with the prototype's ability icon (a yellow-white bolt on a blue disc, abilityIcon('bolt'))
    // and its T key in the corner. A click or T starts aiming (LightningStormAim), again cancels; the frame
    // turns blue while aiming and a line above tells how to aim. A dark sweep with the seconds left covers the
    // icon while it recharges; the icon dims while the storm rages.
    //
    // LightningStorm adds this part to the Level HUD at load; it builds its own widgets.
    public class HudLightningStorm : HudPart
    {
        private static readonly Color Amber = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        private static readonly Color NightColor = new Color32(0x07, 0x07, 0x0d, 0xff);
        private static readonly Color Steel = new Color32(0x55, 0x52, 0x4f, 0xff);
        private static readonly Color TextLight = new Color32(0xe9, 0xe4, 0xda, 0xff);
        private static readonly Color StormBlue = new Color32(0x8c, 0xc4, 0xff, 0xff);

        private static readonly Color CostRed = new Color32(0xe2, 0x41, 0x2f, 0xff);

        private const float TileSize = 132f, Gap = 16f, AirstrikeRight = 60f;

        private static Sprite white;
        private static Sprite icon;

        private GameObject panel;
        private Button button;
        private Image frame;
        private Image picture;
        private Image sweep;
        private TMP_Text seconds;
        private TMP_Text help;
        private TMP_Text cost;

        private LightningStorm storm;
        private LightningStormAim aim;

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

        // The prototype's icon on its 48-unit grid (y down): a radial blue disc with a faint inner rim, and the
        // bolt shape filled white to yellow with a dark outline.
        private static readonly Vector2[] BoltShape =
        {
            new Vector2(28, 6), new Vector2(13, 27), new Vector2(22, 27), new Vector2(18, 43),
            new Vector2(35, 19), new Vector2(26, 19), new Vector2(31, 6),
        };

        private static Sprite Icon
        {
            get
            {
                if (icon != null) return icon;
                const int size = 192;
                const float grid = size / 48f;
                var light = new Color(0x5a / 255f, 0x7a / 255f, 0xd0 / 255f);
                var deep = new Color(0x16 / 255f, 0x20 / 255f, 0x4a / 255f);
                var ink = new Color(0x1a / 255f, 0x13 / 255f, 0x28 / 255f);
                var top = Color.white;
                var bottom = new Color(1f, 0xe2 / 255f, 0x7a / 255f);
                var pixels = new Color[size * size];
                for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    // Grid coordinates, y down like the canvas.
                    var p = new Vector2((px + 0.5f) / grid, (size - py - 0.5f) / grid);
                    float r = Vector2.Distance(p, new Vector2(24f, 24f));
                    var c = new Color(0f, 0f, 0f, 0f);
                    if (r <= 24f)
                    {
                        float g = Mathf.Clamp01((Vector2.Distance(p, new Vector2(17f, 15f)) - 2f) / 28f);
                        c = Color.Lerp(light, deep, g);
                        c.a = Mathf.Clamp01((24f - r) * grid);
                        if (Mathf.Abs(r - 21.5f) < 0.5f) c = Color.Lerp(c, Color.white, 0.22f);
                    }
                    float edge = EdgeDistance(p);
                    bool inside = Inside(p);
                    if (inside || edge < 0.8f)
                    {
                        Color fill = inside && edge >= 0.8f ? Color.Lerp(top, bottom, Mathf.InverseLerp(6f, 43f, p.y)) : ink;
                        c = Color.Lerp(c, fill, 1f);
                        c.a = 1f;
                    }
                    pixels[py * size + px] = c;
                }
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                texture.SetPixels(pixels);
                texture.Apply();
                icon = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                icon.name = "Lightning Storm Icon";
                return icon;
            }
        }

        private static bool Inside(Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = BoltShape.Length - 1; i < BoltShape.Length; j = i++)
            {
                Vector2 a = BoltShape[i], b = BoltShape[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        private static float EdgeDistance(Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0, j = BoltShape.Length - 1; i < BoltShape.Length; j = i++)
            {
                Vector2 a = BoltShape[j], b = BoltShape[i], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        private void Build()
        {
            TMP_FontAsset titleFont = FindFont("BigShoulders"), labelFont = FindFont("BarlowCondensed-SemiBold"), bodyFont = FindFont("BarlowCondensed-Medium");
            var bottomRight = new Vector2(1f, 0f);

            this.panel = new GameObject("Tile", typeof(RectTransform));
            this.panel.transform.SetParent(this.transform, false);
            Place((RectTransform)this.panel.transform, bottomRight, new Vector2(-(AirstrikeRight + TileSize + Gap), 44f), new Vector2(TileSize, TileSize));

            var back = this.panel.AddComponent<Image>();
            back.color = new Color(NightColor.r, NightColor.g, NightColor.b, 0.85f);
            this.button = this.panel.AddComponent<Button>();
            this.button.targetGraphic = back;
            this.button.onClick.AddListener(() => { if (this.aim != null) this.aim.Toggle(); });
            if (this.panel.GetComponent<Audio.ButtonSound>() == null) this.panel.AddComponent<Audio.ButtonSound>();

            this.frame = NewImage("Frame", this.panel.transform, Amber);
            Stretch(this.frame.rectTransform, 0f);
            Image well = NewImage("Well", this.panel.transform, new Color(NightColor.r, NightColor.g, NightColor.b, 0.92f));
            Stretch(well.rectTransform, 3f);
            well.gameObject.AddComponent<RectMask2D>();

            this.picture = NewImage("Icon", well.transform, Color.white);
            this.picture.sprite = Icon;
            this.picture.preserveAspect = true;
            Stretch(this.picture.rectTransform, 14f);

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

            Image keyBack = NewImage("Key", this.panel.transform, new Color(Steel.r, Steel.g, Steel.b, 0.95f));
            Place(keyBack.rectTransform, new Vector2(1f, 1f), new Vector2(-7f, -7f), new Vector2(30f, 28f), new Vector2(1f, 1f));
            TMP_Text key = NewText("Label", keyBack.transform, "T", labelFont, 20f, TextLight);
            key.alignment = TextAlignmentOptions.Center;
            Stretch(key.rectTransform, 0f);

            // The price of one call, a small tag in the bottom left corner: red when it can't be paid.
            Image costBack = NewImage("Cost", this.panel.transform, new Color(NightColor.r, NightColor.g, NightColor.b, 0.9f));
            Place(costBack.rectTransform, new Vector2(0f, 0f), new Vector2(7f, 7f), new Vector2(54f, 28f), new Vector2(0f, 0f));
            this.cost = NewText("Label", costBack.transform, "", labelFont, 22f, Amber);
            this.cost.alignment = TextAlignmentOptions.Center;
            Stretch(this.cost.rectTransform, 0f);

            this.help = NewText("Help", this.transform, "Bão sét · bấm lên bản đồ để gọi bão sét vào vùng đó · Chuột phải: huỷ", bodyFont, 24f, TextLight);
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
            if (this.storm == null)
            {
                this.storm = LightningStorm.Current;
                this.aim = this.storm != null ? this.storm.GetComponent<LightningStormAim>() : null;
            }
            bool show = this.storm != null && this.Day && !this.Run.IsOver;
            SetActive(this.panel, show);
            SetActive(this.help.gameObject, show && this.aim != null && this.aim.Aiming);
            if (!show) return;

            SetText(this.cost, this.storm.Cost.ToString());
            SetText(this.help, string.Format("Bão sét ({0} tài nguyên) · bấm lên bản đồ để gọi bão sét vào vùng đó · Chuột phải: huỷ", this.storm.Cost));
            this.cost.color = this.storm.CanAfford ? Amber : CostRed;

            bool aiming = this.aim != null && this.aim.Aiming;
            bool recharging = !this.storm.Active && this.storm.CooldownLeft > 0f;
            this.frame.color = aiming ? StormBlue : this.storm.IsReady ? Amber : Steel;
            this.button.interactable = this.storm.IsReady || aiming;
            this.picture.color = this.storm.Active || !this.storm.CanAfford ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
            this.sweep.enabled = recharging;
            this.sweep.fillAmount = this.storm.CooldownShare;
            SetText(this.seconds, recharging ? Mathf.CeilToInt(this.storm.CooldownLeft).ToString() : "");
        }
    }
}
