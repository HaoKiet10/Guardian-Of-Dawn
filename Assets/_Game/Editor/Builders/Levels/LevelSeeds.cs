using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static GuardianOfDawn.Editor.UiKit;

namespace GuardianOfDawn.Editor
{
    // Starting data for levels. CreateFromMapFolder makes the LevelDefinition of a new map from its
    // layout.json: name, day count, allowed structures, wall levels and a first wave plan that follows
    // the GDD 4.6 schedule (the map's new tier from day 3, its variant from mid-map, the boss on the
    // last day). The numbers are a starting point: tune them in the Inspector afterwards.
    internal static class LevelSeeds
    {
        private const string LevelDataFolder = "Assets/_Game/Data/Levels";
        private const string WaxDataFolder = "Assets/_Game/Data/Wax";
        // Every later day packs its waves tighter and makes its wax tougher, by these shares per day.
        // Found by playing the Harbor's ten days with a bot.
        private const float DensityPerDay = 0.22f;
        private const float HealthPerDay = 0.2f;

        // Wax data asset per evolution tier (GDD 4.6), per map variant, and the boss of each map.
        private static readonly Dictionary<int, string> TierWax = new Dictionary<int, string>
        {
            { 1, "Standard Wax" }, { 2, "Tiger Wax" }, { 3, "Healer Wax" }, { 4, "Lens Wax" }, { 5, "Ultimate Wax" },
        };
        private static readonly Dictionary<int, string> VariantWax = new Dictionary<int, string>
        {
            { 1, "Shard Wax" }, { 2, "Shell Wax" }, { 3, "Spore Wax" }, { 4, "Mirror Wax" }, { 5, "Rally Wax" },
        };
        private static readonly Dictionary<int, string> BossWax = new Dictionary<int, string>
        {
            { 1, "Primordial Wax" }, { 2, "Alpha Tiger Wax" }, { 3, "Mother Tree Wax" }, { 4, "Prism Wax" }, { 5, "Myriad Wax" },
        };

        // Boss names per map (GDD 5.3), shown on the last day's dawn banner.
        private static readonly Dictionary<int, string> BossNames = new Dictionary<int, string>
        {
            { 1, "Sáp Nguyên Thủy" }, { 2, "Hổ Sáp Đầu Đàn" }, { 3, "Cây Sáp Mẹ" }, { 4, "Lăng Kính Sống" }, { 5, "Khối Sáp Vạn Người" },
        };

        // Footsteps per map folder (Assets/Art/VFX/README.md); anything else walks on dust.
        private static readonly Dictionary<string, GroundType> Grounds = new Dictionary<string, GroundType>
        {
            { "Harbor", GroundType.Splash }, { "WhitePlains", GroundType.Salt }, { "Observatory", GroundType.Snow },
        };

        internal static LevelDefinition CreateFromMapFolder(string mapFolder)
        {
            MapLayout layout = MapLayout.Load(mapFolder);
            string folderName = Path.GetFileName(layout.Folder);
            string path = LevelDataFolder + "/" + folderName + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<LevelDefinition>(path);
            if (existing != null)
            {
                Debug.Log("LevelSeeds: " + path + " already exists, building its scene");
                return existing;
            }

            LevelArtBuilder.BuildAll();
            EnsureFolder(LevelDataFolder);
            var level = ScriptableObject.CreateInstance<LevelDefinition>();
            AssetDatabase.CreateAsset(level, path);
            Set(level, so =>
            {
                so.FindProperty("displayName").stringValue = layout.Name;
                so.FindProperty("mapFolder").stringValue = layout.Folder;
                so.FindProperty("ground").enumValueIndex = (int)(Grounds.TryGetValue(folderName, out GroundType ground) ? ground : GroundType.Dust);
                so.FindProperty("startResources").intValue = 200;
                so.FindProperty("dropScale").floatValue = 0.5f;
                WriteBuildOptions(so.FindProperty("buildOptions"), layout.TowersAllowed);
                WriteWall(so.FindProperty("wallLevels"));
                WriteDays(so.FindProperty("days"), layout);
            });
            AssetDatabase.SaveAssets();
            Selection.activeObject = level;
            Debug.Log("LevelSeeds: created " + path, level);
            return level;
        }

        // Points every build option at the art prefab of its structure, and fills a missing label or hint
        // from the catalog. Labels and hints written by hand are kept.
        internal static void RefreshBuildOptions(LevelDefinition level)
        {
            Set(level, so =>
            {
                SerializedProperty options = so.FindProperty("buildOptions");
                for (int i = 0; i < options.arraySize; i++)
                {
                    SerializedProperty option = options.GetArrayElementAtIndex(i);
                    var prefab = option.FindPropertyRelative("prefab").objectReferenceValue as Structure;
                    if (prefab == null) continue;
                    TowerCatalog.Tower? tower = TowerCatalog.ForPrefab(prefab.name);
                    if (!tower.HasValue) continue;

                    Structure art = LevelArtBuilder.LoadTowerPrefab(tower.Value.prefab);
                    if (art != null) option.FindPropertyRelative("prefab").objectReferenceValue = art;
                    SerializedProperty label = option.FindPropertyRelative("label");
                    if (string.IsNullOrEmpty(label.stringValue) || label.stringValue == "Structure") label.stringValue = tower.Value.label;
                    SerializedProperty description = option.FindPropertyRelative("description");
                    if (string.IsNullOrEmpty(description.stringValue)) description.stringValue = tower.Value.description;
                }
            });
            EditorUtility.SetDirty(level);
        }

