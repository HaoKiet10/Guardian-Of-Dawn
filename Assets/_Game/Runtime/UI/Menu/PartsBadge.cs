using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GuardianOfDawn.UI
{
    // The linh kiện total in the top-right corner of a menu screen: a gear, the word, and the count
    // (TowerWorkshop). Built in code; it updates itself whenever the workshop is saved (a level bought, a map's
    // reward paid).
    public class PartsBadge : MonoBehaviour
    {
        private static readonly Color Amber = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        private static readonly Color Fill = new Color32(0x0d, 0x0c, 0x10, 0xe6);
        private static readonly Color Quiet = new Color32(0xe9, 0xe4, 0xda, 0xb3);

        private TMP_Text count;

        // A badge in the top-right corner of the given screen.
        public static PartsBadge Create(Transform screen, TMP_FontAsset font)
        {
            var rect = new GameObject("PartsBadge", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(screen, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-60f, -52f);
            rect.sizeDelta = new Vector2(250f, 72f);

            Image back = rect.gameObject.AddComponent<Image>();
            back.color = Fill;
            back.raycastTarget = false;
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(Amber.r, Amber.g, Amber.b, 0.7f);
            outline.effectDistance = new Vector2(2f, -2f);

            Image gear = Part<Image>("Gear", rect);
            gear.sprite = GearArt.Sprite;
            gear.color = Amber;
            gear.raycastTarget = false;
            Place(gear.rectTransform, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(46f, 46f));

            TMP_Text label = Part<TextMeshProUGUI>("Label", rect);
            Text(label, font, 16f, Quiet, "LINH KIỆN");
            label.characterSpacing = 4f;
            Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(76f, 15f), new Vector2(160f, 22f));

            var badge = rect.gameObject.AddComponent<PartsBadge>();
            badge.count = Part<TextMeshProUGUI>("Count", rect);
            Text(badge.count, font, 32f, Amber, "0");
            badge.count.fontStyle = FontStyles.Bold;
            Place(badge.count.rectTransform, new Vector2(0f, 0.5f), new Vector2(76f, -10f), new Vector2(160f, 36f));
            badge.Refresh();
            return badge;
        }

        private void OnEnable()
        {
            TowerWorkshop.Changed += this.Refresh;
            this.Refresh();
        }

        private void OnDisable()
        {
            TowerWorkshop.Changed -= this.Refresh;
        }

        private void Refresh()
        {
            if (this.count != null) this.count.text = TowerWorkshop.Load().parts.ToString();
        }

        private static T Part<T>(string name, Transform parent) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.AddComponent<T>();
        }

        private static void Text(TMP_Text text, TMP_FontAsset font, float size, Color color, string value)
        {
            if (font != null) text.font = font;
            text.fontSize = size;
            text.color = color;
            text.text = value;
            text.alignment = TextAlignmentOptions.Left;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
        }

        // Anchored on the badge's left edge, centred vertically, with the given offset and size.
        private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        // A gear with eight teeth and a hole, drawn once in white (tinted by the Image).
        private static class GearArt
        {
            private const int Size = 64;
            private static Sprite sprite;

            public static Sprite Sprite
            {
                get
                {
                    if (sprite != null) return sprite;
                    var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
                    var pixels = new Color32[Size * Size];
                    for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float dx = x + 0.5f - Size * 0.5f, dy = y + 0.5f - Size * 0.5f;
                        float distance = Mathf.Sqrt(dx * dx + dy * dy);
                        float tooth = Mathf.Clamp01((Mathf.Cos(8f * Mathf.Atan2(dy, dx)) - 0.1f) * 2.5f);
                        float outer = (0.35f + 0.12f * tooth) * Size;
                        float alpha = Mathf.Clamp01(outer - distance + 0.5f) * Mathf.Clamp01(distance - 0.15f * Size + 0.5f);
                        pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                    }
                    texture.SetPixels32(pixels);
                    texture.Apply();
                    sprite = Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
                    return sprite;
                }
            }
        }
    }
}
