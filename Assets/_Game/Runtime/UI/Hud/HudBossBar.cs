using TMPro;
using UnityEngine;

namespace GuardianOfDawn.UI
{
    // The boss's name and health under the top bar, while a boss is alive.
    public class HudBossBar : HudPart
    {
        [SerializeField] private GameObject bar;
        [SerializeField] private RectTransform fill;
        [SerializeField] private TMP_Text label;

        private void Awake()
        {
            this.bar.SetActive(false);
        }

        private void Update()
        {
            Wax boss = null;
            foreach (Wax wax in WaxRegistry.Waxes)
            {
                if (wax != null && wax.State != WaxState.Dead && wax.Definition != null && wax.Definition.IsBoss) boss = wax;
            }
            SetActive(this.bar, boss != null);
            if (boss == null) return;
            this.fill.anchorMax = new Vector2(Mathf.Clamp01(boss.Hp / boss.MaxHp), 1f);
            // GDD 5.3, "Mở lõi": tell the player when the core takes double damage.
            SetText(this.label, boss.Definition.DisplayName.ToUpperInvariant()
                + (boss.IsChannelingLight ? "  <color=#ffe070>· LÕI ĐANG MỞ: DỒN SÁT THƯƠNG</color>" : ""));
        }
    }
}
