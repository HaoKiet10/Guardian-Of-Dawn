using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using static GuardianOfDawn.Editor.UiKit;

namespace GuardianOfDawn.Editor
{
    // Makes the art versions of the gameplay prefabs that every map shares: each structure prefab with its
    // tower sprites (TowerVisual), the wax prefab with its sheets and effects (WaxVisual), and the wax art
    // library. Works on the prefabs in place: it clears the art it added last time and adds it again, so the
    // gameplay components (and their Inspector tuning) and the prefabs' GUIDs stay as they are.
    internal static class LevelArtBuilder
    {
        internal const string StructureArtFolder = "Assets/_Game/Prefabs/Structures";
        internal const string WaxArtPath = "Assets/_Game/Prefabs/Wax/Wax.prefab";
        internal const string WaxLibraryPath = "Assets/_Game/Data/Presentation/Wax Art Library.asset";
        private const string WaxArt = "Assets/Art/Wax";
        private const string VfxArt = "Assets/Art/VFX";
        // Relative to the project folder, like the Assets paths (Unity runs with it as the working directory).
        private const string DirectionalFrames = "Tools/ArtGen/source/wax_frames";
        private const string WaxDataFolder = "Assets/_Game/Data/Wax";
        // The tower art fills about 60% of its cell; scaled up, the base covers the foundation slab.
        private const float TowerScale = 1.6f;
        private static readonly Regex SheetCell = new Regex(@"_r(\d+)_c(\d+)$");

        // Rebuilds every art prefab and the wax library. Safe to run again: the files keep their GUIDs.
        internal static void BuildAll()
        {
            EnsureFolder(StructureArtFolder);
            EnsureFolder(Path.GetDirectoryName(WaxArtPath).Replace('\\', '/'));
            EnsureFolder(Path.GetDirectoryName(WaxLibraryPath).Replace('\\', '/'));
            WaxArtLibrary library = BuildWaxLibrary();
            BuildWaxPrefab(library);
            foreach (TowerCatalog.Tower tower in TowerCatalog.Towers)
            {
                if (File.Exists(StructureArtFolder + "/" + tower.prefab + ".prefab")) BuildTowerPrefab(tower);
            }
        }

        // Refills only the wax library after new wax sheets were built (Tools/ArtGen).
        // Batch mode: -executeMethod GuardianOfDawn.Editor.LevelArtBuilder.RebuildWaxLibrary
        public static void RebuildWaxLibrary()
        {
            AssetDatabase.Refresh();
            BuildWaxLibrary();
            AssetDatabase.SaveAssets();
        }

        internal static Wax LoadWaxPrefab()
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(WaxArtPath).GetComponent<Wax>();
        }

