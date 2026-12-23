using System.Collections.Generic;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace GuardianOfDawn.Editor
{
    // Cuts the soldier sheets in Assets/Art/Squads/Looks (drawn by Tools/ArtGen/gen_soldier_lowpoly.py)
    // into sprites, makes a SoldierLook for every type and rank, and gives them and the road fight's numbers to the
    // squad definitions. Safe to run again: it updates what is there.
    public static class SoldierLookBuilder
    {
        private const string Art = "Assets/Art/Squads/Looks";
        private const string Data = "Assets/_Game/Data/Squads";
        // An effect's cell. The soldiers' cells differ: a wider view is drawn in a wider cell.
        private const int Cell = 128;
        // The foot of the flag's pole in its cell.
        private static readonly Vector2 FlagFoot = new Vector2(0.508f, 0.08f);
        // World units per unit of the drawn model.
        private const float ModelUnit = 0.0062f;

        private class Kind
        {
            public string name;
            public float view, fallView, top;
            public Color[] shot;
            public Vector3[] muzzle;
            public Vector3 weld;
        }

        private static readonly Kind[] Kinds =
        {
            new Kind
            {
                name = "Warden", view = 152f, fallView = 204f, top = 110f, shot = new[] { Hex(0xffe08a), Hex(0xffb27a), Hex(0xffcf57) },
                muzzle = new[] { new Vector3(51f, -9f, 70f), new Vector3(55f, -9f, 71f), new Vector3(59f, -9f, 72f) },
            },
            new Kind
            {
                name = "Hunter", view = 184f, fallView = 236f, top = 116f, shot = new[] { Hex(0xa6ff4d), Hex(0xa6ff4d), Hex(0xa6ff4d) },
                muzzle = new[] { new Vector3(55f, -9f, 72f), new Vector3(57f, -9f, 72f), new Vector3(59f, -9f, 72f) },
            },
            new Kind
            {
                name = "Engineer", view = 184f, fallView = 204f, top = 130f, shot = new[] { Hex(0x86dbd2), Hex(0x86dbd2), Hex(0x86dbd2) },
                muzzle = new[] { new Vector3(46f, -10f, 74f), new Vector3(46f, -10f, 74f), new Vector3(46f, -10f, 74f) },
                weld = new Vector3(39f, -16f, 41f),
            },
        };

        private static readonly float[] RankScale = { 1f, 1.08f, 1.17f };

        [MenuItem("Guardian Of Dawn/Art/Build Soldier Looks")]
        public static void Build()
        {
            Dictionary<string, Sprite> atlas = CutEffects();
            SoldierEffects effects = MakeEffects(atlas);
            foreach (Kind kind in Kinds)
            {
                var looks = new SoldierLook[SquadDefinition.MaxRank];
                for (int rank = 1; rank <= looks.Length; rank++) looks[rank - 1] = MakeLook(kind, rank, effects, atlas);
                Equip(kind.name, looks);
                DropSharedBar(kind.name);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("SoldierLookBuilder: done");
        }

        private static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        private static SoldierLook MakeLook(Kind kind, int rank, SoldierEffects effects, Dictionary<string, Sprite> atlas)
        {
            string id = $"{kind.name.ToLowerInvariant()}_r{rank}";
            float unit = ModelUnit * RankScale[rank - 1];
            SoldierLook look = Asset<SoldierLook>($"{Data}/{kind.name} Rank {rank}.asset");
            var so = new SerializedObject(look);
            Fill(so, "walk", Cut(id + "_walk", 8, SoldierLook.WalkFrames, kind.view * unit));
            Fill(so, "fight", Cut(id + "_fight", 8, SoldierLook.FightFrames, kind.view * unit));
            Fill(so, "shoot", Cut(id + "_shoot", 16, SoldierLook.ShotFrames, kind.view * unit));
            Fill(so, "turn", Cut(id + "_turn", 1, SoldierLook.TurnFrames, kind.view * unit));
            Fill(so, "fall", Cut(id + "_fall", 8, SoldierLook.FallFrames, kind.fallView * unit));
            Fill(so, "work", kind.name == "Engineer" ? Cut(id + "_work", 8, SoldierLook.WorkFrames, kind.view * unit) : new Sprite[0]);
            Fill(so, "hit", Row(atlas, "hit_" + id));
            Fill(so, "muzzleFlame", Row(atlas, "muzzle_" + id));
            so.FindProperty("effects").objectReferenceValue = effects;
            so.FindProperty("stride").floatValue = 72f * unit;
            so.FindProperty("muzzle").vector3Value = kind.muzzle[rank - 1] * unit;
            so.FindProperty("weld").vector3Value = kind.weld * unit;
            so.FindProperty("headHeight").floatValue = kind.top * unit;
            so.FindProperty("shotColor").colorValue = kind.shot[rank - 1];
            so.ApplyModifiedPropertiesWithoutUndo();
            return look;
        }

        private static void Equip(string name, SoldierLook[] looks)
        {
            var definition = AssetDatabase.LoadAssetAtPath<SquadDefinition>($"{Data}/{name}.asset");
            if (definition == null)
            {
                Debug.LogError($"SoldierLookBuilder: no squad definition for {name}");
                return;
            }
            var so = new SerializedObject(definition);
            SerializedProperty list = so.FindProperty("looks");
            list.arraySize = looks.Length;
            for (int i = 0; i < looks.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = looks[i];
            so.FindProperty("blocksPerSoldier").intValue = name == "Warden" ? 2 : 1;
            so.FindProperty("strikeSeconds").floatValue = SoldierLook.BlowHit;
            so.FindProperty("bulletSpeed").floatValue = 17f;
            so.FindProperty("shielded").boolValue = name == "Warden";
            // Three abreast would hide each other where the road runs sideways: the middle man stands a step back.
            so.FindProperty("spacing").floatValue = 0.36f;
            so.FindProperty("rowDepth").floatValue = 0.45f;
            so.FindProperty("towerRepairPerSecond").floatValue = name == "Engineer" ? 10f : 0f;
            so.FindProperty("sprite").objectReferenceValue = looks[0].Stand(0f, 0f);
            var portrait = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/_Game/UI/Squads/portrait_{name.ToLowerInvariant()}.png");
            if (portrait != null) so.FindProperty("portrait").objectReferenceValue = portrait;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
        }

        // Every soldier carries his own health bar now: the squad's shared one leaves the prefab.
        private static void DropSharedBar(string name)
        {
            string path = $"Assets/_Game/Prefabs/Squads/{name} Squad.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform bar = root.transform.Find("Squad Plate/Health");
                if (bar == null) return;
                Object.DestroyImmediate(bar.gameObject);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static SoldierEffects MakeEffects(Dictionary<string, Sprite> atlas)
        {
            SoldierEffects effects = Asset<SoldierEffects>($"{Data}/Soldier Effects.asset");
            var so = new SerializedObject(effects);
            foreach (string row in new[] { "push", "block", "slain", "dust", "shard", "soul", "torch", "spark", "plus", "mended", "shell", "flag" }) Fill(so, row, Row(atlas, row));
            so.FindProperty("bullet").objectReferenceValue = atlas["bullet_0"];
            so.ApplyModifiedPropertiesWithoutUndo();
            return effects;
        }

        // ── cutting ──

        // A sheet's frames, row by row from the top. `width`: how wide a cell is in the world. The feet are the pivot.
        private static Sprite[] Cut(string id, int rows, int columns, float width)
        {
            string path = $"{Art}/soldier_{id}.png";
            ((TextureImporter)AssetImporter.GetAtPath(path)).GetSourceTextureWidthAndHeight(out int sheetWidth, out int sheetHeight);
            int cell = sheetWidth / columns;
            if (cell * columns != sheetWidth || cell * rows != sheetHeight) Debug.LogError($"SoldierLookBuilder: {path} is not {columns} x {rows} square cells");
            var names = new List<string>();
            var rects = new List<Rect>();
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    names.Add($"{id}_{r}_{c}");
                    rects.Add(new Rect(c * cell, (rows - 1 - r) * cell, cell, cell));
                }
            }
            Dictionary<string, Sprite> cut = Import(path, names, rects, new Vector2(0.5f, 0.17f), cell / width);
            return names.ConvertAll(n => cut[n]).ToArray();
        }

        // The effects: a strip of 8 frames each, drawn pointing right, at the pixels per unit its file name ends with.
        private static Dictionary<string, Sprite> CutEffects()
        {
            var all = new Dictionary<string, Sprite>();
            foreach (string path in System.IO.Directory.GetFiles(Art, "fx_*.png"))
            {
                // fx_<name>_<pixels per unit>.png
                string file = System.IO.Path.GetFileNameWithoutExtension(path).Substring(3);
                int split = file.LastIndexOf('_');
                string name = file.Substring(0, split);
                var names = new List<string>();
                var rects = new List<Rect>();
                int frames = name == "bullet" ? 1 : 8;
                for (int i = 0; i < frames; i++)
                {
                    names.Add($"{name}_{i}");
                    rects.Add(new Rect(i * Cell, 0f, Cell, Cell));
                }
                foreach (KeyValuePair<string, Sprite> pair in Import(path.Replace('\\', '/'), names, rects, name == "flag" ? FlagFoot : new Vector2(0.5f, 0.5f), int.Parse(file.Substring(split + 1)))) all[pair.Key] = pair.Value;
            }
            return all;
        }

        private static Sprite[] Row(Dictionary<string, Sprite> atlas, string name)
        {
            var frames = new Sprite[8];
            for (int i = 0; i < frames.Length; i++) frames[i] = atlas[$"{name}_{i}"];
            return frames;
        }

        private static Dictionary<string, Sprite> Import(string path, List<string> names, List<Rect> rects, Vector2 pivot, float pixelsPerUnit)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            // Sprites keep their ids when the sheet is cut again, so nothing that points at them breaks.
            var known = new Dictionary<string, GUID>();
            foreach (SpriteRect old in provider.GetSpriteRects()) known[old.name] = old.spriteID;
            var cells = new List<SpriteRect>();
            for (int i = 0; i < names.Count; i++)
            {
                cells.Add(new SpriteRect
                {
                    name = names[i], rect = rects[i], alignment = SpriteAlignment.Custom, pivot = pivot,
                    spriteID = known.TryGetValue(names[i], out GUID id) ? id : GUID.Generate(),
                });
            }
            provider.SetSpriteRects(cells.ToArray());
            var ids = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (ids != null) ids.SetNameFileIdPairs(cells.ConvertAll(c => new SpriteNameFileIdPair(c.name, c.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();

            var sprites = new Dictionary<string, Sprite>();
            foreach (Object part in AssetDatabase.LoadAllAssetsAtPath(path)) if (part is Sprite sprite) sprites[sprite.name] = sprite;
            return sprites;
        }

        private static void Fill(SerializedObject so, string field, Sprite[] sprites)
        {
            SerializedProperty list = so.FindProperty(field);
            list.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }

        private static T Asset<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
