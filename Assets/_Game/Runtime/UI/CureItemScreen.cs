using System;
using System.Collections;
using GuardianOfDawn.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static GuardianOfDawn.UI.HudWaxIntro;

namespace GuardianOfDawn.UI
{
    // The cure item a won campaign map gives (GDD 4.10: NL1–NL5), full screen: the item springs out of its halo
    // over the map and floats there in turning rays and sparks, with its name, what it is and how many of the
    // five are found. "TIẾP TỤC", a click anywhere, Enter, Space or Escape closes it.
    // LevelHud shows it after the map's story scene and before the end screen (on the last map, the ending).
    //
    // Like StoryPlayer it builds its own widgets and removes itself: CureItemScreen.Play(parent, material,
    // fonts, button, then). The art is Resources/CureItems: <code>, the map and the halo with a plain
    // dark band along the bottom that the text sits on, and <code>_item, the item cut out of it. Runs on unscaled time.
    public class CureItemScreen : MonoBehaviour
    {
        private static readonly Color Amber = new Color32(0xff, 0x9f, 0x1c, 0xff);
        private static readonly Color NightDeep = new Color32(0x07, 0x07, 0x0d, 0xff);
        private static readonly Color Violet = new Color32(0x2c, 0x22, 0x40, 0xff);
        private static readonly Color TextLight = new Color32(0xe9, 0xe4, 0xda, 0xff);
        private static readonly Color TextDim = new Color32(0xb4, 0xad, 0xa0, 0xff);

        // The dark band's share of the picture's height.
        public const float BandHeight = 0.22f;
        private const float FadeSeconds = 0.4f;
        // The key or click that ended the scene before must not close this one too.
        private const float InputDelay = 0.6f;
        private const float Margin = 70f;
        // Where the cut-out item sits on the picture, in shares of its size (ITEM_BOX in build_cure_items.py).
        internal static readonly Vector2 ItemMin = new Vector2(536f / 1672f, 1f - 710f / 940f);
        internal static readonly Vector2 ItemMax = new Vector2(1136f / 1672f, 1f - 30f / 940f);
        internal static readonly Vector2 HaloCenter = new Vector2(0.5f, 1f - 366f / 940f);
        // The item springs out from here to here.
        private const float ItemStart = 0.3f, ItemSeconds = 0.6f;

        // The item on screen now, if any.
        public static CureItemScreen Showing { get; private set; }

        private Action onDone;
        private CanvasGroup group, words;
        private RectTransform picture, wordsRect;
        private Image flash, rays, glow, ring, item, dot;
        private UiSparks sparks;
        private float clock;
        private bool landed;
        private bool closing;

        public CureMaterials.Material Material { get; private set; }

        // A picture of Resources/CureItems: "NL1".. "NL5", "NL1_item".., "Serum", "Vial"; null if there is none.
        public static Sprite Picture(string code) => Resources.Load<Sprite>("CureItems/" + code);

        // Shows `material` on `parent` (a full-screen part of a canvas), its button copied from `buttonTemplate`
        // (or a plain one); `then` is called once it is closed, or at once with no material or no picture.
        public static CureItemScreen Play(Transform parent, CureMaterials.Material? material, Transform fontSource, Button buttonTemplate, Action then)
        {
            Sprite sprite = material.HasValue ? Picture(material.Value.Code) : null;
            if (sprite == null)
            {
                then?.Invoke();
                return null;
            }
            var go = new GameObject("CureItem " + material.Value.Code, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var screen = go.AddComponent<CureItemScreen>();
            screen.Material = material.Value;
            screen.onDone = then;
            screen.Build(sprite, fontSource, buttonTemplate);
            Showing = screen;
            screen.StartCoroutine(screen.Open());
            UiAudio.Play(UiCue.DayCleared);
            return screen;
        }

        public void Close()
        {
            if (this.closing || this.clock < InputDelay) return;
            this.closing = true;
            StopAllCoroutines();
            StartCoroutine(CloseRoutine());
        }

        private void OnDestroy()
        {
            if (Showing == this) Showing = null;
        }

        private void Update()
        {
            this.clock += Time.unscaledDeltaTime;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame)) Close();
            Animate();
        }

        // The item springs out, lands with a ring and a burst of sparks, then floats and breathes; the rays turn,
        // the halo pulses and sparks of the item's colour keep rising.
        private void Animate()
        {
            Color color = this.Material.Color;
            float t = Mathf.Clamp01((this.clock - ItemStart) / ItemSeconds);
            float after = Mathf.Max(0f, this.clock - ItemStart - ItemSeconds);
            float settled = Mathf.Clamp01(after / 0.8f);
            float s = UiSparks.OutBack(t) * (1f + 0.018f * settled * Mathf.Sin(after * 2.6f));
            this.item.rectTransform.localScale = new Vector3(s, s, 1f);
            this.item.rectTransform.anchoredPosition = new Vector2(0f, 9f * settled * Mathf.Sin(after * 1.7f));
            this.item.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (1f - t) * -18f + 1.3f * settled * Mathf.Sin(after * 1.1f));

