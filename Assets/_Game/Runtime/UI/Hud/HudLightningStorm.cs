using UnityEngine;

namespace GuardianOfDawn.UI
{
    // The lightning storm's tile, left of the airstrike's: the prototype's bolt icon, key T, blue while aiming.
    public class HudLightningStorm : HudAbilityTile
    {
        private static readonly Color StormBlue = new Color32(0x8c, 0xc4, 0xff, 0xff);

        protected override int Slot => 1;
        protected override string Key => "T";
        protected override Sprite Picture => AbilityIcons.Bolt;
        protected override Color AimColor => StormBlue;
        protected override PlayerAbility FindAbility() => LightningStorm.Current;

        protected override string Title => "Bão sét";
        protected override string Description =>
            "Trời tối sầm, hàng chục tia sét dội xuống cả một vùng rộng trong gần 3 giây, nảy sang Dị Thể Sáp gần đó, kết thúc bằng một tia sét lớn ở tâm.";
        protected override string Instructions =>
            "Rê chuột tới vùng muốn đánh (vòng xanh trên bản đồ) rồi bấm chuột trái để gọi bão.";

        // While aiming the bolt crackles: a sharp jolt every so often on top of a quick tremble.
        protected override void AnimatePicture(RectTransform picture, float aimed, float t)
        {
            float phase = t % 0.9f;
            float jolt = phase < 0.12f ? (1f - phase / 0.12f) : 0f;
            float s = 1f + aimed * (0.03f * Mathf.Sin(t * 31f) + 0.14f * jolt);
            picture.localScale = new Vector3(s, s, 1f);
            picture.localRotation = Quaternion.Euler(0f, 0f, aimed * (2f * Mathf.Sin(t * 27f) + 6f * jolt));
            picture.anchoredPosition = new Vector2(aimed * 1.5f * Mathf.Sin(t * 41f), 0f);
        }
    }
}
