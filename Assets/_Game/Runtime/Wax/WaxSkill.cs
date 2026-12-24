namespace GuardianOfDawn
{
    // The boss skills that have their own animation (Assets/Art/Wax/anim_manifest.json) and name (GDD 5.3).
    public enum WaxSkill
    {
        None,
        Shed,
        Crouch,
        Pounce,
        Roar,
        Headbutt,
        Roots,
        Bark,
        Seed,
        Focus,
        MultiFocus,
        MirrorSkin,
        OpenCore,
        Absorb,
        Scream,
        LastHeart,
        Charge,
    }

    public static class WaxSkills
    {
        // What the GDD calls it; empty for a pose that is only one part of another skill.
        public static string NameOf(WaxSkill skill)
        {
            switch (skill)
            {
                case WaxSkill.Shed: return "Bong tróc";
                case WaxSkill.Crouch: return "Vồ";
                case WaxSkill.Roar: return "Gọi bầy";
                case WaxSkill.Headbutt: return "Húc tường";
                case WaxSkill.Roots: return "Rễ nuôi";
                case WaxSkill.Bark: return "Vỏ cây";
                case WaxSkill.Seed: return "Gieo hạt";
                case WaxSkill.Focus: return "Hội tụ";
                case WaxSkill.MultiFocus: return "Hội tụ đa điểm";
                case WaxSkill.MirrorSkin: return "Da gương";
                case WaxSkill.OpenCore: return "Mở lõi";
                case WaxSkill.Absorb: return "Hấp thụ";
                case WaxSkill.Scream: return "Vạn người";
                case WaxSkill.LastHeart: return "Trái tim cuối cùng";
                default: return "";
            }
        }
    }
}
