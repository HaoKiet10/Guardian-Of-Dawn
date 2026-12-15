using UnityEditor;
using UnityEngine;

namespace GuardianOfDawn.Editor
{
    // Place the Warden's shields by hand in the Scene view (LevelDefinition.WallShields). They show while the
    // level asset, the scene's Level or its Wall is selected: an outline of each shield as it will be drawn,
    // a dot on its foot to drag it, a ring to turn it, and an arrow button that flips which way it faces.
    // Everything is undoable. Add or remove shields in the level asset's inspector (Wall Shields).
    [InitializeOnLoad]
    internal static class WallShieldHandles
    {
        private const string WardenPrefab = "Assets/_Game/Prefabs/Squads/Warden Squad.prefab";
        private static readonly Color ShieldColor = new Color(1f, 0.78f, 0.2f);
        // The panel inside its effect cell, as shares of the cell (measured on vfx_warden_hold).
        private static readonly Vector2 PanelSize = new Vector2(0.5f, 0.78f);
        private const float PanelBottom = 0.12f;
        private const float HandleSize = 0.2f;
        private const float Snap = 0.05f;

        private static GUIStyle style;

        static WallShieldHandles()
        {
            SceneView.duringSceneGui += OnSceneGui;
        }

        private static void OnSceneGui(SceneView view)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            LevelDefinition level = SelectedLevel();
            if (level == null || level.WallShields == null || level.WallShields.Length == 0) return;

            HoldSkill skill = AssetDatabase.LoadAssetAtPath<GameObject>(WardenPrefab)?.GetComponent<HoldSkill>();
            float effectScale = skill != null ? skill.EffectScale : 2.2f;
            float footHeight = skill != null ? skill.FootHeight : 0.38f;
            LevelDefinition.WallShield[] shields = level.WallShields;

            // Outlines first, then labels and handles (GL drawing kept apart from GUI drawing).
            for (int i = 0; i < shields.Length; i++)
            {
                if (shields[i] != null) DrawOutline(shields[i], effectScale, footHeight);
            }
            for (int i = 0; i < shields.Length; i++)
            {
                LevelDefinition.WallShield shield = shields[i];
                if (shield == null) continue;
                float size = effectScale * shield.scale;
                Vector3 centre = HoldSkill.Centre(shield, effectScale, footHeight);
                Quaternion turn = Quaternion.Euler(0f, 0f, shield.angle);
                Vector3 top = centre + turn * new Vector3(-PanelSize.x * 0.5f * size, (PanelSize.y + PanelBottom - 0.5f) * size + 0.3f);
                Handles.Label(top, "Shield " + (i + 1), Style);

                Handles.color = ShieldColor;
                // Drag the foot.
                EditorGUI.BeginChangeCheck();
                Vector3 moved = Handles.FreeMoveHandle((Vector3)shield.position, HandleSize, Vector3.zero, Handles.CircleHandleCap);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(level, "Move Wall Shield");
                    shield.position = new Vector2(Mathf.Round(moved.x / Snap) * Snap, Mathf.Round(moved.y / Snap) * Snap);
                    EditorUtility.SetDirty(level);
                }

                // Turn it with the ring around its middle.
                EditorGUI.BeginChangeCheck();
                Quaternion turned = Handles.Disc(turn, centre, Vector3.forward, size * 0.35f, false, 5f);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(level, "Turn Wall Shield");
                    float angle = Mathf.DeltaAngle(0f, turned.eulerAngles.z);
                    shield.angle = Mathf.Clamp(Mathf.Round(angle), -90f, 90f);
                    EditorUtility.SetDirty(level);
                }

                // Flip which way it faces.
                Vector3 side = centre + turn * new Vector3((shield.faceRight ? 1f : -1f) * (PanelSize.x * 0.5f * size + 0.3f), 0f);
                Handles.Label(side + new Vector3(-0.1f, 0.15f), shield.faceRight ? "▶" : "◀", Style);
                if (Handles.Button(side, Quaternion.identity, HandleSize, HandleSize, Handles.RectangleHandleCap))
                {
                    Undo.RecordObject(level, "Flip Wall Shield");
                    shield.faceRight = !shield.faceRight;
                    EditorUtility.SetDirty(level);
                }
            }
        }

        private static void DrawOutline(LevelDefinition.WallShield shield, float effectScale, float footHeight)
        {
            float size = effectScale * shield.scale;
            Vector3 centre = HoldSkill.Centre(shield, effectScale, footHeight);
            Quaternion turn = Quaternion.Euler(0f, 0f, shield.angle);
            float bottom = (PanelBottom - 0.5f) * size;
            float topY = bottom + PanelSize.y * size;
            float half = PanelSize.x * 0.5f * size;
            var corners = new Vector3[]
            {
                centre + turn * new Vector3(-half, bottom), centre + turn * new Vector3(-half, topY),
                centre + turn * new Vector3(half, topY), centre + turn * new Vector3(half, bottom),
            };
            Handles.DrawSolidRectangleWithOutline(corners, new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b, 0.15f), ShieldColor);
        }

        // The selected level asset, or the open scene's level when its Level or Wall is selected.
        private static LevelDefinition SelectedLevel()
        {
            if (Selection.activeObject is LevelDefinition asset) return asset;
            GameObject selected = Selection.activeGameObject;
            if (selected == null) return null;
            if (selected.GetComponent<LevelRun>() == null && selected.GetComponentInParent<Wall>() == null) return null;
            LevelRun run = Object.FindAnyObjectByType<LevelRun>();
            return run != null ? run.Definition : null;
        }

        private static GUIStyle Style
        {
            get
            {
                if (style == null)
                {
                    style = new GUIStyle(EditorStyles.boldLabel);
                    style.normal.textColor = ShieldColor;
                }
                return style;
            }
        }
    }
}
