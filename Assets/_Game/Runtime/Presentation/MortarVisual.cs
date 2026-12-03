using System;
using UnityEngine;

namespace GuardianOfDawn
{
    // Draws the mortar's shells: each one leaves the barrel (TowerVisual's muzzle), arcs up and drops on the
    // spot SplashShell aimed at, landing exactly when the damage is dealt. Every tier looks different:
    // tier 0 a plain shell, tier 1 a bigger shell trailing smoke, tier 2 a cluster shell that throws bomblets.
    [RequireComponent(typeof(SplashShell))]
    public class MortarVisual : MonoBehaviour
    {
        [Serializable]
        public class TierLook
        {
            [Min(0.1f)] public float shellScale = 1f;
            // Multiplies the blast that matches the splash radius.
            [Min(0.1f)] public float blastScale = 1f;
            public bool trail;
            [Min(0)] public int bomblets;
        }

        [SerializeField] private Sprite[] shell = new Sprite[0];
        [SerializeField] private Sprite[] blast = new Sprite[0];
        [SerializeField] private Sprite shadow;
        // Peak height of the arc above the straight line, in world units (README: H = 160 px at tower scale).
        [SerializeField, Min(0f)] private float arcHeight = 1.9f;
        // Radius the blast sheet is drawn for (its ring at scale 1).
        [SerializeField, Min(0.01f)] private float blastRadiusAtScale1 = 0.33f;
        [SerializeField] private TierLook[] tiers =
        {
            new TierLook { shellScale = 1.4f, blastScale = 0.8f },
            new TierLook { shellScale = 1.7f, blastScale = 0.95f, trail = true },
            new TierLook { shellScale = 2f, blastScale = 1.05f, trail = true, bomblets = 4 },
        };

        private SplashShell action;
        private Structure structure;
        private TowerVisual towerVisual;

        private void Awake()
        {
            this.action = GetComponent<SplashShell>();
            this.structure = GetComponent<Structure>();
            this.towerVisual = GetComponent<TowerVisual>();
        }

        private void OnEnable()
        {
            this.action.Fired += OnFired;
        }

        private void OnDisable()
        {
            this.action.Fired -= OnFired;
        }

        private void OnFired(SplashShell fired, Vector2 impact)
        {
            int tier = this.structure != null ? this.structure.Tier : 0;
            TierLook tierLook = this.tiers.Length > 0 ? this.tiers[Mathf.Clamp(tier, 0, this.tiers.Length - 1)] : new TierLook();
            float radius = fired.SplashRadius;
            var look = new ShellFlight.Look
            {
                shell = this.shell,
                blast = this.blast,
                marker = new Sprite[0],
                shadow = this.shadow,
                shellScale = tierLook.shellScale,
                blastScale = radius / this.blastRadiusAtScale1 * 0.5f * tierLook.blastScale,
                trail = tierLook.trail,
                bomblets = tierLook.bomblets,
                bombletSpread = radius * 0.7f,
            };
            Vector2 ground = this.transform.position;
            Vector2 from = this.towerVisual != null ? this.towerVisual.Muzzle() : ground;
            // No landing marker: the shell's shadow alone shows where it will fall.
            ShellFlight.Launch(look, from, ground, impact, fired.FlightSeconds, this.arcHeight, false);
        }
    }
}
