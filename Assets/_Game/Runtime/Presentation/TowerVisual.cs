using System;
using UnityEngine;

namespace GuardianOfDawn
{
    // Draws a structure with the tower art instead of the placeholder shape: the base of the current tier,
    // and for towers with a turning head, the head row that faces the wax it would shoot. Also draws a short
    // tracer line for every shot so the player can see who is firing at what.
    // Sheet layout is the one in Assets/Art/Towers/README.md: head rows are S, SE, E, NE, N.
    public class TowerVisual : MonoBehaviour
    {
        [Serializable]
        public class TierArt
        {
            public Sprite[] baseIdle = new Sprite[0];
            // Row after row, headColumns sprites in each. Empty for towers without a head.
            public Sprite[] headIdle = new Sprite[0];
            [Min(1)] public int headColumns = 2;
        }

        [SerializeField] private SpriteRenderer baseRenderer;
        [SerializeField] private SpriteRenderer headRenderer;
        [SerializeField] private TierArt[] tiers = new TierArt[0];
        [SerializeField, Min(0.1f)] private float framesPerSecond = 3f;
        // Ground depth is drawn at 72% in the tower art, so angles are stretched back before picking a row.
        [SerializeField, Range(0.1f, 1f)] private float groundSquash = 0.72f;
        [SerializeField] private bool drawTracer = true;
        [SerializeField] private Color tracerColor = new Color(1f, 0.85f, 0.4f, 1f);
        [SerializeField] private Vector2 muzzleOffset = new Vector2(0f, 0.3f);

        private Structure structure;
        private int headRow = 2;
        private bool headFlip;

        private void Awake()
        {
            this.structure = GetComponent<Structure>();
        }

        private void OnEnable()
        {
            if (this.structure != null) this.structure.Acted += OnActed;
        }

        private void OnDisable()
        {
            if (this.structure != null) this.structure.Acted -= OnActed;
        }

        private void LateUpdate()
        {
            if (this.tiers.Length == 0) return;

            TierArt art = this.tiers[Mathf.Min(this.structure.Tier, this.tiers.Length - 1)];
            int frame = Mathf.FloorToInt(Time.time * this.framesPerSecond);
            if (art.baseIdle.Length > 0)
            {
                this.baseRenderer.sprite = art.baseIdle[frame % art.baseIdle.Length];
            }
            int order = SortOrder.ForY(this.transform.position.y);
            this.baseRenderer.sortingOrder = order;

            if (this.headRenderer == null) return;

            bool hasHead = art.headIdle.Length > 0;
            this.headRenderer.enabled = hasHead;
            if (!hasHead) return;

            if (this.structure.IsActive)
            {
                Wax target = TargetSelector.ClosestToWall(this.transform.position, this.structure.Range);
                if (target != null) Aim(target.transform.position - this.transform.position);
            }
            int index = this.headRow * art.headColumns + frame % art.headColumns;
            this.headRenderer.sprite = art.headIdle[Mathf.Min(index, art.headIdle.Length - 1)];
            this.headRenderer.flipX = this.headFlip;
            this.headRenderer.sortingOrder = order + 1;
        }

        // Rows: 0 = S (toward the camera), 1 = SE, 2 = E, 3 = NE, 4 = N. West-facing rows are the east ones flipped.
        private void Aim(Vector2 direction)
        {
            float angle = Mathf.Atan2(direction.y / this.groundSquash, direction.x) * Mathf.Rad2Deg;
            int step = Mathf.RoundToInt(angle / 45f);
            if (step > 4) step -= 8;
            if (step <= -4) step += 8;

            this.headFlip = Mathf.Abs(step) > 2;
            if (this.headFlip) step = step > 0 ? 4 - step : -4 - step;
            this.headRow = step + 2;
        }

        private void OnActed(Structure acted, Wax target)
        {
            if (!this.drawTracer || target == null) return;
            ShotTracer.Draw((Vector2)this.transform.position + this.muzzleOffset, target.transform.position, this.tracerColor);
        }
    }
}
