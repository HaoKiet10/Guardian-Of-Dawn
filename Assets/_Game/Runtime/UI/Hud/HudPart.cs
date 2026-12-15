using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // One part of the level HUD (top bar, build bar, tower panel...). It sits under the HUD's LevelHud and
    // reads the level through it, so the HUD prefab needs no links to the scene.
    public abstract class HudPart : MonoBehaviour
    {
        private LevelHud hud;

        protected LevelHud Hud => this.hud != null ? this.hud : (this.hud = GetComponentInParent<LevelHud>(true));
        protected LevelRun Run => this.Hud.Run;
        protected PlotSelector Selector => this.Hud.Selector;
        protected bool Night => this.Run.Phase == LevelPhase.Night;
        protected bool Day => this.Run.Phase == LevelPhase.Day;

        // Dims a button that can't be used now.
        protected static void SetUsable(Button button, CanvasGroup group, bool usable)
        {
            button.interactable = usable;
            if (group != null) group.alpha = usable ? 1f : 0.4f;
        }

        protected static void SetActive(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active) target.SetActive(active);
        }

        protected static void SetText(TMPro.TMP_Text label, string text)
        {
            if (label != null && label.text != text) label.text = text;
        }

        // Fades a group on unscaled time (it runs while the game is paused), easing out.
        protected static System.Collections.IEnumerator Tween(CanvasGroup group, float from, float to, float seconds)
        {
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / seconds);
                group.alpha = Mathf.Lerp(from, to, 1f - (1f - t) * (1f - t));
                yield return null;
            }
            group.alpha = to;
        }
    }
}
