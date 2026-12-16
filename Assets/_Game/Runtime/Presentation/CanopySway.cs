using UnityEngine;

namespace GuardianOfDawn
{
    // Puts the wind into a map's painted tree canopies: gives the background the CanopySway material and feeds it
    // the mask, the map size and a clock. Unscaled time, so the trees keep their calm pace when the game is sped up
    // and keep swaying behind the pause menu. Presentation only.
    [RequireComponent(typeof(SpriteRenderer))]
    public class CanopySway : MonoBehaviour
    {
        [SerializeField] private Texture2D mask;
        [SerializeField] private Vector2 mapSize = new Vector2(20f, 12f);
        // How far the canopies move, as a share of the map width.
        [SerializeField, Range(0f, 0.004f)] private float sway = 0.0011f;

        private SpriteRenderer spriteRenderer;
        private MaterialPropertyBlock block;

        private void Awake()
        {
            this.spriteRenderer = GetComponent<SpriteRenderer>();
            this.block = new MaterialPropertyBlock();
        }

        private void Update()
        {
            if (this.mask == null) return;
            this.spriteRenderer.GetPropertyBlock(this.block);
            this.block.SetTexture("_MaskTex", this.mask);
            this.block.SetVector("_MapSize", new Vector4(this.mapSize.x, this.mapSize.y, 0f, 0f));
            this.block.SetFloat("_Sway", this.sway);
            this.block.SetFloat("_Clock", Time.unscaledTime);
            this.spriteRenderer.SetPropertyBlock(this.block);
        }
    }
}
