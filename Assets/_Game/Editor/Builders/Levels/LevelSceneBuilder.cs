using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static GuardianOfDawn.Editor.UiKit;

namespace GuardianOfDawn.Editor
{
    // Builds the playable scene of a level from its LevelDefinition and the map folder it names:
    // the map layers, routes, foundations and wall read from the map's layout.json, the level logic
    // (LevelRun, MapView, PlotSelector) and the HUD. Works for any map under Assets/Art/Maps.
    //
    // The scene goes to Assets/Scenes/<MapFolder>/<MapFolder>.unity and is rebuilt from scratch every run,
    // so change the layout through the map's layout.json or this builder, not by hand in the scene.
    // The LevelDefinition asset (days, structures, wall) is only read, so numbers tuned by hand are kept.
    //
    // Menus: Guardian Of Dawn > Levels > ..., or right-click a LevelDefinition / map folder in the Project window.
    public static class LevelSceneBuilder
    {
        private const string LevelDataFolder = "Assets/_Game/Data/Levels";
        // Half strength, the night look MapView starts the level with. At full strength the tint would hide
        // the whole map in the Scene view, where MapView does not run.
        private static readonly Color NightTint = new Color32(0x0a, 0x12, 0x38, 0x80);

        // ---------- menus ----------

        [MenuItem("Guardian Of Dawn/Levels/Build Selected Level Scene")]
        [MenuItem("Assets/Guardian Of Dawn/Build Level Scene")]
        private static void BuildSelected()
        {
            Build((LevelDefinition)Selection.activeObject);
        }

        [MenuItem("Guardian Of Dawn/Levels/Build Selected Level Scene", true)]
        [MenuItem("Assets/Guardian Of Dawn/Build Level Scene", true)]
        private static bool CanBuildSelected() => Selection.activeObject is LevelDefinition;

        [MenuItem("Guardian Of Dawn/Levels/Build All Level Scenes")]
        public static void BuildAll()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:LevelDefinition", new[] { LevelDataFolder }))
            {
                Build(AssetDatabase.LoadAssetAtPath<LevelDefinition>(AssetDatabase.GUIDToAssetPath(guid)));
            }
        }

        [MenuItem("Guardian Of Dawn/Levels/New Level From Selected Map Folder")]
        [MenuItem("Assets/Guardian Of Dawn/New Level From This Map")]
        private static void NewFromSelectedFolder()
        {
            LevelDefinition level = LevelSeeds.CreateFromMapFolder(SelectedMapFolder());
            if (level != null) Build(level);
        }

