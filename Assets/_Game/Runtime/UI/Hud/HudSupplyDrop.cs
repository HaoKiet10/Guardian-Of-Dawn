using UnityEngine;

namespace GuardianOfDawn.UI
{
    // The supply drop's tile, left of the drone's: the crate on its green chute, key Y, green while aiming.
    public class HudSupplyDrop : HudAbilityTile
    {
        private static Sprite portrait;

        protected override int Slot => 2;
        protected override string Key => "Y";
        protected override float PictureInset => -4f;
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

        // Frame 0 of the falling crate, trimmed round the chute and crate.
        protected override Sprite Picture
        {
            get
            {
                if (portrait != null) return portrait;
                Texture2D sheet = Resources.Load<Texture2D>("SupplyDrop/crate_fall");
                if (sheet == null) return null;
                float cell = sheet.width / 6f, k = cell / 400f;
                // The chute and crate fill x 40..260, y 90..380 (from the top) of the 400 px cell.
                return portrait = Sprite.Create(sheet, new Rect(5f * k, sheet.height - 385f * k, 290f * k, 300f * k), new Vector2(0.5f, 0.5f), 100f);
            }
        }
    }
}
