using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;
using GuardianOfDawn.Audio;

namespace GuardianOfDawn.UI
{
    // Plays a StoryScene over the whole screen (GDD 7.7): the chapter card, then each page's picture panning
    // slowly behind its text, which types itself out. A click finishes the text, or turns the page once it is
    // all there; the page also turns by itself a while after. "BỎ QUA" or holding Space skips the whole scene.
    // When it is over (played or skipped) it fades away, calls back and removes itself.
    //
    // It builds its own widgets, so it can be dropped on any canvas: StoryPlayer.Play(parent, story, fonts,
    // then). The main menu plays the opening with it, the level HUD the scene after a won map. Runs on
    // unscaled time.
    //
    // A scene with a film (StoryScene.Video) plays the film instead, full screen with the music held down;
    // only "BỎ QUA" / holding Space cuts it short (a stray click does not). If the film cannot be played,
    // the pages are shown as before.
    public class StoryPlayer : MonoBehaviour
    {
        private static readonly Color Amber = new Color32(0xff, 0x9f, 0x1c, 0xff);
        private static readonly Color NightDeep = new Color32(0x07, 0x07, 0x0d, 0xff);
        private static readonly Color TextLight = new Color32(0xe9, 0xe4, 0xda, 0xff);
        private static readonly Color TextDim = new Color32(0xb4, 0xad, 0xa0, 0xff);
        // The picture is darkened so the text over it reads; the moving portrait is not.
        private static readonly Color BackdropTint = new Color(0.5f, 0.5f, 0.56f, 1f);

        private const float FadeSeconds = 0.5f;
        private const float TitleSeconds = 2.8f;
        private const float CharsPerSecond = 48f;
        // Once the text is all there, the page turns by itself after this long.
        private const float AutoTurnSeconds = 8f;
        private const float HoldToSkipSeconds = 0.7f;
        private const float PortraitFps = 8f;
        // Each page drifts and zooms in this much over this long.
        private const float PanSeconds = 14f;
        private const float PanZoom = 0.1f;
        // How long a film may take to get ready before the pages are shown instead.
        private const float VideoPrepareSeconds = 6f;

        // The story on screen now, if any.
        public static StoryPlayer Showing { get; private set; }

        private StoryScene story;
        private Action onDone;
        private Transform fontSource;
        private TMP_FontAsset titleFont, labelFont, bodyFont;

        private CanvasGroup group, card, pageGroup;
        private RawImage backdrop, portrait;
        private Image portraitGlow, shade;
        private TMP_Text chapterLabel, titleLabel, caption, body, counter, hint, skipLabel;

        private int page = -1;
        private bool clicked;
        private bool finishing;
        private float panClock, portraitClock, hold;
        private int portraitFrames = 1;
        private Texture2D shownBackdrop;

        private VideoPlayer video;
        private RenderTexture videoTarget;
        private bool videoFailed, videoEnded;
        private MusicPlayer music;

        public StoryScene Story => this.story;
        // -1 on the chapter card, then 0.. for the pages.
        public int Page => this.page;
        public bool TextComplete => this.body != null && this.body.maxVisibleCharacters >= this.body.textInfo.characterCount;
        // The page's text is all there and the next click turns the page.
        public bool Waiting { get; private set; }
        public string BodyText => this.body != null ? this.body.text : "";
        // A film is playing (rather than the pages).
        public bool PlayingVideo => this.video != null && this.video.isPlaying;

