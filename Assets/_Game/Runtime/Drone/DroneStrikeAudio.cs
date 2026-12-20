using GuardianOfDawn.Audio;
using UnityEngine;

namespace GuardianOfDawn
{
    // The strike drone's sounds: rotors spinning up when it is sent, the claws clamping on, a crackle of current
    // each jolt and the charge going off. Made by Tools/Audio/compose_support_sounds.py and loaded from
    // Resources/DroneAudio; a missing clip just stays silent.
    [RequireComponent(typeof(DroneStrike))]
    public class DroneStrikeAudio : MonoBehaviour
    {
        private const string Folder = "DroneAudio/";

        [SerializeField, Range(0f, 1f)] private float launchVolume = 0.4f;
        [SerializeField, Range(0f, 1f)] private float latchVolume = 0.45f;
        [SerializeField, Range(0f, 1f)] private float zapVolume = 0.3f;
        [SerializeField, Range(0f, 1f)] private float blastVolume = 0.5f;

        private DroneStrike drone;
        private AudioClip launch, latch, zap, blast;

        private void Awake()
        {
            this.drone = GetComponent<DroneStrike>();
            this.launch = Resources.Load<AudioClip>(Folder + "drone_launch");
            this.latch = Resources.Load<AudioClip>(Folder + "drone_latch");
            this.zap = Resources.Load<AudioClip>(Folder + "drone_zap");
            this.blast = Resources.Load<AudioClip>(Folder + "drone_blast");
        }

        private void OnEnable()
        {
            this.drone.Launched += OnLaunched;
            this.drone.Latched += OnLatched;
            this.drone.Zapped += OnZapped;
            this.drone.Exploded += OnExploded;
        }

        private void OnDisable()
        {
            this.drone.Launched -= OnLaunched;
            this.drone.Latched -= OnLatched;
            this.drone.Zapped -= OnZapped;
            this.drone.Exploded -= OnExploded;
        }

        // The whole flight spins up together: one launch sound for it, not one per drone.
        private void OnLaunched(DroneStrike _, DroneStrike.Unit d)
        {
            if (d.index == 0 && d.target != null) Sfx.PlayAt(this.launch, d.target.transform.position, this.launchVolume);
        }

        private void OnLatched(DroneStrike _, DroneStrike.Unit d) => Sfx.PlayAt(this.latch, d.position, this.latchVolume);
        private void OnZapped(DroneStrike _, DroneStrike.Unit d, Wax target, float damage, float percent) => Sfx.PlayAt(this.zap, d.position, this.zapVolume);
        private void OnExploded(DroneStrike _, DroneStrike.Unit d, Vector2 point) => Sfx.PlayAt(this.blast, point, this.blastVolume);
    }
}
