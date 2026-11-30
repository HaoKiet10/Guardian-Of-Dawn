using System.Collections.Generic;
using System.IO;
using System.Linq;
using GuardianOfDawn.Editor;
using NUnit.Framework;
using UnityEngine;

namespace GuardianOfDawn.Tests
{
    // Checks that every map folder can be turned into a level: its layout reads, its art layers exist,
    // its routes end at the wall, and the structures it offers have art. Run these after adding a map.
    public class MapDataTests
    {
        private static IEnumerable<string> MapFolders() => MapLayout.AllFolders();

        [Test]
        public void FindsAllFiveMaps()
        {
            Assert.That(MapLayout.AllFolders().Count(), Is.GreaterThanOrEqualTo(5));
        }

        [TestCaseSource(nameof(MapFolders))]
        public void Layout_Reads_WithRoutesPlotsAndSize(string folder)
        {
            MapLayout layout = MapLayout.Load(folder);

            Assert.That(layout.Name, Is.Not.Empty);
            Assert.That(layout.Days, Is.GreaterThan(0));
            Assert.That(layout.Size, Is.EqualTo(new Vector2(20f, 12f)));
            Assert.That(layout.Routes, Is.Not.Empty);
            Assert.That(layout.Routes.All(route => route.Points.Count >= 2), Is.True);
            Assert.That(layout.Plots, Is.Not.Empty);
        }

        [TestCaseSource(nameof(MapFolders))]
        public void Layout_ArtLayersExist(string folder)
        {
            MapLayout layout = MapLayout.Load(folder);

            Assert.That(File.Exists(layout.BackgroundPath), layout.BackgroundPath);
            Assert.That(File.Exists(layout.PlotsPath), layout.PlotsPath);
            Assert.That(File.Exists(layout.WallPath(0)), layout.WallPath(0));
        }

        [TestCaseSource(nameof(MapFolders))]
        public void Layout_PlotsAreInsideTheMap(string folder)
        {
            MapLayout layout = MapLayout.Load(folder);
            var bounds = new Rect(Vector2.zero, layout.Size);

            foreach (MapLayout.Plot plot in layout.Plots)
            {
                Assert.That(bounds.Contains(plot.TowerPivot), Is.True, "plot pivot " + plot.TowerPivot);
            }
        }

        [TestCaseSource(nameof(MapFolders))]
        public void Layout_RoutesEndNearTheWall(string folder)
        {
            MapLayout layout = MapLayout.Load(folder);

            foreach (MapLayout.Route route in layout.Routes)
            {
                float distance = Vector2.Distance(route.Points.Last(), layout.WallCenter);
                Assert.That(distance, Is.LessThan(6f), route.Name + " ends " + distance + " units from the wall");
            }
        }

        [Test]
        public void Catalog_EveryStructureHasTierZeroArt()
        {
            foreach (TowerCatalog.Tower tower in TowerCatalog.Towers)
            {
                string sheet = TowerCatalog.TowerArt + "/" + tower.artFolder + "/" + tower.artPrefix + "_t0_base_idle.png";
                Assert.That(File.Exists(sheet), sheet);
                Assert.That(tower.description, Is.Not.Empty, tower.prefab);
            }
        }

        [Test]
        public void MiniJson_ReadsNestedArraysAndEscapes()
        {
            var json = (Dictionary<string, object>)MiniJson.Parse("{\"a\": [[1, 2.5], [-3, 4e1]], \"b\": \"C\\u1ea7u c\\u1ea3ng\", \"c\": true, \"d\": null}");

            var pairs = (List<object>)json["a"];
            Assert.That(((List<object>)pairs[0])[1], Is.EqualTo(2.5));
            Assert.That(((List<object>)pairs[1])[1], Is.EqualTo(40.0));
            Assert.That(json["b"], Is.EqualTo("Cầu cảng"));
            Assert.That(json["c"], Is.EqualTo(true));
            Assert.That(json["d"], Is.Null);
        }
    }
}
