using System.Collections;
using System.Collections.Generic;
using GuardianOfDawn.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The campaign's one ending, "Bình Minh Trở Lại" (GDD 3.4, 5.1: C5), played instead of the end screen
    // when the last campaign map is won. In the night the five cure materials (CureMaterials) appear one by
    // one, each sends its light into the vial of Huyết thanh Bình Minh, the vial fills and flashes, the picture
    // of the finished serum comes alive (Resources/CureItems/Serum, skipped if missing), then the night sky
    // turns to dawn, the sun rises and the epilogue is told. It ends on the menu and replay buttons.
    // It has its own music (Resources/EndingAudio): a tense loop in the lab, and the dawn theme from the flash on.
    //
    // A click anywhere skips to the last frame. It builds its own widgets at runtime, so no prefab or scene
    // holds it: whoever adds it calls Setup first with where to take the fonts from, a button to copy and the
    // buttons of the last frame. Two places do: LevelHud (the win on the last map, with menu and replay) and
    // the collection screen ("XEM LẠI MÀN KẾT" once the campaign is done, with a close button). Everything
    // runs on unscaled time.
    public class CampaignEnding : MonoBehaviour
    {
        // A button of the last frame.
        public readonly struct Choice
        {
            public readonly string Name, Label;
            public readonly System.Action Action;

            public Choice(string name, string label, System.Action action)
            {
                this.Name = name;
                this.Label = label;
                this.Action = action;
            }
        }

        // The ending on screen now, if any (the menu's Escape closes it).
        public static CampaignEnding Showing { get; private set; }

        // Close was called (the menu brings its music back).
        public event System.Action Closed;

        // Art bible §4: amber lamp light is human hope; sun white is the dawn; night blue is safety.
        private static readonly Color Amber = new Color32(0xff, 0x9f, 0x1c, 0xff);
        private static readonly Color SunWhite = new Color32(0xff, 0xf4, 0xd6, 0xff);
        private static readonly Color NightBlue = new Color32(0x1e, 0x2a, 0x4a, 0xff);
        private static readonly Color NightDeep = new Color32(0x07, 0x07, 0x0d, 0xff);
        private static readonly Color Violet = new Color32(0x2c, 0x22, 0x40, 0xff);
        private static readonly Color TextLight = new Color32(0xe9, 0xe4, 0xda, 0xff);
        private static readonly Color TextDim = new Color32(0xb4, 0xad, 0xa0, 0xff);

        private const float SlotSpacing = 300f;
        private const float SlotsY = 150f;
        private const float VialY = -215f;
        // How long the finished serum's picture stays up.
        private const float SerumSeconds = 5.5f;
        private const float VialWidth = 221f, VialHeight = 340f;
        // Where the glass starts and ends, up the vial's height (VIAL_BOX in build_cure_items.py).
        private const float GlassBottom = 0.19f, GlassTop = 0.67f;
        // Under the sound effects, level with the maps' music.
        private const float MusicVolume = 0.35f;

        // The ribbons of the serum picture, from each item into the vial, in shares of the picture (y up).
        private static readonly Vector2[,] Ribbons =
        {
            { new Vector2(0.235f, 0.52f), new Vector2(0.35f, 0.43f), new Vector2(0.44f, 0.56f) },
            { new Vector2(0.315f, 0.63f), new Vector2(0.39f, 0.57f), new Vector2(0.465f, 0.57f) },
            { new Vector2(0.498f, 0.69f), new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.56f) },
            { new Vector2(0.675f, 0.63f), new Vector2(0.61f, 0.57f), new Vector2(0.535f, 0.57f) },
            { new Vector2(0.775f, 0.52f), new Vector2(0.66f, 0.43f), new Vector2(0.56f, 0.56f) },
        };
        private static readonly Vector2 SerumVial = new Vector2(0.5f, 0.38f);

        public static readonly string[] Epilogue =
        {
            "Năm vùng đất. Năm nguyên liệu. Năm mươi bảy ngày giữ vững tường thành.",
            "Huyết thanh Bình Minh lan ra từ Dawnhold. Lớp sáp nứt vỡ, và từ bên trong,\nnhững người đã mất vào ánh sáng lần lượt mở mắt.",
            "Mặt trời vẫn mọc mỗi sáng. Nhưng từ nay, bình minh không còn là kẻ thù.",
        };

        // An item whose light has gone into the vial.
        private static readonly Color Spent = new Color(0.4f, 0.4f, 0.52f, 1f);

        private static Vector2 MouthOfVial => new Vector2(0f, VialY + VialHeight * 0.42f);

        private static Sprite glow, disc;

        private GameObject overlay;
        private CanvasGroup group;
        private Image nightSky, dawnSky, sun, sunCore, flash;
        private CanvasGroup lab, serum, finale, footer;
        private TMP_Text title, skipHint;
        private readonly List<TMP_Text> lines = new List<TMP_Text>();
        private readonly List<CanvasGroup> slots = new List<CanvasGroup>();
        private readonly List<Image> slotOrbs = new List<Image>();
        private Image vialFill, vialGlow;
        private RectTransform vial;
        private UiSparks labSparks, serumSparks, dawnSparks;
        private Image vialRing, serumRays, serumGlow, dawnRays;
        private RectTransform serumPicture, serumName;
        private float clock, ribbonClock, serumClock, vialPunch, vialShake;
        private AudioSource labMusic, dawnMusic;
        private float labVolume, dawnVolume;
        private TMP_Text vialLabel;
        private Transform fontSource;
        private Button buttonTemplate;
        private Choice[] choices = new Choice[0];
        private TMP_Text stats;
        private TMP_FontAsset titleFont, labelFont, bodyFont;
        private Coroutine playing;

        public bool IsOpen => this.overlay != null && this.overlay.activeSelf;
        // True once the last frame is up (the buttons can be pressed).
        public bool IsFinished { get; private set; }
        public float VialFill => this.vialFill != null ? this.vialFill.fillAmount : 0f;
        public string TitleText => this.title != null ? this.title.text : "";

        // Where the fonts come from (any object with the game's TMP labels under it), the button to copy (or
        // null for a plain one) and the buttons of the last frame, left to right. Call before Play.
        public void Setup(Transform fontSource, Button buttonTemplate, params Choice[] choices)
        {
            this.fontSource = fontSource;
            this.buttonTemplate = buttonTemplate;
            this.choices = choices ?? new Choice[0];
        }

        private void OnDisable()
        {
            if (Showing == this) Showing = null;
        }

        // Everything that keeps moving between the steps of the sequence.
        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            FadeMusic(this.labMusic, this.labVolume, dt);
            FadeMusic(this.dawnMusic, this.dawnVolume, dt);
            if (!this.IsOpen) return;
            this.clock += dt;

            if (this.lab.alpha > 0f)
            {
                // The items float, each in its own time.
                for (int i = 0; i < this.slotOrbs.Count; i++)
                {
                    this.slotOrbs[i].rectTransform.anchoredPosition = new Vector2(0f, 40f + 7f * Mathf.Sin(this.clock * 1.8f + i * 1.1f));
                    this.slotOrbs[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, 3f * Mathf.Sin(this.clock * 1.3f + i));
                }
                // The vial jumps as each light lands and shakes before the flash; bubbles rise in what is in it.
                this.vialPunch = Mathf.MoveTowards(this.vialPunch, 0f, dt / 0.35f);
                float s = 1f + 0.1f * this.vialPunch * this.vialPunch;
                this.vial.localScale = new Vector3(s, s, 1f);
                this.vial.anchoredPosition = new Vector2(0f, VialY) + Random.insideUnitCircle * (9f * this.vialShake);
                this.vialRing.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.5f, 0.5f, this.vialPunch);
                this.vialRing.color = WithAlpha(this.vialFill.color, 0.7f * this.vialPunch);
                float depth = (Level(this.vialFill.fillAmount) - GlassBottom) * VialHeight;
                if (depth > 12f && Random.value < (10f + 40f * this.vialShake) * dt)
                {
                    float speed = Random.Range(45f, 90f);
                    this.labSparks.Emit(new Vector2(Random.Range(-55f, 55f), VialY + (GlassBottom - 0.5f) * VialHeight + 8f),
                        new Vector2(0f, speed), depth / speed, Random.Range(12f, 24f), new Color(1f, 1f, 1f, 0.75f), Random.Range(-14f, 14f));
                }
            }

            if (this.serum != null && this.serum.alpha > 0f) AnimateSerum(dt);

            if (this.finale.alpha > 0f)
            {
                this.dawnRays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -4f * this.clock);
                this.dawnSparks.Rate = 14f;
            }
        }

        // The serum's picture draws back to show it whole while light runs down the ribbons into the vial, which
        // glows and throws turning rays.
        private void AnimateSerum(float dt)
        {
            this.serumClock += dt;
            float zoom = Mathf.Lerp(1.09f, 1f, Ease(Mathf.Clamp01(this.serumClock / (SerumSeconds + 1.5f))));
            this.serumPicture.localScale = new Vector3(zoom, zoom, 1f);
            this.serumRays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 10f * this.serumClock);
            this.serumRays.color = WithAlpha(SunWhite, 0.17f + 0.05f * Mathf.Sin(this.serumClock * 2.4f));
            this.serumGlow.color = WithAlpha(SunWhite, 0.3f + 0.18f * Mathf.Sin(this.serumClock * 3.4f));
            float name = Mathf.Clamp01((this.serumClock - 0.5f) / 0.55f);
            float s = UiSparks.OutBack(name);
            this.serumName.localScale = new Vector3(s, s, 1f);

            this.ribbonClock += dt;
            while (this.ribbonClock >= 0.045f)
            {
                this.ribbonClock -= 0.045f;
                int i = Random.Range(0, Ribbons.GetLength(0));
                Vector2 spread = Random.insideUnitCircle * 7f;
                this.serumSparks.Flow(OnPicture(Ribbons[i, 0]) + spread, OnPicture(Ribbons[i, 1]) + spread, OnPicture(Ribbons[i, 2]),
                    Random.Range(0.9f, 1.4f), Random.Range(26f, 44f), Color.Lerp(CureMaterials.All[i].Color, Color.white, 0.5f));
            }
        }

        // A point given in shares of the serum's picture, from its middle.
        private Vector2 OnPicture(Vector2 share) => Vector2.Scale(share - new Vector2(0.5f, 0.5f), this.serumPicture.rect.size);

        // How far up the vial the serum stands, 0 to 1 of the vial's height, at a fill from 0 to 1.
        private static float Level(float fill) => Mathf.Lerp(GlassBottom, GlassTop, fill);

        private static void FadeMusic(AudioSource source, float target, float dt)
        {
            if (source == null || !source.isPlaying) return;
            source.volume = Mathf.MoveTowards(source.volume, target, dt * MusicVolume / 0.9f);
            if (target <= 0f && source.volume <= 0f) source.Stop();
        }

        // Fades the ending's music out (it is closing, or the level is being left).
        public void StopMusic() => this.labVolume = this.dawnVolume = 0f;

        // The dawn theme, from its first beat, over the end of the lab's; without it the plain victory sound.
        private void StartDawnMusic()
        {
            this.labVolume = 0f;
            if (this.dawnMusic.clip == null)
            {
                UiAudio.Play(UiCue.Victory);
                return;
            }
            this.dawnVolume = this.dawnMusic.volume = MusicVolume;
            this.dawnMusic.Play();
        }

        private AudioSource MusicSource(string clip)
        {
            var source = this.gameObject.AddComponent<AudioSource>();
            source.clip = Resources.Load<AudioClip>("EndingAudio/" + clip);
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.priority = 0;
            source.outputAudioMixerGroup = AudioVolumes.Group(AudioKind.Music);
            return source;
        }

        // Plays the ending from the start; `statsLine` is the line over the buttons.
        public void Play(string statsLine)
        {
            if (this.overlay == null) Build();
            StopAllCoroutines();
            Rewind(statsLine);
            this.overlay.SetActive(true);
            Showing = this;
            this.playing = StartCoroutine(Sequence());
        }

        // Fades the ending away (the menu's close button). The music is the caller's.
        public void Close()
        {
            if (!this.IsOpen) return;
            StopAllCoroutines();
            this.playing = null;
            StopMusic();
            if (Showing == this) Showing = null;
            StartCoroutine(CloseRoutine());
            Closed?.Invoke();
        }

        private IEnumerator CloseRoutine()
        {
            this.finale.interactable = this.footer.interactable = false;
            yield return Tween(this.group, this.group.alpha, 0f, 0.4f);
            this.overlay.SetActive(false);
        }

        // Jumps to the last frame: the dawn, the epilogue and the buttons.
        public void Skip()
        {
            if (!this.IsOpen || this.IsFinished) return;
            StopAllCoroutines();
            this.playing = null;
            ShowFinal();
        }

        // ---------- the sequence ----------

        private IEnumerator Sequence()
        {
            MusicPlayer music = FindAnyObjectByType<MusicPlayer>();
            if (music != null) music.FadeOut(1.5f);
            if (this.labMusic.clip != null)
            {
                this.labVolume = MusicVolume;
                this.labMusic.Play();
            }

            // The night closes in over the map.
            yield return Tween(this.group, 0f, 1f, 1.0f);
            yield return Tween(this.lab, 0f, 1f, 0.6f);
            yield return Wait(0.4f);

            // The five materials, one by one.
            for (int i = 0; i < this.slots.Count; i++)
            {
                StartCoroutine(Pop(this.slots[i], 0.45f));
                this.labSparks.Burst(SlotPoint(i), 14, 260f, 0.8f, 20f, CureMaterials.All[i].Color);
                yield return Wait(0.35f);
            }
            yield return Wait(0.6f);

            // Each sends its light into the vial.
            Color mix = this.vialFill.color;
            for (int i = 0; i < this.slots.Count; i++)
            {
                Color color = CureMaterials.All[i].Color;
                yield return Mote(this.slotOrbs[i], color, 0.55f);
                this.vialPunch = 1f;
                this.labSparks.Burst(MouthOfVial, 16, 240f, 0.7f, 22f, color);
                float from = this.vialFill.fillAmount, to = (i + 1) / (float)this.slots.Count;
                Color next = Color.Lerp(color, Amber, (i + 1) / (float)this.slots.Count);
                yield return Animate(0.3f, t =>
                {
                    this.vialFill.fillAmount = Mathf.Lerp(from, to, t);
                    this.vialFill.color = Color.Lerp(mix, next, t);
                    this.vialGlow.color = WithAlpha(this.vialFill.color, Mathf.Lerp(0.25f, 0.55f, to));
                    this.slotOrbs[i].color = Color.Lerp(Color.white, Spent, t);
                });
                mix = next;
            }

            // The serum is done: it brightens to the dawn's white and the screen flashes.
            SetText(this.vialLabel, "HUYẾT THANH BÌNH MINH");
            yield return Animate(1.3f, t =>
            {
                this.vialShake = t * t;
                this.vialFill.color = Color.Lerp(mix, SunWhite, t);
                this.vialGlow.color = WithAlpha(Amber, Mathf.Lerp(0.55f, 0.95f, t));
                float s = 1f + 0.8f * t;
                this.vialGlow.rectTransform.localScale = new Vector3(s, s, 1f);
            });
            yield return Animate(0.25f, t => this.flash.color = WithAlpha(SunWhite, t * 0.95f));
            StartDawnMusic();
            this.lab.alpha = 0f;
            this.vialShake = 0f;
            this.labSparks.Clear();
            if (this.serum != null)
            {
                this.serum.alpha = 1f;
                this.serumSparks.Burst(OnPicture(SerumVial), 60, 700f, 1.6f, 40f, SunWhite);
                yield return Animate(0.9f, t => this.flash.color = WithAlpha(SunWhite, 0.95f * (1f - t)));
                yield return Wait(SerumSeconds);
                yield return Animate(0.5f, t => this.flash.color = WithAlpha(SunWhite, t * 0.95f));
                this.serum.alpha = 0f;
            }
            this.sun.gameObject.SetActive(true);
            yield return Animate(0.9f, t => this.flash.color = WithAlpha(SunWhite, 0.95f * (1f - t)));

            // The sun rises over Dawnhold.
            StartCoroutine(Animate(3.2f, t => SunAt(Ease(t))));
            yield return Wait(0.6f);
            this.finale.alpha = 1f;
            yield return Animate(1.1f, t =>
            {
                this.title.alpha = t;
                float s = Mathf.Lerp(1.3f, 1f, UiSparks.OutBack(t));
                this.title.rectTransform.localScale = new Vector3(s, s, 1f);
            });
            foreach (TMP_Text line in this.lines)
            {
                yield return Wait(0.5f);
                yield return Animate(0.9f, t => line.alpha = t);
            }
            yield return Wait(0.6f);
            yield return Tween(this.footer, 0f, 1f, 0.6f);
            Finish();
        }

        private void ShowFinal()
        {
            this.group.alpha = 1f;
            this.lab.alpha = 0f;
            if (this.serum != null) this.serum.alpha = 0f;
            this.flash.color = WithAlpha(SunWhite, 0f);
            this.sun.gameObject.SetActive(true);
            SunAt(1f);
            this.finale.alpha = 1f;
            this.title.alpha = 1f;
            this.title.rectTransform.localScale = Vector3.one;
            foreach (TMP_Text line in this.lines) line.alpha = 1f;
            this.footer.alpha = 1f;
            if (!this.dawnMusic.isPlaying) StartDawnMusic();
            Finish();
        }

        private void Finish()
        {
            this.playing = null;
            this.IsFinished = true;
            this.finale.interactable = this.footer.interactable = true;
            this.finale.blocksRaycasts = this.footer.blocksRaycasts = true;
            this.skipHint.gameObject.SetActive(false);
        }

        private void Rewind(string statsLine)
        {
            this.IsFinished = false;
            this.group.alpha = 0f;
            this.lab.alpha = 0f;
            if (this.serum != null) this.serum.alpha = 0f;
            this.finale.alpha = 0f;
            this.footer.alpha = 0f;
            this.finale.interactable = this.footer.interactable = false;
            this.finale.blocksRaycasts = this.footer.blocksRaycasts = false;
            this.flash.color = WithAlpha(SunWhite, 0f);
            SunAt(0f);
            // Below the horizon until the serum is done.
            this.sun.gameObject.SetActive(false);
            this.title.alpha = 0f;
            foreach (TMP_Text line in this.lines) line.alpha = 0f;
            for (int i = 0; i < this.slots.Count; i++)
            {
                this.slots[i].alpha = 0f;
                this.slotOrbs[i].color = Color.white;
            }
            this.vialFill.fillAmount = 0f;
            this.vialPunch = this.vialShake = this.serumClock = this.ribbonClock = 0f;
            this.labSparks.Clear();
            this.dawnSparks.Clear();
            this.dawnSparks.Rate = 0f;
            if (this.serum != null) this.serumSparks.Clear();
            this.labMusic.Stop();
            this.dawnMusic.Stop();
            this.labMusic.volume = this.dawnMusic.volume = 0f;
            this.vialFill.color = TextLight;
            this.vialGlow.color = WithAlpha(Amber, 0.15f);
            this.vialGlow.rectTransform.localScale = Vector3.one;
            SetText(this.vialLabel, "ĐANG ĐIỀU CHẾ…");
            this.skipHint.gameObject.SetActive(true);
            SetText(this.stats, statsLine ?? "");
        }

        // The sun from below the horizon (0) to risen (1), the sky warming with it.
        private void SunAt(float t)
        {
            this.sun.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(-640f, -380f, t));
            float s = Mathf.Lerp(0.85f, 1.15f, t);
            this.sun.rectTransform.localScale = new Vector3(s, s, 1f);
            this.sun.color = WithAlpha(Amber, Mathf.Lerp(0.5f, 0.85f, t));
            this.sunCore.color = WithAlpha(SunWhite, Mathf.Lerp(0.6f, 1f, t));
            this.dawnRays.color = WithAlpha(SunWhite, 0.24f * t);
            // The dawn sky comes in over the night as the sun climbs.
            this.dawnSky.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t * 1.4f));
        }

        // A material appears: it fades in and settles from a little larger.
        private IEnumerator Pop(CanvasGroup slot, float seconds)
        {
            RectTransform rect = (RectTransform)slot.transform;
            yield return Animate(seconds, t =>
            {
                slot.alpha = t;
                float s = Mathf.Lerp(1.25f, 1f, Ease(t));
                rect.localScale = new Vector3(s, s, 1f);
            });
        }

        // A spark flies on a curve from a material's orb into the vial.
        private IEnumerator Mote(Image from, Color color, float seconds)
        {
            Image mote = NewImage("Mote", this.lab.transform, WithAlpha(color, 0.95f));
            mote.sprite = Glow;
            Place(mote.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(90f, 90f));
            Vector2 start = (Vector2)this.lab.transform.InverseTransformPoint(from.rectTransform.position);
            Vector2 end = MouthOfVial;
            Vector2 control = new Vector2(start.x * 0.4f, Mathf.Max(start.y, end.y) + 120f);
            yield return Animate(seconds, t =>
            {
                float e = t * t * (3f - 2f * t);
                Vector2 a = Vector2.Lerp(start, control, e), b = Vector2.Lerp(control, end, e);
                mote.rectTransform.anchoredPosition = Vector2.Lerp(a, b, e);
                // A tail of sparks behind it.
                this.labSparks.Emit(mote.rectTransform.anchoredPosition + Random.insideUnitCircle * 10f, Random.insideUnitCircle * 30f, 0.6f, 34f, color);
                float s = Mathf.Lerp(1f, 0.55f, e);
                mote.rectTransform.localScale = new Vector3(s, s, 1f);
            });
            Destroy(mote.gameObject);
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
            this.overlay = back.gameObject;
            this.group = this.overlay.AddComponent<CanvasGroup>();
            // A click anywhere before the end skips to it.
            var skip = this.overlay.AddComponent<Button>();
            skip.transition = Selectable.Transition.None;
            skip.onClick.AddListener(Skip);

            this.nightSky = NewImage("NightSky", this.overlay.transform, Color.white);
            this.nightSky.sprite = Gradient("NightSky", new Color[] { NightDeep, NightBlue, new Color32(0x2a, 0x2c, 0x55, 0xff) });
            Stretch(this.nightSky.rectTransform);
            this.dawnSky = NewImage("DawnSky", this.overlay.transform, Color.white);
            this.dawnSky.sprite = Gradient("DawnSky", new Color[]
            {
                new Color32(0x24, 0x22, 0x48, 0xff), new Color32(0x6a, 0x3c, 0x6e, 0xff),
                new Color32(0xe0, 0x6c, 0x52, 0xff), Amber, SunWhite,
            }, true);
            Stretch(this.dawnSky.rectTransform);

            this.sun = NewImage("Sun", this.overlay.transform, Amber);
            this.sun.sprite = Glow;
            Place(this.sun.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -900f), new Vector2(1100f, 1100f));
            this.dawnRays = NewImage("Rays", this.sun.transform, WithAlpha(SunWhite, 0f));
            this.dawnRays.sprite = UiSparks.Rays;
            Place(this.dawnRays.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2700f, 2700f));
            this.sunCore = NewImage("Core", this.sun.transform, SunWhite);
            this.sunCore.sprite = Disc;
            Place(this.sunCore.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 300f));

            this.dawnSparks = UiSparks.Create("DawnSparks", this.overlay.transform);
            Place(this.dawnSparks.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            this.dawnSparks.Area = new Rect(-1000f, -20f, 2000f, 420f);
            this.dawnSparks.Life = new Vector2(3f, 6f);
            this.dawnSparks.Rise = 110f;
            this.dawnSparks.Colors = new[] { SunWhite, Amber };
            this.labMusic = MusicSource("ending_lab");
            this.dawnMusic = MusicSource("ending_dawn");

            BuildLab();
            BuildSerum();
            BuildFinale();

            this.flash = NewImage("Flash", this.overlay.transform, WithAlpha(SunWhite, 0f));
            Stretch(this.flash.rectTransform);

            this.skipHint = NewText("SkipHint", this.overlay.transform, "NHẤN ĐỂ BỎ QUA", this.labelFont, 20f, WithAlpha(TextDim, 0.7f));
            this.skipHint.characterSpacing = 3f;
            this.skipHint.alignment = TextAlignmentOptions.BottomRight;
            Place(this.skipHint.rectTransform, new Vector2(1f, 0f), new Vector2(-40f, 28f), new Vector2(400f, 30f), new Vector2(1f, 0f));

            this.overlay.SetActive(false);
        }

        private void BuildLab()
        {
            this.lab = Group("Lab", this.overlay.transform);
            var center = new Vector2(0.5f, 0.5f);

            TMP_Text kicker = NewText("Kicker", this.lab.transform, "ĐÊM CUỐI  ·  PHÒNG NGHIÊN CỨU DAWNHOLD", this.labelFont, 24f, TextDim);
            kicker.characterSpacing = 4f;
            kicker.alignment = TextAlignmentOptions.Center;
            Place(kicker.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(1400f, 32f));
            TMP_Text heading = NewText("Heading", this.lab.transform, "ĐIỀU CHẾ HUYẾT THANH BÌNH MINH", this.titleFont, 64f, Amber);
            heading.alignment = TextAlignmentOptions.Center;
            Place(heading.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(1600f, 80f));

            for (int i = 0; i < CureMaterials.All.Count; i++)
            {
                CureMaterials.Material material = CureMaterials.All[i];
                float x = (i - (CureMaterials.All.Count - 1) / 2f) * SlotSpacing;
                // The middle ones sit a little higher: an arc over the vial.
                float y = SlotsY + 40f * (1f - Mathf.Abs(i - 2f) / 2f);
                CanvasGroup slot = Group("Slot" + material.Code, this.lab.transform);
                Place((RectTransform)slot.transform, center, new Vector2(x, y), new Vector2(260f, 220f));

                Image halo = NewImage("Halo", slot.transform, WithAlpha(material.Color, 0.35f));
                halo.sprite = Glow;
                Place(halo.rectTransform, center, new Vector2(0f, 40f), new Vector2(330f, 330f));
                // The item itself (a plain disc if its picture is missing).
                Image orb = NewImage("Orb", slot.transform, Color.white);
                Sprite picture = CureItemScreen.Picture(material.Code + "_item");
                orb.sprite = picture != null ? picture : Disc;
                orb.preserveAspect = true;
                Place(orb.rectTransform, center, new Vector2(0f, 40f), new Vector2(190f, 190f));

                TMP_Text code = NewText("Code", slot.transform, material.Code, this.labelFont, 20f, material.Color);
                code.characterSpacing = 3f;
                code.alignment = TextAlignmentOptions.Center;
                Place(code.rectTransform, center, new Vector2(0f, -68f), new Vector2(250f, 26f));
                TMP_Text name = NewText("Name", slot.transform, material.Name.ToUpperInvariant(), this.labelFont, 26f, TextLight);
                name.alignment = TextAlignmentOptions.Center;
                name.enableAutoSizing = true;
                name.fontSizeMin = 18f;
                name.fontSizeMax = 26f;
                Place(name.rectTransform, center, new Vector2(0f, -96f), new Vector2(250f, 32f));
                TMP_Text map = NewText("Map", slot.transform, material.MapName, this.bodyFont, 20f, TextDim);
                map.alignment = TextAlignmentOptions.Center;
                Place(map.rectTransform, center, new Vector2(0f, -124f), new Vector2(250f, 26f));

                this.slots.Add(slot);
                this.slotOrbs.Add(orb);
            }

            // The vial: a glow behind, then a ring that spreads as each light lands.
            this.vialGlow = NewImage("VialGlow", this.lab.transform, WithAlpha(Amber, 0.15f));
            this.vialGlow.sprite = Glow;
            Place(this.vialGlow.rectTransform, center, new Vector2(0f, VialY), new Vector2(640f, 640f));
            this.vialRing = NewImage("VialRing", this.lab.transform, Color.clear);
            this.vialRing.sprite = UiSparks.Ring;
            Place(this.vialRing.rectTransform, center, new Vector2(0f, VialY), new Vector2(420f, 420f));
            // The art's own vial: the dark inside of the glass, the serum rising in it and the steel frame over both.
            this.vial = Child("Vial", this.lab.transform);
            Place(this.vial, center, new Vector2(0f, VialY), new Vector2(VialWidth, VialHeight));
            Sprite liquid = CureItemScreen.Picture("VialLiquid");
            Image glass = NewImage("Glass", this.vial, new Color32(0x1c, 0x1a, 0x30, 0xff));
            glass.sprite = liquid;
            Stretch(glass.rectTransform);
            // Only the glass's part of the vial fills: this part's fill, 0 to 1, is the serum's level in it.
            this.vialFill = NewImage("Serum", this.vial, TextLight);
            this.vialFill.sprite = GlassPart(liquid);
            this.vialFill.type = Image.Type.Filled;
            this.vialFill.fillMethod = Image.FillMethod.Vertical;
            this.vialFill.fillOrigin = (int)Image.OriginVertical.Bottom;
            this.vialFill.rectTransform.anchorMin = new Vector2(0f, GlassBottom);
            this.vialFill.rectTransform.anchorMax = new Vector2(1f, GlassTop);
            this.vialFill.rectTransform.offsetMin = this.vialFill.rectTransform.offsetMax = Vector2.zero;
            Image frame = NewImage("Frame", this.vial, Color.white);
            frame.sprite = CureItemScreen.Picture("Vial");
            Stretch(frame.rectTransform);
            this.labSparks = UiSparks.Create("Sparks", this.lab.transform);
            Place(this.labSparks.rectTransform, center, Vector2.zero, Vector2.zero);

            this.vialLabel = NewText("VialLabel", this.lab.transform, "", this.labelFont, 24f, Amber);
            this.vialLabel.characterSpacing = 4f;
            this.vialLabel.alignment = TextAlignmentOptions.Center;
            Place(this.vialLabel.rectTransform, center, new Vector2(0f, VialY - VialHeight / 2f - 26f), new Vector2(800f, 30f));
        }

        // The strip of the vial's picture between the bottom and the top of the glass.
        private static Sprite GlassPart(Sprite liquid)
        {
            if (liquid == null) return null;
            Rect all = liquid.rect;
            var part = new Rect(all.x, all.y + all.height * GlassBottom, all.width, all.height * (GlassTop - GlassBottom));
            return Sprite.Create(liquid.texture, part, new Vector2(0.5f, 0.5f), 100f);
        }

        // Where an item stands in the lab.
        private Vector2 SlotPoint(int i) => ((RectTransform)this.slots[i].transform).anchoredPosition + new Vector2(0f, 40f);

        // The five items poured into the finished serum, full screen, its name on the picture's dark band.
        private void BuildSerum()
        {
            Sprite sprite = CureItemScreen.Picture("Serum");
            if (sprite == null) return;
            this.serum = Group("Serum", this.overlay.transform);
            Stretch((RectTransform)this.serum.transform);
            Image back = NewImage("Back", this.serum.transform, NightDeep);
            Stretch(back.rectTransform);
            Image art = NewImage("Picture", this.serum.transform, Color.white);
            art.sprite = sprite;
            CureItemScreen.FitWhole(art, sprite);
            art.gameObject.AddComponent<RectMask2D>();
            // The part that zooms; the name stays still over it.
            Image inner = NewImage("Inner", art.transform, Color.white);
            inner.sprite = sprite;
            Stretch(inner.rectTransform);
            inner.rectTransform.pivot = new Vector2(0.5f, 0f);
            this.serumPicture = inner.rectTransform;
            this.serumRays = NewImage("Rays", inner.transform, Color.clear);
            this.serumRays.sprite = UiSparks.Rays;
            Place(this.serumRays.rectTransform, SerumVial, Vector2.zero, new Vector2(1900f, 1900f));
            this.serumGlow = NewImage("Glow", inner.transform, Color.clear);
            this.serumGlow.sprite = Glow;
            Place(this.serumGlow.rectTransform, SerumVial, Vector2.zero, new Vector2(520f, 520f));
            this.serumSparks = UiSparks.Create("Sparks", inner.transform);
            Place(this.serumSparks.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            // Keeps the picture's dark band plain for the words, over the rays.
            Image shade = NewImage("Band", art.transform, new Color32(0x19, 0x0f, 0x2d, 0xff));
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = new Vector2(1f, 0.145f);
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;

            var band = new Vector2(0.5f, CureItemScreen.BandHeight / 2f);
            TMP_Text name = NewText("Name", art.transform, "HUYẾT THANH BÌNH MINH", this.titleFont, 84f, Amber);
            name.alignment = TextAlignmentOptions.Center;
            this.serumName = name.rectTransform;
            Place(name.rectTransform, band, new Vector2(0f, -18f), new Vector2(1600f, 96f), new Vector2(0.5f, 0.5f));
            TMP_Text about = NewText("About", art.transform, "Năm nguyên liệu, một liều thuốc: mang bình minh trở lại cho loài người.", this.bodyFont, 30f, TextLight);
            about.alignment = TextAlignmentOptions.Center;
            Place(about.rectTransform, band, new Vector2(0f, -82f), new Vector2(1600f, 40f), new Vector2(0.5f, 0.5f));
        }

        private void BuildFinale()
        {
            this.finale = Group("Finale", this.overlay.transform);
            var top = new Vector2(0.5f, 1f);

            // A soft dark band behind the words, so they read over the bright sky.
            Image shade = NewImage("Shade", this.finale.transform, WithAlpha(Violet, 0.45f));
            shade.sprite = Glow;
            Place(shade.rectTransform, top, new Vector2(0f, -330f), new Vector2(1900f, 640f));

            this.title = NewText("Title", this.finale.transform, "BÌNH MINH TRỞ LẠI", this.titleFont, 132f, SunWhite);
            this.title.alignment = TextAlignmentOptions.Center;
            this.title.outlineColor = (Color32)Violet;
            this.title.outlineWidth = 0.12f;
            Place(this.title.rectTransform, top, new Vector2(0f, -190f), new Vector2(1700f, 160f));

            for (int i = 0; i < Epilogue.Length; i++)
            {
                TMP_Text line = NewText("Line" + (i + 1), this.finale.transform, Epilogue[i], this.bodyFont, 34f, TextLight);
                line.alignment = TextAlignmentOptions.Center;
                line.textWrappingMode = TextWrappingModes.Normal;
                line.outlineColor = (Color32)Violet;
                line.outlineWidth = 0.15f;
                float y = -330f - i * 88f - (i > 1 ? 30f : 0f);
                Place(line.rectTransform, top, new Vector2(0f, y), new Vector2(1500f, i == 1 ? 96f : 48f));
                this.lines.Add(line);
            }

            this.footer = Group("Footer", this.finale.transform);
            Stretch((RectTransform)this.footer.transform);
            // Dark on the risen sun and the bright horizon behind it, where light text would vanish.
            TMP_Text stats = this.stats = NewText("Stats", this.footer.transform, "", this.labelFont, 26f, Violet);
            stats.characterSpacing = 3f;
            stats.alignment = TextAlignmentOptions.Center;
            Place(stats.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 170f), new Vector2(1600f, 32f));

            // The buttons side by side, centred, 340 apart.
            for (int i = 0; i < this.choices.Length; i++)
            {
                Choice choice = this.choices[i];
                float x = (i - (this.choices.Length - 1) / 2f) * 340f;
                MakeButton(this.buttonTemplate != null ? this.buttonTemplate.transform : null, choice.Name, choice.Label,
                    new Vector2(x, 70f), () => choice.Action?.Invoke());
            }
        }

        // A copy of the pause menu's button (or a plain amber one), relabelled.
        private Button MakeButton(Transform template, string name, string label, Vector2 position, UnityEngine.Events.UnityAction action)
        {
            Button button;
            if (template != null)
            {
                button = Instantiate(template.gameObject, this.footer.transform).GetComponent<Button>();
            }
            else
            {
                Image back = NewImage(name, this.footer.transform, Amber);
                back.raycastTarget = true;
                button = back.gameObject.AddComponent<Button>();
                button.targetGraphic = back;
                TMP_Text text = NewText("Label", back.transform, "", this.labelFont, 28f, NightDeep);
                text.alignment = TextAlignmentOptions.Center;
                Stretch(text.rectTransform);
            }
            button.name = name;
            button.interactable = true;
            button.gameObject.SetActive(true);
            if (button.GetComponent<ButtonSound>() == null) button.gameObject.AddComponent<ButtonSound>();
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(action);
            Place((RectTransform)button.transform, new Vector2(0.5f, 0f), position, new Vector2(320f, 66f), new Vector2(0.5f, 0f));
            TMP_Text text2 = button.GetComponentInChildren<TMP_Text>(true);
            if (text2 != null) text2.text = label;
            return button;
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

        // ---------- timing ----------

        private static void SetText(TMP_Text label, string text)
        {
            if (label != null && label.text != text) label.text = text;
        }

        // Fades a group on unscaled time, easing out.
        private static IEnumerator Tween(CanvasGroup group, float from, float to, float seconds)
        {
            yield return Animate(seconds, t => group.alpha = Mathf.Lerp(from, to, 1f - (1f - t) * (1f - t)));
        }

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end) yield return null;
        }

        // Calls step with 0..1 over `seconds` of unscaled time, ending on exactly 1.
        private static IEnumerator Animate(float seconds, System.Action<float> step)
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

        private static float Ease(float t) => 1f - (1f - t) * (1f - t) * (1f - t);

        private static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        // ---------- sprites made at runtime (no art needed) ----------

        private static Sprite Glow => glow != null ? glow : glow = MakeSprite(128, (x, y) =>
        {
            float a = Mathf.Clamp01(1f - new Vector2(x, y).magnitude);
            return a * a;
        });

        // A solid round disc with a one-pixel soft edge.
        private static Sprite Disc => disc != null ? disc : disc = MakeSprite(128, (x, y) =>
            Mathf.Clamp01((1f - new Vector2(x, y).magnitude) * 64f));

        // A square white sprite whose alpha is alpha(x, y), with x and y from -1 to 1.
        private static Sprite MakeSprite(int size, System.Func<float, float, float> alpha)
        {
            var texture = new Texture2D(size, size) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha(u, v) * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        // A vertical gradient through `stops`, top to bottom. `low` packs the last stops near the bottom
        // (the horizon), so most of the sky keeps the upper colours.
        private static Sprite Gradient(string name, Color[] stops, bool low = false)
        {
            const int height = 256;
            var texture = new Texture2D(1, height) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, name = name };
            var pixels = new Color[height];
            for (int y = 0; y < height; y++)
            {
                float t = 1f - y / (height - 1f);
                if (low) t = Mathf.Pow(t, 1.8f);
                float scaled = t * (stops.Length - 1);
                int i = Mathf.Min(Mathf.FloorToInt(scaled), stops.Length - 2);
                pixels[y] = Color.Lerp(stops[i], stops[i + 1], scaled - i);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, 1, height), new Vector2(0.5f, 0.5f), 100f);
        }

        // ---------- widget helpers ----------

        private static CanvasGroup Group(string name, Transform parent)
        {
            RectTransform rect = Child(name, parent);
            Stretch(rect);
            CanvasGroup g = rect.gameObject.AddComponent<CanvasGroup>();
            g.interactable = false;
            g.blocksRaycasts = false;
            return g;
        }

        private static RectTransform Child(string name, Transform parent)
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
            Image image = Child(name, parent).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text NewText(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color)
        {
            TextMeshProUGUI label = Child(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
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
