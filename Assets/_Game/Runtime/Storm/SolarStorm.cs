using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GuardianOfDawn
{
    /// <summary>
    /// The storm of a storm day (GDD 4.4): some seconds into the day, 1 structure (40%) or 2 (60%) are marked;
    /// after the warning a bolt hits each through <see cref="LightStrike"/>. This repeats <c>strikesPerDay</c>
    /// times, the same delay apart, so a structure can be hit twice (two bolts destroy it). With no structure
    /// standing the bolt falls on empty ground and does nothing.
    /// </summary>
    public class SolarStorm : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float twoTargetChance = 0.6f;
        // Rounds of bolts on a storm day, each marked after the day's storm delay and struck after the warning.
        [SerializeField, Min(1)] private int strikesPerDay = 5;

        private readonly List<Structure> targets = new List<Structure>();
        private readonly List<TargetMarker> markers = new List<TargetMarker>();
        private System.Random random;
        private float delayLeft;
        private float delaySeconds;
        private int strikesLeft;
        private float warningSeconds = 10f;

        public bool IsArmed { get; private set; }
        public bool IsMarking { get; private set; }
        public float CountdownLeft { get; private set; }
        public IReadOnlyList<Structure> Targets => this.targets;

        /// <summary>Raised when the bolts fall, with the structures that were really hit (after sun rods).</summary>
        public event Action<IReadOnlyList<Structure>> Struck;

        /// <summary>Raised when targets are marked and the countdown starts (the HUD warns the player).</summary>
        public event Action<IReadOnlyList<Structure>> Marked;

        /// <summary>Starts today's storm: targets are marked after <paramref name="delay"/> seconds.</summary>
        public void Begin(float delay, float warning, System.Random rng)
        {
            Stop();
            this.random = rng;
            this.delaySeconds = Mathf.Max(0f, delay);
            this.delayLeft = this.delaySeconds;
            this.warningSeconds = Mathf.Max(0.1f, warning);
            this.strikesLeft = this.strikesPerDay;
            this.IsArmed = true;
        }

        /// <summary>Cancels today's storm (day over, map lost or restarted).</summary>
        public void Stop()
        {
            foreach (TargetMarker marker in this.markers) TargetMarker.Hide(marker);
            this.markers.Clear();
            this.targets.Clear();
            this.IsArmed = false;
            this.IsMarking = false;
            this.CountdownLeft = 0f;
        }

        private void Update()
        {
            if (!this.IsArmed) return;

            if (!this.IsMarking)
            {
                this.delayLeft -= Time.deltaTime;
                if (this.delayLeft <= 0f) Mark();
                return;
            }

            this.CountdownLeft -= Time.deltaTime;
            if (this.CountdownLeft > 0f) return;

            var hit = new List<Structure>();
            foreach (Structure target in this.targets)
            {
                if (target != null) hit.Add(LightStrike.Hit(target));
            }
            this.strikesLeft--;
            if (this.strikesLeft > 0)
            {
                // The next round: marked again after the same delay.
                this.targets.Clear();
                foreach (TargetMarker marker in this.markers) TargetMarker.Hide(marker);
                this.markers.Clear();
                this.IsMarking = false;
                this.CountdownLeft = 0f;
                this.delayLeft = this.delaySeconds;
            }
            else
            {
                Stop();
            }
            Struck?.Invoke(hit);
        }

        private void Mark()
        {
            this.IsMarking = true;
            this.CountdownLeft = this.warningSeconds;

            int count = this.random.NextDouble() < this.twoTargetChance ? 2 : 1;
            List<Structure> candidates = StructureRegistry.Structures.Where(s => s != null && s.State != StructureState.Rubble).ToList();
            for (int i = 0; i < count && candidates.Count > 0; i++)
            {
                int pick = this.random.Next(candidates.Count);
                this.targets.Add(candidates[pick]);
                candidates.RemoveAt(pick);
            }
            foreach (Structure target in this.targets)
            {
                this.markers.Add(TargetMarker.Show(target.transform, new Color(1f, 0.25f, 0.2f), this.warningSeconds));
            }
            Marked?.Invoke(this.targets);
        }
    }
}