        // Batch mode: -executeMethod GuardianOfDawn.Editor.LevelSceneBuilder.NewFromMapFolderArg -mapFolder Assets/Art/Maps/Observatory
        public static void NewFromMapFolderArg()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int index = System.Array.IndexOf(args, "-mapFolder");
            if (index < 0 || index + 1 >= args.Length) throw new System.ArgumentException("LevelSceneBuilder: pass -mapFolder Assets/Art/Maps/<Map>");
            LevelDefinition level = LevelSeeds.CreateFromMapFolder(args[index + 1]);
            if (level != null) Build(level);
        }

        [MenuItem("Guardian Of Dawn/Levels/New Level From Selected Map Folder", true)]
        [MenuItem("Assets/Guardian Of Dawn/New Level From This Map", true)]
        private static bool CanCreateFromSelectedFolder()
        {
            string folder = SelectedMapFolder();
            return folder != null && Directory.GetFiles(folder, "*_layout.json").Length == 1;
        }

        private static string SelectedMapFolder()
        {
            string path = Selection.activeObject != null ? AssetDatabase.GetAssetPath(Selection.activeObject) : null;
            return !string.IsNullOrEmpty(path) && AssetDatabase.IsValidFolder(path) ? path : null;
        }

        // ---------- build ----------

        public static string ScenePathFor(string mapFolder)
        {
            string name = Path.GetFileName(mapFolder.TrimEnd('/'));
            return "Assets/Scenes/" + name + "/" + name + ".unity";
        }

        public static void Build(LevelDefinition level)
        {
            // A tutorial shares its map's scene: LevelRun swaps it in at runtime (LevelDefinition.TutorialLevel).
            // Building it would overwrite the real map's scene with the tutorial's numbers.
            if (level != null && level.IsGuided)
            {
                Debug.Log("LevelSceneBuilder: " + level.name + " is a tutorial; it plays in its map's scene, so build that map instead", level);
                return;
            }
            if (!EnsureTextMeshPro("LevelSceneBuilder")) return;
            if (string.IsNullOrEmpty(level.MapFolder) || !AssetDatabase.IsValidFolder(level.MapFolder))
            {
                Debug.LogError("LevelSceneBuilder: set Map Folder on " + level.name + " to a folder under Assets/Art/Maps", level);
                return;
            }

            MapLayout layout = MapLayout.Load(level.MapFolder);
            string scenePath = ScenePathFor(level.MapFolder);
            if (OtherSceneIsDirty(scenePath) && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string levelPath = AssetDatabase.GetAssetPath(level);
            PrepareUi();
            LevelArtBuilder.BuildAll();
            LevelSeeds.RefreshBuildOptions(level);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Opening a new scene unloads assets nothing refers to yet, so fetch the ones made above again.
            level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(levelPath);
            Wax waxPrefab = LevelArtBuilder.LoadWaxPrefab();
            PrepareUi();

            Camera camera = BuildCamera(layout.Size);
            BuildEventSystem();
            BuildLight();
            SpriteRenderer[] wallLayers = BuildMap(layout, out SpriteRenderer nightTint);
            Wall wall = BuildWall(level, layout.WallCenter);
            WaxPath[] routes = BuildRoutes(layout, wall);
            BuildPlot[] plots = BuildPlots(layout);
            SquadPost[] posts = BuildSquadPosts(level, layout);

            var levelGo = new GameObject("Level");
            // Runs the day's storm on maps that have storms (LevelDefinition.StormChance); idle elsewhere.
            var storm = levelGo.AddComponent<SolarStorm>();
            var run = levelGo.AddComponent<LevelRun>();
            Set(run, so =>
            {
                so.FindProperty("storm").objectReferenceValue = storm;
                so.FindProperty("definition").objectReferenceValue = level;
                so.FindProperty("waxPrefab").objectReferenceValue = waxPrefab;
                so.FindProperty("wall").objectReferenceValue = wall;
                SetArray(so.FindProperty("routes"), routes);
                SetArray(so.FindProperty("plots"), plots);
                SetArray(so.FindProperty("squadPosts"), posts);
                // Squads do not carry over between maps: every map starts with none and they are trained again.
                so.FindProperty("useRoster").boolValue = false;
                SetArray(so.FindProperty("squadPrefabs"), posts.Length > 0 ? LoadSquadPrefabs() : new Squad[0]);
            });
            var view = levelGo.AddComponent<MapView>();
            Set(view, so =>
            {
                so.FindProperty("run").objectReferenceValue = run;
                so.FindProperty("mapCamera").objectReferenceValue = camera;
                so.FindProperty("mapSize").vector2Value = layout.Size;
                so.FindProperty("nightTint").objectReferenceValue = nightTint;
                SetArray(so.FindProperty("wallLayers"), wallLayers);
            });
            BuildWeather(layout);
            PlotSelector selector = BuildSelector(levelGo, run, camera);
            var command = levelGo.AddComponent<SquadCommand>();
            LineRenderer squadRange = RangeLine("Squad Range", GameObject.Find("Selection").transform, new Color(0.55f, 0.85f, 1f, 0.9f));
            Set(command, so =>
            {
                so.FindProperty("run").objectReferenceValue = run;
                so.FindProperty("plots").objectReferenceValue = selector;
                so.FindProperty("rangeLine").objectReferenceValue = squadRange;
            });
            Set(selector, so => so.FindProperty("squads").objectReferenceValue = command);
            LevelHudBuilder.PlaceInScene(run);
            Group(scene);

            SaveAndReopen(scene, scenePath);
            AddSceneToBuild(scenePath, false);
            Debug.Log("LevelSceneBuilder: built " + scenePath);
        }

        // Top-level groups, in hierarchy order. Every group sits at the origin and keeps world positions, so
        // nothing moves; things spawned while playing (wax, towers, puddles) still go to the scene root.
        private static readonly (string group, string[] members)[] Groups =
        {
            ("Setup", new[] { "Main Camera", "Global Light 2D", "EventSystem" }),
            ("Systems", new[] { "Level" }),
            ("World", new[] { "Map", "Weather", "Wall", "Routes", "Plots", "Squad Posts", "Selection" }),
            ("UI", new[] { "HUD" }),
        };

        private static void Group(UnityEngine.SceneManagement.Scene scene)
        {
            var roots = new Dictionary<string, GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects()) roots[root.name] = root;
            for (int i = 0; i < Groups.Length; i++)
            {
                var group = new GameObject(Groups[i].group);
                group.transform.SetSiblingIndex(i);
                foreach (string member in Groups[i].members)
                {
                    if (!roots.TryGetValue(member, out GameObject go)) continue;
                    go.transform.SetParent(group.transform, true);
                    roots.Remove(member);
                }
            }
            foreach (string left in roots.Keys) Debug.LogWarning("LevelSceneBuilder: " + left + " has no group; left at the scene root");
        }

        // ---------- world ----------

        private static Camera BuildCamera(Vector2 mapSize)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.position = new Vector3(mapSize.x * 0.5f, mapSize.y * 0.5f, -10f);
            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = mapSize.y * 0.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Night;
            go.AddComponent<AudioListener>();
            return camera;
        }

        private static void BuildLight()
        {
            var go = new GameObject("Global Light 2D");
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;
        }

        // The map layers all share the image frame: pivot bottom left, placed at the origin.
        private static SpriteRenderer[] BuildMap(MapLayout layout, out SpriteRenderer nightTint)
        {
            var map = new GameObject("Map");
            SpriteRenderer background = Layer("Background", map.transform, layout.BackgroundPath, SortOrder.Background);
            if (File.Exists(layout.SwayMaskPath)) AddCanopySway(background, layout);
            Layer("Plot Art", map.transform, layout.PlotsPath, SortOrder.Plots);

            var walls = new List<SpriteRenderer>();
            for (int level = 0; File.Exists(layout.WallPath(level)); level++)
            {
                SpriteRenderer wall = Layer("Wall Lv" + level, map.transform, layout.WallPath(level), SortOrder.Wall);
                wall.enabled = level == 0;
                walls.Add(wall);
            }

            nightTint = Quad("Night Tint", map.transform, NightTint, SortOrder.NightTint);
            nightTint.transform.position = new Vector3(layout.Size.x * 0.5f, layout.Size.y * 0.5f, 0f);
            nightTint.transform.localScale = new Vector3(layout.Size.x + 8f, layout.Size.y + 8f, 1f);
            return walls.ToArray();
        }

        // The painted tree canopies sway in the wind: the background gets the CanopySway material and the map's mask.
        private static void AddCanopySway(SpriteRenderer background, MapLayout layout)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(layout.SwayMaskPath);
            if (importer.sRGBTexture || importer.mipmapEnabled || importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.sRGBTexture = false;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }

            const string materialPath = "Assets/Art/Maps/CanopySway.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("GuardianOfDawn/CanopySway"));
                AssetDatabase.CreateAsset(material, materialPath);
            }
            background.sharedMaterial = material;
            var sway = background.gameObject.AddComponent<CanopySway>();
            Set(sway, so =>
            {
                so.FindProperty("mask").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(layout.SwayMaskPath);
                so.FindProperty("mapSize").vector2Value = layout.Size;
            });
        }

        // Snow over the map and mist down in its chasm ("weather": "snow"), or a gentle breeze with cloud
        // shadows, leaves and pollen ("weather": "breeze").
        private static void BuildWeather(MapLayout layout)
        {
            if (layout.Weather != "snow" && layout.Weather != "breeze") return;
            var weather = new GameObject("Weather").AddComponent<MapWeather>();
            Set(weather, so =>
            {
                so.FindProperty("mapSize").vector2Value = layout.Size;
                so.FindProperty("snow").boolValue = layout.Weather == "snow";
                so.FindProperty("breeze").boolValue = layout.Weather == "breeze";
                SerializedProperty zones = so.FindProperty("mistZones");
                zones.arraySize = layout.MistZones.Count;
                for (int i = 0; i < layout.MistZones.Count; i++) zones.GetArrayElementAtIndex(i).rectValue = layout.MistZones[i];
            });
        }

        private static SpriteRenderer Layer(string name, Transform parent, string spritePath, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            renderer.sortingOrder = order;
            return renderer;
        }

        private static Wall BuildWall(LevelDefinition level, Vector2 position)
        {
            var go = new GameObject("Wall");
            go.transform.position = position;
            var wall = go.AddComponent<Wall>();
            Set(wall, so => so.FindProperty("maxHp").floatValue = level.WallLevels[0].maxHp);
            return wall;
        }

        private static WaxPath[] BuildRoutes(MapLayout layout, Wall wall)
        {
            var root = new GameObject("Routes");
            var paths = new List<WaxPath>();
            foreach (MapLayout.Route route in layout.Routes)
            {
                var go = new GameObject(route.Name);
                go.transform.SetParent(root.transform, false);
                var points = new List<Transform>();
                foreach (Vector2 point in route.Points)
                {
                    var waypoint = new GameObject("Point " + points.Count);
                    waypoint.transform.SetParent(go.transform, false);
                    waypoint.transform.position = point;
                    points.Add(waypoint.transform);
                }
                var path = go.AddComponent<WaxPath>();
                Set(path, so =>
                {
                    SetArray(so.FindProperty("waypoints"), points.ToArray());
                    so.FindProperty("wall").objectReferenceValue = wall;
                });
                paths.Add(path);
            }
            return paths.ToArray();
        }

        private static BuildPlot[] BuildPlots(MapLayout layout)
        {
            var root = new GameObject("Plots");

            var plots = new List<BuildPlot>();
            for (int i = 0; i < layout.Plots.Count; i++)
            {
                var go = new GameObject("Plot " + (i + 1));
                go.transform.SetParent(root.transform, false);
                go.transform.position = layout.Plots[i].Slab;

                // An empty foundation only shows a small flag planted on it, no frame over the ground.
                var flagGo = new GameObject("Marker");
                flagGo.transform.SetParent(go.transform, false);
                var marker = flagGo.AddComponent<SpriteRenderer>();
                marker.sprite = PlotFlag();
                marker.sortingOrder = SortOrder.GroundMarker + 1;
                var plot = go.AddComponent<BuildPlot>();
                Vector2 pivot = layout.Plots[i].TowerPivot;
                float structureScale = layout.StructureScale;
                Set(plot, so =>
                {
                    so.FindProperty("towerPivot").vector2Value = pivot;
                    so.FindProperty("structureScale").floatValue = structureScale;
                    so.FindProperty("marker").objectReferenceValue = marker;
                    so.FindProperty("markerFill").objectReferenceValue = null;
                });
                plots.Add(plot);
            }
            return plots.ToArray();
        }

        // The squad types a player can train, in the order the training menu lists them.
        private static readonly string[] SquadPrefabPaths =
        {
            "Assets/_Game/Prefabs/Squads/Warden Squad.prefab",
            "Assets/_Game/Prefabs/Squads/Hunter Squad.prefab",
            "Assets/_Game/Prefabs/Squads/Engineer Squad.prefab",
        };

        // The squad types the HUD's training menu offers (the same on every level).
        internal static Squad[] SquadPrefabsForHud() => LoadSquadPrefabs();

        private static Squad[] LoadSquadPrefabs() =>
            SquadPrefabPaths.Select(path => AssetDatabase.LoadAssetAtPath<Squad>(path)).Where(squad => squad != null).ToArray();

        // Where squads stand: one SquadPost per spot in the level asset (LevelDefinition.SquadSpots), in its order
        // (SquadSpotHandles matches them by index). Each post has a ground ring, shown while a squad that could
        // move there is selected.
        private static SquadPost[] BuildSquadPosts(LevelDefinition level, MapLayout layout)
        {
            var root = new GameObject(SquadPostsRoot);
            var posts = new List<SquadPost>();
            LevelDefinition.SquadSpot[] spots = level.SquadSpots ?? new LevelDefinition.SquadSpot[0];
            for (int i = 0; i < spots.Length; i++)
            {
                LevelDefinition.SquadSpot spot = spots[i];
                var go = new GameObject(SquadPostName(spot.kind, i));
                go.transform.SetParent(root.transform, false);
                go.transform.position = spot.position;
                SpriteRenderer marker = BuildSquadPostMarker(go.transform);
                var post = go.AddComponent<SquadPost>();
                Set(post, so =>
                {
                    so.FindProperty("kind").enumValueIndex = (int)spot.kind;
                    so.FindProperty("marker").objectReferenceValue = marker;
                    so.FindProperty("nearWall").boolValue = NearWall(layout, spot.position);
                });
                posts.Add(post);
            }
            return posts.ToArray();
        }

        // A wall cell within this distance of a post's feet puts the post next to the wall: a Công binh there
        // repairs it. Generous because the grid's wall cells are coarse and sit inside the drawn wall.
        private const float NearWallDistance = 3f;

        internal const string SquadPostsRoot = "Squad Posts";

        internal static string SquadPostName(SquadPostKind kind, int index) => kind + " Post " + (index + 1);

        internal static bool NearWall(MapLayout layout, Vector2 position)
        {
            foreach (Vector2 cell in layout.WallCells)
            {
                if (Vector2.Distance(cell, position) <= NearWallDistance) return true;
            }
            return false;
        }

        // A spot's marker, shown while a squad that could move there is selected: the plot selection ring (light
        // inside, ring, ripple, turning arcs, animated by SelectionRingFx), a little wider than the squad's three
        // soldiers so it reads on busy ground.
        private static SpriteRenderer BuildSquadPostMarker(Transform post)
        {
            SpriteRenderer ring = RingLayer("Marker", post, "plot_select_ring.png", SortOrder.GroundMarker + 5);
            SpriteRenderer fill = RingLayer("Light", ring.transform, "plot_select_fill.png", SortOrder.GroundMarker + 3);
            SpriteRenderer ripple = RingLayer("Ripple", ring.transform, "plot_select_ripple.png", SortOrder.GroundMarker + 5);
            SpriteRenderer arcs = RingLayer("Arcs", ring.transform, "plot_select_arcs.png", SortOrder.GroundMarker + 6);
            ring.transform.localScale = new Vector3(SquadPostRingSize.x, SquadPostRingSize.y, 1f);
            var fx = ring.gameObject.AddComponent<SelectionRingFx>();
            Set(fx, so =>
            {
                so.FindProperty("size").vector2Value = SquadPostRingSize;
                so.FindProperty("arcs").objectReferenceValue = arcs.transform;
                so.FindProperty("fill").objectReferenceValue = fill;
                so.FindProperty("ripple").objectReferenceValue = ripple;
            });
            return ring;
        }

        // A squad's ring: wider than its three soldiers (about 1.3 units) so the ring shows round their feet.
        private static readonly Vector2 SquadPostRingSize = new Vector2(1.6f, 0.9f);

        // Marker art drawn by Tools/ArtGen/build_plot_marker_art.py.
        private const string SharedMapArt = "Assets/Art/Maps/Shared/";
        // The selection ring is squashed into this ellipse (in units) so it hugs the painted dirt clearing.
        private static readonly Vector2 SelectionRingSize = new Vector2(2.45f, 1.5f);

        // The flag sprite stands on its pole base, so the plot's slab point is where the pole meets the ground.
        private static Sprite PlotFlag()
        {
            return SharedSprite("plot_flag.png", 128f, new Vector2(21f / 64f, 6f / 72f));
        }

        // The selection sprites are circles one unit across (256 px at 256 PPU), centred.
        private static SpriteRenderer RingLayer(string name, Transform parent, string file, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = SharedSprite(file, 256f, new Vector2(0.5f, 0.5f));
            renderer.sortingOrder = order;
            return renderer;
        }

        private static Sprite SharedSprite(string file, float pixelsPerUnit, Vector2 pivot)
        {
            string path = SharedMapArt + file;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new FileNotFoundException("Missing map marker sprite", path);
            if (importer.textureType != TextureImporterType.Sprite || importer.spritePixelsPerUnit != pixelsPerUnit ||
                importer.spritePivot != pivot)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = pixelsPerUnit;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                importer.SetTextureSettings(settings);
                importer.spritePivot = pivot;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static PlotSelector BuildSelector(GameObject levelGo, LevelRun run, Camera camera)
        {
            var root = new GameObject("Selection");
            // A ground ring round the picked clearing: light inside (under the flag), the ring, a ripple and
            // turning arcs. SelectionRingFx animates them and squashes the ring into the clearing's ellipse.
            SpriteRenderer ring = RingLayer("Ring", root.transform, "plot_select_ring.png", SortOrder.GroundMarker + 2);
            SpriteRenderer fill = RingLayer("Light", ring.transform, "plot_select_fill.png", SortOrder.GroundMarker);
            SpriteRenderer ripple = RingLayer("Ripple", ring.transform, "plot_select_ripple.png", SortOrder.GroundMarker + 2);
            SpriteRenderer arcs = RingLayer("Arcs", ring.transform, "plot_select_arcs.png", SortOrder.GroundMarker + 3);
            ring.transform.localScale = new Vector3(SelectionRingSize.x, SelectionRingSize.y, 1f);
            var fx = ring.gameObject.AddComponent<SelectionRingFx>();
            Set(fx, so =>
            {
                so.FindProperty("size").vector2Value = SelectionRingSize;
                so.FindProperty("arcs").objectReferenceValue = arcs.transform;
                so.FindProperty("fill").objectReferenceValue = fill;
                so.FindProperty("ripple").objectReferenceValue = ripple;
            });
            ring.gameObject.SetActive(false);

            LineRenderer range = RangeLine("Range", root.transform, new Color(Amber.r, Amber.g, Amber.b, 0.9f));

            var selector = levelGo.AddComponent<PlotSelector>();
            Set(selector, so =>
            {
                so.FindProperty("run").objectReferenceValue = run;
                so.FindProperty("mapCamera").objectReferenceValue = camera;
                so.FindProperty("ring").objectReferenceValue = ring;
                so.FindProperty("rangeLine").objectReferenceValue = range;
            });
            return selector;
        }

        // A thin ring on the ground for an attack range (drawn by PlotSelector and SquadCommand).
        private static LineRenderer RangeLine(string name, Transform parent, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            line.useWorldSpace = true;
            line.startWidth = 0.045f;
            line.endWidth = 0.045f;
            line.startColor = color;
            line.endColor = color;
            line.sortingOrder = SortOrder.GroundMarker + 3;
            line.enabled = false;
            return line;
        }
    }
}
