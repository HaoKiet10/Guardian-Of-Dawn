namespace GuardianOfDawn
{
    /// <summary>
    /// The one path every light attack takes (storm bolt, lens wax convergence, the Living Prism):
    /// a Sun Rod in range takes the hit instead, then Giáp phản quang (R14) decides overheat or destroy (GDD 4.4).
    /// </summary>
    public static class LightStrike
    {
        /// <summary>Strikes <paramref name="target"/> and returns the structure that was really hit.</summary>
        public static Structure Hit(Structure target)
        {
            if (target == null) return null;

            Structure hit = LightningRod.Redirect(target);
            hit.HitByLight(ResearchState.Active.Has(ResearchState.ReflectivePlating));
            return hit;
        }
    }
}
