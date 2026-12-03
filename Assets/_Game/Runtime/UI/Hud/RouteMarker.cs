using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // One warning badge on the map for the night forecast: a round badge on the route where wax will come in,
    // showing the wax that leads it, with a pointer on its rim aimed the way they walk. No text, so it never
    // covers the map. Built by LevelHudBuilder, placed and filled by RouteForecast.
    public class RouteMarker : MonoBehaviour
    {
        [SerializeField] private RectTransform badge;
        [SerializeField] private RectTransform pointer;
        [SerializeField] private Image ring;
        [SerializeField] private Image portrait;
        [SerializeField] private Color ringColor = new Color32(0xff, 0x4a, 0x2e, 0xff);
        [SerializeField] private Color bossRingColor = new Color32(0xff, 0xc4, 0x3a, 0xff);
        // Distance from the badge centre to the pointer, in canvas pixels.
        [SerializeField] private float pointerDistance = 40f;

        public RectTransform Badge => this.badge;

        public void Show(Sprite wax, bool boss)
        {
            this.portrait.sprite = wax;
            this.portrait.enabled = wax != null;
            this.portrait.preserveAspect = true;
            this.ring.color = boss ? this.bossRingColor : this.ringColor;
        }

        // Pointer on the rim, toward the walking direction (canvas space, normalized).
        public void Point(Vector2 walk)
        {
            this.pointer.anchoredPosition = walk * this.pointerDistance;
            this.pointer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(walk.y, walk.x) * Mathf.Rad2Deg);
        }

        // A gentle pulse so the badge catches the eye without moving off the path.
        public void Animate(float time, Vector2 walk)
        {
            this.badge.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(time * 4f));
            this.pointer.anchoredPosition = walk * (this.pointerDistance + 4f * Mathf.Max(0f, Mathf.Sin(time * 4f)));
        }
    }
}
