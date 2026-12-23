using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The place of a squad the player doesn't have (GDD 4.5, 4.6, 9.4): its portrait with the price under it. One
    // click at night buys the squad, and its card takes the place (SquadCardPanel). When it can't be bought the tile
    // is dimmed; the tag beside it, shown while hovered, says why. Hidden until a first squad type is researched.
    public class SquadBuyTile : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private Image portrait;
        [SerializeField] private Image priceStrip;
        [SerializeField] private TMP_Text priceLabel;
        // The tag with the name, where the squad stands and what is missing; shown while hovered.
        [SerializeField] private CanvasGroup details;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text placeLabel;
        [SerializeField] private TMP_Text noteLabel;

        [SerializeField] private Color stripReady = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        [SerializeField] private Color stripOff = new Color32(0x24, 0x20, 0x26, 0xf2);
        [SerializeField] private Color priceReady = new Color32(0x07, 0x07, 0x0d, 0xff);
        [SerializeField] private Color priceOff = new Color32(0xe9, 0xe4, 0xda, 0xff);
        [SerializeField] private Color costShort = new Color32(0xff, 0x4a, 0x2e, 0xff);
        [SerializeField] private Color noteReady = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        [SerializeField, Range(0f, 1f)] private float offAlpha = 0.4f;

        private bool hovered;

        public Button Button => this.button;
        public bool Hovered => this.hovered;
        public string Price => this.priceLabel.text;
        public string Note => this.noteLabel.text;
        public event System.Action Clicked;

        private void Awake()
        {
            this.button.onClick.AddListener(() => Clicked?.Invoke());
        }

        private void OnDisable()
        {
            this.hovered = false;
        }

        public void OnPointerEnter(PointerEventData eventData) => this.hovered = true;
        public void OnPointerExit(PointerEventData eventData) => this.hovered = false;

        // Shows what buying `prefab` in `run` takes right now, or hides the tile when `prefab` is null.
        public void Show(LevelRun run, Squad prefab)
        {
            if (this.gameObject.activeSelf != (prefab != null)) this.gameObject.SetActive(prefab != null);
            if (prefab == null) return;

            SquadDefinition type = prefab.Definition;
            bool unlocked = run.IsUnlocked(type);
            bool canPay = run.CanAfford(type.TrainCost);
            bool ready = run.CanTrain(prefab);

            this.button.interactable = ready;
            this.portrait.sprite = type.Portrait;
            this.portrait.color = new Color(1f, 1f, 1f, ready ? 1f : this.offAlpha);
            this.priceStrip.color = ready ? this.stripReady : this.stripOff;
            Write(this.priceLabel, unlocked ? "MUA " + type.TrainCost : "KHÓA");
            this.priceLabel.color = ready ? this.priceReady : unlocked && !canPay ? this.costShort : this.priceOff;

            this.details.alpha = this.hovered ? 1f : 0f;
            Write(this.nameLabel, type.DisplayName.ToUpperInvariant());
            Write(this.placeLabel, type.PostKind == SquadPostKind.Wall ? "Chặn đường sát tường"
                : type.PostKind == SquadPostKind.Support ? "Tự đi sửa tháp gần đó" : "Chặn dọc đường");
            Write(this.noteLabel, ready ? "BẤM ĐỂ MUA"
                : !unlocked ? "CẦN NGHIÊN CỨU " + type.Research
                : !run.CanBuild ? "CHỈ MUA BAN ĐÊM"
                : !canPay ? "THIẾU TÀI NGUYÊN"
                : !run.HasSquadRoom ? "ĐÃ ĐỦ SỐ ĐỘI" : "HẾT CHỖ ĐỨNG");
            this.noteLabel.color = ready ? this.noteReady : this.costShort;
        }

        private static void Write(TMP_Text label, string text)
        {
            if (label.text != text) label.text = text;
        }
    }
}