        // Plays `story` on `parent` (a full-screen part of a canvas) with the fonts of the TMP labels under
        // `fontSource`; `then` is called once it is over, played through or skipped. With no story (or no
        // pages) `then` is called at once.
        public static StoryPlayer Play(Transform parent, StoryScene story, Transform fontSource, Action then)
        {
            if (story == null || story.IsEmpty)
            {
                then?.Invoke();
                return null;
            }
            var go = new GameObject("Story " + story.name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.SetAsLastSibling();
            var player = go.AddComponent<StoryPlayer>();
            player.story = story;
            player.onDone = then;
            player.fontSource = fontSource;
            player.Build();
            Showing = player;
            player.StartCoroutine(player.Sequence());
            return player;
        }

        // A click: finishes the text being typed, or moves on.
        public void Next() => this.clicked = true;

        // Skips the rest of the scene.
        public void Skip()
        {
            if (this.finishing) return;
            StopAllCoroutines();
            StartCoroutine(Finish());
        }

        private void OnDestroy()
        {
            if (Showing == this) Showing = null;
            ReleaseVideo();
        }

        private void Update()
        {
            if (this.finishing) return;
            if (this.video != null)
            {
                FitVideo();
            }
            else
            {
                this.panClock += Time.unscaledDeltaTime;
                Pan();
            }

            if (this.portrait.enabled && this.portraitFrames > 1)
            {
                this.portraitClock += Time.unscaledDeltaTime;
                int frame = Mathf.FloorToInt(this.portraitClock * PortraitFps) % this.portraitFrames;
                this.portrait.uvRect = new Rect(frame / (float)this.portraitFrames, 0f, 1f / this.portraitFrames, 1f);
            }

            // GDD 9.3: holding Space skips the scene; the skip label fills in while it is held.
            // Not while the loading gates cover the film: a skip then would end the scene under them.
            Keyboard keyboard = Keyboard.current;
            this.hold = keyboard != null && keyboard.spaceKey.isPressed && !GateTransition.Busy ? this.hold + Time.unscaledDeltaTime : 0f;
            this.skipLabel.alpha = Mathf.Lerp(0.75f, 1f, this.hold / HoldToSkipSeconds);
            if (this.hold >= HoldToSkipSeconds) Skip();
        }

        // ---------- the sequence ----------

        private IEnumerator Sequence()
        {
            if (this.story.Video != null)
            {
                yield return PlayVideo();
                if (!this.videoFailed || this.story.Pages == null || this.story.Pages.Length == 0)
                {
                    yield return Finish();
                    yield break;
                }
            }
            this.group.alpha = 0f;
            this.card.alpha = 0f;
            this.pageGroup.alpha = 0f;
            SetBackdrop(this.story.Pages[0].backdrop);
            yield return Fade(this.group, 0f, 1f, FadeSeconds);

            // The chapter card.
            if (!string.IsNullOrEmpty(this.story.Title) || !string.IsNullOrEmpty(this.story.Chapter))
            {
                this.chapterLabel.text = this.story.Chapter;
                this.titleLabel.text = this.story.Title;
                this.clicked = false;
                yield return Fade(this.card, 0f, 1f, 0.8f);
                yield return WaitOrClick(TitleSeconds);
                yield return Fade(this.card, 1f, 0f, FadeSeconds);
            }

            for (int i = 0; i < this.story.Pages.Length; i++)
            {
                StoryScene.Page next = this.story.Pages[i];
                if (i > 0)
                {
                    yield return Fade(this.pageGroup, 1f, 0f, FadeSeconds * 0.6f);
                }
                // A new picture fades through the night; the same one carries on panning.
                if (next.backdrop != null && next.backdrop != this.shownBackdrop)
                {
                    yield return Tint(BackdropTint, NightDeep, FadeSeconds * 0.6f);
                    SetBackdrop(next.backdrop);
                    yield return Tint(NightDeep, BackdropTint, FadeSeconds);
                }
                this.page = i;
                // A click from here on (even while the page fades in) shows its whole text.
                this.clicked = false;
                FillPage(next, i);
                yield return Fade(this.pageGroup, 0f, 1f, FadeSeconds * 0.6f);

                // The text types itself out; a click finishes it.
                this.body.maxVisibleCharacters = 0;
                this.body.ForceMeshUpdate();
                int total = this.body.textInfo.characterCount;
                float shown = 0f;
                while (shown < total && !this.clicked)
                {
                    shown += CharsPerSecond * Time.unscaledDeltaTime;
                    this.body.maxVisibleCharacters = Mathf.Min(total, Mathf.FloorToInt(shown));
                    yield return null;
                }
                this.body.maxVisibleCharacters = total;
                this.clicked = false;
                this.hint.gameObject.SetActive(true);
                this.Waiting = true;
                yield return WaitOrClick(AutoTurnSeconds);
                this.Waiting = false;
                this.hint.gameObject.SetActive(false);
            }
            yield return Finish();
        }

        // The film, full screen over black: gets it ready (giving up after a while), fades in, plays it to the
        // end. The pages' widgets stay hidden; the skip button stays.
        private IEnumerator PlayVideo()
        {
            this.group.alpha = 0f;
            this.card.alpha = 0f;
            this.pageGroup.alpha = 0f;
            this.shade.enabled = false;
            this.backdrop.enabled = false;

            VideoClip clip = this.story.Video;
            this.videoTarget = new RenderTexture((int)Mathf.Max(16, clip.width), (int)Mathf.Max(16, clip.height), 0) { name = "Story video" };
            this.video = this.gameObject.AddComponent<VideoPlayer>();
            this.video.playOnAwake = false;
            this.video.isLooping = false;
            this.video.source = VideoSource.VideoClip;
            this.video.clip = clip;
            this.video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            this.video.renderMode = VideoRenderMode.RenderTexture;
            this.video.targetTexture = this.videoTarget;
            this.video.aspectRatio = VideoAspectRatio.FitInside;
            this.video.errorReceived += (_, _) => this.videoFailed = true;
            this.video.loopPointReached += _ => this.videoEnded = true;
            if (clip.audioTrackCount > 0)
            {
                // Through the mixer's Music group, so the music volume the player set applies.
                var sound = this.gameObject.AddComponent<AudioSource>();
                sound.playOnAwake = false;
                sound.outputAudioMixerGroup = AudioVolumes.Group(AudioKind.Music);
                this.video.audioOutputMode = VideoAudioOutputMode.AudioSource;
                this.video.controlledAudioTrackCount = 1;
                this.video.EnableAudioTrack(0, true);
                this.video.SetTargetAudioSource(0, sound);
            }
            else
            {
                this.video.audioOutputMode = VideoAudioOutputMode.None;
            }

            this.video.Prepare();
            float giveUp = Time.unscaledTime + VideoPrepareSeconds;
            Func<bool> ready = () => this.video == null || this.video.isPrepared || this.videoFailed || Time.unscaledTime >= giveUp;
            // The film gets ready behind Dawnhold's gates (the game's loading screen, GateTransition), which open
            // as it starts; without them, over black as before.
            bool opening = false;
            if (GateTransition.Cover(ready, onOpening: () => opening = true))
            {
                while (!opening) yield return null;
            }
            else
            {
                while (!ready()) yield return null;
            }
            if (!this.video.isPrepared || this.videoFailed)
            {
                Debug.LogWarning("StoryPlayer: could not play " + clip.name + "; showing the pages instead.", this);
                this.videoFailed = true;
                ReleaseVideo();
                this.shade.enabled = true;
                yield break;
            }

            // The film has its own score: the scene's music is held down while it plays.
            this.music = FindAnyObjectByType<MusicPlayer>();
            if (this.music != null) this.music.Duck(0f, 0.8f);

            this.backdrop.texture = this.videoTarget;
            this.backdrop.uvRect = new Rect(0f, 0f, 1f, 1f);
            this.backdrop.color = Color.white;
            this.backdrop.enabled = true;
            FitVideo();
            this.video.Play();
            yield return Fade(this.group, 0f, 1f, FadeSeconds);
            while (!this.videoEnded && !this.videoFailed) yield return null;
        }

        // The film fills the screen without stretching: letterboxed or pillarboxed on the night panel.
        private void FitVideo()
        {
            var rect = this.backdrop.rectTransform;
            var area = ((RectTransform)this.backdrop.transform.parent).rect;
            if (this.videoTarget == null || area.width <= 0f || area.height <= 0f) return;
            float film = this.videoTarget.width / (float)this.videoTarget.height, screen = area.width / area.height;
            Vector2 size = film > screen ? new Vector2(area.width, area.width / film) : new Vector2(area.height * film, area.height);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
        }

        private void ReleaseVideo()
        {
            if (this.video != null)
            {
                this.video.Stop();
                Destroy(this.video);
                this.video = null;
            }
            if (this.videoTarget != null)
            {
                if (this.backdrop != null && this.backdrop.texture == this.videoTarget) this.backdrop.texture = null;
                this.videoTarget.Release();
                Destroy(this.videoTarget);
                this.videoTarget = null;
            }
        }

        private IEnumerator Finish()
        {
            this.finishing = true;
            if (this.music != null)
            {
                this.music.Duck(1f, 1.5f);
                this.music = null;
            }
            float volume = this.video != null && this.video.audioOutputMode == VideoAudioOutputMode.AudioSource
                ? this.video.GetTargetAudioSource(0).volume : 0f;
            yield return Animate(FadeSeconds, t =>
            {
                this.group.alpha = Mathf.Min(this.group.alpha, 1f - t);
                if (this.video != null && this.video.audioOutputMode == VideoAudioOutputMode.AudioSource)
                {
                    this.video.GetTargetAudioSource(0).volume = volume * (1f - t);
                }
            });
            if (Showing == this) Showing = null;
            Action then = this.onDone;
            this.onDone = null;
            Destroy(this.gameObject);
            then?.Invoke();
        }

        private IEnumerator WaitOrClick(float seconds)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end && !this.clicked) yield return null;
            this.clicked = false;
        }

