using System;
using System.Collections.Generic;

namespace GuardianOfDawn
{
    /// <summary>
    /// The research nodes finished in the current run (GDD 4.9). Gameplay that depends on research asks
    /// <see cref="Active"/>; the map session swaps it in on start and on restart.
    /// </summary>
    public class ResearchState
    {
        // Squads (GDD 4.6): none at the start of the campaign.
        public const string LightSurvival = "R03";      // Lính trấn thủ
        public const string HunterTraining = "R04";     // Thợ săn
        public const string EngineerTraining = "R08";   // Công binh
        public const string SunRod = "R07";
        public const string CryoTower = "R10";
        public const string AntiWaxSolvent = "R11";
        public const string SolventSprayer = "R22";
        public const string HeatDecoy = "R23";
        public const string ReflectivePlating = "R14";
        public const string FieldWorkshop = "R17";
        public const string PiercingCannon = "R24";

        private readonly HashSet<string> done = new HashSet<string>();

        /// <summary>The run being played. Never null: an empty state means nothing is researched.</summary>
        public static ResearchState Active { get; set; } = new ResearchState();

        public event Action<string> Completed;

        public ResearchState(IEnumerable<string> alreadyDone = null)
        {
            if (alreadyDone == null) return;
            foreach (string id in alreadyDone)
            {
                if (!string.IsNullOrEmpty(id)) this.done.Add(id);
            }
        }

        /// <summary>True for an empty id (no research needed) or a finished node.</summary>
        public bool Has(string id) => string.IsNullOrEmpty(id) || this.done.Contains(id);

        public IEnumerable<string> Done => this.done;

        public void Complete(string id)
        {
            if (string.IsNullOrEmpty(id) || !this.done.Add(id)) return;
            Completed?.Invoke(id);
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active = new ResearchState();
        }
    }
}
