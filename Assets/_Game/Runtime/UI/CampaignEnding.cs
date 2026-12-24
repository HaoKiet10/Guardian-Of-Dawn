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
    // of the finished serum comes alive (Resources/CureItems/Serum, skipped if missing). Then the serum goes out
    // to the five lands: a picture of each drops in under the stars, the sun comes up behind Dawnhold's wall, and
    // as its light reaches them the pictures turn from night to day one by one, each under the material it gave.
    // Last come the title and the epilogue. It ends on the menu and replay buttons.
    // It has its own music (Resources/EndingAudio): a tense loop in the lab, and the dawn theme from the flash on,
    // and a sound for each thing that happens (ending_*.wav, cut to these timings by assemble_ending_sounds.py).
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
        private const float VialY = -196f;
        // How long the finished serum's picture stays up.
        private const float SerumSeconds = 5.5f;
        // When its name springs out, from the picture coming up.
        private const float NameAt = 0.5f;
        // The vial's picture (Tools/ArtGen/build_serum_vial.py prints these): its width over its height, where the
        // glass starts and ends up its height, and how far over its middle the open port on its cap is.
        internal const float VialAspect = 0.577f, GlassBottom = 0.189f, GlassTop = 0.683f, VialMouth = 0.46f;
        private const float VialHeight = 380f, VialWidth = VialHeight * VialAspect;
        // Under the sound effects, level with the maps' music.
        private const float MusicVolume = 0.35f;
        // Of the ending's own sound effects, and of the serum's bubbling, a bed under them.
        private const float SoundVolume = 0.7f, FlowVolume = 0.35f;

        // The ribbons of the serum picture, from each item into the vial, in shares of the picture (y up).
        internal static readonly Vector2[,] Ribbons =
        {
            { new Vector2(0.235f, 0.52f), new Vector2(0.35f, 0.43f), new Vector2(0.44f, 0.56f) },
            { new Vector2(0.315f, 0.63f), new Vector2(0.39f, 0.57f), new Vector2(0.465f, 0.57f) },
            { new Vector2(0.498f, 0.69f), new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.56f) },
            { new Vector2(0.675f, 0.63f), new Vector2(0.61f, 0.57f), new Vector2(0.535f, 0.57f) },
            { new Vector2(0.775f, 0.52f), new Vector2(0.66f, 0.43f), new Vector2(0.56f, 0.56f) },
        };
        internal static readonly Vector2 SerumVial = new Vector2(0.5f, 0.38f);

        public static readonly string[] Epilogue =
        {
            "Năm vùng đất. Năm nguyên liệu. Năm mươi bảy ngày giữ vững tường thành.",
            "Mặt trời vẫn mọc mỗi sáng. Nhưng từ nay, bình minh không còn là kẻ thù.",
        };

        // The lab's picture behind the items: its tint, and how far in it starts (VialY stands the vial on its
        // pedestal at 1).
        private static readonly Color LabDim = new Color(0.8f, 0.8f, 0.86f, 1f);
        private const float LabZoom = 1f;
        // An item whose light has gone into the vial.
        private static readonly Color Spent = new Color(0.4f, 0.4f, 0.52f, 1f);

        // The pictures of the five lands (Resources/CureItems/Land_<scene>): where the row stands from the top of
        // the screen, how far apart, and how big one is with its caption.
        private const float LandsY = -575f, LandSpacing = 364f, LandWidth = 336f, LandHeight = 262f;
        // A land the dawn has not reached: its picture and its frame.
        private static readonly Color LandNight = new Color(0.36f, 0.34f, 0.6f, 1f);
        private static readonly Color FrameNight = new Color(0.2f, 0.18f, 0.33f, 1f);
        private static readonly float[] LandTilts = { -2.2f, 1.4f, -0.8f, 1.8f, -1.6f };
        private static readonly float[] LandLifts = { 0f, 10f, -6f, 8f, -2f };
        // Dawnhold's wall along the bottom of the screen, and the ruins behind it.
        private const int SkylineHeight = 320;
        private static readonly Color WallNight = new Color32(0x0b, 0x0a, 0x16, 0xff), WallDawn = new Color32(0x22, 0x19, 0x36, 0xff);
        private static readonly Color RuinsNight = new Color32(0x14, 0x13, 0x2a, 0xff), RuinsDawn = new Color32(0x6e, 0x3c, 0x66, 0xff);
        private static readonly Color CloudNight = new Color(0.1f, 0.11f, 0.24f, 0.55f), CloudDawn = new Color(1f, 0.7f, 0.55f, 0.5f);

        // The film of the last part, drawn like the opening's: pictures that drift slowly between two black bars,
        // a small amber line over each and a sentence under it. How high a bar is, and how long one picture
        // takes to come in over the one before.
        private const float BarHeight = 92f, ShotFade = 0.9f;
        // The night over the picture while the five lands hang in front of it.
        private const float FilmDim = 0.66f;

        // One picture of the film (Resources/CureItems/<picture>).
        private class Shot
        {
            public string picture, kicker, words;
            // How long it stays once it is in, and how long its drift takes (0: as long as it stays).
            public float seconds, drift;
            // The drift: how far in it starts and ends (1 is the picture just filling the screen) and where its
            // middle is, in pixels. Kept inside the picture's edges whatever is asked.
            public float zoomFrom, zoomTo;
            public Vector2 from, to;
            public RectTransform rect;
            public Image image;
            public float clock;
        }

        // The serum leaves Dawnhold (0, 1), the five lands come between, the wax lets go (2, 3, 4), and the last
        // picture is the dawn the title stands on.
        private static Shot[] Film() => new[]
        {
            new Shot { picture = "Ending_Convoy", kicker = "NHẬT KÝ DAWNHOLD  ·  SAU ĐÊM CUỐI", words = "Cổng Dawnhold mở ra. Lần này, đoàn xe không chở đạn dược.",
                seconds = 3.9f, zoomFrom = 1.16f, zoomTo = 1.06f, from = new Vector2(-70f, -20f), to = new Vector2(40f, 10f) },
            new Shot { picture = "Ending_Rain", kicker = "CHIẾN DỊCH BÌNH MINH", words = "Huyết thanh được rải xuống từng vùng đất mà đoàn viễn chinh đã giữ vững.",
                seconds = 3.6f, drift = 12f, zoomFrom = 1.06f, zoomTo = 1.2f, from = new Vector2(0f, 30f), to = new Vector2(0f, -60f) },
            new Shot { picture = "Ending_Thaw", kicker = "BÁO CÁO HIỆN TRƯỜNG", words = "Lớp sáp nứt vỡ. Bên trong vẫn còn hơi ấm.",
                seconds = 3.9f, zoomFrom = 1.18f, zoomTo = 1.07f, from = new Vector2(50f, -30f), to = new Vector2(-20f, 10f) },
            new Shot { picture = "Ending_Awake", kicker = "VÙNG ĐÃ GIẢI CỨU", words = "Những người đã mất vào ánh sáng lần lượt mở mắt.",
                seconds = 3.9f, zoomFrom = 1.07f, zoomTo = 1.16f, from = new Vector2(-50f, 10f), to = new Vector2(50f, -20f) },
            new Shot { picture = "Ending_Colossus", kicker = "HỒ SƠ DỊ THỂ  ·  KHỐI SÁP VẠN NGƯỜI", words = "Hàng nghìn người từng hợp thành nó bước ra, từng người một.",
                seconds = 4.1f, zoomFrom = 1.2f, zoomTo = 1.06f, from = new Vector2(0f, -70f), to = new Vector2(0f, 20f) },
            new Shot { picture = "Ending_Dawn", kicker = "", words = "", seconds = 0.5f, drift = 22f, zoomFrom = 1.14f, zoomTo = 1.02f, from = new Vector2(0f, -40f), to = Vector2.zero },
        };

        // One of the five lands in the last part.
        private class Land
        {
            public RectTransform root;
            public CanvasGroup group;
            public Image glow, frame, photo, flash, icon, iconGlow;
            public TMP_Text name, line;
            public Vector2 home;
            public float tilt;
            // 1 while it is still above its place, 0 once it has dropped in; 0 to 1 as the dawn reaches it; its jump.
            public float drop, healed, punch;
        }

        private static Vector2 MouthOfVial => new Vector2(0f, VialY + VialHeight * VialMouth);

        private static Sprite glow, disc, cloud, wall, ruins;
        private static readonly Sprite[] starFields = new Sprite[2];

        private GameObject overlay;
        private CanvasGroup group;
        private Image nightSky, dawnSky, sun, sunCore, flash;
        private CanvasGroup lab, serum, finale, footer;
        private TMP_Text title, skipHint;
        private readonly List<TMP_Text> lines = new List<TMP_Text>();
        private readonly List<CanvasGroup> slots = new List<CanvasGroup>();
        private readonly List<Image> slotOrbs = new List<Image>();
        private Image vialFill, vialGlow;
        private RectTransform vial, labRoom;
        private UiSparks labSparks, serumSparks, dawnSparks;
        private Image vialRing, serumRays, serumGlow, dawnRays;
        private readonly Image[] stars = new Image[2];
        private readonly List<Image> clouds = new List<Image>();
        private readonly List<float> cloudSpeeds = new List<float>();
        private Image wallLine, ruinsLine, wordsShade;
        private readonly List<Land> lands = new List<Land>();
        private UiSparks landSparks;
        private TMP_Text landsCaption;
        private Shot[] shots = new Shot[0];
        private CanvasGroup film;
        private Image filmNight, filmShade, filmTop, footerShade;
        private RectTransform barTop, barBottom;
        private TMP_Text filmKicker, filmWords;
        private UiSparks filmSparks;
        // How far the film's two bars are in, 0 to 1.
        private float bars;
        // How far the dawn has come, 0 to 1 (SunAt).
        private float dawn;
        private RectTransform serumPicture, serumName;
        private float clock, ribbonClock, serumClock, vialPunch, vialShake;
        private AudioSource labMusic, dawnMusic;
        private float labVolume, dawnVolume;
        private AudioSource sounds, flow;
        private float flowVolume;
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
        // The film's picture on screen now ("Ending_Convoy"..), or empty outside the film.
        public string Picture
        {
            get
            {
                if (this.film == null || this.film.alpha <= 0f) return "";
                for (int i = this.shots.Length - 1; i >= 0; i--)
                {
                    if (this.shots[i].image.enabled && this.shots[i].image.color.a > 0f) return this.shots[i].picture;
                }
                return "";
            }
        }
        public int Pictures => this.shots.Length;
        // How many of the five lands the dawn has reached.
        public int LandsHealed
        {
            get
            {
                int count = 0;
                foreach (Land land in this.lands)
                {
                    if (land.healed >= 1f) count++;
                }
                return count;
            }
        }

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
            FadeMusic(this.flow, this.flowVolume, dt);
            if (!this.IsOpen) return;
            this.clock += dt;

            // The stars twinkle and go out with the dawn; the clouds drift and take its colour.
            for (int i = 0; i < this.stars.Length; i++)
            {
                this.stars[i].color = WithAlpha(Color.white, (1f - Mathf.Clamp01(this.dawn * 1.7f)) * (0.6f + 0.4f * Mathf.Sin(this.clock * 1.1f + i * Mathf.PI)));
            }
            for (int i = 0; i < this.clouds.Count; i++)
            {
                RectTransform rect = this.clouds[i].rectTransform;
                float x = rect.anchoredPosition.x + this.cloudSpeeds[i] * dt;
                if (x > 1400f) x -= 2800f;
                rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
                this.clouds[i].color = Color.Lerp(CloudNight, CloudDawn, this.dawn);
            }

            if (this.lab.alpha > 0f)
            {
                if (this.labRoom != null)
                {
                    float near = LabZoom + 0.02f * Mathf.Clamp01(this.clock / 16f);
                    this.labRoom.localScale = new Vector3(near, near, 1f);
                }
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

            if (this.film.alpha > 0f) AnimateFilm(dt);

            if (this.finale.alpha > 0f)
            {
                this.dawnRays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -4f * this.clock);
                this.dawnSparks.Rate = 14f;
                for (int i = 0; i < this.lands.Count; i++) AnimateLand(this.lands[i], i, dt);
            }
        }

        // Each picture on screen drifts, the bars stand as far in as they are asked, and motes of the serum's light
        // rise over it all.
        private void AnimateFilm(float dt)
        {
            Vector2 screen = ((RectTransform)this.film.transform).rect.size;
            foreach (Shot shot in this.shots)
            {
                if (shot.image.color.a <= 0f) continue;
                shot.clock += dt;
                float t = Mathf.Clamp01(shot.clock / (shot.drift > 0f ? shot.drift : shot.seconds + 2f * ShotFade));
                // The last one comes to rest; the others are cut while still moving.
                if (shot.drift > 0f) t = 1f - (1f - t) * (1f - t);
                float zoom = Mathf.Lerp(shot.zoomFrom, shot.zoomTo, t);
                Vector2 at = Vector2.Lerp(shot.from, shot.to, t), room = screen * ((zoom - 1f) / 2f);
                shot.rect.localScale = new Vector3(zoom, zoom, 1f);
                shot.rect.anchoredPosition = new Vector2(Mathf.Clamp(at.x, -room.x, room.x), Mathf.Clamp(at.y, -room.y, room.y));
            }
            this.barTop.sizeDelta = this.barBottom.sizeDelta = new Vector2(0f, BarHeight * this.bars);
            this.filmTop.color = WithAlpha(Color.white, this.bars);
            this.filmSparks.Rate = 10f;
        }

        // A land's picture floats a little where it hangs; night blue until the dawn reaches it, then its own
        // colours, with the material it gave springing out on its corner.
        private void AnimateLand(Land land, int i, float dt)
        {
            Color color = CureMaterials.All[i].Color;
            land.punch = Mathf.MoveTowards(land.punch, 0f, dt / 0.4f);
            float s = 1f + 0.12f * land.punch * land.punch;
            land.root.localScale = new Vector3(s, s, 1f);
            land.root.anchoredPosition = land.home + new Vector2(0f, 90f * land.drop + 4f * Mathf.Sin(this.clock * 1.2f + i * 1.3f));
            land.root.localRotation = Quaternion.Euler(0f, 0f, land.tilt + 0.5f * Mathf.Sin(this.clock * 0.9f + i));
            land.photo.color = Color.Lerp(LandNight, Color.white, land.healed);
            land.frame.color = Color.Lerp(FrameNight, SunWhite, land.healed);
            land.name.color = Color.Lerp(TextLight, Violet, land.healed);
            land.line.alpha = land.healed;
            float pop = UiSparks.OutBack(land.healed);
            land.icon.rectTransform.localScale = new Vector3(pop, pop, 1f);
            land.iconGlow.color = WithAlpha(color, 0.6f * land.healed * (0.8f + 0.2f * Mathf.Sin(this.clock * 2.6f + i)));
            land.glow.color = WithAlpha(Color.Lerp(color, SunWhite, 0.5f), 0.3f * land.healed);
        }

        // The serum's picture draws back to show it whole while light runs down the ribbons into the vial, which
        // glows and throws turning rays.
        private void AnimateSerum(float dt)
        {
            if (this.serumClock < NameAt && this.serumClock + dt >= NameAt) PlaySound("name");
            this.serumClock += dt;
            float zoom = Mathf.Lerp(1.09f, 1f, Ease(Mathf.Clamp01(this.serumClock / (SerumSeconds + 1.5f))));
            this.serumPicture.localScale = new Vector3(zoom, zoom, 1f);
            this.serumRays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 10f * this.serumClock);
            this.serumRays.color = WithAlpha(SunWhite, 0.17f + 0.05f * Mathf.Sin(this.serumClock * 2.4f));
            this.serumGlow.color = WithAlpha(SunWhite, 0.3f + 0.18f * Mathf.Sin(this.serumClock * 3.4f));
            float name = Mathf.Clamp01((this.serumClock - NameAt) / 0.55f);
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
        public void StopMusic() => this.labVolume = this.dawnVolume = this.flowVolume = 0f;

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

        private static AudioClip Clip(string name) => Resources.Load<AudioClip>("EndingAudio/" + name);

        // One of the ending's sound effects ("flash" for ending_flash).
        private void PlaySound(string name)
        {
            AudioClip clip = Clip("ending_" + name);
            if (clip != null) this.sounds.PlayOneShot(clip, SoundVolume);
        }

        private AudioSource Source(string clip, AudioKind kind)
        {
            var source = this.gameObject.AddComponent<AudioSource>();
            source.clip = clip != null ? Clip(clip) : null;
            source.loop = clip != null;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.priority = 0;
            source.outputAudioMixerGroup = AudioVolumes.Group(kind);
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
            this.sounds.Stop();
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
                PlaySound("item_" + (i + 1));
                this.labSparks.Burst(SlotPoint(i), 14, 260f, 0.8f, 20f, CureMaterials.All[i].Color);
                yield return Wait(0.35f);
            }
            yield return Wait(0.6f);

            // Each sends its light into the vial.
            Color mix = this.vialFill.color;
            for (int i = 0; i < this.slots.Count; i++)
            {
                Color color = CureMaterials.All[i].Color;
                PlaySound("drop_" + (i + 1));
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
            PlaySound("charge");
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
            PlaySound("flash");
            this.lab.alpha = 0f;
            this.vialShake = 0f;
            this.labSparks.Clear();
            if (this.serum != null)
            {
                this.serum.alpha = 1f;
                this.flowVolume = FlowVolume;
                if (this.flow.clip != null) this.flow.Play();
                this.serumSparks.Burst(OnPicture(SerumVial), 60, 700f, 1.6f, 40f, SunWhite);
                yield return Animate(0.9f, t => this.flash.color = WithAlpha(SunWhite, 0.95f * (1f - t)));
                yield return Wait(SerumSeconds);
                PlaySound("sweep");
                this.flowVolume = 0f;
                yield return Animate(0.5f, t => this.flash.color = WithAlpha(SunWhite, t * 0.95f));
                this.serum.alpha = 0f;
            }
            // Behind the film the day has come: what shows where a picture is missing.
            this.sun.gameObject.SetActive(true);
            SunAt(1f);
            this.film.alpha = 1f;
            if (this.shots.Length > 0) this.shots[0].image.color = Color.white;
            StartCoroutine(Animate(0.9f, t => this.flash.color = WithAlpha(SunWhite, 0.95f * (1f - t))));

            // The serum leaves Dawnhold and is spread over the land.
            int last = this.shots.Length - 1, before = Mathf.Min(2, last);
            for (int i = 0; i < before; i++) yield return Show(i);

            // The five lands it reaches hang in front of the picture, still in the night.
            this.finale.alpha = 1f;
            PlaySound("sweep");
            StartCoroutine(Animate(0.6f, t =>
            {
                this.filmNight.color = WithAlpha(NightDeep, FilmDim * t);
                this.filmWords.alpha = this.filmKicker.alpha = Mathf.Min(this.filmWords.alpha, 1f - t);
                this.landsCaption.alpha = t;
            }));
            foreach (Land land in this.lands)
            {
                StartCoroutine(Drop(land));
                yield return Wait(0.16f);
            }
            yield return Wait(0.6f);

            // The dawn reaches them one by one.
            for (int i = 0; i < this.lands.Count; i++)
            {
                PlaySound("item_" + (i + 1));
                StartCoroutine(Heal(i));
                yield return Wait(0.55f);
            }
            yield return Wait(1.3f);
            // They lift away, and the film goes on.
            yield return Animate(0.55f, t =>
            {
                this.filmNight.color = WithAlpha(NightDeep, FilmDim * (1f - t));
                this.landsCaption.alpha = 1f - t;
                foreach (Land land in this.lands)
                {
                    land.group.alpha = 1f - t;
                    land.drop = 0.7f * t * t;
                }
            });

            // The wax lets go of the people in it.
            for (int i = before; i < last; i++) yield return Show(i);

            // The dawn itself: the bars draw back and the title stands on it.
            StartCoroutine(Animate(1.4f, t => this.bars = 1f - Ease(t)));
            StartCoroutine(Animate(1.4f, t => this.footerShade.color = WithAlpha(Color.white, t)));
            if (last >= 0) yield return Show(last);
            PlaySound("name");
            this.filmSparks.Burst(new Vector2(0f, 930f), 60, 760f, 1.5f, 20f, SunWhite);
            yield return Animate(1.1f, t =>
            {
                this.title.alpha = t;
                this.wordsShade.color = WithAlpha(Violet, 0.5f * t);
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

        // The film's next picture comes in over the one before, its words after it, and stays its time.
        private IEnumerator Show(int i)
        {
            Shot shot = this.shots[i];
            shot.clock = 0f;
            float had = shot.image.color.a, words = this.filmWords.alpha;
            yield return Animate(ShotFade, t =>
            {
                shot.image.color = WithAlpha(Color.white, Mathf.Max(had, t));
                this.filmWords.alpha = this.filmKicker.alpha = words * Mathf.Clamp01(1f - t * 2.5f);
            });
            if (i > 0) this.shots[i - 1].image.color = WithAlpha(Color.white, 0f);
            SetText(this.filmKicker, shot.kicker);
            SetText(this.filmWords, shot.words);
            StartCoroutine(Animate(0.5f, t => this.filmWords.alpha = this.filmKicker.alpha = t));
            yield return Wait(shot.seconds);
        }

        // A land's picture falls into its place, still dark.
        private IEnumerator Drop(Land land)
        {
            yield return Animate(0.5f, t =>
            {
                land.group.alpha = Mathf.Clamp01(t * 2.5f);
                land.drop = 1f - UiSparks.OutBack(t);
            });
        }

        // The dawn reaches a land: a flash, a burst of its material's colour, and it is day there.
        private IEnumerator Heal(int i)
        {
            Land land = this.lands[i];
            land.punch = 1f;
            this.landSparks.Burst(land.home, 26, 340f, 1f, 22f, Color.Lerp(CureMaterials.All[i].Color, Color.white, 0.3f));
            yield return Animate(0.7f, t =>
            {
                land.healed = t;
                land.flash.color = WithAlpha(SunWhite, 0.9f * (1f - t) * (1f - t));
            });
        }

        private void ShowFinal()
        {
            this.sounds.Stop();
            this.flowVolume = 0f;
            this.group.alpha = 1f;
            this.lab.alpha = 0f;
            if (this.serum != null) this.serum.alpha = 0f;
            this.flash.color = WithAlpha(SunWhite, 0f);
            this.sun.gameObject.SetActive(true);
            SunAt(1f);
            this.finale.alpha = 1f;
            this.title.alpha = 1f;
            this.title.rectTransform.localScale = Vector3.one;
            this.wordsShade.color = WithAlpha(Violet, 0.5f);
            this.landsCaption.alpha = 0f;
            // The lands have had their dawn and are gone; the film stands on its last picture, at rest.
            foreach (Land land in this.lands)
            {
                land.group.alpha = 0f;
                land.healed = 1f;
                land.drop = land.punch = 0f;
                land.flash.color = WithAlpha(SunWhite, 0f);
            }
            this.film.alpha = 1f;
            for (int i = 0; i < this.shots.Length; i++)
            {
                bool last = i == this.shots.Length - 1;
                this.shots[i].image.color = WithAlpha(Color.white, last ? 1f : 0f);
                if (last) this.shots[i].clock = this.shots[i].drift;
            }
            this.filmNight.color = WithAlpha(NightDeep, 0f);
            this.filmWords.alpha = this.filmKicker.alpha = 0f;
            this.footerShade.color = Color.white;
            this.bars = 0f;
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
            this.wordsShade.color = WithAlpha(Violet, 0f);
            this.landsCaption.alpha = 0f;
            foreach (Land land in this.lands)
            {
                land.group.alpha = 0f;
                land.healed = land.punch = 0f;
                land.drop = 1f;
                land.flash.color = WithAlpha(SunWhite, 0f);
            }
            this.landSparks.Clear();
            this.film.alpha = 0f;
            foreach (Shot shot in this.shots)
            {
                shot.image.color = WithAlpha(Color.white, 0f);
                shot.clock = 0f;
            }
            this.filmNight.color = WithAlpha(NightDeep, 0f);
            this.filmWords.alpha = this.filmKicker.alpha = 0f;
            SetText(this.filmWords, "");
            SetText(this.filmKicker, "");
            this.footerShade.color = WithAlpha(Color.white, 0f);
            this.filmSparks.Clear();
            this.filmSparks.Rate = 0f;
            this.bars = 1f;
            foreach (TMP_Text line in this.lines) line.alpha = 0f;
            for (int i = 0; i < this.slots.Count; i++)
            {
                this.slots[i].alpha = 0f;
                this.slotOrbs[i].color = Color.white;
            }
            this.vialFill.fillAmount = 0f;
            this.clock = this.vialPunch = this.vialShake = this.serumClock = this.ribbonClock = 0f;
            this.labSparks.Clear();
            this.dawnSparks.Clear();
            this.dawnSparks.Rate = 0f;
            if (this.serum != null) this.serumSparks.Clear();
            this.labMusic.Stop();
            this.dawnMusic.Stop();
            this.flow.Stop();
            this.sounds.Stop();
            this.labMusic.volume = this.dawnMusic.volume = this.flow.volume = this.flowVolume = 0f;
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
            this.dawn = t;
            this.wallLine.color = Color.Lerp(WallNight, WallDawn, t);
            this.ruinsLine.color = Color.Lerp(RuinsNight, RuinsDawn, t);
            this.sun.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(-640f, -350f, t));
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
            // Two fields of stars that take turns to shine, thinning towards the horizon.
            for (int i = 0; i < this.stars.Length; i++)
            {
                Image field = this.stars[i] = NewImage("Stars" + (i + 1), this.overlay.transform, Color.white);
                field.sprite = StarField(i);
                field.rectTransform.anchorMin = new Vector2(0f, 0.2f);
                field.rectTransform.anchorMax = Vector2.one;
                field.rectTransform.offsetMin = field.rectTransform.offsetMax = Vector2.zero;
            }

            this.sun = NewImage("Sun", this.overlay.transform, Amber);
            this.sun.sprite = Glow;
            Place(this.sun.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -900f), new Vector2(1100f, 1100f));
            this.dawnRays = NewImage("Rays", this.sun.transform, WithAlpha(SunWhite, 0f));
            this.dawnRays.sprite = UiSparks.Rays;
            Place(this.dawnRays.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2700f, 2700f));
            this.sunCore = NewImage("Core", this.sun.transform, SunWhite);
            this.sunCore.sprite = Disc;
            Place(this.sunCore.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 300f));

            // Clouds across the sky, each at its own height, size and pace.
            float[,] cloudSpots = { { -700f, -120f, 620f, 7f }, { 380f, -70f, 760f, 11f }, { 980f, -250f, 520f, 9f }, { -180f, -300f, 460f, 14f },
                { -1100f, -400f, 560f, 6f }, { 640f, -470f, 680f, 12f } };
            for (int i = 0; i < cloudSpots.GetLength(0); i++)
            {
                Image puff = NewImage("Cloud" + (i + 1), this.overlay.transform, CloudNight);
                puff.sprite = Cloud;
                Place(puff.rectTransform, new Vector2(0.5f, 1f), new Vector2(cloudSpots[i, 0], cloudSpots[i, 1]), new Vector2(cloudSpots[i, 2], cloudSpots[i, 2] * 0.3f));
                this.clouds.Add(puff);
                this.cloudSpeeds.Add(cloudSpots[i, 3]);
            }
            // The sun rises behind these.
            this.ruinsLine = Skyline("Ruins", RuinsShape, RuinsNight);
            this.wallLine = Skyline("Wall", WallShape, WallNight);

            this.dawnSparks = UiSparks.Create("DawnSparks", this.overlay.transform);
            Place(this.dawnSparks.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            this.dawnSparks.Area = new Rect(-1000f, -20f, 2000f, 420f);
            this.dawnSparks.Life = new Vector2(3f, 6f);
            this.dawnSparks.Rise = 110f;
            this.dawnSparks.Colors = new[] { SunWhite, Amber };
            this.labMusic = Source("ending_lab", AudioKind.Music);
            this.dawnMusic = Source("ending_dawn", AudioKind.Music);
            this.flow = Source("ending_flow", AudioKind.Effects);
            this.sounds = Source(null, AudioKind.Effects);
            this.sounds.volume = 1f;

            BuildLab();
            BuildSerum();
            BuildFilm();
            BuildFinale();

            this.flash = NewImage("Flash", this.overlay.transform, WithAlpha(SunWhite, 0f));
            Stretch(this.flash.rectTransform);

            this.skipHint = NewText("SkipHint", this.overlay.transform, "NHẤN ĐỂ BỎ QUA", this.labelFont, 20f, WithAlpha(TextDim, 0.7f));
            this.skipHint.characterSpacing = 3f;
            this.skipHint.alignment = TextAlignmentOptions.BottomRight;
            Place(this.skipHint.rectTransform, new Vector2(1f, 0f), new Vector2(-40f, 28f), new Vector2(400f, 30f), new Vector2(1f, 0f));

            this.overlay.SetActive(false);
        }

        // A silhouette along the bottom of the screen, as wide as it.
        private Image Skyline(string name, Sprite sprite, Color color)
        {
            Image line = NewImage(name, this.overlay.transform, color);
            line.sprite = sprite;
            line.rectTransform.anchorMin = Vector2.zero;
            line.rectTransform.anchorMax = new Vector2(1f, 0f);
            line.rectTransform.pivot = new Vector2(0.5f, 0f);
            line.rectTransform.offsetMin = Vector2.zero;
            line.rectTransform.offsetMax = new Vector2(0f, SkylineHeight);
            return line;
        }

        private void BuildLab()
        {
            this.lab = Group("Lab", this.overlay.transform);
            var center = new Vector2(0.5f, 0.5f);

            // The research lab itself, dim so the items and the words stand out; it draws slowly nearer. Without
            // its picture the night sky stays.
            Sprite room = CureItemScreen.Picture("Ending_Lab");
            if (room != null)
            {
                this.labRoom = Child("Room", this.lab.transform);
                Stretch(this.labRoom);
                // Grows from the floor, so the pedestal stays under the vial.
                this.labRoom.pivot = new Vector2(0.5f, 0f);
                Image picture = NewImage("Picture", this.labRoom, LabDim);
                picture.sprite = room;
                var fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectRatio = room.rect.width / room.rect.height;
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }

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
        internal static Sprite GlassPart(Sprite liquid)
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

        // The film: its pictures one over the other, the night that falls on them for the five lands, the motes,
        // the two bars and the words.
        private void BuildFilm()
        {
            this.film = Group("Film", this.overlay.transform);
            Stretch((RectTransform)this.film.transform);
            this.shots = Film();
            foreach (Shot shot in this.shots)
            {
                Sprite sprite = CureItemScreen.Picture(shot.picture);
                // The part that drifts; the picture in it covers the screen whatever its shape.
                shot.rect = Child(shot.picture, this.film.transform);
                Stretch(shot.rect);
                shot.image = NewImage("Picture", shot.rect, WithAlpha(Color.white, 0f));
                shot.image.sprite = sprite;
                shot.image.enabled = sprite != null;
                if (sprite == null) continue;
                var fitter = shot.image.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }
            this.filmNight = NewImage("Night", this.film.transform, WithAlpha(NightDeep, 0f));
            Stretch(this.filmNight.rectTransform);
            // Darker under the words.
            this.filmShade = NewImage("Shade", this.film.transform, Color.white);
            this.filmShade.sprite = Gradient("FilmShade", new[] { WithAlpha(NightDeep, 0f), WithAlpha(NightDeep, 0.8f) });
            this.filmShade.rectTransform.anchorMin = Vector2.zero;
            this.filmShade.rectTransform.anchorMax = new Vector2(1f, 0.34f);
            this.filmShade.rectTransform.offsetMin = this.filmShade.rectTransform.offsetMax = Vector2.zero;
            // And under the small line at the top; it goes with the bars.
            this.filmTop = NewImage("TopShade", this.film.transform, Color.white);
            this.filmTop.sprite = Gradient("FilmTop", new[] { WithAlpha(NightDeep, 0.75f), WithAlpha(NightDeep, 0f) });
            this.filmTop.rectTransform.anchorMin = new Vector2(0f, 0.74f);
            this.filmTop.rectTransform.anchorMax = Vector2.one;
            this.filmTop.rectTransform.offsetMin = this.filmTop.rectTransform.offsetMax = Vector2.zero;
            this.filmSparks = UiSparks.Create("Motes", this.film.transform);
            Place(this.filmSparks.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            this.filmSparks.Area = new Rect(-1000f, -20f, 2000f, 700f);
            this.filmSparks.Life = new Vector2(3f, 6f);
            this.filmSparks.Rise = 90f;
            this.filmSparks.Colors = new[] { SunWhite, Amber };

            this.barTop = Bar("BarTop", 1f);
            this.barBottom = Bar("BarBottom", 0f);
            this.filmKicker = NewText("Kicker", this.film.transform, "", this.labelFont, 28f, Amber);
            this.filmKicker.characterSpacing = 5f;
            this.filmKicker.alignment = TextAlignmentOptions.Left;
            this.filmKicker.outlineColor = (Color32)NightDeep;
            this.filmKicker.outlineWidth = 0.2f;
            Place(this.filmKicker.rectTransform, new Vector2(0f, 1f), new Vector2(64f, -BarHeight - 30f), new Vector2(1400f, 36f), new Vector2(0f, 1f));
            this.filmWords = NewText("Words", this.film.transform, "", this.bodyFont, 42f, Color.white);
            this.filmWords.alignment = TextAlignmentOptions.Center;
            this.filmWords.outlineColor = (Color32)NightDeep;
            this.filmWords.outlineWidth = 0.2f;
            Place(this.filmWords.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, BarHeight + 36f), new Vector2(1760f, 56f), new Vector2(0.5f, 0f));
        }

        // One of the film's two black bars, along the top (1) or the bottom (0) of the screen.
        private RectTransform Bar(string name, float edge)
        {
            Image bar = NewImage(name, this.film.transform, NightDeep);
            bar.rectTransform.anchorMin = new Vector2(0f, edge);
            bar.rectTransform.anchorMax = new Vector2(1f, edge);
            bar.rectTransform.pivot = new Vector2(0.5f, edge);
            bar.rectTransform.anchoredPosition = Vector2.zero;
            bar.rectTransform.sizeDelta = new Vector2(0f, BarHeight);
            return bar.rectTransform;
        }

        private void BuildFinale()
        {
            this.finale = Group("Finale", this.overlay.transform);
            var top = new Vector2(0.5f, 1f);

            // Darker along the bottom of the last picture, under the buttons.
            this.footerShade = NewImage("FooterShade", this.finale.transform, WithAlpha(Color.white, 0f));
            this.footerShade.sprite = Gradient("FooterShade", new[] { WithAlpha(Violet, 0f), WithAlpha(NightDeep, 0.85f) });
            this.footerShade.rectTransform.anchorMin = Vector2.zero;
            this.footerShade.rectTransform.anchorMax = new Vector2(1f, 0.26f);
            this.footerShade.rectTransform.offsetMin = this.footerShade.rectTransform.offsetMax = Vector2.zero;

            // A soft dark band behind the words, so they read over the bright sky.
            this.wordsShade = NewImage("Shade", this.finale.transform, WithAlpha(Violet, 0f));
            this.wordsShade.sprite = Glow;
            Place(this.wordsShade.rectTransform, top, new Vector2(0f, -250f), new Vector2(1900f, 560f));

            // While the pictures of the lands come in, before the title.
            this.landsCaption = NewText("LandsCaption", this.finale.transform, "HUYẾT THANH LAN RA TỪ DAWNHOLD, TỚI TỪNG VÙNG ĐẤT", this.labelFont, 40f, TextLight);
            this.landsCaption.characterSpacing = 5f;
            this.landsCaption.alignment = TextAlignmentOptions.Center;
            Place(this.landsCaption.rectTransform, top, new Vector2(0f, -205f), new Vector2(1800f, 52f));

            this.title = NewText("Title", this.finale.transform, "BÌNH MINH TRỞ LẠI", this.titleFont, 124f, SunWhite);
            this.title.alignment = TextAlignmentOptions.Center;
            this.title.outlineColor = (Color32)Violet;
            this.title.outlineWidth = 0.12f;
            Place(this.title.rectTransform, top, new Vector2(0f, -140f), new Vector2(1700f, 150f));

            float[] lineY = { -246f, -300f };
            for (int i = 0; i < Epilogue.Length; i++)
            {
                TMP_Text line = NewText("Line" + (i + 1), this.finale.transform, Epilogue[i], this.bodyFont, 30f, TextLight);
                line.alignment = TextAlignmentOptions.Center;
                line.textWrappingMode = TextWrappingModes.Normal;
                line.outlineColor = (Color32)Violet;
                line.outlineWidth = 0.15f;
                Place(line.rectTransform, top, new Vector2(0f, lineY[Mathf.Min(i, lineY.Length - 1)]), new Vector2(1500f, 42f));
                this.lines.Add(line);
            }

            BuildLands();

            this.footer = Group("Footer", this.finale.transform);
            Stretch((RectTransform)this.footer.transform);
            // On Dawnhold's wall, over the buttons.
            TMP_Text stats = this.stats = NewText("Stats", this.footer.transform, "", this.labelFont, 24f, TextLight);
            stats.characterSpacing = 3f;
            stats.alignment = TextAlignmentOptions.Center;
            Place(stats.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 142f), new Vector2(1600f, 32f));

            // The buttons side by side, centred, 340 apart.
            for (int i = 0; i < this.choices.Length; i++)
            {
                Choice choice = this.choices[i];
                float x = (i - (this.choices.Length - 1) / 2f) * 340f;
                MakeButton(this.buttonTemplate != null ? this.buttonTemplate.transform : null, choice.Name, choice.Label,
                    new Vector2(x, 44f), () => choice.Action?.Invoke());
            }
        }

        // The five lands in a row, each a framed picture of the map held, its name, how many days it took and the
        // material it gave, which sits on the picture's corner.
        private void BuildLands()
        {
            var top = new Vector2(0.5f, 1f);
            var center = new Vector2(0.5f, 0.5f);
            var bottom = new Vector2(0.5f, 0f);
            CampaignLevels campaign = CampaignLevels.Load();
            const float border = 8f;
            float photoHeight = (LandWidth - 2f * border) * 9f / 16f;
            for (int i = 0; i < CureMaterials.All.Count; i++)
            {
                CureMaterials.Material material = CureMaterials.All[i];
                LevelDefinition level = campaign != null ? campaign.For(material.Scene) : null;
                var land = new Land
                {
                    home = new Vector2((i - (CureMaterials.All.Count - 1) / 2f) * LandSpacing, LandsY + LandLifts[i % LandLifts.Length]),
                    tilt = LandTilts[i % LandTilts.Length],
                    drop = 1f,
                };
                land.group = Group("Land" + material.Scene, this.finale.transform);
                land.root = (RectTransform)land.group.transform;
                Place(land.root, top, land.home, new Vector2(LandWidth, LandHeight));

                land.glow = NewImage("Glow", land.root, Color.clear);
                land.glow.sprite = Glow;
                Place(land.glow.rectTransform, center, Vector2.zero, new Vector2(LandWidth * 1.9f, LandHeight * 1.9f));
                land.frame = NewImage("Frame", land.root, FrameNight);
                Stretch(land.frame.rectTransform);
                Sprite picture = CureItemScreen.Picture("Land_" + material.Scene);
                land.photo = NewImage("Photo", land.root, LandNight);
                land.photo.sprite = picture;
                if (picture == null) land.photo.color = NightBlue;
                land.photo.rectTransform.anchorMin = new Vector2(0f, 1f);
                land.photo.rectTransform.anchorMax = Vector2.one;
                land.photo.rectTransform.pivot = top;
                land.photo.rectTransform.offsetMin = new Vector2(border, -border - photoHeight);
                land.photo.rectTransform.offsetMax = new Vector2(-border, -border);
                land.flash = NewImage("Flash", land.root, WithAlpha(SunWhite, 0f));
                Stretch(land.flash.rectTransform);

                land.name = NewText("Name", land.root, material.MapName.ToUpperInvariant(), this.labelFont, 27f, TextLight);
                land.name.alignment = TextAlignmentOptions.Center;
                land.name.characterSpacing = 2f;
                land.name.enableAutoSizing = true;
                land.name.fontSizeMin = 16f;
                land.name.fontSizeMax = 27f;
                Place(land.name.rectTransform, bottom, new Vector2(0f, 48f), new Vector2(LandWidth - 2f * border, 32f));
                land.line = NewText("Line", land.root, (level != null ? level.Days.Length + " NGÀY  ·  " : "") + material.Name.ToUpperInvariant(),
                    this.labelFont, 19f, WithAlpha(Violet, 0.8f));
                land.line.alignment = TextAlignmentOptions.Center;
                land.line.characterSpacing = 2f;
                land.line.enableAutoSizing = true;
                land.line.fontSizeMin = 12f;
                land.line.fontSizeMax = 19f;
                Place(land.line.rectTransform, bottom, new Vector2(0f, 21f), new Vector2(LandWidth - 2f * border, 24f));

                land.iconGlow = NewImage("ItemGlow", land.root, Color.clear);
                land.iconGlow.sprite = Glow;
                Place(land.iconGlow.rectTransform, Vector2.one, new Vector2(-26f, -8f), new Vector2(190f, 190f));
                land.icon = NewImage("Item", land.root, Color.white);
                land.icon.sprite = CureItemScreen.Picture(material.Code + "_item");
                land.icon.preserveAspect = true;
                land.icon.enabled = land.icon.sprite != null;
                Place(land.icon.rectTransform, Vector2.one, new Vector2(-26f, -8f), new Vector2(110f, 122f));
                this.lands.Add(land);
            }

            this.landSparks = UiSparks.Create("LandSparks", this.finale.transform);
            Place(this.landSparks.rectTransform, top, Vector2.zero, Vector2.zero);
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

        // A cloud: a few soft puffs side by side, flat underneath.
        private static Sprite Cloud => cloud != null ? cloud : cloud = MakeSprite(128, (x, y) =>
        {
            float a = Puff(x, y, -0.5f, -0.1f, 0.5f) + Puff(x, y, -0.1f, 0.15f, 0.7f) + Puff(x, y, 0.35f, 0f, 0.55f) + Puff(x, y, 0.68f, -0.15f, 0.32f);
            return Mathf.Clamp01(a) * Mathf.SmoothStep(0f, 1f, (y + 0.75f) / 0.45f);
        });

        private static float Puff(float x, float y, float cx, float cy, float radius)
        {
            float a = Mathf.Clamp01(1f - new Vector2(x - cx, (y - cy) * 1.25f).magnitude / radius);
            return a * a * 1.4f;
        }

        // Dawnhold's wall, drawn 1920 wide: battlements, four towers whose heads stand out over their bodies, an
        // arrow slit in each, and a pennant on the two nearest the middle.
        private static Sprite WallShape => wall != null ? wall : wall = Silhouette("Wall", (x, y) =>
        {
            foreach (int pole in WallFlags)
            {
                int d = x - pole;
                if (d >= -2 && d < 2 && y < 316) return true;
                if (d >= 2 && d < 46 && Mathf.Abs(y - 304f) <= 12f * (1f - (d - 2) / 44f)) return true;
            }
            int top = 170 + (x % 44 < 26 ? 14 : 0);
            foreach (int tower in WallTowers)
            {
                int d = x - tower;
                if (d < -66 || d >= 66) continue;
                if (y >= 236) return y < 262 + ((d + 66) % 33 < 20 ? 14 : 0);
                if (Mathf.Abs(d) >= 54) return y < top;
                return !(y >= 196 && y < 224 && d >= -3 && d < 3);
            }
            return y < top;
        });

        private static readonly int[] WallTowers = { 150, 560, 1360, 1770 };
        private static readonly int[] WallFlags = { 560, 1360 };

        // The old town behind the wall: houses side by side, flat, gabled, with a chimney or broken down in steps,
        // lower where the sun comes up, and windows the sky shows through.
        private static Sprite RuinsShape => ruins != null ? ruins : ruins = Silhouette("Ruins", Town());

        private static System.Func<int, int, bool> Town()
        {
            const int width = 1920;
            var solid = new bool[width * SkylineHeight];
            // Its own numbers, so the town is the same every time.
            int state = 5;
            System.Func<int> next = () =>
            {
                state = (int)((state * 1103515245L + 12345L) & 0x7fffffff);
                return state >> 8;
            };
            int x = 0;
            while (x < width)
            {
                int w = 64 + next() % 84, kind = next() % 7, h = 228 + next() % 62, steps = 2 + next() % 2, flip = next() % 2, lit = next();
                if (Mathf.Abs(x + w / 2f - 960f) < 230f) h -= 34;
                var tops = new float[w];
                for (int i = 0; i < w; i++)
                {
                    int j = flip == 1 ? w - 1 - i : i;
                    float top;
                    switch (kind)
                    {
                        // An empty lot; a gable; a wall broken down in steps; a chimney; a ragged top; a flat roof.
                        case 0: top = 0f; break;
                        case 2:
                        case 5: top = h - 26f + 0.7f * (w / 2f - Mathf.Abs(i - w / 2f)); break;
                        case 3: top = h - 24 * (j * steps / w) - (j / 9 % 2 == 1 && j * steps / w == steps - 1 ? 6 : 0); break;
                        case 4: top = h + (j > w * 0.62f && j < w * 0.62f + 13f ? 28 : 0); break;
                        case 6: top = j / 7 % 2 == 0 ? h - 18 : h - 30; break;
                        default: top = h; break;
                    }
                    tops[i] = top;
                    if (x + i >= width) continue;
                    for (int y = 0; y < (int)top && y < SkylineHeight; y++) solid[y * width + x + i] = true;
                }
                if (kind != 0 && h > 214)
                {
                    int count = 0;
                    for (int i = 14; i + 10 < w - 10; i += 26)
                    for (int y = kind == 2 || kind == 5 ? h - 34 : h - 20; y - 15 > 190; y -= 30)
                    {
                        count++;
                        if ((lit >> count % 12 & 1) == 0 || x + i + 10 >= width) continue;
                        bool fits = true;
                        for (int c = i; c < i + 10; c++) fits &= tops[c] > y + 6;
                        if (!fits) continue;
                        for (int wy = y - 15; wy < y; wy++)
                        for (int wx = x + i; wx < x + i + 10; wx++)
                        {
                            solid[wy * width + wx] = false;
                        }
                    }
                }
                x += w + (next() % 3 == 0 ? 12 : 0);
            }
            return (px, py) => solid[py * width + px];
        }

        // A white sprite 1920 wide and SkylineHeight tall, solid where `inside` says so (x from the left, y from the bottom).
        private static Sprite Silhouette(string name, System.Func<int, int, bool> inside)
        {
            const int width = 1920;
            var texture = new Texture2D(width, SkylineHeight, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, name = name };
            var pixels = new Color32[width * SkylineHeight];
            for (int y = 0; y < SkylineHeight; y++)
            for (int x = 0; x < width; x++)
            {
                pixels[y * width + x] = new Color32(255, 255, 255, inside(x, y) ? (byte)255 : (byte)0);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, SkylineHeight), new Vector2(0.5f, 0.5f), 100f);
        }

        // Stars scattered over a clear sprite, fewer towards its bottom; the bright ones have a small cross of light.
        private static Sprite StarField(int which)
        {
            if (starFields[which] != null) return starFields[which];
            const int width = 768, height = 346;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 0);
            var random = new System.Random(31 + which * 17);
            for (int i = 0; i < 260; i++)
            {
                int x = random.Next(2, width - 2), y = random.Next(2, height - 2);
                if (random.NextDouble() > (double)y / height + 0.2) continue;
                int alpha = random.Next(70, 256);
                pixels[y * width + x].a = (byte)alpha;
                if (alpha < 200) continue;
                byte side = (byte)(alpha / 3);
                pixels[y * width + x - 1].a = pixels[y * width + x + 1].a = pixels[(y - 1) * width + x].a = pixels[(y + 1) * width + x].a = side;
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return starFields[which] = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
        }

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
