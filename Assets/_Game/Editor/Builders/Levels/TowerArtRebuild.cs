using System;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace GuardianOfDawn.Editor
{
    // Rebuilds one tower's art prefab after its sprites change, without rebuilding the level scenes (the
    // prefab keeps its GUID, so scenes pick the new art up). From the command line it can also open a
    // level and press Play, to look at the tower right away:
    //   Unity.exe -projectPath . -executeMethod GuardianOfDawn.Editor.TowerArtRebuild.RebuildAndPlay
    //             -tower pierce -scene Assets/Scenes/WhitePlains/WhitePlains.unity
    public static class TowerArtRebuild
    {
        [MenuItem("Guardian Of Dawn/Art/Rebuild All Tower Prefabs")]
        public static void RebuildAll()
        {
            LevelArtBuilder.BuildAll();
            AssetDatabase.SaveAssets();
        }

        public static void RebuildAndPlay()
        {
            string code = Arg("-tower") ?? "pierce";
            string scene = Arg("-scene") ?? "Assets/Scenes/WhitePlains/WhitePlains.unity";
            TowerCatalog.Tower? tower = TowerCatalog.ForCode(code);
            if (tower == null) throw new ArgumentException("Unknown tower code " + code);
            LevelArtBuilder.BuildTowerPrefab(tower.Value);
            AssetDatabase.SaveAssets();
            // -level Assets/_Game/Data/Levels/<Map>.asset also rebuilds that level's scene, so its build
            // buttons pick up a changed name or icon from the catalog.
            string levelPath = Arg("-level");
            if (levelPath != null)
            {
                var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(levelPath);
                if (level == null) throw new ArgumentException("No LevelDefinition at " + levelPath);
                LevelSceneBuilder.Build(level);
            }
            EditorSceneManager.OpenScene(scene);
            EditorApplication.EnterPlaymode();
        }

        private static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
