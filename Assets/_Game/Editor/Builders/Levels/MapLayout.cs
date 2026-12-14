using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GuardianOfDawn.Editor
{
    // One map folder under Assets/Art/Maps: its art layers and what its layout.json says
    // (format in Assets/Art/Maps/README.md). Coordinates are units, origin bottom left, y up.
    public class MapLayout
    {
        public class Route
        {
            public string Name;
            public List<Vector2> Points = new List<Vector2>();
        }

        public class Plot
        {
            public Vector2 Slab;
            public Vector2 TowerPivot;
        }

        public class SquadPost
        {
            public SquadPostKind Kind;
            public Vector2 Position;
        }

        public string Folder { get; private set; }
        // File name stem shared by every layer, e.g. "map_old_town".
        public string Prefix { get; private set; }
        public int Id { get; private set; }
        public string Name { get; private set; }
        public int Days { get; private set; }
        public Vector2 Size { get; private set; }
        public float StructureScale { get; private set; } = 1f;
        public List<Route> Routes { get; } = new List<Route>();
        public List<Plot> Plots { get; } = new List<Plot>();
        // Where squads stand, in the order new squads take them (optional; no posts = no squads on the map).
        public List<SquadPost> SquadPosts { get; } = new List<SquadPost>();
        // Structure codes the map allows: mg, flame, mortar, reinf, tesla, net, cryo, solvent, decoy, pierce.
        public List<string> TowersAllowed { get; } = new List<string>();
        public List<int> EnemyTiers { get; } = new List<int>();
        // Middle of the wall cells ('#') in the grid.
        public Vector2 WallCenter { get; private set; }
        // Centre of every wall cell ('#').
        public List<Vector2> WallCells { get; } = new List<Vector2>();
        // "snow", or empty for a map with no weather.
        public string Weather { get; private set; } = "";
        // Open chasm ('v' in the grid) well clear of its rim, bridges and props: where mist may drift.
        public List<Rect> MistZones { get; } = new List<Rect>();

        public string BackgroundPath => this.Folder + "/" + this.Prefix + "_background.png";
        public string PlotsPath => this.Folder + "/" + this.Prefix + "_plots.png";
        public string WallPath(int level) => this.Folder + "/" + this.Prefix + "_wall_lv" + level + ".png";

        // Every map folder that has a layout file.
        public static IEnumerable<string> AllFolders()
        {
            const string root = "Assets/Art/Maps";
            return Directory.GetDirectories(root)
                .Select(folder => folder.Replace('\\', '/'))
                .Where(folder => Directory.GetFiles(folder, "*_layout.json").Length > 0)
                .OrderBy(folder => folder);
        }

        public static MapLayout Load(string folder)
        {
            folder = folder.TrimEnd('/');
            string[] layouts = Directory.GetFiles(folder, "*_layout.json");
            if (layouts.Length != 1) throw new IOException("Expected one *_layout.json in " + folder + ", found " + layouts.Length);

            string file = layouts[0].Replace('\\', '/');
            var json = (Dictionary<string, object>)MiniJson.Parse(File.ReadAllText(file));
            var layout = new MapLayout
            {
                Folder = folder,
                Prefix = Path.GetFileName(file).Replace("_layout.json", ""),
                Id = (int)Number(json["id"]),
                Name = (string)json["name"],
                Days = (int)Number(json["days"]),
            };

            var units = (Dictionary<string, object>)json["units"];
            layout.Size = Point(units["sizeUnits"]);
            float tile = 1f / (float)Number(units["gridTilesPerUnit"]);

            foreach (Dictionary<string, object> route in List(json["routes"]))
            {
                var parsed = new Route { Name = (string)route["name"] };
                foreach (object point in List(route["points"])) parsed.Points.Add(Point(point));
                layout.Routes.Add(parsed);
            }
            foreach (Dictionary<string, object> plot in List(json["towerPlots"]))
            {
                layout.Plots.Add(new Plot { Slab = Point(plot["slabCenter"]), TowerPivot = Point(plot["towerPivot"]) });
            }
            if (json.TryGetValue("squadPosts", out object posts))
            {
                foreach (Dictionary<string, object> post in List(posts))
                {
                    string kind = (string)post["kind"];
                    layout.SquadPosts.Add(new SquadPost
                    {
                        Kind = kind == "wall" ? SquadPostKind.Wall : kind == "support" ? SquadPostKind.Support : SquadPostKind.Road,
                        Position = Point(post["pos"]),
                    });
                }
            }
            // Optional: how much bigger than usual structures stand on this map, to fill its painted clearings.
            if (json.TryGetValue("structureScale", out object structureScale))
            {
                layout.StructureScale = (float)Number(structureScale);
            }
            if (json.TryGetValue("towersAllowed", out object towers))
            {
                foreach (object code in List(towers)) layout.TowersAllowed.Add((string)code);
            }
            if (json.TryGetValue("enemyTiers", out object tiers))
            {
                foreach (object tier in List(tiers)) layout.EnemyTiers.Add((int)Number(tier));
            }

            // The grid's first row is the top of the map.
            var grid = List(json["grid"]).Cast<string>().ToList();
            Vector2 sum = Vector2.zero;
            int count = 0;
            for (int row = 0; row < grid.Count; row++)
            {
                for (int column = 0; column < grid[row].Length; column++)
                {
                    if (grid[row][column] != '#') continue;
                    var cell = new Vector2((column + 0.5f) * tile, layout.Size.y - (row + 0.5f) * tile);
                    layout.WallCells.Add(cell);
                    sum += cell;
                    count++;
                }
            }
            layout.WallCenter = count > 0 ? sum / count : layout.Size * 0.5f;

            if (json.TryGetValue("weather", out object weather) && weather is string name) layout.Weather = name;
            var covered = new List<Rect>();
            if (json.TryGetValue("props", out object props))
            {
                foreach (Dictionary<string, object> prop in List(props))
                {
                    var rect = List(prop["rectUnits"]);
                    // Prop art overhangs its rect, a rope bridge sags below it.
                    const float overhang = 0.75f;
                    covered.Add(new Rect((float)Number(rect[0]) - overhang, (float)Number(rect[1]) - overhang,
                        (float)Number(rect[2]) + overhang * 2f, (float)Number(rect[3]) + overhang * 2f));
                }
            }
            FindMistZones(layout, grid, tile, covered);
            return layout;
        }

        // Chasm cells with chasm all round them (one cell sideways, three up and down, since a bridge's arch
        // hangs well below its deck), grouped into the rectangle each connected patch fills.
        private static void FindMistZones(MapLayout layout, List<string> grid, float tile, List<Rect> covered)
        {
            int rows = grid.Count;
            int columns = rows > 0 ? grid[0].Length : 0;
            bool Chasm(int row, int column) =>
                row < 0 || row >= rows || column < 0 || column >= columns || grid[row][column] == 'v';
            Vector2 Center(int row, int column) => new Vector2((column + 0.5f) * tile, layout.Size.y - (row + 0.5f) * tile);

            var open = new bool[rows, columns];
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    bool clear = !covered.Any(rect => rect.Contains(Center(row, column)));
                    for (int dy = -3; dy <= 3 && clear; dy++)
                    {
                        for (int dx = -1; dx <= 1 && clear; dx++) clear = Chasm(row + dy, column + dx);
                    }
                    open[row, column] = clear;
                }
            }

            var seen = new bool[rows, columns];
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    if (!open[row, column] || seen[row, column]) continue;
                    int minRow = row, maxRow = row, minColumn = column, maxColumn = column;
                    var pending = new Stack<(int row, int column)>();
                    pending.Push((row, column));
                    seen[row, column] = true;
                    while (pending.Count > 0)
                    {
                        (int r, int c) = pending.Pop();
                        minRow = Mathf.Min(minRow, r);
                        maxRow = Mathf.Max(maxRow, r);
                        minColumn = Mathf.Min(minColumn, c);
                        maxColumn = Mathf.Max(maxColumn, c);
                        foreach ((int nr, int nc) in new[] { (r + 1, c), (r - 1, c), (r, c + 1), (r, c - 1) })
                        {
                            if (nr < 0 || nr >= rows || nc < 0 || nc >= columns || !open[nr, nc] || seen[nr, nc]) continue;
                            seen[nr, nc] = true;
                            pending.Push((nr, nc));
                        }
                    }
                    layout.MistZones.Add(Rect.MinMaxRect(minColumn * tile, layout.Size.y - (maxRow + 1) * tile,
                        (maxColumn + 1) * tile, layout.Size.y - minRow * tile));
                }
            }
        }

        private static List<object> List(object value) => (List<object>)value;

        private static double Number(object value) => System.Convert.ToDouble(value, CultureInfo.InvariantCulture);

        private static Vector2 Point(object value)
        {
            var pair = List(value);
            return new Vector2((float)Number(pair[0]), (float)Number(pair[1]));
        }
    }
}