        private void FillPage(StoryScene.Page next, int index)
        {
            this.caption.text = next.caption ?? "";
            this.body.text = next.text ?? "";
            this.counter.text = (index + 1) + " / " + this.story.Pages.Length;
            this.hint.gameObject.SetActive(false);

            Texture2D strip = next.portrait;
            this.portrait.enabled = this.portraitGlow.enabled = strip != null;
            if (strip != null)
            {
                this.portrait.texture = strip;
                this.portraitFrames = Mathf.Max(1, strip.width / Mathf.Max(1, strip.height));
                this.portrait.uvRect = new Rect(0f, 0f, 1f / this.portraitFrames, 1f);
                this.portraitClock = 0f;
            }
        }

        private void SetBackdrop(Texture2D texture)
        {
            if (texture == null) return;
            this.shownBackdrop = texture;
            this.backdrop.texture = texture;
            this.backdrop.enabled = true;
            this.panClock = 0f;
            Pan();
        }

        // Fills the screen with the picture (cropped, never stretched) and drifts across it, zooming in a little.
        private void Pan()
        {
            Texture texture = this.backdrop.texture;
            if (texture == null) return;
            Rect rect = this.backdrop.rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f) return;
            float screen = rect.width / rect.height, picture = texture.width / (float)texture.height;
            Vector2 size = picture > screen ? new Vector2(screen / picture, 1f) : new Vector2(1f, picture / screen);
            float t = Mathf.Clamp01(this.panClock / PanSeconds);
            float eased = t * t * (3f - 2f * t);
            size /= 1f + PanZoom * eased;
            // Each page drifts the other way from the last.
            float direction = this.page % 2 == 0 ? 1f : -1f;
            Vector2 slack = Vector2.one - size;
            float x = Mathf.Lerp(0.5f - 0.4f * direction, 0.5f + 0.4f * direction, eased);
            this.backdrop.uvRect = new Rect(slack.x * x, slack.y * 0.5f, size.x, size.y);
        }

        private IEnumerator Tint(Color from, Color to, float seconds)
        {
            yield return Animate(seconds, t => this.backdrop.color = Color.Lerp(from, to, t));
        }

        private static IEnumerator Fade(CanvasGroup target, float from, float to, float seconds)
        {
            yield return Animate(seconds, t => target.alpha = Mathf.Lerp(from, to, 1f - (1f - t) * (1f - t)));
        }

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

        // ---------- widgets ----------

        private void Build()
        {
            this.titleFont = FindFont("BigShoulders");
            this.labelFont = FindFont("BarlowCondensed-SemiBold");
            this.bodyFont = FindFont("BarlowCondensed-Medium");
            Stretch((RectTransform)this.transform);

            Image back = NewImage("Panel", this.transform, NightDeep);
            back.raycastTarget = true;
            Stretch(back.rectTransform);
            this.group = back.gameObject.AddComponent<CanvasGroup>();
            // A click anywhere: finish the text or turn the page.
            var click = back.gameObject.AddComponent<Button>();
            click.transition = Selectable.Transition.None;
            click.onClick.AddListener(Next);

            this.backdrop = NewChild("Backdrop", back.transform).gameObject.AddComponent<RawImage>();
            this.backdrop.raycastTarget = false;
            this.backdrop.color = BackdropTint;
            this.backdrop.enabled = false;
            Stretch(this.backdrop.rectTransform);

            // Dark at the bottom, where the text sits, and a little at the top.
            this.shade = NewImage("Shade", back.transform, Color.white);
            this.shade.sprite = Shade();
            Stretch(this.shade.rectTransform);

            // The chapter card.
            this.card = Group("Card", back.transform);
            this.chapterLabel = NewText("Chapter", this.card.transform, "", this.labelFont, 30f, Amber);
            this.chapterLabel.characterSpacing = 8f;
            this.chapterLabel.alignment = TextAlignmentOptions.Center;
            Place(this.chapterLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 96f), new Vector2(1600f, 40f));
            Image rule = NewImage("Rule", this.card.transform, new Color(Amber.r, Amber.g, Amber.b, 0.8f));
            Place(rule.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 62f), new Vector2(220f, 3f));
            this.titleLabel = NewText("Title", this.card.transform, "", this.titleFont, 104f, TextLight);
            this.titleLabel.alignment = TextAlignmentOptions.Center;
            this.titleLabel.enableAutoSizing = true;
            this.titleLabel.fontSizeMin = 60f;
            this.titleLabel.fontSizeMax = 104f;
            Place(this.titleLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(1700f, 140f));

            // A page: the portrait in the middle, the text at the bottom.
            this.pageGroup = Group("Page", back.transform);
            this.portraitGlow = NewImage("Glow", this.pageGroup.transform, new Color(Amber.r, Amber.g, Amber.b, 0.28f));
            this.portraitGlow.sprite = Glow();
            Place(this.portraitGlow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(720f, 720f));
            this.portrait = NewChild("Portrait", this.pageGroup.transform).gameObject.AddComponent<RawImage>();
            this.portrait.raycastTarget = false;
            Place(this.portrait.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(520f, 520f));

            var bottom = new Vector2(0.5f, 0f);
            this.caption = NewText("Caption", this.pageGroup.transform, "", this.labelFont, 26f, Amber);
            this.caption.characterSpacing = 6f;
            this.caption.alignment = TextAlignmentOptions.Center;
            Place(this.caption.rectTransform, bottom, new Vector2(0f, 300f), new Vector2(1500f, 34f));
            this.body = NewText("Text", this.pageGroup.transform, "", this.bodyFont, 38f, TextLight);
            this.body.alignment = TextAlignmentOptions.Top;
            this.body.textWrappingMode = TextWrappingModes.Normal;
            this.body.lineSpacing = 8f;
            Place(this.body.rectTransform, bottom, new Vector2(0f, 280f), new Vector2(1440f, 180f), new Vector2(0.5f, 1f));

            this.counter = NewText("Counter", this.pageGroup.transform, "", this.labelFont, 24f, TextDim);
            this.counter.characterSpacing = 3f;
            Place(this.counter.rectTransform, Vector2.zero, new Vector2(64f, 40f), new Vector2(200f, 30f), Vector2.zero);
            this.hint = NewText("Hint", this.pageGroup.transform, "NHẤP ĐỂ TIẾP TỤC", this.labelFont, 22f, TextDim);
            this.hint.characterSpacing = 4f;
            this.hint.alignment = TextAlignmentOptions.Right;
            Place(this.hint.rectTransform, new Vector2(1f, 0f), new Vector2(-64f, 40f), new Vector2(600f, 30f), new Vector2(1f, 0f));
            this.hint.gameObject.SetActive(false);

            // "BỎ QUA" at the top right; holding Space does the same.
            Image skipBack = NewImage("SkipButton", back.transform, new Color(NightDeep.r, NightDeep.g, NightDeep.b, 0.55f));
            skipBack.raycastTarget = true;
            Place(skipBack.rectTransform, new Vector2(1f, 1f), new Vector2(-48f, -40f), new Vector2(300f, 54f), new Vector2(1f, 1f));
            var skip = skipBack.gameObject.AddComponent<Button>();
            skip.targetGraphic = skipBack;
            skip.onClick.AddListener(Skip);
            skipBack.gameObject.AddComponent<Audio.ButtonSound>();
            this.skipLabel = NewText("Label", skipBack.transform, "BỎ QUA  <size=70%>· GIỮ SPACE</size>", this.labelFont, 26f, TextLight);
            this.skipLabel.characterSpacing = 3f;
            this.skipLabel.alignment = TextAlignmentOptions.Center;
            Stretch(this.skipLabel.rectTransform);
        }

        private TMP_FontAsset FindFont(string name)
        {
            TMP_FontAsset any = null;
            if (this.fontSource == null) return null;
            foreach (TMP_Text text in this.fontSource.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.font == null) continue;
                if (any == null) any = text.font;
                if (text.font.name.Contains(name)) return text.font;
            }
            return any;
        }

        private static Sprite shadeSprite, glowSprite;

        // Black at the bottom (under the text), clear in the middle, a little dark at the top.
        private static Sprite Shade()
        {
            if (shadeSprite != null) return shadeSprite;
            const int height = 128;
            var texture = new Texture2D(1, height) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < height; y++)
            {
                float v = y / (height - 1f);
                float a = v < 0.42f ? Mathf.Lerp(0.92f, 0f, Mathf.SmoothStep(0f, 1f, v / 0.42f))
                        : v > 0.8f ? Mathf.Lerp(0f, 0.45f, (v - 0.8f) / 0.2f) : 0f;
                texture.SetPixel(0, y, new Color(NightDeep.r, NightDeep.g, NightDeep.b, a));
            }
            texture.Apply();
            return shadeSprite = Sprite.Create(texture, new Rect(0, 0, 1, height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite Glow()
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

        private static CanvasGroup Group(string name, Transform parent)
        {
            RectTransform rect = NewChild(name, parent);
            Stretch(rect);
            CanvasGroup g = rect.gameObject.AddComponent<CanvasGroup>();
            g.interactable = false;
            g.blocksRaycasts = false;
            return g;
        }

        private static RectTransform NewChild(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Image NewImage(string name, Transform parent, Color color)
        {
            Image image = NewChild(name, parent).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text NewText(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color)
        {
            TextMeshProUGUI label = NewChild(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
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
