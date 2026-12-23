using UnityEngine;

namespace GuardianOfDawn.UI
{
    // The airstrike's tile, on top of the ability column: the plane's portrait (the Cá Voi sprite, heading SE),
    // key R, red while aiming.
    public class HudAirstrike : HudAbilityTile
    {
        // East sheet: 9 rows top to bottom S SSE SE ESE E ENE NE NNE N, 4 frames a row; the portrait is SE.
        private const int SheetRows = 9, SheetFrames = 4, PortraitRow = 2;

        private static Sprite portrait;

        protected override int Slot => 0;
        protected override string Key => "R";
        // The sprite's cell has room round the plane: it sits a little larger than the well.
        protected override float PictureInset => -16f;
        protected override PlayerAbility FindAbility() => Airstrike.Current;

        protected override string Title => "Không kích";
        protected override string Description =>
            "Gọi máy bay ném bom Cá Voi bay ngang bản đồ, thả một dải 4 quả bom hạng nặng dọc đường bay, hất lùi Dị Thể Sáp.";
        protected override string Instructions =>
            "Nhấn giữ trên bản đồ ở chỗ muốn thả bom, kéo chuột theo hướng máy bay bay, rồi thả tay để gọi.";

        // While aiming the plane cruises: it drifts along its heading and rocks on its wings.
        protected override void AnimatePicture(RectTransform picture, float aimed, float t)
        {
            float drift = Mathf.Sin(t * 2.2f);
            picture.anchoredPosition = new Vector2(7f * aimed * drift, -4f * aimed * drift + 3f * aimed * Mathf.Sin(t * 5.3f));
            picture.localRotation = Quaternion.Euler(0f, 0f, 4f * aimed * Mathf.Sin(t * 3.7f));
            float s = 1f + 0.04f * aimed;
            picture.localScale = new Vector3(s, s, 1f);
        }

        // Frame 0 of the SE row of the east flight sheet, sliced by row and column count.
        protected override Sprite Picture
        {
            get
            {
                if (portrait != null) return portrait;
                Texture2D sheet = Resources.Load<Texture2D>("Airstrike/air_ca_voi_fly_e");
                if (sheet == null) return null;
                float w = sheet.width / (float)SheetFrames, h = sheet.height / (float)SheetRows;
                return portrait = Sprite.Create(sheet, new Rect(0f, sheet.height - (PortraitRow + 1) * h, w, h), new Vector2(0.5f, 0.5f), 100f);
            }
        }
    }
}
