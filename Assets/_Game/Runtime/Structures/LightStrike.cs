using System;
using UnityEngine;

namespace GuardianOfDawn
{
    /// <summary>
    /// The one path every light attack takes (storm bolt, lens wax convergence, the Living Prism):
    /// a Sun Rod in range takes the hit instead, then Giáp phản quang (R14) decides overheat or destroy (GDD 4.4).
    /// </summary>
    public static class LightStrike
    {
        /// <summary>
        /// Raised after every strike: the structure aimed at, the one really hit (a sun rod may take it), and where
        /// the light came from (null = from the sky, a storm bolt). Presentation draws the bolt or beam from it.
        /// </summary>
        public static event Action<Structure, Structure, Vector2?> Struck;

        /// <summary>Strikes <paramref name="target"/> and returns the structure that was really hit.</summary>
        public static Structure Hit(Structure target, Vector2? source = null)
        {
            if (target == null) return null;

            Structure hit = LightningRod.Redirect(target);
            bool plating = ResearchState.Active.Has(ResearchState.ReflectivePlating);
            // A storm bolt (from the sky) takes two hits to destroy; a wax's beam still destroys at once.
            if (source == null) hit.HitByStorm(plating);
            else hit.HitByLight(plating);
            Struck?.Invoke(target, hit, source);
            return hit;
        }
    }
}
