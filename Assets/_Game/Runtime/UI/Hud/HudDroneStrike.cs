using UnityEngine;

namespace GuardianOfDawn.UI
{
    // The strike drone's tile, left of the airstrike's: the drone's own sprite (facing the camera), key T,
    // red while aiming like the lock it draws.
    public class HudDroneStrike : HudAbilityTile
    {
        // drone_fly: 16 rows (row = heading, 0 = E anticlockwise), 4 frames; row 13 faces down and a little right.
        private const int Rows = 16, Frames = 4, PortraitRow = 13;

        private static Sprite portrait;

        protected override int Slot => 1;
        protected override string Key => "T";
        protected override float PictureInset => -6f;
        protected override PlayerAbility FindAbility() => DroneStrike.Current;

        protected override string Title => "Drone kẹp điện";
        protected override string Description
        {
            get
            {
                DroneStrike d = DroneStrike.Current;
                float seconds = d != null ? d.LatchSeconds : 5f;
                int drones = d != null ? d.DroneCount : 4, targets = d != null ? d.TargetCount : 3;
                return "Thả " + drones + " drone bay tới " + targets + " con Dị Thể Sáp mạnh nhất trong vùng (con mạnh nhất bị 2 chiếc), quặp chân kẹp vào đầu và chích điện: mỗi drone lấy 4% máu tối đa mỗi giây (trùm 2%), quái bị làm chậm trong "
                    + seconds.ToString("0") + " giây, rồi drone tự nổ.";
            }
        }
        protected override string Instructions =>
            "Rê chuột tới vùng có quái (vòng đỏ): những con bị khoá có khung đỏ và số drone sẽ tới. Bấm chuột trái để thả.";

        // While aiming the drone hovers: a quick bob from its rotors and a slight sway.
        protected override void AnimatePicture(RectTransform picture, float aimed, float t)
        {
            picture.anchoredPosition = new Vector2(3f * aimed * Mathf.Sin(t * 2.3f), 5f * aimed * Mathf.Sin(t * 6.5f));
            picture.localRotation = Quaternion.Euler(0f, 0f, 4f * aimed * Mathf.Sin(t * 2.9f));
            float s = 1f + 0.05f * aimed;
            picture.localScale = new Vector3(s, s, 1f);
        }

        protected override Sprite Picture
        {
            get
            {
                if (portrait != null) return portrait;
                Texture2D sheet = Resources.Load<Texture2D>("DroneStrike/drone_fly");
                if (sheet == null) return null;
                float w = sheet.width / (float)Frames, h = sheet.height / (float)Rows;
                // Trimmed to the drone (the cell has room round it for the rotors' blur).
                float pad = w * 0.14f;
                return portrait = Sprite.Create(sheet, new Rect(pad, sheet.height - (PortraitRow + 1) * h + pad, w - 2f * pad, h - 2f * pad), new Vector2(0.5f, 0.5f), 100f);
            }
        }
    }
}
