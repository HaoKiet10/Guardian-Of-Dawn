using UnityEditor;
using UnityEngine;
using static GuardianOfDawn.Editor.UiKit;

namespace GuardianOfDawn.Editor
{
    // Map 4, Đồng bằng trắng (GDD 5.3): makes the level the team's way (LevelSeeds, then LevelSceneBuilder) and adds
    // what map 4 needs on top: solar storms, research nodes paid in M4 samples, the Living Prism's skills, samples
    // and boss flags on the wax, and the NL4 reward. Plan: production/plans/map-4-white-plains.md.
    // Decisions: design/quick-specs/map-4-open-decisions-2026-11-29.md. Safe to run again.
    public static class WhitePlainsSetup
    {
        private const string MapFolder = "Assets/Art/Maps/WhitePlains";
        private const string WaxFolder = "Assets/_Game/Data/Wax";
        private const string TraitFolder = "Assets/_Game/Data/WaxTraits";

        // GDD 4.8: map N's wax drop sample N. Variants count for the map that introduces them.
        private static readonly (string wax, int sample, bool boss, string name)[] WaxData =
        {
            ("Standard Wax", 1, false, null), ("Shard Wax", 1, false, null),
            ("Tiger Wax", 2, false, null), ("Shell Wax", 2, false, null),
            ("Healer Wax", 3, false, null), ("Spore Wax", 3, false, null),
            ("Lens Wax", 4, false, null), ("Mirror Wax", 4, false, null),
            ("Ultimate Wax", 5, false, null), ("Rally Wax", 5, false, null),
            // Bosses carry their GDD 5.3 name, shown on the boss health bar.
            ("Primordial Wax", 1, true, "Sáp Nguyên Thủy"), ("Alpha Tiger Wax", 2, true, "Hổ Sáp Đầu Đàn"),
            ("Mother Tree Wax", 3, true, "Cây Sáp Mẹ"), ("Prism Wax", 4, true, "Lăng Kính Sống"),
            ("Myriad Wax", 5, true, "Khối Sáp Vạn Người"),
        };

        [MenuItem("Guardian Of Dawn/Levels/Set Up White Plains (Map 4)")]
        public static void Run()
        {
            LevelDefinition level = LevelSeeds.CreateFromMapFolder(MapFolder);
            ApplyWaxData();
            ApplyPrism();
            ApplyLevel(level);
            AssetDatabase.SaveAssets();
            LevelSceneBuilder.Build(level);
        }

        private static void ApplyLevel(LevelDefinition level)
        {
            Set(level, so =>
            {
                // Map 4 is harder than the Harbor the seed numbers were tuned on: three routes, lens wax that
                // destroy structures, and storms. More to start with, and more from each kill (playtest feedback).
                so.FindProperty("startResources").intValue = 400;
                so.FindProperty("dropScale").floatValue = 0.75f;

                // GDD 5.3: 15% a day; quick spec Q4: no storm on the bottleneck days 6 and 12.
                so.FindProperty("stormChance").floatValue = 0.15f;
                SerializedProperty free = so.FindProperty("stormFreeDays");
                free.arraySize = 2;
                free.GetArrayElementAtIndex(0).intValue = 6;
                free.GetArrayElementAtIndex(1).intValue = 12;
                so.FindProperty("reward").stringValue = "NL4 · Lõi khúc xạ";

                // Research done on maps 1-3 (GDD 4.9, tiers 1-3), and map 4's nodes. Sample costs are playtest
                // starting points: the GDD does not give them yet.
                string[] starting = { "R01", "R02", "R03", "R04", "R05", ResearchState.SunRod, "R08", "R09", ResearchState.CryoTower, "R12", "R20", "R21", "R22", "R23" };
                SerializedProperty startingProp = so.FindProperty("startingResearch");
                startingProp.arraySize = starting.Length;
                for (int i = 0; i < starting.Length; i++) startingProp.GetArrayElementAtIndex(i).stringValue = starting[i];

                var nodes = new[]
                {
                    (ResearchState.ReflectivePlating, "Giáp phản quang", "Công trình bị bão hoặc tia hội tụ đánh trúng chỉ quá nhiệt: nghỉ tới đêm, giữ nguyên cấp. Trúng lần hai trong ngày mới bị phá.", 6, ResearchState.SunRod),
                    (ResearchState.FieldWorkshop, "Xưởng dã chiến", "Xây lại công trình bị phá chỉ tốn 25% giá xây thay vì 50%.", 5, "R08"),
                    (ResearchState.PiercingCannon, "Pháo xuyên giáp", "Mở khóa Pháo xuyên giáp: sẵn sàng trước Dị Thể Sáp tối thượng ở bản đồ 5.", 6, "R02"),
                };
                SerializedProperty nodeProp = so.FindProperty("researchNodes");
                nodeProp.arraySize = nodes.Length;
                for (int i = 0; i < nodes.Length; i++)
                {
                    SerializedProperty node = nodeProp.GetArrayElementAtIndex(i);
                    node.FindPropertyRelative("id").stringValue = nodes[i].Item1;
                    node.FindPropertyRelative("displayName").stringValue = nodes[i].Item2;
                    node.FindPropertyRelative("effect").stringValue = nodes[i].Item3;
                    node.FindPropertyRelative("sampleTier").intValue = 4;
                    node.FindPropertyRelative("sampleCost").intValue = nodes[i].Item4;
                    SerializedProperty requires = node.FindPropertyRelative("requires");
                    requires.arraySize = 1;
                    requires.GetArrayElementAtIndex(0).stringValue = nodes[i].Item5;
                }

                // R24 unlocks the piercing cannon (GDD 4.9); everything else here was unlocked on maps 1-3.
                SerializedProperty options = so.FindProperty("buildOptions");
                for (int i = 0; i < options.arraySize; i++)
                {
                    SerializedProperty option = options.GetArrayElementAtIndex(i);
                    Object prefab = option.FindPropertyRelative("prefab").objectReferenceValue;
                    bool locked = prefab != null && prefab.name == "Piercing Cannon";
                    option.FindPropertyRelative("research").stringValue = locked ? ResearchState.PiercingCannon : "";
                }
            });
            EditorUtility.SetDirty(level);
        }