            this.rays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -9f * this.clock);
            this.rays.color = UiSparks.Fade(Color.Lerp(color, Color.white, 0.35f), t * (0.42f + 0.1f * Mathf.Sin(this.clock * 2.2f)));
            this.glow.color = UiSparks.Fade(Color.Lerp(color, Color.white, 0.5f), t * (0.4f + 0.18f * Mathf.Sin(this.clock * 2.6f)));

            if (!this.landed && t > 0.55f)
            {
                this.landed = true;
                this.sparks.Burst(Vector2.zero, 46, 520f, 1.1f, 26f, Color.Lerp(color, Color.white, 0.4f));
            }
            float r = Mathf.Clamp01((this.clock - ItemStart - 0.55f * ItemSeconds) / 0.7f);
            this.ring.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.5f, 2.1f, EaseOut(r));
            this.ring.color = UiSparks.Fade(Color.white, r > 0f ? 0.8f * (1f - r) : 0f);
            this.sparks.Rate = this.landed ? 16f : 0f;

            // The dot of the item just found swells in time with the halo.
            float d = 1f + 0.35f * Mathf.Max(0f, Mathf.Sin(this.clock * 3.2f));
            this.dot.rectTransform.localScale = new Vector3(1f, d, 1f);
        }

        // The picture settles in from a little larger under a flash of the item's colour, then the words rise.
        private IEnumerator Open()
        {
            Color color = this.Material.Color;
            yield return Animate(FadeSeconds, t =>
            {
                this.group.alpha = t;
                Settle(0.5f * t);
                this.flash.color = new Color(color.r, color.g, color.b, 0.55f * t);
            });
            yield return Animate(0.5f, t =>
            {
                Settle(0.5f + 0.5f * t);
                this.flash.color = new Color(color.r, color.g, color.b, 0.55f * (1f - t));
                this.words.alpha = t;
                this.wordsRect.anchoredPosition = new Vector2(0f, -24f * (1f - EaseOut(t)));
            });
        }

        private void Settle(float t)
        {
            float s = Mathf.Lerp(1.06f, 1f, EaseOut(t));
            this.picture.localScale = new Vector3(s, s, 1f);
        }

        private IEnumerator CloseRoutine()
        {
            float from = this.group.alpha;
            yield return Animate(FadeSeconds, t => this.group.alpha = from * (1f - t));
            if (Showing == this) Showing = null;
            Action then = this.onDone;
            this.onDone = null;
            Destroy(this.gameObject);
            then?.Invoke();
        }

        // ---------- widgets ----------

        private void Build(Sprite sprite, Transform fontSource, Button buttonTemplate)
        {
            TMP_FontAsset titleFont = FindFont(fontSource, "BigShoulders");
            TMP_FontAsset labelFont = FindFont(fontSource, "BarlowCondensed-SemiBold");
            TMP_FontAsset bodyFont = FindFont(fontSource, "BarlowCondensed-Medium");

            Stretch((RectTransform)this.transform);
            this.group = this.gameObject.AddComponent<CanvasGroup>();
            this.group.alpha = 0f;

            Image back = NewImage("Panel", this.transform, NightDeep);
            back.raycastTarget = true;
            Stretch(back.rectTransform);
            var anywhere = back.gameObject.AddComponent<Button>();
            anywhere.transition = Selectable.Transition.None;
            anywhere.onClick.AddListener(Close);

            // The whole picture, never cropped: the words are placed on its band, whatever the screen's shape.
            Image art = NewImage("Picture", back.transform, Color.white);
            art.sprite = sprite;
            FitWhole(art, sprite);
            this.picture = art.rectTransform;

            BuildItem();

            this.wordsRect = Child("Words", art.transform);
            this.wordsRect.anchorMin = Vector2.zero;
            this.wordsRect.anchorMax = new Vector2(1f, BandHeight);
            this.wordsRect.offsetMin = this.wordsRect.offsetMax = Vector2.zero;
            this.words = this.wordsRect.gameObject.AddComponent<CanvasGroup>();
            this.words.alpha = 0f;

            var topLeft = new Vector2(0f, 1f);
            int number = 0;
            for (int i = 0; i < CureMaterials.All.Count; i++)
            {
                if (CureMaterials.All[i].Code == this.Material.Code) number = i + 1;
            }
            TMP_Text kicker = NewText("Kicker", this.wordsRect, "NGUYÊN LIỆU CHỮA TRỊ " + number + " / " + CureMaterials.All.Count
                + "  ·  " + this.Material.MapName.ToUpperInvariant(), labelFont, 24f, TextDim);
            kicker.characterSpacing = 4f;
            Place(kicker.rectTransform, topLeft, new Vector2(Margin, -24f), new Vector2(900f, 30f), topLeft);

            TMP_Text title = NewText("Name", this.wordsRect, this.Material.Name.ToUpperInvariant(), titleFont, 72f, this.Material.Color);
            Place(title.rectTransform, topLeft, new Vector2(Margin, -56f), new Vector2(1200f, 84f), topLeft);

            TMP_Text about = NewText("About", this.wordsRect, this.Material.About, bodyFont, 30f, TextLight);
            Place(about.rectTransform, topLeft, new Vector2(Margin, -148f), new Vector2(1300f, 40f), topLeft);

            // One dot per item, lit in its colour up to this one.
            for (int i = 0; i < CureMaterials.All.Count; i++)
            {
                Image dot = NewImage("Dot" + (i + 1), this.wordsRect, i < number ? CureMaterials.All[i].Color : Violet);
                dot.sprite = White;
                if (i == number - 1) this.dot = dot;
                Place(dot.rectTransform, Vector2.one, new Vector2(-Margin - 66f * (CureMaterials.All.Count - 1 - i), -34f), new Vector2(56f, 10f), Vector2.one);
            }

            Button button = MakeButton(buttonTemplate, labelFont);
            Place((RectTransform)button.transform, Vector2.one, new Vector2(-Margin, -84f), new Vector2(320f, 66f), Vector2.one);

            this.flash = NewImage("Flash", this.transform, Color.clear);
            Stretch(this.flash.rectTransform);
        }

        // The moving parts, over the picture and cut off at its dark band. Behind the item: the halo's light and
        // its rays; in front: the sparks.
        private void BuildItem()
        {
            RectTransform stage = Child("Stage", this.picture);
            stage.anchorMin = new Vector2(0f, BandHeight);
            stage.anchorMax = Vector2.one;
            stage.offsetMin = stage.offsetMax = Vector2.zero;
            stage.gameObject.AddComponent<RectMask2D>();
            var center = new Vector2(HaloCenter.x, (HaloCenter.y - BandHeight) / (1f - BandHeight));
            var middle = new Vector2(0.5f, 0.5f);

            this.rays = NewImage("Rays", stage, Color.clear);
            this.rays.sprite = UiSparks.Rays;
            Place(this.rays.rectTransform, center, Vector2.zero, new Vector2(1900f, 1900f), middle);
            this.glow = NewImage("Glow", stage, Color.clear);
            this.glow.sprite = GlowSprite;
            Place(this.glow.rectTransform, center, Vector2.zero, new Vector2(1150f, 1150f), middle);
            this.ring = NewImage("Ring", stage, Color.clear);
            this.ring.sprite = UiSparks.Ring;
            Place(this.ring.rectTransform, center, Vector2.zero, new Vector2(760f, 760f), middle);

            Sprite cut = Picture(this.Material.Code + "_item");
            this.item = NewImage("Item", this.picture, cut != null ? Color.white : Color.clear);
            this.item.sprite = cut;
            this.item.rectTransform.anchorMin = ItemMin;
            this.item.rectTransform.anchorMax = ItemMax;
            this.item.rectTransform.offsetMin = this.item.rectTransform.offsetMax = Vector2.zero;
            this.item.rectTransform.localScale = Vector3.zero;

            this.sparks = UiSparks.Create("Sparks", this.picture);
            Place(this.sparks.rectTransform, HaloCenter, Vector2.zero, Vector2.zero, middle);
            this.sparks.Area = new Rect(-620f, -420f, 1240f, 420f);
            this.sparks.Rise = 95f;
            this.sparks.Colors = new[] { this.Material.Color, Color.Lerp(this.Material.Color, Color.white, 0.6f) };
        }

        // Centres `image` in its parent as large as fits, at the sprite's own shape.
        internal static void FitWhole(Image image, Sprite sprite)
        {
            var fitter = image.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        }

        private Button MakeButton(Button template, TMP_FontAsset font)
        {
            Button button;
            if (template != null)
            {
                button = Instantiate(template, this.wordsRect);
                button.gameObject.SetActive(true);
                button.interactable = true;
            }
            else
            {
                Image back = NewImage("ContinueButton", this.wordsRect, Amber);
                back.raycastTarget = true;
                button = back.gameObject.AddComponent<Button>();
                button.targetGraphic = back;
                TMP_Text text = NewText("Label", back.transform, "", font, 28f, NightDeep);
                text.alignment = TextAlignmentOptions.Center;
                Stretch(text.rectTransform);
            }
            button.name = "ContinueButton";
            if (button.GetComponent<ButtonSound>() == null) button.gameObject.AddComponent<ButtonSound>();
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(Close);
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = "TIẾP TỤC";
            return button;
        }

        private static TMP_FontAsset FindFont(Transform source, string name)
        {
            TMP_FontAsset any = null;
            if (source == null) return null;
            foreach (TMP_Text text in source.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.font == null) continue;
                if (any == null) any = text.font;
                if (text.font.name.Contains(name)) return text.font;
            }
            return any;
        }

        private static float EaseOut(float t) => 1f - (1f - t) * (1f - t) * (1f - t);

        private static IEnumerator Animate(float seconds, Action<float> step)
        {
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                step(Mathf.Clamp01(elapsed / seconds));
                yield return null;
            }
            step(1f);
        }
    }
}
