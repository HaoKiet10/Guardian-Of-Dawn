using GuardianOfDawn.Audio;
using UnityEngine;

namespace GuardianOfDawn
{
    // The supply drop's sounds: the transport droning over (the airstrike's flyby: it flies at the same speed),
    // a wooden thud as each crate lands and a bright chime as its boost takes hold. The crate sounds are made by
    // Tools/Audio/compose_support_sounds.py and loaded from Resources/SupplyAudio.
    [RequireComponent(typeof(SupplyDrop))]
    public class SupplyDropAudio : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float flybyVolume = 0.45f;
        [SerializeField, Range(0f, 1f)] private float landVolume = 0.45f;
        [SerializeField, Range(0f, 1f)] private float boostVolume = 0.3f;

        private SupplyDrop drop;
        private AudioClip flyby, land, boost;

        private void Awake()
        {
            this.drop = GetComponent<SupplyDrop>();
            this.flyby = Resources.Load<AudioClip>("AirstrikeAudio/airstrike_flyby");
            this.land = Resources.Load<AudioClip>("SupplyAudio/supply_land");
            this.boost = Resources.Load<AudioClip>("SupplyAudio/supply_boost");
        }

        private void OnEnable()
        {
            this.drop.Launched += OnLaunched;
            this.drop.CrateLanded += OnLanded;
        }

        private void OnDisable()
        {
            this.drop.Launched -= OnLaunched;
            this.drop.CrateLanded -= OnLanded;
        }

        private void OnLaunched(SupplyDrop _) => Sfx.PlayAt(this.flyby, new Vector2(this.drop.PlaneX, this.drop.PlaneY), this.flybyVolume);

        private void OnLanded(SupplyDrop _, SupplyDrop.Crate crate)
        {
            Sfx.PlayAt(this.land, crate.land, this.landVolume);
            Sfx.PlayAt(this.boost, crate.UnitPosition, this.boostVolume);
        }
    }
}
