using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GuardianOfDawn
{
    // The plate over a squad: its rank as gold stars (one per rank, in a row) and its
    // shared health as a bar with one segment per soldier, so a lost segment is a fallen soldier. The bar
    // shows only while the squad is hurt or under the mouse (art bible: health bars). On a rank up the new
    // star pops in, the soldiers glow gold and "Cấp N" floats up. Presentation only: it reads the Squad.
    [RequireComponent(typeof(Squad))]
    public class SquadPlate : MonoBehaviour
    {
        private const float SegmentWidth = 0.2f;
        private const float SegmentGap = 0.03f;
        private const float BarHeight = 0.06f;
        private const float Border = 0.02f;
        // Distance between star centres, and the stars' height over the bar.
        private const float StarStep = 0.2f;
        private const float StarLift = 0.15f;
        private const float PopTime = 0.35f;
        private const float PopScale = 1.8f;

        private static readonly Color Frame = new Color(0.03f, 0.03f, 0.05f, 0.85f);
        private static readonly Color Lost = new Color(0.3f, 0.24f, 0.22f, 0.9f);
        private static readonly Color Health = new Color(0.45f, 0.9f, 0.35f, 1f);
        // Soldier palette (art bible): visor yellow, orange stripe, dark outline.
        private static readonly Color32 Gold = new Color32(0xff, 0xc9, 0x4a, 0xff);
        private static readonly Color32 Shade = new Color32(0xff, 0x8a, 0x3d, 0xff);
        private static readonly Color32 Outline = new Color32(0x2c, 0x22, 0x40, 0xff);

        // The squad prefab holds the plate as children (built by the Roster builder), so it shows and can be
        // moved in the editor. A squad without them (one put together in code) builds them on Start.
        [SerializeField] private Transform plate;
        [SerializeField] private GameObject bar;
        [SerializeField] private SpriteRenderer[] stars = new SpriteRenderer[0];
        [SerializeField] private SpriteRenderer[] fills = new SpriteRenderer[0];
        // Height of a plate built in code, above the squad's point (the soldiers' feet); soldiers are ~0.6 tall.
        [SerializeField] private float height = 0.8f;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Color labelColor = new Color(1f, 0.86f, 0.4f);
        [SerializeField] private float labelRise = 0.4f;
        [SerializeField] private float labelTime = 1f;

        private static Sprite starSprite;

        private Squad squad;
        private int shownRank;
        private int popIndex = -1;
        private float popStart;

        public bool BarVisible => this.bar != null && this.bar.activeSelf;
        public int StarsShown
        {
            get
            {
                int n = 0;
                foreach (SpriteRenderer star in this.stars) if (star != null && star.enabled) n++;
                return n;
            }
        }

        // 1 = that soldier's share of the health is full, 0 = gone.
        public float SegmentFill(int index) =>
            index >= 0 && index < this.fills.Length ? this.fills[index].transform.localScale.x / SegmentWidth : 0f;

        private void Awake()
        {
            this.squad = GetComponent<Squad>();
        }

        private void OnEnable() => this.squad.RankChanged += OnRankChanged;
        private void OnDisable() => this.squad.RankChanged -= OnRankChanged;

        // Start: the Squad has gathered its soldiers in Awake, so the segment count is known.
        private void Start()
        {
            if (this.plate == null) BuildParts(Mathf.Max(1, this.squad.StartCount), Star, FxShapes.Square);
            this.shownRank = this.squad.Rank;
            Refresh();
        }

        private void LateUpdate()
        {
            if (this.plate != null) Refresh();
        }

        private void Refresh()
        {
            bool alive = !this.squad.IsWiped && this.squad.MaxHp > 0f;
            if (this.plate.gameObject.activeSelf != alive) this.plate.gameObject.SetActive(alive);
            if (!alive) return;

            float health = Mathf.Clamp01(this.squad.Hp / this.squad.MaxHp);
            bool showBar = health < 1f || Hovered();
            if (this.bar.activeSelf != showBar) this.bar.SetActive(showBar);
            for (int i = 0; i < this.fills.Length; i++)
            {
                float share = Mathf.Clamp01(health * this.fills.Length - i);
                this.fills[i].transform.localScale = new Vector3(SegmentWidth * share, BarHeight, 1f);
            }

            float popK = this.popIndex >= 0 ? (Time.time - this.popStart) / PopTime : 1f;
            int rank = this.squad.Rank;
            for (int i = 0; i < this.stars.Length; i++)
            {
                SpriteRenderer star = this.stars[i];
                star.enabled = i < rank;
                // The row stays centred over the bar.
                star.transform.localPosition = new Vector3((i - (rank - 1) * 0.5f) * StarStep, StarLift, 0f);
                float scale = 1f;
                if (i == this.popIndex && popK < 1f) scale = Mathf.Lerp(PopScale, 1f, Ease.OutCubic(popK));
                star.transform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        private bool Hovered()
        {
            Mouse mouse = Mouse.current;
            Camera cam = Camera.main;
            if (mouse == null || cam == null) return false;
            Vector2 point = cam.ScreenToWorldPoint(mouse.position.ReadValue());
            Vector2 d = point - (Vector2)this.transform.position;
            float halfWidth = (this.squad.StartCount - 1) * this.squad.Definition.Spacing * 0.5f + 0.35f;
            return Mathf.Abs(d.x) < halfWidth && d.y > -0.35f && d.y < this.plate.localPosition.y + 0.1f;
        }

        private void OnRankChanged(Squad changed)
        {
            int rank = changed.Rank;
            if (rank > this.shownRank && this.plate != null && !changed.IsWiped)
            {
                this.popIndex = rank - 1;
                this.popStart = Time.time;
                foreach (Soldier soldier in changed.Members)
                {
                    SoldierAnimator anim = soldier.GetComponent<SoldierAnimator>();
                    if (anim != null) anim.PlayRankUp();
                }
                StartCoroutine(FloatLabel($"Cấp {rank}"));
            }
            this.shownRank = rank;
        }

        private IEnumerator FloatLabel(string text)
        {
            var go = new GameObject("Rank Up");
            go.transform.SetParent(this.plate, false);
            Vector3 start = new Vector3(0f, StarLift + 0.22f, 0f);
            go.transform.localPosition = start;
            var label = go.AddComponent<TextMeshPro>();
            if (this.font != null) label.font = this.font;
            label.text = text;
            label.fontSize = 2.2f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(2f, 0.5f);
            // A dark outline, so the label reads on the snow. On an instance of the font material.
            Material material = label.fontMaterial;
            material.EnableKeyword(ShaderUtilities.Keyword_Outline);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.3f);
            material.SetColor(ShaderUtilities.ID_OutlineColor, (Color)Outline);
            label.sortingOrder = SortOrder.HealthBar + 10;

            for (float t = 0f; t < this.labelTime; t += Time.deltaTime)
            {
                float k = t / this.labelTime;
                go.transform.localPosition = start + Vector3.up * this.labelRise * Ease.OutCubic(k);
                Color c = this.labelColor;
                c.a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
                label.color = c;
                yield return null;
            }
            Destroy(go);
        }

        // Makes the plate's children: the health bar (`segments` soldiers) and the star slots, showing rank 1.
        // `star` and `square` are the sprites (assets in the prefab; drawn at runtime otherwise).
        public void BuildParts(int segments, Sprite star, Sprite square)
        {
            this.plate = new GameObject("Squad Plate").transform;
            this.plate.SetParent(this.transform, false);
            this.plate.localPosition = new Vector3(0f, this.height, 0f);

            this.bar = new GameObject("Health").gameObject;
            this.bar.transform.SetParent(this.plate, false);
            float width = segments * SegmentWidth + (segments - 1) * SegmentGap;
            float left = -width * 0.5f;
            Piece("Frame", this.bar.transform, square, left - Border, width + Border * 2f, BarHeight + Border * 2f, Frame, 0);
            this.fills = new SpriteRenderer[segments];
            for (int i = 0; i < segments; i++)
            {
                float x = left + i * (SegmentWidth + SegmentGap);
                Piece("Lost " + (i + 1), this.bar.transform, square, x, SegmentWidth, BarHeight, Lost, 1);
                this.fills[i] = Piece("Soldier " + (i + 1), this.bar.transform, square, x, SegmentWidth, BarHeight, Health, 2);
            }

            this.stars = new SpriteRenderer[SquadDefinition.MaxRank];
            for (int i = 0; i < this.stars.Length; i++)
            {
                var go = new GameObject("Star " + (i + 1));
                go.transform.SetParent(this.plate, false);
                go.transform.localPosition = new Vector3(0f, StarLift, 0f);
                SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = star;
                renderer.sortingOrder = SortOrder.HealthBar + 3;
                renderer.enabled = i == 0;
                this.stars[i] = renderer;
            }
        }

        private static SpriteRenderer Piece(string name, Transform parent, Sprite sprite, float left, float width,
                                            float height, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(left, 0f, 0f);
            go.transform.localScale = new Vector3(width, height, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = SortOrder.HealthBar + order;
            return renderer;
        }

        // A pixel-art rank star: gold, orange on its lower half, a dark outline; about 0.2 wide.
        public static Sprite Star
        {
            get
            {
                if (starSprite != null) return starSprite;
                const int size = 15;
                const float c = (size - 1) * 0.5f, outer = 6.2f, inner = 2.6f;
                // The 10 corners of a five-point star, the top point straight up.
                var corners = new Vector2[10];
                for (int k = 0; k < 10; k++)
                {
                    float angle = Mathf.PI * 0.5f + k * Mathf.PI / 5f;
                    float r = k % 2 == 0 ? outer : inner;
                    corners[k] = new Vector2(c + Mathf.Cos(angle) * r, c - 0.4f + Mathf.Sin(angle) * r);
                }
                bool Fill(int x, int y)
                {
                    if (x < 0 || y < 0 || x >= size || y >= size) return false;
                    var p = new Vector2(x, y);
                    bool inside = false;
                    for (int a = 0, b = corners.Length - 1; a < corners.Length; b = a++)
                    {
                        Vector2 u = corners[a], v = corners[b];
                        if ((u.y > p.y) != (v.y > p.y) && p.x < (v.x - u.x) * (p.y - u.y) / (v.y - u.y) + u.x) inside = !inside;
                    }
                    return inside;
                }
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        Color32 col = new Color32(0, 0, 0, 0);
                        if (Fill(x, y)) col = y < c - 1f ? Shade : Gold;
                        else
                        {
                            for (int dy = -1; dy <= 1 && col.a == 0; dy++)
                                for (int dx = -1; dx <= 1 && col.a == 0; dx++)
                                    if (Fill(x + dx, y + dy)) col = Outline;
                        }
                        pixels[y * size + x] = col;
                    }
                }
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Point,
                };
                texture.SetPixels32(pixels);
                texture.Apply();
                starSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 72f);
                starSprite.name = "Rank Star";
                return starSprite;
            }
        }
    }
}
