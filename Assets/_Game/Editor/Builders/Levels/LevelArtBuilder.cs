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
    // library. The hand-made prefabs stay untouched; the art versions are prefab variants in GeneratedFolder.
    internal static class LevelArtBuilder
    {
        internal const string StructurePrefabFolder = "Assets/_Game/Prefabs/Structures";
        internal const string WaxPrefabPath = "Assets/_Game/Prefabs/Wax/Wax.prefab";
        internal const string GeneratedFolder = "Assets/_Game/Prefabs/Generated";
        internal const string WaxLibraryPath = "Assets/_Game/Data/Presentation/Wax Art Library.asset";
        private const string WaxArt = "Assets/Art/Wax";
        private const string VfxArt = "Assets/Art/VFX";
        private const string WaxDataFolder = "Assets/_Game/Data/Wax";
        // The tower art fills about 60% of its cell; scaled up, the base covers the foundation slab.
        private const float TowerScale = 1.6f;
        private static readonly Regex SheetCell = new Regex(@"_r(\d+)_c(\d+)$");

        // Rebuilds every art prefab and the wax library. Safe to run again: the files keep their GUIDs.
        internal static void BuildAll()
        {
            EnsureFolder(GeneratedFolder);
            EnsureFolder(Path.GetDirectoryName(WaxLibraryPath).Replace('\\', '/'));
            WaxArtLibrary library = BuildWaxLibrary();
            BuildWaxPrefab(library);
            foreach (TowerCatalog.Tower tower in TowerCatalog.Towers)
            {
                if (File.Exists(StructurePrefabFolder + "/" + tower.prefab + ".prefab")) BuildTowerPrefab(tower);
            }
        }

        internal static Wax LoadWaxPrefab()
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(GeneratedFolder + "/Wax.prefab").GetComponent<Wax>();
        }

        internal static Structure LoadTowerPrefab(string prefabName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GeneratedFolder + "/" + prefabName + ".prefab");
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
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(StructurePrefabFolder + "/" + tower.prefab + ".prefab");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            instance.transform.position = Vector3.zero;
            // The tower art fills about 60% of its cell; scaled up, the base covers the foundation slab.
            instance.transform.localScale = Vector3.one * TowerScale;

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
            var tiers = new List<(Sprite[] baseIdle, Sprite[] headIdle, int headColumns)>();
            for (int tier = 0; File.Exists(sheetBase + "_t" + tier + "_base_idle.png"); tier++)
            {
                Sprite[] baseIdle = Sheet(sheetBase + "_t" + tier + "_base_idle.png", out _);
                int headColumns = 1;
                Sprite[] headIdle = tower.hasHead ? Sheet(sheetBase + "_t" + tier + "_head_idle.png", out headColumns) : new Sprite[0];
                tiers.Add((baseIdle, headIdle, headColumns));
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
                SerializedProperty array = so.FindProperty("tiers");
                array.arraySize = tiers.Count;
                for (int i = 0; i < tiers.Count; i++)
                {
                    SerializedProperty element = array.GetArrayElementAtIndex(i);
                    SetArray(element.FindPropertyRelative("baseIdle"), tiers[i].baseIdle);
                    SetArray(element.FindPropertyRelative("headIdle"), tiers[i].headIdle);
                    element.FindPropertyRelative("headColumns").intValue = tiers[i].headColumns;
                }
            });

            string path = GeneratedFolder + "/" + tower.prefab + ".prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, path);
            Object.DestroyImmediate(instance);
            return saved.GetComponent<Structure>();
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
                }
                foreach (var effect in TowerCatalog.WaxEffects)
                {
                    SerializedProperty property = so.FindProperty(effect.field);
                    SetArray(property.FindPropertyRelative("frames"), Sheet(VfxArt + "/" + effect.sheet + ".png", out _));
                    property.FindPropertyRelative("fps").floatValue = effect.fps;
                }
            });
            EditorUtility.SetDirty(library);
            return library;
        }

        internal static Wax BuildWaxPrefab(WaxArtLibrary library)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(WaxPrefabPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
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

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, GeneratedFolder + "/Wax.prefab");
            Object.DestroyImmediate(instance);
            return saved.GetComponent<Wax>();
        }

        internal static WaxDefinition LoadWax(string name)
        {
            return AssetDatabase.LoadAssetAtPath<WaxDefinition>(WaxDataFolder + "/" + name + ".asset");
        }
    }
}
