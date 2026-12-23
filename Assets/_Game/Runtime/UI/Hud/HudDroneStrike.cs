using UnityEngine;

namespace GuardianOfDawn.UI
{
    // The strike drone's tile, under the airstrike's: the drone face on with its claws live, key T,
    // red while aiming like the lock it draws.
    public class HudDroneStrike : HudAbilityTile
    {
        private static Sprite portrait;
        private static Sprite backdrop;

        protected override int Slot => 1;
        protected override string Key => "T";
        protected override float PictureInset => 2f;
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

        protected override Sprite Picture => portrait != null ? portrait : portrait = LoadPicture("DroneStrike/drone_icon");
        protected override Sprite Backdrop => backdrop != null ? backdrop : backdrop = LoadPicture("DroneStrike/drone_icon_back");
    }
}
