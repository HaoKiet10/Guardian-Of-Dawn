using UnityEngine;

namespace GuardianOfDawn.UI
{
    // Khiên cầu's tile, at the bottom of the column: a sphere of light over a tower, key I. Used at once (no
    // aiming); greyed with "Mở khóa sau khi qua map 4" until that map is cleared.
    public class HudTowerShield : HudAbilityTile
    {
        protected override int Slot => 4;
        protected override string Key => "I";
        protected override float PictureInset => 8f;
        protected override Color AimColor => TowerShield.ShieldColor;
        protected override PlayerAbility FindAbility() => TowerShield.Current;

        protected override string Title => "Khiên cầu";
        protected override string Description
        {
            get
            {
                float seconds = TowerShield.Current != null ? TowerShield.Current.Seconds : 60f;
                return "Bọc mọi công trình đang đứng trong một quả cầu ánh sáng " + seconds.ToString("0")
                    + " giây: sét bão, tia hội tụ và đòn của quái đều không gây sát thương. Tháp vẫn bắn bình thường.";
            }
        }
        protected override string Instructions => "";

        protected override Sprite Picture => AbilityIcons.ShieldIcon;
        protected override Sprite Backdrop => AbilityIcons.ShieldBack;
    }
}
