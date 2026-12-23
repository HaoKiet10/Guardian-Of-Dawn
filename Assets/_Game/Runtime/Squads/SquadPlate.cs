using System.Collections;
using TMPro;
using UnityEngine;

namespace GuardianOfDawn
{
    // A squad's rank up on the map: the soldiers glow gold and "Cấp N" floats up over them. The rank itself shows
    // on the HUD card and in how they look, not over their heads. Presentation only: it reads the Squad.
    [RequireComponent(typeof(Squad))]
    public class SquadPlate : MonoBehaviour
    {
        private const float LabelLift = 0.37f;

        private static readonly Color32 Outline = new Color32(0x2c, 0x22, 0x40, 0xff);

        // The point the label rises from: a child of the squad prefab, or made on Start for a squad put together in code.
        [SerializeField] private Transform plate;
        // Height of a plate built in code, above the squad's point (the soldiers' feet); soldiers are ~0.6 tall.
        [SerializeField] private float height = 0.8f;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Color labelColor = new Color(1f, 0.86f, 0.4f);
        [SerializeField] private float labelRise = 0.4f;
        [SerializeField] private float labelTime = 1f;

        private Squad squad;
        public TMP_FontAsset Font => this.font;
        private int shownRank;

        private void Awake()
        {
            this.squad = GetComponent<Squad>();
        }

        private void OnEnable() => this.squad.RankChanged += OnRankChanged;
        private void OnDisable() => this.squad.RankChanged -= OnRankChanged;

        private void Start()
        {
            if (this.plate == null) BuildParts();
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

            // Over the tallest head in the row, so the label never covers a face.
            float top = this.height;
            foreach (Soldier soldier in this.squad.Members)
            {
                if (soldier == null || soldier.IsAway || soldier.Animator == null || soldier.Animator.Look == null) continue;
                top = Mathf.Max(top, soldier.transform.position.y - this.transform.position.y + soldier.Animator.HeadHeight + 0.08f);
            }
            this.plate.localPosition = new Vector3(0f, Mathf.MoveTowards(this.plate.localPosition.y, top, 2f * Time.deltaTime), 0f);
        }

        private void OnRankChanged(Squad changed)
        {
            int rank = changed.Rank;
            if (rank > this.shownRank && this.plate != null && !changed.IsWiped)
            {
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
            Vector3 start = new Vector3(0f, LabelLift, 0f);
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

        // Makes the plate: the point the label rises from.
        public void BuildParts()
        {
            this.plate = new GameObject("Squad Plate").transform;
            this.plate.SetParent(this.transform, false);
            this.plate.localPosition = new Vector3(0f, this.height, 0f);
        }
    }
}
