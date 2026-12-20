using TMPro;
using UnityEngine;

namespace GuardianOfDawn
{
    // Small pieces the day abilities share: the ground ellipse they aim with, how tall a wax or a tower stands,
    // a line ellipse drawn on the ground, and a word that floats up from a unit and fades (−4%, +30%).
    public static class AbilityFx
    {
        // The camera looks down at 38°, as the art was drawn: ground depth is foreshortened by its sine.
        public const float CameraElevation = 38f;

        private static TMP_FontAsset font;

        public static float GroundSquash => Mathf.Sin(CameraElevation * Mathf.Deg2Rad);

        // True if `point` is inside the ground ellipse `radius` wide and `radius * squash` tall round `center`.
        public static bool InZone(Vector2 center, Vector2 point, float radius, float squash)
        {
            Vector2 d = point - center;
            float rx = Mathf.Max(0.01f, radius), ry = Mathf.Max(0.01f, radius * squash);
            return (d.x * d.x) / (rx * rx) + (d.y * d.y) / (ry * ry) <= 1f;
        }

        public static bool IsAlive(Wax wax) => wax != null && wax.State != WaxState.Dead;

        // Height of a wax's head above its feet.
        public static float HeadHeight(Wax wax)
        {
            if (wax == null) return 0.6f;
            WaxVisual visual = wax.GetComponent<WaxVisual>();
            float h = visual != null ? visual.BodyHeight : 0f;
            return h > 0.05f ? h : 0.6f;
        }

        // Height of the top of whatever is drawn for `unit` (a tower's art, a squad's soldiers) above its position.
        public static float TopHeight(Component unit, float fallback)
        {
            if (unit == null) return fallback;
            float top = float.NegativeInfinity;
            foreach (SpriteRenderer r in unit.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!r.enabled || r.sprite == null || r.sortingOrder >= SortOrder.Tracer) continue;
                top = Mathf.Max(top, r.bounds.max.y);
            }
            float h = top - unit.transform.position.y;
            return float.IsInfinity(top) || h < 0.1f || h > 4f ? fallback : h;
        }

        // The HUD's own font (it has the Vietnamese letters), for words drawn on the map.
        public static TMP_FontAsset Font
        {
            get
            {
                if (font != null) return font;
                UI.LevelHud hud = Object.FindAnyObjectByType<UI.LevelHud>();
                TMP_Text label = hud != null ? hud.GetComponentInChildren<TMP_Text>(true) : null;
                if (label != null) font = label.font;
                return font;
            }
        }

        // A word on the map with a dark outline, centred on its position.
        public static TextMeshPro Label(Transform parent, string text, float size, Color color, int order)
        {
            var go = new GameObject("Label");
            if (parent != null) go.transform.SetParent(parent, false);
            TextMeshPro label = go.AddComponent<TextMeshPro>();
            if (Font != null) label.font = Font;
            label.text = text;
            label.fontSize = size;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.outlineWidth = 0.25f;
            label.outlineColor = new Color32(0x2c, 0x22, 0x40, 0xff);
            label.rectTransform.sizeDelta = new Vector2(6f, 1f);
            label.sortingOrder = order;
            return label;
        }

        // A word that rises from `position` and fades over `seconds`.
        public static void Float(string text, Vector2 position, Color color, float size = 2.4f, float seconds = 0.9f)
        {
            TextMeshPro label = Label(null, text, size, color, SortOrder.HealthBar + 20);
            label.transform.position = position;
            label.gameObject.AddComponent<FloatingWord>().Init(label, seconds);
        }

        // A looped line ellipse on the ground (its points set by SetEllipse).
        public static LineRenderer Ellipse(Transform parent, string name, int points, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = FxShapes.LineMaterial;
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = points;
            line.numCornerVertices = 1;
            line.sortingOrder = order;
            return line;
        }

        public static void SetEllipse(LineRenderer line, Vector2 center, float rx, float ry)
        {
            int n = line.positionCount;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                line.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * rx, center.y + Mathf.Sin(a) * ry, 0f));
            }
        }

        public static void SetColor(LineRenderer line, Color color, float width)
        {
            line.startColor = color;
            line.endColor = color;
            line.startWidth = width;
            line.endWidth = width;
        }

        private class FloatingWord : MonoBehaviour
        {
            private TextMeshPro label;
            private Color color;
            private float seconds;
            private float age;

            public void Init(TextMeshPro label, float seconds)
            {
                this.label = label;
                this.color = label.color;
                this.seconds = Mathf.Max(0.1f, seconds);
                this.transform.localScale = Vector3.one * 0.6f;
            }

            private void Update()
            {
                this.age += Time.deltaTime;
                float t = this.age / this.seconds;
                if (t >= 1f)
                {
                    Destroy(this.gameObject);
                    return;
                }
                this.transform.position += new Vector3(0f, 0.55f * Time.deltaTime, 0f);
                // Pops in a little larger, then settles.
                float pop = t < 0.15f ? Mathf.Lerp(0.6f, 1.15f, t / 0.15f) : Mathf.Lerp(1.15f, 1f, Mathf.Min(1f, (t - 0.15f) / 0.2f));
                this.transform.localScale = Vector3.one * pop;
                Color c = this.color;
                c.a *= t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                this.label.color = c;
            }
        }
    }
}
