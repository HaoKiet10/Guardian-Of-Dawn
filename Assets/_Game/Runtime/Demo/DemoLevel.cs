using System.Collections.Generic;
using UnityEngine;

namespace GuardianOfDawn
{
    // Turns a campaign map's level into its demo: a copy made when the map loads, with a single day built from the
    // wax of the real days, so a map whose wax change needs no work here. The day has two waves. First every kind of
    // wax walks in by itself, a few at a time, then each kind of boss, so each can be watched. Then the flood: every
    // kind and all the bosses (DemoLibrary) pour out of every road at once, with a solar storm if the map's demo
    // asks for one.
    public static class DemoLevel
    {
        private const float FirstWave = 0.5f;
        // The introductions: this many of a kind, and the seconds each kind and each boss has to itself.
        private const int IntroPack = 3;
        private const float KindSeconds = 4f, BossSeconds = 8f;
        // The whole flood is out after this long.
        private const float FloodSeconds = 10f;
        private const float BossGap = 1.5f;
        private const int Pack = 4;

        public static LevelDefinition Create(LevelDefinition real, DemoLibrary.Map map, IReadOnlyList<Squad> squads, int routeCount)
        {
            var kinds = new List<WaxDefinition>();
            foreach (LevelDefinition.Day day in real.Days)
            {
                foreach (LevelDefinition.WaveEntry entry in day.entries)
                {
                    if (entry.wax == null) continue;
                    if (!entry.wax.IsBoss && !kinds.Contains(entry.wax)) kinds.Add(entry.wax);
                }
            }

            // Everything the map's towers and squads need is researched.
            var research = new List<string>(real.StartingResearch);
            foreach (LevelDefinition.BuildOption option in real.BuildOptions) research.Add(option.research);
            foreach (Squad squad in squads)
            {
                if (squad != null && squad.Definition != null) research.Add(squad.Definition.Research);
            }

            return real.CopyForDemo(new[] { TheDay(kinds, map, routeCount) }, map.resources, research.ToArray(), map.storm ? 1 : 0);
        }

        private static LevelDefinition.Day TheDay(List<WaxDefinition> kinds, DemoLibrary.Map map, int routeCount)
        {
            var entries = new List<LevelDefinition.WaveEntry>();
            var names = new List<string>();
            float at = FirstWave;
            int turn = 0;
            foreach (WaxDefinition kind in kinds)
            {
                entries.Add(Entry(kind, IntroPack, IntroPack, Route(turn++, routeCount), at, 1f, 0));
                at += KindSeconds;
            }
            foreach (DemoLibrary.Boss boss in map.bosses)
            {
                entries.Add(Entry(boss.wax, 1, 1, Route(turn++, routeCount), at, 1f, 0));
                at += BossSeconds;
            }

            // The flood. One of each boss first, then the seconds and thirds.
            int come = 0, most = 0;
            foreach (DemoLibrary.Boss boss in map.bosses)
            {
                names.Add(boss.wax.DisplayName + (boss.count > 1 ? " ×" + boss.count : ""));
                most = Mathf.Max(most, boss.count);
            }
            for (int round = 0; round < most; round++)
            {
                foreach (DemoLibrary.Boss boss in map.bosses)
                {
                    if (round >= boss.count) continue;
                    entries.Add(Entry(boss.wax, 1, 1, Route(come, routeCount), at + come * BossGap, 1f, 1));
                    come++;
                }
            }
            // Every kind at the same time, all along the flood, on every road.
            foreach (WaxDefinition kind in kinds)
            {
                int packs = Mathf.Max(1, Mathf.CeilToInt(map.hordePerKind / (kind.IsLarge ? 5f : 1f) / Pack));
                entries.Add(Entry(kind, packs * Pack, Pack, -1, at + entries.Count % 5 * 0.1f, FloodSeconds / packs, 1));
            }
            string who = string.Join(", ", names);
            return new LevelDefinition.Day
            {
                title = "Từng loại ra mắt, rồi tất cả cùng tràn tới",
                forecast = "Từng loại ra mắt, rồi tất cả tràn tới, trùm: " + who + (map.storm ? ", có bão mặt trời" : ""),
                healthScale = map.health,
                entries = entries.ToArray(),
            };
        }

        private static int Route(int index, int routeCount) => routeCount > 0 ? index % routeCount : 0;

        private static LevelDefinition.WaveEntry Entry(WaxDefinition wax, int count, int groupSize, int route, float startDelay, float interval, int wave) =>
            new LevelDefinition.WaveEntry { wax = wax, count = count, groupSize = groupSize, route = route, startDelay = startDelay, interval = interval, wave = wave };
    }
}
