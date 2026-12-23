using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static GuardianOfDawn.Editor.UiKit;

namespace GuardianOfDawn.Editor
{
    // Map 3, Phố cổ đổ nát (GDD 5.3): adds what map 3 needs on top of the level the team made: solar storms,
    // tier 3 research paid in M3 samples (with Tháp làm lạnh, Tháp phun dung môi and Mồi nhiệt locked until
    // researched), the NL3 reward, and a forecast that names the map's two attack directions. Also gives the
    // Thợ săn and Công binh their role numbers (GDD 4.6). Leaves the waves and the wax alone. Safe to run again.
    public static class OldTownSetup
    {
        private const string LevelPath = "Assets/_Game/Data/Levels/OldTown.asset";
        private const string MapFolder = "Assets/Art/Maps/OldTown";
        private const string SquadFolder = "Assets/_Game/Data/Squads";

        // Research done on maps 1-2 (GDD 4.9, tiers 1-2).
        private static readonly string[] StartingResearch =
            { "R01", "R02", "R03", "R04", "R05", ResearchState.SunRod, "R08", "R09", "R20", "R21" };

        // Tier 3 nodes that do something in the game. R12 (wall Hồi phục branch), R13 (squad healing at night)
        // and C2 (cure milestone) wait for the systems they need. Sample costs are playtest starting points.
        private static readonly (string id, string name, string effect, int cost, string requires)[] Nodes =
        {
            (ResearchState.AntiWaxSolvent, "Dung môi chống sáp", "Đạn dung môi của Thợ săn và lửa của Súng phun lửa ngăn Dị Thể Sáp hồi máu lâu gấp đôi.", 4, "R04"),
            (ResearchState.SolventSprayer, "Tháp phun dung môi", "Mở khóa Tháp phun dung môi: khắc chế Dị Thể Sáp hồi phục và Sáp bào tử.", 4, ResearchState.AntiWaxSolvent),
            (ResearchState.HeatDecoy, "Mồi nhiệt", "Mở khóa Mồi nhiệt: kéo Dị Thể Sáp ra khỏi vòng hồi máu.", 4, "R21"),
            (ResearchState.CryoTower, "Tháp làm lạnh", "Mở khóa Tháp làm lạnh: sẵn sàng trước Dị Thể Sáp thấu kính ở bản đồ 4.", 5, "R02"),
        };

        // Build options locked behind research on this map, by prefab name.
        private static readonly Dictionary<string, string> Locks = new Dictionary<string, string>
        {
            { "Cryo Aura", ResearchState.CryoTower },
            { "Solvent Sprayer", ResearchState.SolventSprayer },
            { "Heat Decoy", ResearchState.HeatDecoy },
        };

        [MenuItem("Guardian Of Dawn/Levels/Set Up Old Town (Map 3)")]
        public static void Run()
        {
            var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelPath);
            if (level == null)
            {
                Debug.LogError("OldTownSetup: missing " + LevelPath);
                return;
            }
            ApplyLevel(level, MapLayout.Load(MapFolder));
            ApplySquadRoles();
            AssetDatabase.SaveAssets();
            LevelSceneBuilder.Build(level);
        }

