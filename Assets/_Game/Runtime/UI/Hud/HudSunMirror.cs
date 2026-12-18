using UnityEngine;

namespace GuardianOfDawn.UI
{
    // The sun mirror's tile, left of the lightning storm's: the prototype's sun icon, key Y, gold while aiming.
    public class HudSunMirror : HudAbilityTile
    {
        // Near-white gold, so the aiming frame stands apart from the idle amber one.
        private static readonly Color SunGold = new Color32(0xff, 0xf4, 0xd0, 0xff);

        protected override int Slot => 2;
        protected override string Key => "Y";
        protected override Sprite Picture => AbilityIcons.Sun;
        protected override Color AimColor => SunGold;
        protected override PlayerAbility FindAbility() => SunMirror.Current;

        protected override string Title => "Gương hội tụ";
        protected override string Description =>
            "Bẻ ánh mặt trời thành một tia khổng lồ quét ngang chiến trường, thiêu đốt Dị Thể Sáp và để lại đất nóng chảy. Dùng chính thứ đã hủy diệt thế giới để chống lại nó.";
        protected override string Instructions =>
            "Nhấn giữ ở điểm bắt đầu, kéo tới điểm kết thúc rồi thả tay: tia quét theo đường vàng. Bấm một cái thì tia quét ngang qua chỗ đó.";

        // While aiming the sun turns slowly and its glow throbs.
        protected override void AnimatePicture(RectTransform picture, float aimed, float t)
        {
            float s = 1f + aimed * 0.08f * (0.5f + 0.5f * Mathf.Sin(t * 4f));
            picture.localScale = new Vector3(s, s, 1f);
            picture.localRotation = Quaternion.Euler(0f, 0f, -t * 40f * aimed);
            picture.anchoredPosition = Vector2.zero;
        }
    }
}
