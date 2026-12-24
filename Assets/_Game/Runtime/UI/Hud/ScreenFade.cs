using System.Collections;
using UnityEngine;

namespace GuardianOfDawn.UI
{
    // A full-screen black that fades out when the level opens and back in before it leaves. Blocks clicks
    // while it covers the screen.
    [RequireComponent(typeof(CanvasGroup))]
    public class ScreenFade : HudPart
    {
        [SerializeField, Min(0f)] private float seconds = 0.3f;

        private CanvasGroup Group => GetComponent<CanvasGroup>();

        public IEnumerator FadeIn()
        {
            CanvasGroup group = this.Group;
            if (GateTransition.Busy)
            {
                // The level was opened through the gates: show it at once behind them, and finish when they are open.
                group.alpha = 0f;
                group.blocksRaycasts = false;
                while (GateTransition.Busy) yield return null;
                yield break;
            }
            group.blocksRaycasts = true;
            yield return Tween(group, 1f, 0f, this.seconds);
            group.blocksRaycasts = false;
        }

        public IEnumerator FadeOut()
        {
            CanvasGroup group = this.Group;
            group.blocksRaycasts = true;
            yield return Tween(group, group.alpha, 1f, this.seconds);
        }
    }
}