        private static void ApplyWaxData()
        {
            foreach (var entry in WaxData)
            {
                var wax = AssetDatabase.LoadAssetAtPath<WaxDefinition>($"{WaxFolder}/{entry.wax}.asset");
                if (wax == null)
                {
                    Debug.LogWarning($"WhitePlainsSetup: missing {WaxFolder}/{entry.wax}.asset");
                    continue;
                }
                Set(wax, so =>
                {
                    so.FindProperty("sampleTier").intValue = entry.sample;
                    so.FindProperty("isBoss").boolValue = entry.boss;
                    if (entry.name != null) so.FindProperty("displayName").stringValue = entry.name;
                });
                EditorUtility.SetDirty(wax);
            }
        }

        // Trùm 4 – Lăng Kính Sống (GDD 5.3): Hội tụ every ~20 s with a longer reach, Hội tụ đa điểm at 50% HP on
        // the 3 strongest structures (quick spec Q5), Da gương, and Mở lõi (x2 damage while it focuses light).
        private static void ApplyPrism()
        {
            var boss = AssetDatabase.LoadAssetAtPath<WaxDefinition>($"{WaxFolder}/Prism Wax.asset");
            var mirror = AssetDatabase.LoadAssetAtPath<WaxTrait>($"{TraitFolder}/Mirror.asset");
            if (boss == null || mirror == null)
            {
                Debug.LogError("WhitePlainsSetup: Prism Wax (the map 4 boss) or the Mirror trait is missing; run the roster builder first");
                return;
            }

            Convergence focus = Trait<Convergence>("Prism Focus", so =>
            {
                so.FindProperty("channelTime").floatValue = 5f;
                so.FindProperty("reach").floatValue = 3f;
                so.FindProperty("cooldown").floatValue = 15f;
            });
            MultiFocus multiFocus = Trait<MultiFocus>("Prism Multi Focus", so =>
            {
                so.FindProperty("hpThreshold").floatValue = 0.5f;
                so.FindProperty("targetCount").intValue = 3;
                so.FindProperty("chargeTime").floatValue = 5f;
            });
            OpenCore openCore = Trait<OpenCore>("Prism Open Core", so => so.FindProperty("damageMultiplier").floatValue = 2f);

            Set(boss, so =>
            {
                SerializedProperty traits = so.FindProperty("traits");
                WaxTrait[] list = { focus, multiFocus, mirror, openCore };
                traits.arraySize = list.Length;
                for (int i = 0; i < list.Length; i++) traits.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
            });
            EditorUtility.SetDirty(boss);
        }

        private static T Trait<T>(string name, System.Action<SerializedObject> configure) where T : WaxTrait
        {
            string path = $"{TraitFolder}/{name}.asset";
            var trait = AssetDatabase.LoadAssetAtPath<T>(path);
            if (trait == null)
            {
                trait = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(trait, path);
            }
            Set(trait, configure);
            EditorUtility.SetDirty(trait);
            return trait;
        }
    }
}
