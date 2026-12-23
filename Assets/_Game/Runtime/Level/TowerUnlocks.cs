using System;
using System.Collections.Generic;

namespace GuardianOfDawn
{
    // Which campaign map first gives each structure. The player starts with the four basic ones; every later
    // map adds the towers that answer the wax it brings in, so each new tower arrives with the wax it counters:
    //   map 1 Ngoại ô           + Tháp điện chuỗi           Sáp vụn come in swarms
    //   map 2 Cầu cảng          + Tháp phóng lưới           Sáp hổ and its leader are fast
    //   map 3 Phố cổ đổ nát     + Tháp phun dung môi, Mồi nhiệt   Sáp hồi phục heal, Sáp bào tử burst, Cây Sáp Mẹ
    //   map 4 Đồng bằng trắng   + Tháp làm lạnh, Cột thu sáng     Sáp thấu kính and Lăng Kính Sống focus light
    //   map 5 Đài thiên văn     + Pháo xuyên giáp           Sáp tối thượng, Sáp kích động
    // A tower stays offered on every map after the one that gives it. Clearing a map tells the player which
    // towers the next one adds (LevelHud), and the build bar marks the towers new on the map being played.
    // The level assets offer exactly this (TowerUnlocksTests checks it).
    public static class TowerUnlocks
    {
        public struct Unlock
        {
            // The StructureDefinition asset's name.
            public string structure;
            // Its name in the game.
            public string label;
            // The campaign map (scene) that first offers it.
            public string scene;
            // The wax it is given for, shown to the player. Empty for the starting towers.
            public string answers;
        }

        private static readonly Unlock[] Table =
        {
            new Unlock { structure = "Machine Gun", label = "Súng máy", scene = "Outskirts" },
            new Unlock { structure = "Flame Thrower", label = "Súng phun lửa", scene = "Outskirts" },
            new Unlock { structure = "Mortar", label = "Súng cối", scene = "Outskirts" },
            new Unlock { structure = "Fortifier", label = "Tháp gia cố", scene = "Outskirts" },
            new Unlock { structure = "Chain Tesla", label = "Tháp điện chuỗi", scene = "Outskirts", answers = "Sáp vụn đi thành bầy" },
            new Unlock { structure = "Net Launcher", label = "Tháp phóng lưới", scene = "Harbor", answers = "Dị Thể Sáp hổ, Hổ Sáp Đầu Đàn" },
            new Unlock { structure = "Solvent Sprayer", label = "Tháp phun dung môi", scene = "OldTown", answers = "Dị Thể Sáp hồi phục, Sáp bào tử, Cây Sáp Mẹ" },
            new Unlock { structure = "Heat Decoy", label = "Mồi nhiệt", scene = "OldTown", answers = "Cây Sáp Mẹ, kéo Sáp bào tử nổ xa tường" },
            new Unlock { structure = "Cryo Aura", label = "Tháp làm lạnh", scene = "WhitePlains", answers = "Dị Thể Sáp thấu kính, Lăng Kính Sống" },
            new Unlock { structure = "Sun Rod", label = "Cột thu sáng", scene = "WhitePlains", answers = "tia hội tụ của Sáp thấu kính và Lăng Kính Sống" },
            new Unlock { structure = "Piercing Cannon", label = "Pháo xuyên giáp", scene = "Observatory", answers = "Dị Thể Sáp tối thượng, Sáp kích động" },
        };

        public static IReadOnlyList<Unlock> All => Table;

        // 1-based campaign map that first offers the structure; 0 when it is not in the table.
        public static int MapOf(string structure)
        {
            foreach (Unlock unlock in Table)
            {
                if (unlock.structure == structure) return MapNumber(unlock.scene);
            }
            return 0;
        }

        // The player has the structure in this campaign: a starting one, or the map before the one that gives it
        // is cleared (so that map is open). Structures not in the table count as had.
        public static bool IsOwned(string structure, CampaignSave.Progress progress)
        {
            int map = MapOf(structure);
            return map <= 1 || (progress != null && progress.IsCleared(CampaignSave.Campaign[map - 2]));
        }

        // The table entry of a structure, if it has one.
        public static bool TryGet(string structure, out Unlock found)
        {
            foreach (Unlock unlock in Table)
            {
                if (unlock.structure != structure) continue;
                found = unlock;
                return true;
            }
            found = default;
            return false;
        }

        // 1-based position of a scene in the campaign; 0 outside it.
        public static int MapNumber(string scene) => Array.IndexOf(CampaignSave.Campaign, scene) + 1;

        // The towers a campaign map adds for the wax it brings in (none outside the campaign).
        public static List<Unlock> NewOn(string scene)
        {
            var found = new List<Unlock>();
            int map = MapNumber(scene);
            if (map <= 0) return found;
            foreach (Unlock unlock in Table)
            {
                // The starting towers (no wax named) are never "new".
                if (MapNumber(unlock.scene) == map && !string.IsNullOrEmpty(unlock.answers)) found.Add(unlock);
            }
            return found;
        }

        // The structure is one the given campaign map adds for its wax (the four starting towers are not).
        public static bool IsNewOn(string structure, string scene)
        {
            foreach (Unlock unlock in NewOn(scene))
            {
                if (unlock.structure == structure) return true;
            }
            return false;
        }

        // What the next map adds, as one line for the win screen, e.g. "Tháp phóng lưới (khắc chế ...)". Empty
        // when there is no next map or it adds nothing.
        public static string NextMapLine(string scene)
        {
            string next = CampaignSave.NextAfter(scene);
            if (string.IsNullOrEmpty(next)) return "";
            var parts = new List<string>();
            foreach (Unlock unlock in NewOn(next)) parts.Add(unlock.label + " (khắc chế " + unlock.answers + ")");
            return string.Join(", ", parts);
        }
    }
}
