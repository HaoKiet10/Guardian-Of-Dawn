using UnityEngine;

namespace GuardianOfDawn.UI
{
    // The supply drop's tile, under the drone's: the crate on its green chute, key Y, green while aiming.
    public class HudSupplyDrop : HudAbilityTile
    {
        private static Sprite portrait;
        private static Sprite backdrop;

        protected override int Slot => 2;
        protected override string Key => "Y";
        protected override float PictureInset => 2f;
        protected override Color AimColor => SupplyDrop.BoostColor;
        protected override PlayerAbility FindAbility() => SupplyDrop.Current;

        protected override string Title => "Thả tiếp tế";
        protected override string Description
        {
            get
            {
                SupplyDrop s = SupplyDrop.Current;
                float pct = s != null ? s.BoostPercent : 30f, secs = s != null ? s.BoostSeconds : 8f;
                return "Gọi máy bay Cá Voi bay ngang vùng chọn, thả cho mỗi tháp và đội lính trong vùng một thùng tiếp tế: thùng chạm đất thì đơn vị đó gây thêm "
                    + pct.ToString("0") + "% sát thương trong " + secs.ToString("0") + " giây.";
            }
        }
        protected override string Instructions =>
            "Rê chuột tới vùng có tháp hoặc lính (vòng xanh): dấu X là chỗ mỗi thùng sẽ rơi. Bấm chuột trái để gọi máy bay.";

        // While aiming the crate sways under its chute.
        protected override void AnimatePicture(RectTransform picture, float aimed, float t)
        {
            picture.localRotation = Quaternion.Euler(0f, 0f, 7f * aimed * Mathf.Sin(t * 2.4f));
            picture.anchoredPosition = new Vector2(0f, 4f * aimed * Mathf.Sin(t * 1.7f));
            float s = 1f + 0.04f * aimed;
            picture.localScale = new Vector3(s, s, 1f);
        }

        protected override Sprite Picture => portrait != null ? portrait : portrait = LoadPicture("SupplyDrop/supply_icon");
        protected override Sprite Backdrop => backdrop != null ? backdrop : backdrop = LoadPicture("SupplyDrop/supply_icon_back");
    }
}
