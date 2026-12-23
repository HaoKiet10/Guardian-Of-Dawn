using UnityEngine;

namespace GuardianOfDawn.UI
{
    // Hồi máu toàn quân's tile, under the supply drop's: a glowing plus sign, key U. Used at once (no aiming);
    // greyed with "Mở khóa sau khi qua map 3" until that map is cleared.
    public class HudMassHeal : HudAbilityTile
    {
        protected override int Slot => 3;
        protected override string Key => "U";
        protected override float PictureInset => 10f;
        protected override Color AimColor => MassHeal.HealColor;
        protected override PlayerAbility FindAbility() => MassHeal.Current;

        protected override string Title => "Hồi máu toàn quân";
        protected override string Description =>
            "Mọi đội lính trên sân hồi đầy máu ngay, lính đã ngã được thay người mới. Đội đã bị xóa sổ thì không cứu được.";
        protected override string Instructions => "";

        protected override Sprite Picture => AbilityIcons.HealIcon;
        protected override Sprite Backdrop => AbilityIcons.HealBack;
    }
}