        private static void WriteBuildOptions(SerializedProperty options, List<string> codes)
        {
            var towers = codes.Select(TowerCatalog.ForCode).Where(tower => tower.HasValue).Select(tower => tower.Value).ToList();
            var skipped = codes.Where(code => !TowerCatalog.ForCode(code).HasValue).ToList();
            if (skipped.Count > 0) Debug.LogWarning("LevelSeeds: no catalog entry yet for " + string.Join(", ", skipped) + " (add it to TowerCatalog)");

            options.arraySize = towers.Count;
            for (int i = 0; i < towers.Count; i++)
            {
                SerializedProperty option = options.GetArrayElementAtIndex(i);
                option.FindPropertyRelative("label").stringValue = towers[i].label;
                option.FindPropertyRelative("description").stringValue = towers[i].description;
                option.FindPropertyRelative("prefab").objectReferenceValue = LevelArtBuilder.LoadTowerPrefab(towers[i].prefab);
            }
        }

        private static void WriteDays(SerializedProperty days, MapLayout layout)
        {
            int dayCount = Mathf.Max(1, layout.Days);
            int routes = Mathf.Max(1, layout.Routes.Count);
            int newTier = layout.EnemyTiers.Count > 0 ? layout.EnemyTiers.Max() : Mathf.Clamp(layout.Id, 1, 5);
            int variantDay = Mathf.CeilToInt(dayCount * 0.5f);
            WaxDefinition variant = LoadWax(VariantWax, layout.Id);
            WaxDefinition boss = LoadWax(BossWax, layout.Id);

            days.arraySize = dayCount;
            for (int d = 1; d <= dayCount; d++)
            {
                var waves = new List<(WaxDefinition wax, int count, int group, int route, float delay, float interval)>();
                string title = "";
                waves.Add((LoadWax(TierWax, 1), 6 + d, d > 4 ? 2 : 1, d % routes, 2f, 1.6f));
                for (int tier = 2; tier < newTier; tier++)
                {
                    waves.Add((LoadWax(TierWax, tier), 3 + d / 2, 2, (d + tier) % routes, 6f, 2.4f));
                }
                if (newTier > 1 && d >= 3)
                {
                    WaxDefinition fresh = LoadWax(TierWax, newTier);
                    waves.Add((fresh, 2 + d, 2, (d + 1) % routes, 8f, 2.6f));
                    if (d == 3) title = fresh.DisplayName + " xuất hiện";
                }
                if (variant != null && d >= variantDay)
                {
                    waves.Add((variant, 3 + d / 2, 1, (d + 2) % routes, 10f, 2.8f));
                    if (d == variantDay) title = variant.DisplayName + " xuất hiện";
                }
                if (boss != null && d == dayCount)
                {
                    waves.Add((boss, 1, 1, 0, 16f, 1f));
                    title = "TRÙM · " + (BossNames.TryGetValue(layout.Id, out string bossName) ? bossName : boss.DisplayName);
                }

                SerializedProperty day = days.GetArrayElementAtIndex(d - 1);
                day.FindPropertyRelative("title").stringValue = title;
                var used = waves.Select(wave => layout.Routes[wave.route].Name).Distinct();
                day.FindPropertyRelative("forecast").stringValue = "Dị Thể Sáp tới từ: " + string.Join(", ", used);
                float density = 1f + DensityPerDay * (d - 1);
                day.FindPropertyRelative("healthScale").floatValue = 1f + HealthPerDay * (d - 1);

                SerializedProperty entries = day.FindPropertyRelative("entries");
                entries.arraySize = waves.Count;
                for (int w = 0; w < waves.Count; w++)
                {
                    var wave = waves[w];
                    bool single = wave.count == 1;
                    SerializedProperty entry = entries.GetArrayElementAtIndex(w);
                    entry.FindPropertyRelative("wax").objectReferenceValue = wave.wax;
                    entry.FindPropertyRelative("count").intValue = single ? 1 : Mathf.RoundToInt(wave.count * density);
                    entry.FindPropertyRelative("groupSize").intValue = wave.group;
                    entry.FindPropertyRelative("route").intValue = wave.route;
                    entry.FindPropertyRelative("startDelay").floatValue = wave.delay;
                    entry.FindPropertyRelative("interval").floatValue = single ? wave.interval : wave.interval / density;
                }
            }
        }

        private static WaxDefinition LoadWax(Dictionary<int, string> table, int key)
        {
            return table.TryGetValue(key, out string name)
                ? AssetDatabase.LoadAssetAtPath<WaxDefinition>(WaxDataFolder + "/" + name + ".asset")
                : null;
        }

        // Wall names follow the art layers map_*_wall_lv0..3 (GDD 4.9).
        private static void WriteWall(SerializedProperty levels)
        {
            var plan = new (string label, float maxHp, int cost)[]
            {
                ("Rào phế liệu", 100f, 0),
                ("Tường bê tông", 180f, 120),
                ("Thép gia cố", 280f, 200),
                ("Tường điện", 400f, 300),
            };
            levels.arraySize = plan.Length;
            for (int i = 0; i < plan.Length; i++)
            {
                SerializedProperty level = levels.GetArrayElementAtIndex(i);
                level.FindPropertyRelative("label").stringValue = plan[i].label;
                level.FindPropertyRelative("maxHp").floatValue = plan[i].maxHp;
                level.FindPropertyRelative("cost").intValue = plan[i].cost;
            }
        }
    }
}