        private static void ApplyLevel(LevelDefinition level, MapLayout layout)
        {
            Set(level, so =>
            {
                // GDD 5.3: 12% a day; no storm on the day the spore wax arrive (6) nor on the boss day (12).
                so.FindProperty("stormChance").floatValue = 0.12f;
                SerializedProperty free = so.FindProperty("stormFreeDays");
                free.arraySize = 2;
                free.GetArrayElementAtIndex(0).intValue = 6;
                free.GetArrayElementAtIndex(1).intValue = 12;
                so.FindProperty("reward").stringValue = "NL3 · Hạt giống kho lạnh";

                SerializedProperty starting = so.FindProperty("startingResearch");
                starting.arraySize = StartingResearch.Length;
                for (int i = 0; i < StartingResearch.Length; i++) starting.GetArrayElementAtIndex(i).stringValue = StartingResearch[i];

                SerializedProperty nodes = so.FindProperty("researchNodes");
                nodes.arraySize = Nodes.Length;
                for (int i = 0; i < Nodes.Length; i++)
                {
                    SerializedProperty node = nodes.GetArrayElementAtIndex(i);
                    node.FindPropertyRelative("id").stringValue = Nodes[i].id;
                    node.FindPropertyRelative("displayName").stringValue = Nodes[i].name;
                    node.FindPropertyRelative("effect").stringValue = Nodes[i].effect;
                    node.FindPropertyRelative("sampleTier").intValue = 3;
                    node.FindPropertyRelative("sampleCost").intValue = Nodes[i].cost;
                    SerializedProperty requires = node.FindPropertyRelative("requires");
                    requires.arraySize = 1;
                    requires.GetArrayElementAtIndex(0).stringValue = Nodes[i].requires;
                }

                SerializedProperty options = so.FindProperty("buildOptions");
                for (int i = 0; i < options.arraySize; i++)
                {
                    SerializedProperty option = options.GetArrayElementAtIndex(i);
                    Object prefab = option.FindPropertyRelative("prefab").objectReferenceValue;
                    string research = prefab != null && Locks.TryGetValue(prefab.name, out string id) ? id : "";
                    option.FindPropertyRelative("research").stringValue = research;
                }

                WriteForecasts(so.FindProperty("days"), layout);
            });
            EditorUtility.SetDirty(level);
        }

        // GDD 5.3 gives map 3 two attack directions (HƯỚNG 1 left, HƯỚNG 2 right), but the layout has four
        // routes: two per entrance. Routes that start at the same spot share a direction, numbered in route order.
        private static void WriteForecasts(SerializedProperty days, MapLayout layout)
        {
            var directionOf = new int[layout.Routes.Count];
            var starts = new List<Vector2>();
            for (int r = 0; r < layout.Routes.Count; r++)
            {
                Vector2 start = layout.Routes[r].Points[0];
                int found = starts.FindIndex(s => Vector2.Distance(s, start) < 0.5f);
                if (found < 0)
                {
                    starts.Add(start);
                    found = starts.Count - 1;
                }
                directionOf[r] = found + 1;
            }

            for (int d = 0; d < days.arraySize; d++)
            {
                SerializedProperty entries = days.GetArrayElementAtIndex(d).FindPropertyRelative("entries");
                var names = new List<string>();
                for (int e = 0; e < entries.arraySize; e++)
                {
                    int route = entries.GetArrayElementAtIndex(e).FindPropertyRelative("route").intValue;
                    if (route < 0 || route >= directionOf.Length) continue;
                    string name = "Hướng " + directionOf[route];
                    if (!names.Contains(name)) names.Add(name);
                }
                names.Sort();
                days.GetArrayElementAtIndex(d).FindPropertyRelative("forecast").stringValue =
                    names.Count > 0 ? "Dị Thể Sáp tới từ: " + string.Join(", ", names) : "";
            }
        }

        // GDD 4.6: Thợ săn's solvent rounds and blocking, Công binh's wall repair and day rebuilds.
        private static void ApplySquadRoles()
        {
            SetSquad("Hunter", so =>
            {
                so.FindProperty("healBlockSeconds").floatValue = 2.5f;
                so.FindProperty("blocksPerSoldier").intValue = 1;
                so.FindProperty("blockRadius").floatValue = 0.6f;
            });
            SetSquad("Engineer", so =>
            {
                so.FindProperty("wallRepairPerSecond").floatValue = 1.5f;
                so.FindProperty("rebuildSeconds").floatValue = 8f;
                so.FindProperty("wallHpPerXp").floatValue = 10f;
                so.FindProperty("xpPerRebuild").intValue = 3;
            });
        }

        private static void SetSquad(string name, System.Action<SerializedObject> write)
        {
            var squad = AssetDatabase.LoadAssetAtPath<SquadDefinition>($"{SquadFolder}/{name}.asset");
            if (squad == null)
            {
                Debug.LogError($"OldTownSetup: missing {SquadFolder}/{name}.asset");
                return;
            }
            Set(squad, write);
            EditorUtility.SetDirty(squad);
        }
    }
}
