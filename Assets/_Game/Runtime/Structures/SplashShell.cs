using System;
using System.Collections.Generic;
using GuardianOfDawn.Audio;
using UnityEngine;

namespace GuardianOfDawn
{
    // Mortar: long range, lobs a shell at the spot the target stands on (no leading) and, when it lands
    // flightSeconds later, damages every wax around that spot. Wax that walk out before it lands are missed.
    public class SplashShell : StructureAction
    {
        [SerializeField, Min(0.1f)] private float splashRadius = 1.2f;
        // Time in the air (Assets/Art/Towers/Mortar/README.md: T = 1.1 s). 0 = lands at once.
        [SerializeField, Min(0f)] private float flightSeconds = 1.1f;

        private struct Shell
        {
            public Vector2 impact;
            public float landsAt;
            public float damage;
            public DamageType type;
            public StructureDefinition definition;
        }

        private readonly List<Shell> inFlight = new List<Shell>();
        private readonly List<Wax> hits = new List<Wax>();

        public float SplashRadius => this.splashRadius;
        public float FlightSeconds => this.flightSeconds;

        // A shell left the barrel toward this spot; it lands after FlightSeconds (presentation draws the arc).
        public event Action<SplashShell, Vector2> Fired;
        // A shell landed here and has dealt its damage.
        public event Action<SplashShell, Vector2> Landed;

        public override void Act(Structure structure, Wax target)
        {
            var shell = new Shell
            {
                impact = target.transform.position,
                landsAt = Time.time + this.flightSeconds,
                damage = structure.Damage,
                type = structure.Definition.DamageType,
                definition = structure.Definition,
            };
            Fired?.Invoke(this, shell.impact);
            if (this.flightSeconds <= 0f) Land(shell);
            else this.inFlight.Add(shell);
        }

        private void Update()
        {
            for (int i = this.inFlight.Count - 1; i >= 0; i--)
            {
                if (Time.time < this.inFlight[i].landsAt) continue;
                Shell shell = this.inFlight[i];
                this.inFlight.RemoveAt(i);
                Land(shell);
            }
        }

        private void Land(Shell shell)
        {
            TargetSelector.InRange(shell.impact, this.splashRadius, this.hits);
            foreach (Wax wax in this.hits)
            {
                Vector2 direction = ((Vector2)wax.transform.position - shell.impact).normalized;
                wax.TakeHit(new Hit(shell.damage, shell.type, direction));
            }
            Sfx.PlayAt(shell.definition.ImpactSound, shell.impact, shell.definition.ImpactVolume);
            Landed?.Invoke(this, shell.impact);
        }
    }
}
