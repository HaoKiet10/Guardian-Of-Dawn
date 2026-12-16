using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.Audio
{
    // Asks UiAudio for a cue whenever this button is clicked. A button that is not interactable
    // never fires onClick, so locked buttons stay silent.
    [RequireComponent(typeof(Button))]
    public class ButtonSound : MonoBehaviour
    {
        [SerializeField] private UiCue cue = UiCue.Click;

        private void Awake()
        {
            this.GetComponent<Button>().onClick.AddListener(this.OnClick);
        }

        private void OnClick()
        {
            UiAudio.Play(this.cue);
        }
    }
}
