using GuardianOfDawn.Audio;
using UnityEngine;

namespace GuardianOfDawn
{
    // Shows Công binh at work on a structure: welding sparks and flashes on it, and for an overheated one a
    // progress bar and steam (one being rebuilt has its own bar, TowerVisual). On the squad. Presentation only.
    [RequireComponent(typeof(Squad))]
    public class RepairVisual : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] private float sparkEvery = 0.18f;
        [SerializeField, Min(1)] private int sparksEach = 7;
        [SerializeField] private Color sparkColor = new Color(1f, 0.85f, 0.35f, 1f);
        [SerializeField] private Color flashColor = new Color(0.75f, 0.92f, 1f, 0.9f);
        // Where on the structure they work, above its feet, and how high its bar hangs.
        [SerializeField] private Vector2 workHeight = new Vector2(0.15f, 0.7f);
        [SerializeField] private float barHeight = 1.25f;

        private Squad squad;
        private BuildProgressBar bar;
        private float nextSpark;

        private void Awake()
        {
            this.squad = GetComponent<Squad>();
        }

        private void OnEnable()
        {
            this.squad.Repaired += OnRepaired;
        }

        private void OnDisable()
        {
            this.squad.Repaired -= OnRepaired;
            HideBar();
        }

        private void Update()
        {
            Structure structure = this.squad.IsRepairing && this.squad.RepairTarget != null ? this.squad.RepairTarget.Occupant : null;
            bool cooling = structure != null && structure.State == StructureState.Overheated;
            if (!cooling) HideBar();
            if (structure == null) return;

            Vector2 feet = structure.transform.position;
            if (cooling)
            {
                if (this.bar == null) this.bar = BuildProgressBar.Show(feet + Vector2.up * this.barHeight);
                this.bar.Set(this.squad.CoolingProgress);
            }
            if (Time.time < this.nextSpark) return;
            this.nextSpark = Time.time + this.sparkEvery * Random.Range(0.6f, 1.4f);
            Spark(feet + new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(this.workHeight.x, this.workHeight.y)));
            if (cooling) Steam(feet + new Vector2(Random.Range(-0.3f, 0.3f), 0.5f));
        }

        private void Spark(Vector2 at)
        {
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = at, lifetime = 0.12f, startScale = 0.55f, endScale = 0.25f,
                color = this.flashColor, order = SortOrder.Tracer + 4,
            });
            for (int i = 0; i < this.sparksEach; i++)
            {
                FxParticle.Spawn(new FxParticle.Spec
                {
                    sprite = FxShapes.SoftDot, position = at, velocity = new Vector2(Random.Range(-1.8f, 1.8f), Random.Range(0.6f, 2.4f)),
                    gravity = new Vector2(0f, -6f), lifetime = Random.Range(0.3f, 0.5f), startScale = 0.13f, endScale = 0.04f,
                    color = this.sparkColor, fadeOutFrom = 0.6f, order = SortOrder.Tracer + 5,
                });
            }
        }

        private static void Steam(Vector2 at)
        {
            FxParticle.Spawn(new FxParticle.Spec
            {
                sprite = FxShapes.SoftDot, position = at, velocity = new Vector2(Random.Range(-0.15f, 0.15f), 0.9f), lifetime = 1f,
                startScale = 0.25f, endScale = 0.8f, color = new Color(1f, 1f, 1f, 0.4f), fadeIn = 0.2f, fadeOutFrom = 0.4f,
                order = SortOrder.Tracer + 2,
            });
        }

        // A rebuilt structure flashes and sounds by itself when it is done; a cooled one does it here.
        private void OnRepaired(Structure structure, bool cooled)
        {
            if (!cooled) return;
            HideBar();
            FxRing.Spawn(new FxRing.Spec
            {
                center = structure.transform.position, startRadius = 0.25f, endRadius = 1.1f, duration = 0.45f, width = 0.1f,
                color = new Color(0.6f, 0.9f, 1f, 0.9f), ripples = 8, rippleSize = 0.05f, order = SortOrder.Tracer - 2,
            });
            AudioLibrary sounds = AudioLibrary.Instance;
            if (sounds != null) Sfx.PlayAt(sounds.BuildDone, structure.transform.position, sounds.BuildVolume);
        }

        private void HideBar()
        {
            BuildProgressBar.Hide(this.bar);
            this.bar = null;
        }
    }
}
