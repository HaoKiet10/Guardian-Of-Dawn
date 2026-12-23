using UnityEngine;

namespace GuardianOfDawn.Audio
{
    // Puts the saved volumes on the mixer when the game starts: Start is the earliest Unity allows it.
    internal class AudioVolumesStarter : MonoBehaviour
    {
        private void Start()
        {
            AudioVolumes.Apply();
            Destroy(this.gameObject);
        }
    }
}
