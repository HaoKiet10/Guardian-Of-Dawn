using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // A tower strengthened by Dựng khẩn cấp: a warm outline that follows its shape, soft light at its foot and thin
    // streaks rising behind it, for as long as the strength lasts. Presentation only.
    public class TowerPower : MonoBehaviour
    {
        private const int Around = 12;

        private static readonly Color Line = new Color32(0xff, 0xe2, 0x7a, 0xff);
        private static readonly Color Warm = new Color32(0xff, 0x9a, 0x3c, 0xff);
        private static readonly Color Sun = new Color32(0xff, 0xd6, 0x5a, 0xff);

        private Structure structure;
        private TowerVisual visual;
        private Material line;
        private Material haze;
        private FxCanvas canvas;
        private readonly List<SpriteRenderer> bases = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> heads = new List<SpriteRenderer>();
        private float shown;

        public static void Show(Structure structure)
        {
            TowerVisual visual = structure.GetComponent<TowerVisual>();
            if (visual == null || visual.Base == null || structure.GetComponentInChildren<TowerPower>() != null) return;
            Shader shader = null;
            foreach (Squad squad in Squad.All)
                foreach (Soldier soldier in squad.Members)
                    if (shader == null && soldier.Animator != null && soldier.Animator.Look != null && soldier.Animator.Look.Effects != null) shader = soldier.Animator.Look.Effects.SpriteLight;
            if (shader == null) return;
            var go = new GameObject("Power");
            go.transform.SetParent(structure.transform, false);
            var power = go.AddComponent<TowerPower>();
            power.structure = structure;
            power.visual = visual;
            power.line = Light(shader, Line);
            power.haze = Light(shader, Warm);
            power.canvas = FxCanvas.Make("Power Light", null, 0);
            for (int i = 0; i < Around * 2; i++)
            {
                power.bases.Add(power.Copy(i));
                if (visual.Head != null) power.heads.Add(power.Copy(i));
            }
        }

        private static Material Light(Shader shader, Color color)
        {
            var material = new Material(shader);
            material.SetColor("_Tint", color);
            return material;
        }

        private SpriteRenderer Copy(int i)
        {
            var copy = new GameObject("Outline").AddComponent<SpriteRenderer>();
            copy.transform.SetParent(this.transform, false);
            copy.sharedMaterial = i < Around ? this.haze : this.line;
            return copy;
        }

        private void OnDestroy()
        {
            if (this.canvas != null) Destroy(this.canvas.gameObject);
            Destroy(this.line);
            Destroy(this.haze);
        }

        // After the tower has drawn itself for the frame.
        private void LateUpdate()
        {
            if (!this.structure.IsPowered)
            {
                Destroy(this.gameObject);
                return;
            }
            this.shown = Mathf.MoveTowards(this.shown, 1f, Time.deltaTime / 0.4f);
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
            this.haze.SetFloat("_Fade", this.shown * (0.09f + 0.05f * beat));
            this.line.SetFloat("_Fade", this.shown);
            Follow(this.bases, this.visual.Base);
            if (this.visual.Head != null) Follow(this.heads, this.visual.Head);
            DrawLight(beat);
        }

        private void Follow(List<SpriteRenderer> copies, SpriteRenderer from)
        {
            for (int i = 0; i < copies.Count; i++)
            {
                SpriteRenderer copy = copies[i];
                copy.enabled = from.enabled && from.sprite != null;
                if (!copy.enabled) continue;
                copy.sprite = from.sprite;
                copy.flipX = from.flipX;
                float a = i * Mathf.PI * 2f / Around, far = i < Around ? 0.07f : 0.026f;
                Transform own = copy.transform, theirs = from.transform;
                own.position = theirs.position + new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * far;
                own.rotation = theirs.rotation;
                Vector3 parent = this.transform.lossyScale;
                own.localScale = new Vector3(theirs.lossyScale.x / parent.x, theirs.lossyScale.y / parent.y, 1f);
                copy.sortingOrder = this.visual.Base.sortingOrder - (i < Around ? 2 : 1);
            }
        }

        private void DrawLight(float beat)
        {
            FxCanvas c = this.canvas;
            Vector2 foot = this.structure.transform.position;
            c.Order = this.visual.Base.sortingOrder - 3;
            c.Clear();
            c.Glow(foot + Vector2.up * 0.05f, 0.95f, 0.5f, FxCanvas.Fade(Sun, this.shown * (0.6f + 0.15f * beat)));
            for (int i = 0; i < 9; i++)
            {
                float k = Mathf.Repeat(Time.time * (0.7f + 0.05f * i % 0.4f) + i * 0.37f, 1f), show = Mathf.Sin(k * Mathf.PI);
                Vector2 low = foot + new Vector2((i - 4) * 0.125f, 0.2f + k * 0.75f);
                float length = (0.3f + 0.03f * i) * show;
                c.Quad(low, low + new Vector2(0.014f, length * 0.3f), low + Vector2.up * length, low + new Vector2(-0.014f, length * 0.3f),
                       FxCanvas.Fade(Sun, 0f), FxCanvas.Fade(i % 2 == 0 ? Line : Warm, this.shown * show), FxCanvas.Fade(Line, 0f), FxCanvas.Fade(i % 2 == 0 ? Line : Warm, this.shown * show));
            }
            c.Apply();
        }
    }
}
