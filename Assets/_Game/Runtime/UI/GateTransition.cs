using System;
using System.Collections;
using GuardianOfDawn.Audio;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The game's one loading screen, used for every scene change and every other wait that would otherwise show
    // a blank screen (the game starting, a film getting ready): Dawnhold's two blast gates slam shut, the gear
    // ring turns and two bolts lock, the seal glows while the work finishes behind them, then they unlock and roll
    // apart. Art: Assets/Art/Transition/Resources/GateTransition (Tools/LoadingVideo/make_gate_transition.py).
    // Sounds: Assets/_Game/Audio/Transition/Resources/GateTransition (Tools/Audio/assemble_gate_sounds.py),
    // timed to the motion below.
    //
    // Lives on its own overlay canvas that survives the load, above every scene's UI, and takes every click
    // while it covers the screen. Runs on unscaled time, so a paused level can still leave.
    public class GateTransition : MonoBehaviour
    {
        private const string ResourceFolder = "GateTransition/";
        // The art is drawn for a 1920×1080 screen: each gate is half of it.
        private const float ArtWidth = 1920f;
        private const float ArtHeight = 1080f;
        // A little bigger than the screen, so the impact shake never shows an edge.
        private const float Overscan = 1.04f;

        private const float CloseSeconds = 0.55f;
        private const float SettleSeconds = 0.2f;
        private const float LockSeconds = 0.5f;
        // The seal glows at least this long, so a fast load still reads as a lock, not a flicker.
        private const float MinHoldSeconds = 0.6f;
        private const float GlowPeriod = 1.2f;
        private const float UnlockSeconds = 0.4f;
        private const float OpenDelay = 0.05f;
        private const float OpenSeconds = 0.75f;
        // The ring turns two teeth (16 teeth) while locking; bolts slide this far across the seam.
        private const float RingTurnDegrees = 45f;
        private const float BoltTravel = 140f;
        private const float SoundVolume = 0.9f;
        private const float HumVolume = 0.55f;

        private static GateTransition instance;

        private RectTransform root;
        private RectTransform shaker;
        private RectTransform leftGate;
        private RectTransform rightGate;
        private RectTransform ring;
        private Image ringLeftHalf;
        private Image ringRightHalf;
        private RectTransform[] bolts;
        private Image glow;
        private Image flash;
        private Image blocker;
        private AudioSource sfx;
        private AudioSource hum;
        private AudioClip closeClip;
        private AudioClip lockClip;
        private AudioClip loopClip;
        private AudioClip openClip;
        private float shakeStart = -1f;
        private float shakeAmount;

        // True from the moment the gates start to close (or appear shut) until they are fully open again.
        public static bool Busy { get; private set; }

        // Closes the gates, loads `scene` behind them and opens them on it. `onClosed` runs once the screen is
        // covered, just before the load starts (e.g. to stop the old scene's music). Ignored while one is running.
        public static void LoadScene(string scene, Action onClosed = null)
        {
            if (Busy || string.IsNullOrEmpty(scene)) return;
            GateTransition gates = Get();
            if (gates == null)
            {
                onClosed?.Invoke();
                SceneManager.LoadScene(scene);
                return;
            }
            gates.StartCoroutine(gates.RunLoad(scene, onClosed));
        }

        // Any other wait that would show a blank screen (a film getting ready, ...): the gates close, `onClosed`
        // runs once the screen is covered, the seal glows until `ready` says so, then `onOpening` runs as they
        // start to unlock (so what is behind can begin while they roll apart) and they open. False (and nothing
        // runs) when the gates are already busy or their art is missing; the caller then goes on without them.
        public static bool Cover(Func<bool> ready, Action onClosed = null, Action onOpening = null)
        {
            if (Busy || ready == null) return false;
            GateTransition gates = Get();
            if (gates == null) return false;
            gates.StartCoroutine(gates.RunCover(ready, onClosed, onOpening));
            return true;
        }

        // The game starting up: the gates are already shut and sealed on the first frame, glow a moment while the
        // first screen settles (and until `ready`, if given), then open on it. False when busy or the art is missing.
        public static bool OpenFromShut(Func<bool> ready = null)
        {
            if (Busy) return false;
            GateTransition gates = Get();
            if (gates == null) return false;
            gates.Begin();
            gates.SetGates(0f);
            gates.ShowFullRing(true);
            gates.SetLocked(1f);
            gates.StartCoroutine(gates.RunOpenFromShut(ready));
            return true;
        }

        private static GateTransition Get()
        {
            if (instance != null) return instance;
            Sprite left = Resources.Load<Sprite>(ResourceFolder + "gate_left");
            Sprite right = Resources.Load<Sprite>(ResourceFolder + "gate_right");
            if (left == null || right == null) return null;
            var go = new GameObject("GateTransition");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GateTransition>();
            instance.Build(left, right);
            return instance;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
                Busy = false;
            }
        }

        // ---------- the sequences ----------

        private IEnumerator RunLoad(string scene, Action onClosed)
        {
            yield return this.Close(onClosed);

            // Load only once the lock has played: starting a load can stall the main thread for a moment, and a
            // stall during the slam or the bolts would freeze the shake. The glowing seal hides it.
            AsyncOperation load = SceneManager.LoadSceneAsync(scene);
            if (load == null)
            {
                // Not in the build: open again on the scene we are still in, rather than stay shut forever.
                Debug.LogWarning("GateTransition: cannot load scene " + scene);
                this.SetLocked(0f);
                this.ShowFullRing(false);
                this.blocker.raycastTarget = false;
                yield return this.Animate(OpenSeconds, t => this.SetGates(t * t * (3f - 2f * t)));
                this.End();
                yield break;
            }
            load.allowSceneActivation = false;

            float holdStart = this.StartHold();
            while (Time.unscaledTime - holdStart < MinHoldSeconds || load.progress < 0.9f)
            {
                this.Hold(Time.unscaledTime - holdStart);
                yield return null;
            }
            load.allowSceneActivation = true;
            while (!load.isDone)
            {
                this.Hold(Time.unscaledTime - holdStart);
                yield return null;
            }
            // One frame for the new scene's Start (its music and HUD) before it is shown.
            yield return null;

            yield return this.Open();
        }

        private IEnumerator RunCover(Func<bool> ready, Action onClosed, Action onOpening)
        {
            yield return this.Close(onClosed);
            yield return this.HoldUntil(ready);
            onOpening?.Invoke();
            yield return this.Open();
        }

        private IEnumerator RunOpenFromShut(Func<bool> ready)
        {
            yield return this.HoldUntil(ready);
            yield return this.Open();
        }

        // ---------- the steps ----------

        private void Begin()
        {
            Busy = true;
            this.root.gameObject.SetActive(true);
            this.blocker.raycastTarget = true;
            this.SetGates(1f);
            this.SetLocked(0f);
            this.SetGlow(0f);
        }

        private void End()
        {
            this.SetGates(1f);
            this.root.gameObject.SetActive(false);
            Busy = false;
        }

        // Slam shut, then the ring turns and the bolts lock.
        private IEnumerator Close(Action onClosed)
        {
            this.Begin();
            this.Play(this.closeClip);
            yield return this.Animate(CloseSeconds, t => this.SetGates(1f - t * t * t));
            this.SetGates(0f);
            this.Shake(16f);
            this.StartCoroutine(this.Flash());
            onClosed?.Invoke();

            yield return Wait(SettleSeconds - 0.07f);
            this.Play(this.lockClip);
            yield return Wait(0.07f);
            this.ShowFullRing(true);
            float lockStart = Time.unscaledTime;
            yield return this.Animate(LockSeconds, t =>
            {
                this.SetLocked(BackOut(t));
                float since = Time.unscaledTime - lockStart;
                if (since >= 0.12f && this.shakeStart < lockStart + 0.1f) this.Shake(4f);
                else if (since >= 0.32f && this.shakeStart < lockStart + 0.3f) this.Shake(4f);
            });
            this.SetLocked(1f);
        }

        // The seal glows and the hum swells with it; returns when the hold began.
        private float StartHold()
        {
            this.hum.clip = this.loopClip;
            this.hum.volume = 0f;
            if (this.loopClip != null) this.hum.Play();
            return Time.unscaledTime;
        }

        private IEnumerator HoldUntil(Func<bool> ready)
        {
            float holdStart = this.StartHold();
            while (Time.unscaledTime - holdStart < MinHoldSeconds || (ready != null && !SafeReady(ready)))
            {
                this.Hold(Time.unscaledTime - holdStart);
                yield return null;
            }
        }

        // A check that throws (its object destroyed, ...) counts as ready, so the gates never stay shut.
        private static bool SafeReady(Func<bool> ready)
        {
            try { return ready(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                return true;
            }
        }

        // Unlock: the glow and hum die away, bolts pull back, the ring turns home; then the gates roll apart.
        private IEnumerator Open()
        {
            this.Play(this.openClip);
            float glowFrom = this.glow.color.a;
            float humFrom = this.hum.volume;
            yield return this.Animate(UnlockSeconds, t =>
            {
                float e = t * t * (3f - 2f * t);
                this.SetLocked(1f - e);
                this.SetGlowAlpha(glowFrom * (1f - Mathf.Clamp01(t / 0.75f)));
                this.hum.volume = humFrom * (1f - t);
            });
            this.hum.Stop();
            this.SetLocked(0f);
            this.ShowFullRing(false);

            yield return Wait(OpenDelay);
            this.blocker.raycastTarget = false;
            yield return this.Animate(OpenSeconds, t => this.SetGates(t * t * (3f - 2f * t)));
            this.End();
        }

        private void Hold(float elapsed)
        {
            float fadeIn = Mathf.Clamp01(elapsed / 0.3f);
            float pulse = 0.65f + 0.35f * Mathf.Sin(elapsed * 2f * Mathf.PI / GlowPeriod);
            this.SetGlowAlpha(0.75f * fadeIn * pulse);
            this.hum.volume = HumVolume * fadeIn;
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

        private IEnumerator Flash()
        {
            yield return this.Animate(0.15f, t =>
            {
                Color c = this.flash.color;
                c.a = 0.8f * (1f - t);
                this.flash.color = c;
            });
            Color done = this.flash.color;
            done.a = 0f;
            this.flash.color = done;
        }

        // ---------- poses ----------

        // 0 = shut, 1 = each gate a full half-screen off its own side.
        private void SetGates(float open)
        {
            float travel = this.leftGate.rect.width * 1.02f;
            this.leftGate.anchoredPosition = new Vector2(-open * travel, 0f);
            this.rightGate.anchoredPosition = new Vector2(open * travel, 0f);
        }

        // 0 = ring home and bolts in their housings, 1 = turned and bolted.
        private void SetLocked(float amount)
        {
            this.ring.localEulerAngles = new Vector3(0f, 0f, -amount * RingTurnDegrees);
            for (int i = 0; i < this.bolts.Length; i++)
            {
                RectTransform bolt = this.bolts[i];
                bolt.anchoredPosition = new Vector2(-230f + Mathf.Clamp01(amount * 1.15f - i * 0.15f) * BoltTravel, bolt.anchoredPosition.y);
            }
        }

        // While the gates move, each carries its half of the ring; once shut the whole ring takes over to turn.
        private void ShowFullRing(bool full)
        {
            this.ring.gameObject.SetActive(full);
            this.ringLeftHalf.enabled = !full;
            this.ringRightHalf.enabled = !full;
            foreach (RectTransform bolt in this.bolts) bolt.gameObject.SetActive(full);
        }

        private void SetGlow(float alpha)
        {
            this.ShowFullRing(false);
            this.SetGlowAlpha(alpha);
        }

        private void SetGlowAlpha(float alpha)
        {
            Color c = this.glow.color;
            c.a = alpha;
            this.glow.color = c;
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

        // ---------- construction ----------

        private void Build(Sprite left, Sprite right)
        {
            var canvas = this.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = this.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ArtWidth, ArtHeight);
            scaler.matchWidthOrHeight = 0.5f;
            this.gameObject.AddComponent<GraphicRaycaster>();

            this.root = NewRect("Gates", this.transform);
            Stretch(this.root);
            // Covers the screen whatever its shape: the art scales up until both sides are filled.
            var fitter = this.root.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = ArtWidth / ArtHeight;
            this.root.localScale = Vector3.one * Overscan;

            // Invisible, catches every click while the gates are moving or shut.
            this.blocker = this.NewImage("Blocker", this.root, null);
            Stretch(this.blocker.rectTransform);
            this.blocker.color = new Color(0f, 0f, 0f, 0f);

            this.shaker = NewRect("Shake", this.root);
            Stretch(this.shaker);

            this.leftGate = this.NewImage("LeftGate", this.shaker, left).rectTransform;
            this.leftGate.anchorMin = new Vector2(0f, 0f);
            this.leftGate.anchorMax = new Vector2(0.5f, 1f);
            this.leftGate.offsetMin = this.leftGate.offsetMax = Vector2.zero;
            this.rightGate = this.NewImage("RightGate", this.shaker, right).rectTransform;
            this.rightGate.anchorMin = new Vector2(0.5f, 0f);
            this.rightGate.anchorMax = new Vector2(1f, 1f);
            this.rightGate.offsetMin = this.rightGate.offsetMax = Vector2.zero;

            Sprite ringSprite = Resources.Load<Sprite>(ResourceFolder + "gate_ring");
            Sprite boltSprite = Resources.Load<Sprite>(ResourceFolder + "gate_bolt");
            Sprite glowSprite = Resources.Load<Sprite>(ResourceFolder + "gate_glow");

            // The ring's halves, one on each gate's inner edge.
            this.ringLeftHalf = this.HalfRing("RingLeft", this.leftGate, ringSprite, true);
            this.ringRightHalf = this.HalfRing("RingRight", this.rightGate, ringSprite, false);

            // Bolts sit on the left gate's housings (200 px from the top and bottom of the art) and slide right.
            this.bolts = new RectTransform[2];
            for (int i = 0; i < 2; i++)
            {
                RectTransform bolt = this.NewImage("Bolt" + i, this.shaker, boltSprite).rectTransform;
                bolt.anchorMin = bolt.anchorMax = new Vector2(0.5f, 0.5f);
                bolt.pivot = new Vector2(0f, 0.5f);
                bolt.sizeDelta = boltSprite != null ? boltSprite.rect.size : new Vector2(170f, 40f);
                bolt.anchoredPosition = new Vector2(-230f, i == 0 ? ArtHeight / 2f - 200f : 200f - ArtHeight / 2f);
                this.bolts[i] = bolt;
            }

            this.ring = this.NewImage("Ring", this.shaker, ringSprite).rectTransform;
            this.ring.anchorMin = this.ring.anchorMax = new Vector2(0.5f, 0.5f);
            this.ring.sizeDelta = ringSprite != null ? ringSprite.rect.size : new Vector2(488f, 488f);
            this.ring.anchoredPosition = Vector2.zero;

            this.glow = this.NewImage("Glow", this.shaker, glowSprite);
            RectTransform glowRect = this.glow.rectTransform;
            glowRect.anchorMin = glowRect.anchorMax = new Vector2(0.5f, 0.5f);
            glowRect.sizeDelta = glowSprite != null ? glowSprite.rect.size : new Vector2(780f, 780f);

            // A soft upright streak of light down the seam at the moment of impact.
            this.flash = this.NewImage("Flash", this.shaker, glowSprite);
            RectTransform flashRect = this.flash.rectTransform;
            flashRect.anchorMin = new Vector2(0.5f, 0f);
            flashRect.anchorMax = new Vector2(0.5f, 1f);
            flashRect.sizeDelta = new Vector2(180f, 200f);
            this.flash.color = new Color(1f, 0.93f, 0.8f, 0f);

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
            this.closeClip = Resources.Load<AudioClip>(ResourceFolder + "gate_close");
            this.lockClip = Resources.Load<AudioClip>(ResourceFolder + "gate_lock");
            this.loopClip = Resources.Load<AudioClip>(ResourceFolder + "gate_loading_loop");
            this.openClip = Resources.Load<AudioClip>(ResourceFolder + "gate_open");

            this.ShowFullRing(false);
            this.SetGlowAlpha(0f);
            this.root.gameObject.SetActive(false);
        }

        private Image HalfRing(string name, RectTransform gate, Sprite sprite, bool leftHalf)
        {
            Image half = this.NewImage(name, gate, sprite);
            half.type = Image.Type.Filled;
            half.fillMethod = Image.FillMethod.Horizontal;
            half.fillOrigin = leftHalf ? (int)Image.OriginHorizontal.Left : (int)Image.OriginHorizontal.Right;
            half.fillAmount = 0.5f;
            RectTransform rect = half.rectTransform;
            float x = leftHalf ? 1f : 0f;
            rect.anchorMin = rect.anchorMax = new Vector2(x, 0.5f);
            rect.sizeDelta = sprite != null ? sprite.rect.size : new Vector2(488f, 488f);
            rect.anchoredPosition = Vector2.zero;
            return half;
        }

        private Image NewImage(string name, Transform parent, Sprite sprite)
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
