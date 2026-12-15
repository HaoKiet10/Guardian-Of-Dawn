using System.Collections;
using TMPro;
using UnityEngine;

namespace GuardianOfDawn.UI
{
    // The big band across the middle of the screen: "BÌNH MINH", "ĐÊM XUỐNG", storm warnings. It fades in,
    // stays a moment and fades out. Sits on the banner itself (its CanvasGroup starts at alpha 0).
    [RequireComponent(typeof(CanvasGroup))]
    public class HudBanner : HudPart
    {
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text subtitle;
        [SerializeField, Min(0.1f)] private float seconds = 2.2f;

        private CanvasGroup group;
        private Coroutine showing;

        private void Awake()
        {
            this.group = GetComponent<CanvasGroup>();
            this.group.alpha = 0f;
        }

        public void Show(string titleText, string subtitleText)
        {
            this.title.text = titleText;
            this.subtitle.text = subtitleText;
            if (this.showing != null) StopCoroutine(this.showing);
            this.showing = StartCoroutine(Showing());
        }

        private IEnumerator Showing()
        {
            yield return Tween(this.group, this.group.alpha, 1f, 0.15f);
            yield return new WaitForSecondsRealtime(this.seconds);
            yield return Tween(this.group, 1f, 0f, 0.4f);
            this.showing = null;
        }
    }
}
