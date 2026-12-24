using System;
using System.Collections;
using GuardianOfDawn.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The way into the campaign map (a new campaign): the war room's iris shutter swirls shut over the title, the
    // compass seal drops in and its bezel locks, the radar sweeps and the route ticks light up while the map gets
    // ready behind it, then the needle points the expedition north-east, the seal sinks and the iris opens on the
    // map. Map loads keep Dawnhold's gates (GateTransition); this one is for the campaign's own screen.
    // Art: Assets/Art/Transition/Resources/IrisTransition (seal pieces from
    // Tools/LoadingVideo/make_campaign_transition.py; the blades are IrisBlades.shader, a port of the same script).
    // Sounds: the gates' (Assets/_Game/Audio/Transition/Resources/GateTransition), timed to this motion.
    //
    // Lives on its own overlay canvas above every scene's UI and takes every click while it covers the screen.
    // Runs on unscaled time.
    public class IrisTransition : MonoBehaviour
    {
        private const string ResourceFolder = "IrisTransition/";
        private const string SoundFolder = "GateTransition/";
        private const float ArtWidth = 1920f;
        private const float ArtHeight = 1080f;
        private const float Overscan = 1.04f;

        // Aperture (reference px from the centre) and twist of the blades, open and shut. Open clears the corners
        // of the overscanned screen; shut leaves a hole the seal covers, so the blades show a pinwheel of edges.
        private const float RadiusOpen = 1192f;
        private const float RadiusShut = 96f;
        private const float PhiShut = Mathf.PI / 2f;
        private const float PhiOpen = PhiShut - 0.8f;

        private const float CloseSeconds = 0.65f;
        // The seal punches in this long before the blades meet.
        private const float SealLead = 0.12f;
        private const float SealInSeconds = 0.34f;
        private const float LockSeconds = 0.4f;
        // The sweep runs at least this long, so the route ticks get to light up even when nothing is loading.
        private const float MinHoldSeconds = 1.6f;
        private const float SweepPeriod = 1.3f;
        private const float PointSeconds = 0.3f;
        private const float SinkSeconds = 0.25f;
        private const float OpenSeconds = 0.75f;
        // The bezel turns two of its 20 teeth while locking; the needle settles this far east of north.
        private const float BezelTurnDegrees = 36f;
        private const float RouteHeading = 62f;
        private const int TickCount = 24;
        private const float SoundVolume = 0.9f;
        private const float HumVolume = 0.55f;

        private static readonly Color Outline = new Color32(0x2c, 0x22, 0x40, 0xff);
        private static readonly Color TickOff = new Color32(72, 82, 106, 0xff);
        private static readonly Color TickOn = new Color32(255, 190, 96, 0xff);
        private static readonly Color TickNext = new Color32(255, 226, 160, 0xff);

        private static IrisTransition instance;

        private RectTransform root;
        private RectTransform shaker;
        private Material blades;
        private Image blocker;
        private Image glow;
        private Image flash;
        private Image sealShadow;
        private RectTransform seal;
        private RectTransform bezel;
        private RectTransform needle;
        private Image sweep;
        private Image[] ticks;
        private AudioSource sfx;
        private AudioSource hum;
        private AudioClip closeClip;
        private AudioClip lockClip;
        private AudioClip loopClip;
        private AudioClip openClip;
        private float shakeStart = -1f;
        private float shakeAmount;
        private float needleAngle;

        private static readonly int RadiusId = Shader.PropertyToID("_Radius");
        private static readonly int PhiId = Shader.PropertyToID("_Phi");

        // True from the moment the blades start to close until they are fully open again.
        public static bool Busy { get; private set; }

        // The iris closes, `onClosed` runs once the screen is covered (swap what is behind it there), the compass
        // sweeps until `ready` says so (at least MinHoldSeconds), `onOpening` runs as the seal sinks (start what
        // should move as it opens) and `onOpened` once it is fully open. False (nothing runs) when it is already
        // busy or its art is missing; the caller then goes on without it.
        public static bool Cover(Action onClosed, Func<bool> ready = null, Action onOpening = null, Action onOpened = null)
        {
            if (Busy) return false;
            IrisTransition iris = Get();
            if (iris == null) return false;
            iris.StartCoroutine(iris.Run(onClosed, ready, onOpening, onOpened));
            return true;
        }

        private static IrisTransition Get()
        {
            if (instance != null) return instance;
            Shader shader = Resources.Load<Shader>(ResourceFolder + "IrisBlades");
            Sprite dial = Resources.Load<Sprite>(ResourceFolder + "seal_dial");
            if (shader == null || !shader.isSupported || dial == null) return null;
            var go = new GameObject("IrisTransition");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IrisTransition>();
            instance.Build(shader, dial);
            return instance;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
                Busy = false;
            }
            if (this.blades != null) Destroy(this.blades);
        }

        // ---------- the sequence ----------

        private IEnumerator Run(Action onClosed, Func<bool> ready, Action onOpening, Action onOpened)
        {
            Busy = true;
            this.root.gameObject.SetActive(true);
            this.blocker.raycastTarget = true;
            this.SetAperture(1f);
            this.SetSeal(0f);
            this.SetGlow(0f);
            this.SetTicks(0f, 0f);
            this.SetSweep(0f);
            this.SetNeedle(0f);
            this.bezel.localEulerAngles = Vector3.zero;

            // Swirl shut; the seal punches in as the blades meet.
            this.Play(this.closeClip);
            bool sealStarted = false;
            yield return this.Animate(CloseSeconds, t =>
            {
                this.SetAperture(1f - t * t * t);
                if (!sealStarted && t * CloseSeconds >= CloseSeconds - SealLead)
                {
                    sealStarted = true;
                    this.StartCoroutine(this.SealIn());
                }
            });
            this.SetAperture(0f);
            this.Shake(15f);
            this.StartCoroutine(this.Flash());
            SafeRun(onClosed);

            // The bezel turns and locks.
            yield return Wait(SealInSeconds - SealLead - 0.07f);
            this.Play(this.lockClip);
            yield return Wait(0.07f);
            yield return this.Animate(LockSeconds, t => this.bezel.localEulerAngles = new Vector3(0f, 0f, -BackOut(t) * BezelTurnDegrees));
            this.Shake(5f);

            // The loading loop: glow pulse, the sweep and needle turn, the route ticks light up.
            this.hum.clip = this.loopClip;
            this.hum.volume = 0f;
            if (this.loopClip != null) this.hum.Play();
            float holdStart = Time.unscaledTime;
            while (true)
            {
                float elapsed = Time.unscaledTime - holdStart;
                bool done = elapsed >= MinHoldSeconds && (ready == null || SafeReady(ready));
                float fadeIn = Mathf.Clamp01(elapsed / 0.25f);
                float pulse = 0.6f + 0.4f * Mathf.Sin(elapsed * 2f * Mathf.PI / SweepPeriod);
                this.SetGlow(0.7f * fadeIn * pulse);
                this.SetSweep(fadeIn);
                this.SetNeedle(elapsed * 360f / SweepPeriod);
                // The last tick waits for the work to finish.
                this.SetTicks(Mathf.Min(TickCount - 1, elapsed / MinHoldSeconds * TickCount), elapsed);
                this.hum.volume = HumVolume * fadeIn;
                if (done) break;
                yield return null;
            }

            // The needle swings to the route and every tick lights; the hum dies, the seal sinks.
            this.Play(this.openClip);
            float spun = this.needleAngle;
            float target = Mathf.Ceil(spun / 360f) * 360f + RouteHeading;
            float glowFrom = this.glow.color.a;
            float humFrom = this.hum.volume;
            this.SetTicks(TickCount, 0f);
            yield return this.Animate(PointSeconds, t =>
            {
                this.SetNeedle(spun + (target - spun) * BackOut(t, 1.2f));
                this.SetSweep(1f - t);
                this.SetGlow(glowFrom * (1f - t));
                this.hum.volume = humFrom * (1f - t);
            });
            this.hum.Stop();
            SafeRun(onOpening);
            yield return this.Animate(SinkSeconds, t => this.SetSeal(1f - t * t * t));
            this.SetSeal(0f);

            // Swirl open on what is behind.
            this.blocker.raycastTarget = false;
            yield return this.Animate(OpenSeconds, t => this.SetAperture(t * t * (3f - 2f * t)));
            this.root.gameObject.SetActive(false);
            Busy = false;
            SafeRun(onOpened);
        }

        private IEnumerator SealIn()
        {
            yield return this.Animate(SealInSeconds, t => this.SetSeal(BackOut(t, 2.4f)));
            this.SetSeal(1f);
        }

        private IEnumerator Flash()
        {
            yield return this.Animate(0.16f, t =>
            {
                Color c = this.flash.color;
                c.a = 0.9f * (1f - t);
                this.flash.color = c;
            });
            Color done = this.flash.color;
            done.a = 0f;
            this.flash.color = done;
        }

        private void Update()
        {
            if (this.shaker == null) return;
            float dt = Time.unscaledTime - this.shakeStart;
            if (this.shakeStart < 0f || dt > 0.5f)
            {
                this.shaker.anchoredPosition = Vector2.zero;
                return;
            }
            float y = this.shakeAmount * Mathf.Exp(-dt * 14f) * Mathf.Sin(dt * 70f);
            float x = this.shakeAmount * 0.4f * Mathf.Exp(-(dt + 0.03f) * 14f) * Mathf.Sin((dt + 0.03f) * 70f);
            this.shaker.anchoredPosition = new Vector2(x, y);
        }

        private void Shake(float amount)
        {
            this.shakeStart = Time.unscaledTime;
            this.shakeAmount = amount;
        }

        // ---------- poses ----------

        // 1 = open, 0 = shut.
        private void SetAperture(float open)
        {
            this.blades.SetFloat(RadiusId, Mathf.Lerp(RadiusShut, RadiusOpen, open));
            this.blades.SetFloat(PhiId, Mathf.Lerp(PhiShut, PhiOpen, open));
        }

        // The seal's size: 0 = gone, 1 = full (overshoots while it punches in).
        private void SetSeal(float scale)
        {
            bool shown = scale > 0.01f;
            this.seal.gameObject.SetActive(shown);
            this.sealShadow.gameObject.SetActive(shown);
            this.seal.localScale = Vector3.one * scale;
            this.sealShadow.rectTransform.localScale = Vector3.one * scale;
        }

        private void SetGlow(float alpha)
        {
            Color c = this.glow.color;
            c.a = alpha;
            this.glow.color = c;
        }

        private void SetSweep(float alpha)
        {
            Color c = this.sweep.color;
            c.a = alpha;
            this.sweep.color = c;
        }

        // Clockwise degrees from north; the sweep trails the needle.
        private void SetNeedle(float degrees)
        {
            this.needleAngle = degrees;
            this.needle.localEulerAngles = new Vector3(0f, 0f, -degrees);
            this.sweep.rectTransform.localEulerAngles = new Vector3(0f, 0f, -degrees);
        }

        // The first `lit` ticks are amber; the next one blinks.
        private void SetTicks(float lit, float time)
        {
            int next = Mathf.FloorToInt(lit);
            bool blinkOn = (time * 6f) % 1f < 0.5f;
            for (int i = 0; i < this.ticks.Length; i++)
            {
                this.ticks[i].color = i < lit ? TickOn : (i == next && blinkOn && lit > 0f ? TickNext : TickOff);
            }
        }

        // ---------- helpers ----------

        private void Play(AudioClip clip)
        {
            if (clip != null) this.sfx.PlayOneShot(clip, SoundVolume);
        }

        private IEnumerator Animate(float seconds, Action<float> step)
        {
            float start = Time.unscaledTime;
            while (true)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - start) / seconds);
                step(t);
                if (t >= 1f) yield break;
                yield return null;
            }
        }

        private static IEnumerator Wait(float seconds)
        {
            if (seconds > 0f) yield return new WaitForSecondsRealtime(seconds);
        }

        private static float BackOut(float t, float k = 1.9f)
        {
            t -= 1f;
            return 1f + (k + 1f) * t * t * t + k * t * t;
        }

        // A callback that throws must not leave the iris shut.
        private static void SafeRun(Action action)
        {
            try { action?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // A check that throws (its object destroyed, ...) counts as ready, so the iris never stays shut.
        private static bool SafeReady(Func<bool> ready)
        {
            try { return ready(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                return true;
            }
        }

        // ---------- construction ----------

        private void Build(Shader shader, Sprite dialSprite)
        {
            var canvas = this.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32001;
            var scaler = this.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ArtWidth, ArtHeight);
            scaler.matchWidthOrHeight = 0.5f;
            this.gameObject.AddComponent<GraphicRaycaster>();

            this.root = NewRect("Iris", this.transform);
            Stretch(this.root);
            // Covers the screen whatever its shape: the art scales up until both sides are filled.
            var fitter = this.root.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = ArtWidth / ArtHeight;
            this.root.localScale = Vector3.one * Overscan;

            // Invisible, catches every click while the iris is moving or shut.
            this.blocker = NewImage("Blocker", this.root, null);
            Stretch(this.blocker.rectTransform);
            this.blocker.color = new Color(0f, 0f, 0f, 0f);

            this.shaker = NewRect("Shake", this.root);
            Stretch(this.shaker);

            Image bladesImage = NewImage("Blades", this.shaker, null);
            Stretch(bladesImage.rectTransform);
            this.blades = new Material(shader) { name = "IrisBlades (runtime)" };
            bladesImage.material = this.blades;

            Sprite glowSprite = Resources.Load<Sprite>(ResourceFolder + "seal_glow");
            this.glow = NewCentred("Glow", this.shaker, glowSprite, new Vector2(912f, 912f));
            this.glow.color = new Color(1f, 1f, 1f, 0f);
            this.flash = NewCentred("Flash", this.shaker, glowSprite, new Vector2(912f, 912f));
            this.flash.color = new Color(1f, 0.93f, 0.8f, 0f);

            // A soft dark disc under the seal, a little down and right of it (light from the top left).
            this.sealShadow = NewCentred("SealShadow", this.shaker, glowSprite, new Vector2(560f, 560f));
            this.sealShadow.color = new Color(Outline.r, Outline.g, Outline.b, 0.9f);
            this.sealShadow.rectTransform.anchoredPosition = new Vector2(10f, -14f);

            this.seal = NewRect("Seal", this.shaker);
            this.seal.anchorMin = this.seal.anchorMax = new Vector2(0.5f, 0.5f);
            this.seal.sizeDelta = new Vector2(488f, 488f);

            NewCentred("Dial", this.seal, dialSprite, new Vector2(336f, 336f));
            this.sweep = NewCentred("Sweep", this.seal, Resources.Load<Sprite>(ResourceFolder + "seal_sweep"), new Vector2(336f, 336f));
            this.sweep.color = new Color(1f, 1f, 1f, 0f);

            // 24 route ticks round the dial's rim (radius 144..158 on the 164 px dial), each an outlined bar.
            RectTransform tickRing = NewRect("Ticks", this.seal);
            tickRing.anchorMin = tickRing.anchorMax = new Vector2(0.5f, 0.5f);
            this.ticks = new Image[TickCount];
            for (int i = 0; i < TickCount; i++)
            {
                RectTransform arm = NewRect("Tick" + i, tickRing);
                arm.anchorMin = arm.anchorMax = new Vector2(0.5f, 0.5f);
                arm.localEulerAngles = new Vector3(0f, 0f, -360f * i / TickCount);
                Image edge = NewImage("Edge", arm, null);
                edge.color = Outline;
                edge.rectTransform.sizeDelta = new Vector2(9f, 14f);
                edge.rectTransform.anchoredPosition = new Vector2(0f, 151f);
                this.ticks[i] = NewImage("Light", edge.rectTransform, null);
                this.ticks[i].rectTransform.sizeDelta = new Vector2(4.5f, 11f);
            }

            this.needle = NewCentred("Needle", this.seal, Resources.Load<Sprite>(ResourceFolder + "seal_needle"), new Vector2(336f, 336f)).rectTransform;
            this.bezel = NewCentred("Bezel", this.seal, Resources.Load<Sprite>(ResourceFolder + "seal_bezel"), new Vector2(488f, 488f)).rectTransform;

            this.sfx = this.gameObject.AddComponent<AudioSource>();
            this.hum = this.gameObject.AddComponent<AudioSource>();
            foreach (AudioSource source in new[] { this.sfx, this.hum })
            {
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.ignoreListenerPause = true;
                source.outputAudioMixerGroup = AudioVolumes.Group(AudioKind.Effects);
            }
            this.hum.loop = true;
            this.closeClip = Resources.Load<AudioClip>(SoundFolder + "gate_close");
            this.lockClip = Resources.Load<AudioClip>(SoundFolder + "gate_lock");
            this.loopClip = Resources.Load<AudioClip>(SoundFolder + "gate_loading_loop");
            this.openClip = Resources.Load<AudioClip>(SoundFolder + "gate_open");

            this.SetSeal(0f);
            this.root.gameObject.SetActive(false);
        }

        private static Image NewCentred(string name, Transform parent, Sprite sprite, Vector2 fallbackSize)
        {
            Image image = NewImage(name, parent, sprite);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = sprite != null ? sprite.rect.size : fallbackSize;
            rect.anchoredPosition = Vector2.zero;
            return image;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite)
        {
            RectTransform rect = NewRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