        internal static Structure LoadTowerPrefab(string prefabName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StructureArtFolder + "/" + prefabName + ".prefab");
            return prefab != null ? prefab.GetComponent<Structure>() : null;
        }

        internal static Sprite[] Sheet(string path, out int columns)
        {
            var cells = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .Select(sprite => (sprite, match: SheetCell.Match(sprite.name)))
                .Where(cell => cell.match.Success)
                .Select(cell => (cell.sprite, row: int.Parse(cell.match.Groups[1].Value), column: int.Parse(cell.match.Groups[2].Value)))
                .OrderBy(cell => cell.row).ThenBy(cell => cell.column)
                .ToList();
            columns = cells.Count == 0 ? 1 : cells.Max(cell => cell.column) + 1;
            return cells.Select(cell => cell.sprite).ToArray();
        }

        internal static Structure BuildTowerPrefab(TowerCatalog.Tower tower)
        {
            string path = StructureArtFolder + "/" + tower.prefab + ".prefab";
            GameObject instance = PrefabUtility.LoadPrefabContents(path);
            ClearArt(instance, "Head");
            SyncDisplayName(instance.GetComponent<Structure>(), tower.label);
            instance.transform.position = Vector3.zero;
            // The tower art fills about 60% of its cell; scaled up, the base covers the foundation slab.
            instance.transform.localScale = Vector3.one * (tower.scale > 0f ? tower.scale : TowerScale);

            SpriteRenderer baseRenderer = instance.GetComponentInChildren<SpriteRenderer>(true);
            baseRenderer.transform.localPosition = Vector3.zero;
            baseRenderer.transform.localScale = Vector3.one;
            baseRenderer.color = Color.white;
            baseRenderer.spriteSortPoint = SpriteSortPoint.Pivot;

            SpriteRenderer headRenderer = null;
            if (tower.hasHead)
            {
                var head = new GameObject("Head");
                head.transform.SetParent(instance.transform, false);
                head.transform.localPosition = tower.headOffset;
                headRenderer = head.AddComponent<SpriteRenderer>();
            }

            string sheetBase = TowerCatalog.TowerArt + "/" + tower.artFolder + "/" + tower.artPrefix;
            var tiers = new List<(Sprite[] baseIdle, Sprite[] baseFire, Sprite[] headIdle, int headColumns, Sprite[] headFire, int headFireColumns, Vector2[] headMuzzle, Sprite[] baseDestroy, Sprite[] baseBuild)>();
            float baseFireSeconds = 0.5f;
            for (int tier = 0; File.Exists(sheetBase + "_t" + tier + "_base_idle.png"); tier++)
            {
                string tierBase = sheetBase + "_t" + tier;
                Sprite[] baseIdle = Sheet(tierBase + "_base_idle.png", out _);
                // The shot animation of a tower without a head: the mortar's recoil, the tesla's discharge (0.3 s).
                Sprite[] baseFire = new Sprite[0];
                if (File.Exists(tierBase + "_base_fire.png")) baseFire = Sheet(tierBase + "_base_fire.png", out _);
                else if (File.Exists(tierBase + "_base_discharge.png"))
                {
                    baseFire = Sheet(tierBase + "_base_discharge.png", out _);
                    baseFireSeconds = 0.3f;
                }
                int headColumns = 1;
                int headFireColumns = 1;
                string headSheet = tierBase + "_head_idle.png";
                Sprite[] headIdle = tower.hasHead ? Sheet(headSheet, out headColumns) : new Sprite[0];
                // The head's firing loop: the flamethrower's fire_loop, the guns' fire.
                Sprite[] headFire = new Sprite[0];
                if (tower.hasHead && File.Exists(tierBase + "_head_fire_loop.png")) headFire = Sheet(tierBase + "_head_fire_loop.png", out headFireColumns);
                else if (tower.hasHead && File.Exists(tierBase + "_head_fire.png")) headFire = Sheet(tierBase + "_head_fire.png", out headFireColumns);
                Vector2[] headMuzzle = tower.hasHead ? HeadMuzzles(headSheet, headIdle, headColumns) : new Vector2[0];
                // The collapse when a light attack destroys it (flash, blast, rubble).
                Sprite[] baseDestroy = File.Exists(tierBase + "_base_destroy.png") ? Sheet(tierBase + "_base_destroy.png", out _) : new Sprite[0];
                // Going up: the build sheet at tier 0 (stakes, dust, the tower rising), the upgrade sheet above it.
                string buildSheet = tierBase + (tier == 0 ? "_base_build.png" : "_base_upgrade.png");
                Sprite[] baseBuild = File.Exists(buildSheet) ? Sheet(buildSheet, out _) : new Sprite[0];
                tiers.Add((baseIdle, baseFire, headIdle, headColumns, headFire, headFireColumns, headMuzzle, baseDestroy, baseBuild));
            }
            baseRenderer.sprite = tiers[0].baseIdle[0];
            if (headRenderer != null) headRenderer.sprite = tiers[0].headIdle[2 * tiers[0].headColumns];

            var visual = instance.AddComponent<TowerVisual>();
            Set(visual, so =>
            {
                so.FindProperty("baseRenderer").objectReferenceValue = baseRenderer;
                so.FindProperty("headRenderer").objectReferenceValue = headRenderer;
                so.FindProperty("drawTracer").boolValue = tower.tracer;
                so.FindProperty("tracerColor").colorValue = tower.tracerColor;
                so.FindProperty("muzzleOffset").vector2Value = tower.muzzle;
                so.FindProperty("baseFireSeconds").floatValue = baseFireSeconds;
                so.FindProperty("headFireShotFrames").intValue = tower.headFireShotFrames;
                SerializedProperty array = so.FindProperty("tiers");
                array.arraySize = tiers.Count;
                for (int i = 0; i < tiers.Count; i++)
                {
                    SerializedProperty element = array.GetArrayElementAtIndex(i);
                    SetArray(element.FindPropertyRelative("baseIdle"), tiers[i].baseIdle);
                    SetArray(element.FindPropertyRelative("baseFire"), tiers[i].baseFire);
                    SetArray(element.FindPropertyRelative("baseDestroy"), tiers[i].baseDestroy);
                    SetArray(element.FindPropertyRelative("baseBuild"), tiers[i].baseBuild);
                    SetArray(element.FindPropertyRelative("headIdle"), tiers[i].headIdle);
                    element.FindPropertyRelative("headColumns").intValue = tiers[i].headColumns;
                    SetArray(element.FindPropertyRelative("headFire"), tiers[i].headFire);
                    element.FindPropertyRelative("headFireColumns").intValue = tiers[i].headFireColumns;
                    SerializedProperty muzzles = element.FindPropertyRelative("headMuzzle");
                    muzzles.arraySize = tiers[i].headMuzzle.Length;
                    for (int m = 0; m < tiers[i].headMuzzle.Length; m++)
                    {
                        muzzles.GetArrayElementAtIndex(m).vector2Value = tiers[i].headMuzzle[m];
                    }
                }
            });

            AddShotVisual(instance, tower);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, path);
            PrefabUtility.UnloadPrefabContents(instance);
            return saved.GetComponent<Structure>();
        }

        // The tower's name in its definition follows the catalog, as the build buttons do.
        private static void SyncDisplayName(Structure structure, string label)
        {
            if (structure == null || structure.Definition == null || string.IsNullOrEmpty(label)) return;
            var so = new SerializedObject(structure.Definition);
            SerializedProperty name = so.FindProperty("displayName");
            if (name.stringValue == label) return;
            name.stringValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(structure.Definition);
        }

        // Takes off what an earlier run of this builder added: the *Visual components and the named children.
        private static void ClearArt(GameObject root, params string[] children)
        {
            foreach (MonoBehaviour behaviour in root.GetComponents<MonoBehaviour>())
            {
                if (behaviour != null && behaviour.GetType().Name.EndsWith("Visual")) Object.DestroyImmediate(behaviour);
            }
            foreach (string child in children)
            {
                Transform found;
                while ((found = root.transform.Find(child)) != null) Object.DestroyImmediate(found.gameObject);
            }
        }

        // The effect that shows what each kind of tower does, picked by its action: the mortar's arcing shells,
        // the flamethrower's fire blobs, the tesla's lightning, the cryo tower's cold waves, the cannon's bolts.
        // Sheets are the tower's own.
        private static void AddShotVisual(GameObject instance, TowerCatalog.Tower tower)
        {
            string folder = TowerCatalog.TowerArt + "/" + tower.artFolder + "/";
            if (instance.GetComponent<SplashShell>() != null)
            {
                var visual = instance.AddComponent<MortarVisual>();
                Set(visual, so =>
                {
                    SetArray(so.FindProperty("shell"), Sheet(folder + "vfx_mortar_shell.png", out _));
                    SetArray(so.FindProperty("blast"), Sheet(folder + "vfx_mortar_blast.png", out _));
                    so.FindProperty("shadow").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(VfxArt + "/Shared/vfx_shadow_blob.png");
                });
            }
            else if (instance.GetComponent<ConeSpray>() != null)
            {
                var visual = instance.AddComponent<FlameVisual>();
                Set(visual, so => SetArray(so.FindProperty("flame"), Sheet(folder + "vfx_burning.png", out _)));
            }
            else if (instance.GetComponent<ChainLightning>() != null)
            {
                var visual = instance.AddComponent<TeslaVisual>();
                Set(visual, so => SetArray(so.FindProperty("hit"), Sheet(folder + "vfx_tesla_hit.png", out _)));
            }
            else if (instance.GetComponent<CryoAura>() != null)
            {
                var visual = instance.AddComponent<CryoVisual>();
                Set(visual, so =>
                {
                    SetArray(so.FindProperty("ring"), Sheet(folder + "vfx_frost_ring.png", out _));
                    SetArray(so.FindProperty("crystal"), Sheet(folder + "vfx_frozen.png", out _));
                    SetArray(so.FindProperty("flake"), Sheet(folder + "vfx_slow.png", out _));
                });
            }
            else if (instance.GetComponent<PiercingShot>() != null)
            {
                var visual = instance.AddComponent<PierceVisual>();
                Set(visual, so =>
                {
                    SetArray(so.FindProperty("bolt"), Sheet(folder + "vfx_piercing_bolt.png", out _));
                    SetArray(so.FindProperty("blast"), Sheet(folder + "vfx_cannon_blast.png", out _));
                });
            }
        }

        // Barrel tip of each head row (S, SE, E, NE, N), in the head's local units from its pivot. Read from the
        // first frame of each row: the opaque pixel farthest along the row's facing (ground depth drawn at 72%),
        // within a narrow band around the barrel's line, averaged over the last few pixels of the barrel end.
        // Measured from the PNG so redrawn art moves the tip with it. Empty when the sheet cannot be read.
        internal static Vector2[] HeadMuzzles(string sheetPath, Sprite[] headIdle, int columns)
        {
            const float GroundSquash = 0.72f;
            const float BandPixels = 9f;
            const float TipDepthPixels = 3f;
            int rows = columns > 0 ? headIdle.Length / columns : 0;
            if (rows == 0 || !File.Exists(sheetPath)) return new Vector2[0];

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(sheetPath))) return new Vector2[0];
                var tips = new Vector2[rows];
                for (int row = 0; row < rows; row++)
                {
                    Sprite sprite = headIdle[row * columns];
                    Rect rect = sprite.rect;
                    Vector2 pivot = rect.position + sprite.pivot;
                    float angle = (row - 2) * 45f * Mathf.Deg2Rad;
                    Vector2 facing = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * GroundSquash).normalized;
                    Vector2 across = new Vector2(-facing.y, facing.x);

                    float best = float.NegativeInfinity;
                    var points = new List<(Vector2 point, float along)>();
                    for (int y = (int)rect.yMin; y < (int)rect.yMax; y++)
                    {
                        for (int x = (int)rect.xMin; x < (int)rect.xMax; x++)
                        {
                            if (texture.GetPixel(x, y).a < 0.5f) continue;
                            Vector2 offset = new Vector2(x + 0.5f, y + 0.5f) - pivot;
                            if (Mathf.Abs(Vector2.Dot(offset, across)) > BandPixels) continue;
                            float along = Vector2.Dot(offset, facing);
                            points.Add((offset, along));
                            best = Mathf.Max(best, along);
                        }
                    }
                    if (points.Count == 0) return new Vector2[0];

                    Vector2 sum = Vector2.zero;
                    int count = 0;
                    foreach (var p in points)
                    {
                        if (p.along < best - TipDepthPixels) continue;
                        sum += p.point;
                        count++;
                    }
                    tips[row] = sum / count / sprite.pixelsPerUnit;
                }
                return tips;
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        internal static WaxArtLibrary BuildWaxLibrary()
        {
            var library = AssetDatabase.LoadAssetAtPath<WaxArtLibrary>(WaxLibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<WaxArtLibrary>();
                AssetDatabase.CreateAsset(library, WaxLibraryPath);
            }
            Set(library, so =>
            {
                SerializedProperty entries = so.FindProperty("entries");
                entries.arraySize = TowerCatalog.WaxSheets.Length;
                for (int i = 0; i < TowerCatalog.WaxSheets.Length; i++)
                {
                    string sheet = WaxArt + "/" + TowerCatalog.WaxSheets[i].folder + "/" + TowerCatalog.WaxSheets[i].prefix;
                    Sprite[] walk = Sheet(sheet + "_walk.png", out int walkColumns);
                    Sprite[] attack = Sheet(sheet + "_attack.png", out int attackColumns);
                    Sprite[] hit = Sheet(sheet + "_hit.png", out int hitColumns);
                    Sprite[] die = Sheet(sheet + "_die.png", out int dieColumns);
                    SerializedProperty entry = entries.GetArrayElementAtIndex(i);
                    entry.FindPropertyRelative("wax").objectReferenceValue = LoadWax(TowerCatalog.WaxSheets[i].data);
                    SetArray(entry.FindPropertyRelative("walk"), walk);
                    SetArray(entry.FindPropertyRelative("attack"), attack);
                    SetArray(entry.FindPropertyRelative("hit"), hit);
                    SetArray(entry.FindPropertyRelative("die"), die);
                    entry.FindPropertyRelative("walkColumns").intValue = walkColumns;
                    entry.FindPropertyRelative("attackColumns").intValue = attackColumns;
                    entry.FindPropertyRelative("hitColumns").intValue = hitColumns;
                    entry.FindPropertyRelative("dieColumns").intValue = dieColumns;
                    // Frame rates and the impact frame are the same for every wax in Assets/Art/Wax/anim_manifest.json.
                    entry.FindPropertyRelative("walkFps").floatValue = 10f;
                    entry.FindPropertyRelative("attackFps").floatValue = 12f;
                    entry.FindPropertyRelative("hitFps").floatValue = 14f;
                    entry.FindPropertyRelative("dieFps").floatValue = 16f;
                    entry.FindPropertyRelative("attackImpactFrame").intValue = 3;
                    entry.FindPropertyRelative("clawAttack").boolValue = TowerCatalog.WaxSheets[i].claw;
                    entry.FindPropertyRelative("effectScale").floatValue = TowerCatalog.WaxSheets[i].fx;
                    // Sheets built by Tools/ArtGen/build_wax_directional.py draw every direction separately.
                    entry.FindPropertyRelative("directional").boolValue =
                        Directory.Exists(DirectionalFrames + "/" + TowerCatalog.WaxSheets[i].folder);
                    Sprite[] idle = File.Exists(sheet + "_idle.png") ? Sheet(sheet + "_idle.png", out int idleColumns) : new Sprite[0];
                    Sprite[] spawn = File.Exists(sheet + "_spawn.png") ? Sheet(sheet + "_spawn.png", out int spawnColumns) : new Sprite[0];
                    SetArray(entry.FindPropertyRelative("idle"), idle);
                    SetArray(entry.FindPropertyRelative("spawn"), spawn);
                    if (idle.Length > 0) entry.FindPropertyRelative("idleColumns").intValue = idle.Length / 3;
                    if (spawn.Length > 0) entry.FindPropertyRelative("spawnColumns").intValue = spawn.Length / 3;
                    entry.FindPropertyRelative("walkStride").floatValue = WalkStride(TowerCatalog.WaxSheets[i].folder);
                }
                foreach (var effect in TowerCatalog.WaxEffects)
                {
                    SerializedProperty property = so.FindProperty(effect.field);
                    SetArray(property.FindPropertyRelative("frames"), Sheet(VfxArt + "/" + effect.sheet + ".png", out _));
                    property.FindPropertyRelative("fps").floatValue = effect.fps;
                }
                SetArray(so.FindProperty("statusIcons"), Sheet(VfxArt + "/Status/vfx_status_icons.png", out _));
            });
            EditorUtility.SetDirty(library);
            return library;
        }

        // "stride" of a creature in Assets/Art/Wax/anim_manifest.json (written right after "cell"), 0 if it has none.
        private static float WalkStride(string folder)
        {
            const string Manifest = "Assets/Art/Wax/anim_manifest.json";
            if (!File.Exists(Manifest)) return 0f;
            var match = Regex.Match(File.ReadAllText(Manifest),
                "\"folder\":\\s*\"" + Regex.Escape(folder) + "\"[^{]*?\"stride\":\\s*([0-9.]+)");
            return match.Success ? float.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : 0f;
        }

        internal static Wax BuildWaxPrefab(WaxArtLibrary library)
        {
            GameObject instance = PrefabUtility.LoadPrefabContents(WaxArtPath);
            ClearArt(instance, "Art", "StatusOver", "StatusGround", "HealthBar");
            SpriteRenderer placeholder = instance.GetComponentInChildren<SpriteRenderer>(true);

            var artGo = new GameObject("Art");
            artGo.transform.SetParent(instance.transform, false);
            var art = artGo.AddComponent<SpriteRenderer>();
            art.spriteSortPoint = SpriteSortPoint.Pivot;

            var overGo = new GameObject("StatusOver");
            overGo.transform.SetParent(instance.transform, false);
            var statusOver = overGo.AddComponent<SpriteRenderer>();
            var groundGo = new GameObject("StatusGround");
            groundGo.transform.SetParent(instance.transform, false);
            var statusGround = groundGo.AddComponent<SpriteRenderer>();

            var bar = new GameObject("HealthBar");
            bar.transform.SetParent(instance.transform, false);
            SpriteRenderer back = Quad("Back", bar.transform, new Color(0.03f, 0.03f, 0.05f, 0.85f), SortOrder.HealthBar);
            back.transform.localScale = new Vector3(0.62f, 0.09f, 1f);
            var fillPivot = new GameObject("Fill");
            fillPivot.transform.SetParent(bar.transform, false);
            fillPivot.transform.localPosition = new Vector3(-0.29f, 0f, 0f);
            SpriteRenderer fill = Quad("Bar", fillPivot.transform, Danger, SortOrder.HealthBar + 1);
            fill.transform.localPosition = new Vector3(0.29f, 0f, 0f);
            fill.transform.localScale = new Vector3(0.58f, 0.05f, 1f);

            var visual = instance.AddComponent<WaxVisual>();
            Set(visual, so =>
            {
                so.FindProperty("library").objectReferenceValue = library;
                so.FindProperty("art").objectReferenceValue = art;
                so.FindProperty("placeholder").objectReferenceValue = placeholder;
                so.FindProperty("statusOver").objectReferenceValue = statusOver;
                so.FindProperty("statusGround").objectReferenceValue = statusGround;
                so.FindProperty("healthBar").objectReferenceValue = bar.transform;
                so.FindProperty("healthFill").objectReferenceValue = fillPivot.transform;
            });

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, WaxArtPath);
            PrefabUtility.UnloadPrefabContents(instance);
            return saved.GetComponent<Wax>();
        }

        internal static WaxDefinition LoadWax(string name)
        {
            return AssetDatabase.LoadAssetAtPath<WaxDefinition>(WaxDataFolder + "/" + name + ".asset");
        }
    }
}
