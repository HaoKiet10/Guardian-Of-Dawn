using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GuardianOfDawn.Editor
{
    // Drag squad spots in the Scene view (GDD 4.6). The spots live in the level asset (LevelDefinition.SquadSpots).
    // Their handles show while that asset, the scene's Level, the Squad Posts group or one of its posts is
    // selected, with the box a squad takes up and the spot's kind and number (the order new squads take them).
    // Dragging a handle moves the spot in the asset and the matching SquadPost in the open scene, both undoable;
    // moving a post with the usual Move tool writes back to the asset too. Deleting a post in the scene removes
    // its spot from the asset and duplicating one (Ctrl+D) adds a spot after it; the posts are renumbered and the
    // Level's post list follows. Adding or removing spots in the asset's inspector instead needs the scene
    // rebuilt (LevelSceneBuilder) to add or remove the posts.
    [InitializeOnLoad]
    internal static class SquadSpotHandles
    {
        private static readonly Color WallColor = new Color(1f, 0.35f, 0.9f);
        private static readonly Color RoadColor = new Color(0.35f, 1f, 0.45f);
        private static readonly Color SupportColor = new Color(0.35f, 0.8f, 1f);
        // The box a squad takes up around its feet: 1.3 wide, from 0.3 below the feet to 0.9 above.
        private static readonly Vector2 FootprintSize = new Vector2(1.3f, 1.2f);
        private const float FootprintBelow = 0.3f;
        private const float HandleSize = 0.22f;
        // Dragged spots land on this grid, in map units.
        private const float Snap = 0.05f;

        private static readonly Dictionary<string, MapLayout> Layouts = new Dictionary<string, MapLayout>();
        private static readonly Dictionary<Color, GUIStyle> Styles = new Dictionary<Color, GUIStyle>();

        static SquadSpotHandles()
        {
            SceneView.duringSceneGui += OnSceneGui;
            EditorApplication.hierarchyChanged += SyncFromHierarchy;
            Undo.undoRedoPerformed += SyncFromHierarchy;
        }

        // The scene's posts are the truth for which spots exist: when one was deleted or duplicated, rewrite the
        // asset's spots and the Level's post list from the posts now in the scene, in hierarchy order.
        private static void SyncFromHierarchy()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            LevelRun run = Object.FindAnyObjectByType<LevelRun>();
            LevelDefinition level = run != null ? run.Definition : null;
            if (level == null) return;

            List<SquadPost> scene = PostsInScene(run);
            IReadOnlyList<SquadPost> listed = run.SquadPosts;
            LevelDefinition.SquadSpot[] spots = level.SquadSpots ?? new LevelDefinition.SquadSpot[0];
            bool same = listed.Count == scene.Count && spots.Length == scene.Count;
            for (int i = 0; same && i < scene.Count; i++) same = listed[i] == scene[i];
            if (same) return;
            // A scene with no posts at all while the asset has spots is not one to empty the asset from (e.g. a
            // scene built before squads existed): rebuild it instead.
            if (scene.Count == 0 && listed.Count == 0) return;

            Undo.RecordObject(level, "Change Squad Spots");
            Undo.RecordObject(run, "Change Squad Spots");
            var newSpots = new LevelDefinition.SquadSpot[scene.Count];
            for (int i = 0; i < scene.Count; i++)
            {
                newSpots[i] = new LevelDefinition.SquadSpot { kind = scene[i].Kind, position = scene[i].transform.position };
            }
            var levelSo = new SerializedObject(level);
            SerializedProperty spotsProp = levelSo.FindProperty("squadSpots");
            spotsProp.arraySize = newSpots.Length;
            for (int i = 0; i < newSpots.Length; i++)
            {
                SerializedProperty element = spotsProp.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("kind").enumValueIndex = (int)newSpots[i].kind;
                element.FindPropertyRelative("position").vector2Value = newSpots[i].position;
            }
            levelSo.ApplyModifiedProperties();

            var runSo = new SerializedObject(run);
            SerializedProperty postsProp = runSo.FindProperty("squadPosts");
            postsProp.arraySize = scene.Count;
            for (int i = 0; i < scene.Count; i++) postsProp.GetArrayElementAtIndex(i).objectReferenceValue = scene[i];
            runSo.ApplyModifiedProperties();

            PushToScene(level, scene);
            EditorUtility.SetDirty(level);
            Debug.Log($"SquadSpotHandles: {level.name} now has {scene.Count} squad spots (was {spots.Length}).");
        }

        // The scene's posts: the Squad Posts group's children in order, then any post elsewhere in the scene.
        private static List<SquadPost> PostsInScene(LevelRun run)
        {
            var posts = new List<SquadPost>();
            foreach (GameObject root in run.gameObject.scene.GetRootGameObjects())
            {
                foreach (Transform group in root.GetComponentsInChildren<Transform>(true))
                {
                    if (group.name != LevelSceneBuilder.SquadPostsRoot) continue;
                    foreach (Transform child in group)
                    {
                        SquadPost post = child.GetComponent<SquadPost>();
                        if (post != null) posts.Add(post);
                    }
                }
            }
            foreach (GameObject root in run.gameObject.scene.GetRootGameObjects())
            {
                foreach (SquadPost post in root.GetComponentsInChildren<SquadPost>(true))
                {
                    if (!posts.Contains(post)) posts.Add(post);
                }
            }
            return posts;
        }

        private static void OnSceneGui(SceneView view)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            LevelRun run = Object.FindAnyObjectByType<LevelRun>();
            LevelDefinition level = SelectedLevel(run, out SquadPost selectedPost);
            if (level == null || level.SquadSpots == null) return;

            LevelDefinition.SquadSpot[] spots = level.SquadSpots;
            IReadOnlyList<SquadPost> posts = run != null && run.Definition == level ? run.SquadPosts : null;
            bool inStep = posts != null && posts.Count == spots.Length;

            // A post moved with the usual tools: the asset follows it.
            if (inStep && selectedPost != null) PullFromScene(level, posts);

            // Boxes first, then labels, then handles: a box drawn right after another spot's label and handle
            // could fail to show (seen on the third spot), so the GL drawing is kept apart from the GUI drawing.
            for (int i = 0; i < spots.Length; i++) DrawFootprint(spots[i].position, ColorOf(spots[i].kind));
            for (int i = 0; i < spots.Length; i++)
            {
                Color color = ColorOf(spots[i].kind);
                Handles.Label((Vector3)spots[i].position + new Vector3(-FootprintSize.x * 0.5f, FootprintSize.y - FootprintBelow + 0.25f),
                              spots[i].kind + " " + (i + 1), StyleFor(color));
            }
            for (int i = 0; i < spots.Length; i++)
            {
                LevelDefinition.SquadSpot spot = spots[i];
                Color color = ColorOf(spot.kind);
                Vector3 at = spot.position;

                EditorGUI.BeginChangeCheck();
                Handles.color = color;
                Vector3 moved = Handles.FreeMoveHandle(at, HandleSize, Vector3.zero, Handles.CircleHandleCap);
                if (!EditorGUI.EndChangeCheck()) continue;
                Undo.RecordObject(level, "Move Squad Spot");
                spot.position = new Vector2(Mathf.Round(moved.x / Snap) * Snap, Mathf.Round(moved.y / Snap) * Snap);
                EditorUtility.SetDirty(level);
            }

            if (inStep) PushToScene(level, posts);
            else if (posts != null)
            {
                Handles.BeginGUI();
                GUI.Label(new Rect(10f, 10f, 520f, 22f),
                    $"{spots.Length} squad spots in {level.name}, {posts.Count} posts in the scene: rebuild the scene to match",
                    StyleFor(new Color(1f, 0.55f, 0.4f)));
                Handles.EndGUI();
            }
        }

        // The level whose spots to show: the selected level asset, or the open scene's level when its Level,
        // the Squad Posts group or a post is selected.
        private static LevelDefinition SelectedLevel(LevelRun run, out SquadPost selectedPost)
        {
            selectedPost = null;
            if (Selection.activeObject is LevelDefinition asset) return asset;
            GameObject selected = Selection.activeGameObject;
            if (selected == null || run == null) return null;
            selectedPost = selected.GetComponent<SquadPost>();
            bool ours = selectedPost != null || selected.GetComponent<LevelRun>() != null
                        || selected.name == LevelSceneBuilder.SquadPostsRoot;
            return ours ? run.Definition : null;
        }

        private static void PullFromScene(LevelDefinition level, IReadOnlyList<SquadPost> posts)
        {
            LevelDefinition.SquadSpot[] spots = level.SquadSpots;
            for (int i = 0; i < spots.Length; i++)
            {
                if (posts[i] == null) continue;
                Vector2 scene = posts[i].transform.position;
                if (scene == spots[i].position) continue;
                Undo.RecordObject(level, "Move Squad Spot");
                spots[i].position = scene;
                EditorUtility.SetDirty(level);
            }
        }

        // Keeps the scene's posts where the asset says, with the same kind, name and next-to-the-wall flag.
        private static void PushToScene(LevelDefinition level, IReadOnlyList<SquadPost> posts)
        {
            LevelDefinition.SquadSpot[] spots = level.SquadSpots;
            for (int i = 0; i < spots.Length && i < posts.Count; i++)
            {
                SquadPost post = posts[i];
                if (post == null) continue;
                LevelDefinition.SquadSpot spot = spots[i];
                string name = LevelSceneBuilder.SquadPostName(spot.kind, i);
                bool moved = (Vector2)post.transform.position != spot.position;
                if (!moved && post.Kind == spot.kind && post.gameObject.name == name) continue;

                Undo.RecordObject(post.transform, "Move Squad Spot");
                post.transform.position = spot.position;
                Undo.RecordObject(post.gameObject, "Move Squad Spot");
                post.gameObject.name = name;
                var so = new SerializedObject(post);
                so.FindProperty("kind").enumValueIndex = (int)spot.kind;
                MapLayout layout = LayoutOf(level);
                if (layout != null) so.FindProperty("nearWall").boolValue = LevelSceneBuilder.NearWall(layout, spot.position);
                so.ApplyModifiedProperties();
            }
        }

        private static MapLayout LayoutOf(LevelDefinition level)
        {
            if (string.IsNullOrEmpty(level.MapFolder)) return null;
            if (!Layouts.TryGetValue(level.MapFolder, out MapLayout layout))
            {
                try { layout = MapLayout.Load(level.MapFolder); }
                catch (System.Exception e) { Debug.LogWarning("SquadSpotHandles: can't read the layout in " + level.MapFolder + ": " + e.Message); }
                Layouts[level.MapFolder] = layout;
            }
            return layout;
        }

        private static void DrawFootprint(Vector3 feet, Color color)
        {
            var box = new Rect(feet.x - FootprintSize.x * 0.5f, feet.y - FootprintBelow, FootprintSize.x, FootprintSize.y);
            Handles.DrawSolidRectangleWithOutline(box, new Color(color.r, color.g, color.b, 0.12f), color);
        }

        private static Color ColorOf(SquadPostKind kind) =>
            kind == SquadPostKind.Wall ? WallColor : kind == SquadPostKind.Support ? SupportColor : RoadColor;

        private static GUIStyle StyleFor(Color color)
        {
            if (!Styles.TryGetValue(color, out GUIStyle style))
            {
                style = new GUIStyle(EditorStyles.boldLabel);
                style.normal.textColor = color;
                Styles[color] = style;
            }
            return style;
        }
    }
}
