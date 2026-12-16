using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The tutorial's look (GDD 9.5): one framed panel at the side of the screen with the step's text and its
    // buttons, an amber frame that pulses around the HUD element the step asks for with an arrow at it, and
    // breathing rings over foundations on the map. Built in code at runtime from the HUD's own fonts and
    // sprites, so the HUD prefab and the level scenes stay untouched. The panel and its buttons catch the mouse; the
    // frame, arrow and rings are raycast-transparent. Under them a dimmer (TutorialSpotlight) darkens the screen
    // around what the step points at and takes every click outside it, so only the asked-for control works.
    // Every animation runs on unscaled time, so x2 speed does not rush it and a pause does not freeze it half-way.
    public class TutorialOverlay : MonoBehaviour
    {
        // The HUD palette (UiKit, art bible): night, panel ink, wax amber, steel, light text.
        private static readonly Color Night = new Color32(0x07, 0x07, 0x0d, 0xff);
        private static readonly Color PanelInk = new Color32(0x0b, 0x0a, 0x12, 0xff);
        private static readonly Color Amber = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        private static readonly Color AmberHover = new Color32(0xff, 0xf1, 0xc4, 0xff);
        private static readonly Color Steel = new Color32(0x55, 0x52, 0x4f, 0xff);
        private static readonly Color TextLight = new Color32(0xe9, 0xe4, 0xda, 0xff);
        // The dimmer's colour: the night ink, so the darkened map reads as night, not as a grey film.
        private static readonly Color Veil = new Color32(0x03, 0x04, 0x0b, 0xff);

        private const float PanelWidth = 580f;
        private const float EdgeMargin = 48f;
        private const float SlidePixels = 32f;
        private const float FadeSeconds = 0.22f;
        private const float RootFadeSeconds = 0.18f;
        private const float RingSize = 132f;
        private const string SkipText = "BỎ QUA";

        private struct Content
        {
            public bool has;
            public string counter;
            public string title;
            public string body;
            public string next;
            public string skip;
            public bool right;
        }

        public event Action NextPressed;
        public event Action SkipPressed;

        private Canvas canvas;
        private RectTransform root;
        private CanvasGroup rootGroup;
        private RectTransform panel;
        private CanvasGroup panelGroup;
        private TMP_Text counterText;
        private TMP_Text titleText;
        private TMP_Text bodyText;
        private TutorialButton nextButton;
        private TMP_Text nextLabel;
        private TMP_Text skipLabel;
        private RectTransform frame;
        private RectTransform arrow;
        private RectTransform ringLayer;
        private TutorialSpotlight spotlight;
        private readonly List<RectTransform> rings = new List<RectTransform>();
        private int ringsUsed;
        private readonly Vector3[] corners = new Vector3[4];

        private Sprite frameFill;
        private Sprite frameLine;
        private Sprite ringSprite;
        private Sprite pointerSprite;
        private TMP_FontAsset titleFont;
        private TMP_FontAsset bodyFont;
        private TMP_FontAsset labelFont;

        private Content shown;
        private Content pending;
        private bool hasPending;
        private float panelShown;
        private bool visible;
        private RectTransform target;

        public bool IsFullyHidden => this.rootGroup == null || this.rootGroup.alpha <= 0.001f;

        // Builds the overlay on this (full-screen) RectTransform under the HUD canvas, taking fonts and
        // sprites from the HUD so the tutorial reads as part of it.
        public void Build(LevelHud hud)
        {
            this.root = (RectTransform)this.transform;
            this.root.anchorMin = Vector2.zero;
            this.root.anchorMax = Vector2.one;
            this.root.offsetMin = Vector2.zero;
            this.root.offsetMax = Vector2.zero;
            this.canvas = GetComponentInParent<Canvas>().rootCanvas;
            this.rootGroup = this.gameObject.AddComponent<CanvasGroup>();
            this.rootGroup.alpha = 0f;
            this.rootGroup.blocksRaycasts = false;

            TakeStyle(hud);

            // First child: under the rings, frame, arrow and panel, over the rest of the HUD and the map.
            RectTransform veil = Child("Spotlight", this.root);
            Stretch(veil);
            veil.gameObject.AddComponent<RawImage>();
            this.spotlight = veil.gameObject.AddComponent<TutorialSpotlight>();
            this.spotlight.Setup(Veil);

            this.ringLayer = Child("PlotRings", this.root);
            Stretch(this.ringLayer);

            this.frame = Child("Frame", this.root);
            CenterAnchor(this.frame);
            NewImage(this.frame, this.frameLine, Amber, this.frameLine != null).raycastTarget = false;
            this.frame.gameObject.SetActive(false);

            this.arrow = Child("Arrow", this.root);
            CenterAnchor(this.arrow);
            this.arrow.sizeDelta = new Vector2(64f, 64f);
            Image arrowImage = NewImage(this.arrow, this.pointerSprite, Amber, false);
            arrowImage.raycastTarget = false;
            // Without the pointer sprite a plain square turned 45 degrees still reads as an arrow head.
            if (this.pointerSprite == null) this.arrow.sizeDelta = new Vector2(30f, 30f);
            this.arrow.gameObject.SetActive(false);

            BuildPanel();
        }

        // Shows a step's panel. If another panel is up it fades out first, then this one slides in. `skip` relabels
        // the left button (null: "BỎ QUA"); `next` null hides the right one, for steps the player finishes by acting.
        public void Show(string counter, string title, string body, string next, bool right, string skip = null)
        {
            Content content = new Content { has = true, counter = counter, title = title, body = body, next = next, skip = skip ?? SkipText, right = right };
            if (this.shown.has && !this.hasPending && Same(this.shown, content)) return;
            this.pending = content;
            this.hasPending = true;
        }

        public void HidePanel()
        {
            this.pending = default;
            this.hasPending = true;
        }

        // The whole overlay, e.g. while the game is paused (the pause menu must read on its own).
        public void SetVisible(bool on) => this.visible = on;

        // Frames a HUD element (null or inactive: no frame).
        public void Point(RectTransform element) => this.target = element;

        public void BeginRings() => this.ringsUsed = 0;

        public void Ring(Vector3 world, Camera mapCamera)
        {
            if (mapCamera == null) return;
            Vector3 screen = mapCamera.WorldToScreenPoint(world);
            if (screen.z < 0f) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(this.root, screen, UiCamera(), out Vector2 local)) return;

            if (this.ringsUsed >= this.rings.Count)
            {
                RectTransform ring = Child("Ring", this.ringLayer);
                CenterAnchor(ring);
                NewImage(ring, this.ringSprite, Amber, false).raycastTarget = false;
                this.rings.Add(ring);
            }
            RectTransform at = this.rings[this.ringsUsed];
            // Each ring breathes a little out of step with its neighbours, like the foundation flags sway.
            float phase = Mathf.Sin(Time.unscaledTime * 4f + this.ringsUsed * 0.9f) * 0.5f + 0.5f;
            at.anchoredPosition = local;
            at.sizeDelta = Vector2.one * RingSize * (0.85f + 0.3f * phase);
            at.GetComponent<Image>().color = new Color(Amber.r, Amber.g, Amber.b, 0.45f + 0.5f * (1f - phase));
            if (!at.gameObject.activeSelf) at.gameObject.SetActive(true);
            this.ringsUsed++;
        }

        // ---------- the dimmer: what stays lit and clickable this frame ----------

        public void BeginSpots() => this.spotlight.Begin();

        // Lights a HUD element (null or inactive: nothing). `usable`: clicks on it go through.
        public void SpotElement(RectTransform element, bool usable, float pad = 12f, float radius = 16f)
        {
            if (element == null || !element.gameObject.activeInHierarchy) return;
            LocalBounds(element, out Vector2 min, out Vector2 max);
            this.spotlight.Add(Rect.MinMaxRect(min.x - pad, min.y - pad, max.x + pad, max.y + pad), radius, usable);
        }

        // Lights the printed text of a label only, not its whole box (a wide right-aligned label would light empty
        // space). Empty or hidden label: nothing.
        public void SpotText(TMP_Text text, bool usable, float pad = 10f)
        {
            if (text == null || !text.gameObject.activeInHierarchy || string.IsNullOrEmpty(text.text)) return;
            Bounds bounds = text.textBounds;
            if (bounds.size.x <= 0f || bounds.size.y <= 0f) return;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            Camera uiCamera = UiCamera();
            for (int i = 0; i < 4; i++)
            {
                Vector3 corner = new Vector3(i % 2 == 0 ? bounds.min.x : bounds.max.x, i < 2 ? bounds.min.y : bounds.max.y, 0f);
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCamera, text.rectTransform.TransformPoint(corner));
                RectTransformUtility.ScreenPointToLocalPointInRectangle(this.root, screen, uiCamera, out Vector2 local);
                min = Vector2.Min(min, local);
                max = Vector2.Max(max, local);
            }
            this.spotlight.Add(Rect.MinMaxRect(min.x - pad, min.y - pad, max.x + pad, max.y + pad), 12f, usable);
        }

        // Lights a round spot of `radius` canvas pixels around an element's centre, ignoring its scale (for
        // pulsing badges, so the hole does not redraw every frame).
        public void SpotRound(RectTransform element, float radius, bool usable)
        {
            if (element == null || !element.gameObject.activeInHierarchy) return;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(UiCamera(), element.position);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(this.root, screen, UiCamera(), out Vector2 local)) return;
            this.spotlight.Add(new Rect(local - Vector2.one * radius, Vector2.one * radius * 2f), radius, usable);
        }

        // Lights a round spot on the map, e.g. a foundation.
        public void SpotWorld(Vector3 world, Camera mapCamera, float radius, bool usable)
        {
            if (mapCamera == null) return;
            Vector3 screen = mapCamera.WorldToScreenPoint(world);
            if (screen.z < 0f) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(this.root, screen, UiCamera(), out Vector2 local)) return;
            this.spotlight.Add(new Rect(local - Vector2.one * radius, Vector2.one * radius * 2f), radius, usable);
        }

        // `dim` 0: no veil, every click goes through.
        public void EndSpots(float dim) => this.spotlight.End(dim);

        public bool HasUsableSpot => this.spotlight.HasUsableHole;

        public const float FoundationSpot = RingSize * 0.5f + 6f;

        public void EndRings()
        {
            for (int i = this.ringsUsed; i < this.rings.Count; i++)
            {
                if (this.rings[i].gameObject.activeSelf) this.rings[i].gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (this.root == null) return;
            float dt = Time.unscaledDeltaTime;

            this.rootGroup.alpha = Mathf.MoveTowards(this.rootGroup.alpha, this.visible ? 1f : 0f, dt / RootFadeSeconds);
            this.rootGroup.blocksRaycasts = this.visible;
            this.rootGroup.interactable = this.visible;

            if (this.hasPending)
            {
                this.panelShown = Mathf.MoveTowards(this.panelShown, 0f, dt / FadeSeconds);
                if (this.panelShown <= 0f)
                {
                    Apply(this.pending);
                    this.hasPending = false;
                }
            }
            else
            {
                this.panelShown = Mathf.MoveTowards(this.panelShown, this.shown.has ? 1f : 0f, dt / FadeSeconds);
            }

            float eased = 1f - (1f - this.panelShown) * (1f - this.panelShown);
            this.panelGroup.alpha = eased;
            this.panelGroup.blocksRaycasts = this.shown.has && !this.hasPending && this.panelShown > 0.5f;
            float side = this.shown.right ? -1f : 1f;
            this.panel.anchoredPosition = new Vector2(side * (EdgeMargin - SlidePixels * (1f - eased)), 40f);
            if (this.panel.gameObject.activeSelf != (this.panelShown > 0f)) this.panel.gameObject.SetActive(this.panelShown > 0f);

            UpdatePointer();
        }

        // ---------- the frame and arrow around the target ----------

        private void UpdatePointer()
        {
            bool on = this.target != null && this.target.gameObject.activeInHierarchy;
            if (this.frame.gameObject.activeSelf != on) this.frame.gameObject.SetActive(on);
            if (this.arrow.gameObject.activeSelf != on) this.arrow.gameObject.SetActive(on);
            if (!on) return;

            LocalBounds(this.target, out Vector2 min, out Vector2 max);

            float pulse = Mathf.Sin(Time.unscaledTime * 5f) * 0.5f + 0.5f;
            float pad = 10f + 8f * pulse;
            Vector2 center = (min + max) * 0.5f;
            this.frame.anchoredPosition = center;
            this.frame.sizeDelta = max - min + Vector2.one * pad * 2f;
            this.frame.GetComponent<Image>().color = new Color(Amber.r, Amber.g, Amber.b, 0.55f + 0.45f * pulse);

            // The pointer sprite aims at +x. A target in the lower half gets the arrow above it pointing down,
            // one in the upper half gets it below pointing up, so the arrow always sits over open map.
            float bob = 10f * Mathf.Sin(Time.unscaledTime * 6f);
            bool below = center.y < 0f;
            float angle;
            // In the bottom-right corner (the dawn button, with the forecast above it) the arrow comes from the
            // left, pointing right, so it never covers the text over the target.
            if (below && center.x > this.root.rect.width * 0.25f)
            {
                this.arrow.anchoredPosition = new Vector2(min.x - pad - 44f - bob, center.y);
                angle = 0f;
            }
            else
            {
                float edge = below ? max.y + pad : min.y - pad;
                this.arrow.anchoredPosition = new Vector2(center.x, edge + (below ? 1f : -1f) * (44f + bob));
                angle = below ? -90f : 90f;
            }
            if (this.pointerSprite == null) angle += 45f;
            this.arrow.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        // An element's corners in the overlay's local space.
        private void LocalBounds(RectTransform element, out Vector2 min, out Vector2 max)
        {
            Camera uiCamera = UiCamera();
            element.GetWorldCorners(this.corners);
            min = new Vector2(float.MaxValue, float.MaxValue);
            max = new Vector2(float.MinValue, float.MinValue);
            foreach (Vector3 corner in this.corners)
            {
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCamera, corner);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(this.root, screen, uiCamera, out Vector2 local);
                min = Vector2.Min(min, local);
                max = Vector2.Max(max, local);
            }
        }

        // ---------- panel ----------

        private void BuildPanel()
        {
            this.panel = Child("Panel", this.root);
            this.panelGroup = this.panel.gameObject.AddComponent<CanvasGroup>();
            this.panelGroup.alpha = 0f;
            Color fill = PanelInk;
            fill.a = 0.96f;
            // The panel's own fill is the one raycast target of the overlay besides its buttons.
            NewImage(this.panel, this.frameFill, fill, this.frameFill != null).raycastTarget = true;

            RectTransform outline = Child("Outline", this.panel);
            Stretch(outline);
            outline.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            NewImage(outline, this.frameLine, Amber, this.frameLine != null).raycastTarget = false;
            // No frame sprite: a thin amber edge would need four images; a dimmer fill border is enough.
            if (this.frameLine == null) outline.GetComponent<Image>().color = new Color(Amber.r, Amber.g, Amber.b, 0.15f);

            var layout = this.panel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(34, 34, 26, 28);
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = this.panel.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Color quiet = Amber;
            quiet.a = 0.8f;
            this.counterText = NewText("Counter", this.panel, this.labelFont, 18f, quiet);
            this.counterText.characterSpacing = 6f;
            this.titleText = NewText("Title", this.panel, this.titleFont, 40f, Amber);
            this.bodyText = NewText("Body", this.panel, this.bodyFont, 25f, TextLight);
            this.bodyText.lineSpacing = 8f;

            RectTransform row = Child("Buttons", this.panel);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 58f;
            var rowLayout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 14f;
            rowLayout.padding = new RectOffset(0, 0, 8, 0);
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = true;
            rowLayout.childForceExpandHeight = true;

            Color skipFill = Night;
            skipFill.a = 0.9f;
            Color skipLabel = TextLight;
            skipLabel.a = 0.75f;
            TutorialButton skip = NewButton("SkipButton", row, SkipText, skipFill, Steel, skipLabel, TextLight, out this.skipLabel);
            skip.Button.onClick.AddListener(() => SkipPressed?.Invoke());
            this.nextButton = NewButton("NextButton", row, "TIẾP", Amber, AmberHover, Night, Night, out this.nextLabel);
            this.nextButton.Button.onClick.AddListener(() => NextPressed?.Invoke());

            this.panel.gameObject.SetActive(false);
        }

        private void Apply(Content content)
        {
            this.shown = content;
            if (!content.has) return;

            this.panel.anchorMin = this.panel.anchorMax = new Vector2(content.right ? 1f : 0f, 0.5f);
            this.panel.pivot = new Vector2(content.right ? 1f : 0f, 0.5f);
            this.panel.sizeDelta = new Vector2(PanelWidth, this.panel.sizeDelta.y);
            this.counterText.text = content.counter;
            this.titleText.text = content.title;
            this.bodyText.text = content.body;
            bool hasNext = !string.IsNullOrEmpty(content.next);
            this.nextButton.gameObject.SetActive(hasNext);
            if (hasNext) this.nextLabel.text = content.next;
            this.skipLabel.text = content.skip;
            LayoutRebuilder.ForceRebuildLayoutImmediate(this.panel);
        }

        private TutorialButton NewButton(string name, Transform parent, string label, Color fillNormal, Color fillHover, Color labelNormal, Color labelHover, out TMP_Text text)
        {
            RectTransform rt = Child(name, parent);
            Image fill = NewImage(rt, this.frameFill, fillNormal, this.frameFill != null);
            fill.raycastTarget = true;
            RectTransform line = Child("Outline", rt);
            Stretch(line);
            NewImage(line, this.frameLine, Amber, this.frameLine != null).raycastTarget = false;
            if (this.frameLine == null) line.gameObject.SetActive(false);

            text = NewText("Label", rt, this.labelFont, 22f, labelNormal);
            text.alignment = TextAlignmentOptions.Center;
            text.characterSpacing = 4f;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.text = label;
            Stretch(text.rectTransform);

            var button = rt.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = fill;
            // Mouse-only UI (GDD 9.3): no keyboard navigation, so Enter and Space stay the HUD's.
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var style = rt.gameObject.AddComponent<TutorialButton>();
            style.Setup(fill, text, fillNormal, fillHover, labelNormal, labelHover);
            return style;
        }

        // ---------- style taken from the HUD ----------

        private void TakeStyle(LevelHud hud)
        {
            foreach (Image image in hud.GetComponentsInChildren<Image>(true))
            {
                Sprite sprite = image.sprite;
                if (sprite == null) continue;
                switch (sprite.name)
                {
                    case "ui_frame_fill": this.frameFill = sprite; break;
                    case "ui_frame_line": this.frameLine = sprite; break;
                    case "ui_ring": this.ringSprite = sprite; break;
                    case "ui_pointer": this.pointerSprite = sprite; break;
                }
            }

            // The HUD builder's names: "Day" uses the title font, "Hint" the body font, "WallLabel" the label font.
            TMP_Text[] texts = hud.GetComponentsInChildren<TMP_Text>(true);
            TMP_FontAsset any = null;
            foreach (TMP_Text text in texts)
            {
                if (text.font == null) continue;
                if (any == null) any = text.font;
                if (text.name == "Day" && this.titleFont == null) this.titleFont = text.font;
                else if (text.name == "Hint" && this.bodyFont == null) this.bodyFont = text.font;
                else if (text.name == "WallLabel" && this.labelFont == null) this.labelFont = text.font;
            }
            if (any == null) any = TMP_Settings.defaultFontAsset;
            if (this.titleFont == null) this.titleFont = any;
            if (this.bodyFont == null) this.bodyFont = any;
            if (this.labelFont == null) this.labelFont = any;
        }

        // ---------- helpers ----------

        private Camera UiCamera() =>
            this.canvas == null || this.canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : this.canvas.worldCamera;

        private static bool Same(Content a, Content b) =>
            a.has == b.has && a.right == b.right && a.counter == b.counter && a.title == b.title && a.body == b.body && a.next == b.next && a.skip == b.skip;

        private static RectTransform Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void CenterAnchor(RectTransform rt)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        }

        private static Image NewImage(RectTransform rt, Sprite sprite, Color color, bool sliced)
        {
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text NewText(string name, Transform parent, TMP_FontAsset font, float size, Color color)
        {
            RectTransform rt = Child(name, parent);
            var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.fontSize = size;
            text.color = color;
            text.richText = true;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.alignment = TextAlignmentOptions.TopLeft;
            return text;
        }
    }
}
