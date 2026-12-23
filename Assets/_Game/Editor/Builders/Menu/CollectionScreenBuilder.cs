using System.Collections.Generic;
using GuardianOfDawn.Audio;
using GuardianOfDawn.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using static GuardianOfDawn.Editor.UiKit;

namespace GuardianOfDawn.Editor
{
    // Builds the "Bộ sưu tập" screen of the main menu (CollectionScreen): tabs for towers and squads, the
    // list on the left, and on the right the name, a short description and one card a level. Towers come
    // from TowerCatalog in its order, squads from their assets. The pictures are the 512 px portraits made
    // by Tools/ArtGen/build_collection_portraits.py (towers in the 3/4 view, one per tier), not the map sprites.
    internal static class CollectionScreenBuilder
    {
        private const string StructureData = "Assets/_Game/Data/Structures";
        private const string SquadData = "Assets/_Game/Data/Squads";
        private const string Portraits = "Assets/_Game/UI/Collection";
        private const int Cards = 3;

        // Squads in the order the campaign unlocks them, with what each is for (GDD 4.6).
        private static readonly (string asset, string description)[] Squads =
        {
            ("Warden", "Giữ tường thành, bắn mọi Dị Thể Sáp tới gần tường. Ban ngày không đổi chỗ được. Máu của đội cộng thẳng vào máu tường thành, lên bậc càng cộng nhiều."),
            ("Hunter", "Đứng dọc đường đi, chặn Dị Thể Sáp lại và bắn những con đang giữ trước. Đạn tẩm dung môi khiến Dị Thể Sáp không hồi máu được một lúc. Sát thương cao nhất trong ba đội."),
            ("Engineer", "Đứng cạnh tường và các công trình. Ban ngày sửa tường và dựng lại công trình bị phá trong tầm (vẫn trả giá dựng lại). Bắn yếu, dùng để giữ phòng tuyến đứng vững."),
        };

        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);

        internal static CanvasGroup Build(Transform root, out UnityEngine.UI.Button backButton)
        {
            RectTransform screen = Child("Collection", root);
            Stretch(screen);
            var group = screen.gameObject.AddComponent<CanvasGroup>();
            MainMenuSceneBuilder.BuildCampaignBoard(screen);

            TMP_Text header = NewText("Header", screen, "BỘ SƯU TẬP", titleFont, 64f, Amber);
            Place(header.rectTransform, TopLeft, TopLeft, new Vector2(150f, -60f), new Vector2(1000f, 80f));
            header.characterSpacing = 2f;
            Color quiet = TextLight;
            quiet.a = 0.85f;
            TMP_Text sub = NewText("Subtitle", screen, "Chỉ số từng cấp của các công trình và đội lính.", bodyFont, 28f, quiet);
            Place(sub.rectTransform, TopLeft, TopLeft, new Vector2(154f, -142f), new Vector2(1200f, 40f));

            UnityEngine.UI.Button towerTab = Tab(screen, "TowerTab", "CÔNG TRÌNH", 150f, out GameObject towerMark);
            UnityEngine.UI.Button squadTab = Tab(screen, "SquadTab", "ĐỘI LÍNH", 400f, out GameObject squadMark);

            RectTransform towerList = List(screen, "TowerList");
            RectTransform squadList = List(screen, "SquadList");

            var towers = new List<(CollectionScreen.Entry entry, Sprite icon, Sprite head)>();
            foreach (TowerCatalog.Tower tower in TowerCatalog.Towers)
            {
                var definition = AssetDatabase.LoadAssetAtPath<StructureDefinition>(StructureData + "/" + tower.prefab + ".asset");
                if (definition == null) continue;
                var pictures = new Sprite[definition.MaxTier + 1];
                for (int tier = 0; tier < pictures.Length; tier++)
                {
                    pictures[tier] = Portrait("tower_" + tower.artFolder + "_t" + tier);
                }
                var entry = new CollectionScreen.Entry
                {
                    name = tower.label,
                    description = tower.description,
                    structure = definition,
                    pictures = pictures,
                    heads = new Sprite[0],
                };
                towers.Add((entry, pictures[0], null));
            }

            var squads = new List<(CollectionScreen.Entry entry, Sprite icon, Sprite head)>();
            foreach ((string asset, string blurb) in Squads)
            {
                var definition = AssetDatabase.LoadAssetAtPath<SquadDefinition>(SquadData + "/" + asset + ".asset");
                if (definition == null) continue;
                var entry = new CollectionScreen.Entry
                {
                    name = definition.DisplayName,
                    description = blurb,
                    squad = definition,
                    pictures = new[] { Portrait("squad_" + asset) },
                    heads = new Sprite[0],
                };
                squads.Add((entry, entry.pictures[0], null));
            }

            foreach (var item in towers) Row(towerList, item.entry, item.icon, item.head, item.entry.structure.BuildCost);
            foreach (var item in squads) Row(squadList, item.entry, item.icon, item.head, item.entry.squad.TrainCost);

            // ----- detail -----
            RectTransform detail = Child("Detail", screen);
            Place(detail, TopLeft, TopLeft, new Vector2(700f, -196f), new Vector2(1070f, 754f));
            Color fill = Panel;
            fill.a = 0.92f;
            NewImage(detail, frameFill, fill, true).raycastTarget = true;
            RectTransform detailLine = Child("Outline", detail);
            Stretch(detailLine);
            NewImage(detailLine, frameLine, Amber, true);

            TMP_Text name = NewText("Name", detail, "", titleFont, 56f, Amber);
            Place(name.rectTransform, TopLeft, TopLeft, new Vector2(36f, -24f), new Vector2(1000f, 68f));
            name.characterSpacing = 2f;
            TMP_Text meta = NewText("Meta", detail, "", labelFont, 22f, TextLight);
            meta.characterSpacing = 3f;
            Place(meta.rectTransform, TopLeft, TopLeft, new Vector2(38f, -94f), new Vector2(1000f, 32f));
            TMP_Text description = NewText("Description", detail, "", bodyFont, 22f, TextLight);
            description.textWrappingMode = TextWrappingModes.Normal;
            description.alignment = TextAlignmentOptions.TopLeft;
            description.lineSpacing = -4f;
            Place(description.rectTransform, TopLeft, TopLeft, new Vector2(38f, -136f), new Vector2(996f, 120f));

            var cards = new CollectionScreen.Card[Cards];
            const float cardWidth = 316f;
            const float gap = 25f;
            for (int i = 0; i < Cards; i++)
            {
                cards[i] = Card(detail, i, new Vector2(36f + i * (cardWidth + gap), -270f), new Vector2(cardWidth, 448f));
            }

            backButton = MenuButton("BackButton", screen, "QUAY LẠI");
            Object.DestroyImmediate(backButton.GetComponent<UnityEngine.UI.LayoutElement>());
            Place((RectTransform)backButton.transform, Vector2.zero, Vector2.zero, new Vector2(150f, 50f), new Vector2(260f, 64f));
            AddSound(backButton);

            var component = screen.gameObject.AddComponent<CollectionScreen>();
            Set(component, so =>
            {
                WriteEntries(so.FindProperty("towers"), towers);
                WriteEntries(so.FindProperty("squads"), squads);
                so.FindProperty("towerTab").objectReferenceValue = towerTab;
                so.FindProperty("squadTab").objectReferenceValue = squadTab;
                so.FindProperty("towerTabMark").objectReferenceValue = towerMark;
                so.FindProperty("squadTabMark").objectReferenceValue = squadMark;
                so.FindProperty("towerList").objectReferenceValue = towerList.gameObject;
                so.FindProperty("squadList").objectReferenceValue = squadList.gameObject;
                so.FindProperty("nameLabel").objectReferenceValue = name;
                so.FindProperty("metaLabel").objectReferenceValue = meta;
                so.FindProperty("descriptionLabel").objectReferenceValue = description;
                so.FindProperty("outlineNormal").colorValue = Steel;
                so.FindProperty("outlineSelected").colorValue = Amber;
                SerializedProperty cardArray = so.FindProperty("cards");
                cardArray.arraySize = cards.Length;
                for (int i = 0; i < cards.Length; i++)
                {
                    SerializedProperty card = cardArray.GetArrayElementAtIndex(i);
                    card.FindPropertyRelative("root").objectReferenceValue = cards[i].root;
                    card.FindPropertyRelative("title").objectReferenceValue = cards[i].title;
                    card.FindPropertyRelative("picture").objectReferenceValue = cards[i].picture;
                    card.FindPropertyRelative("head").objectReferenceValue = cards[i].head;
                    card.FindPropertyRelative("stats").objectReferenceValue = cards[i].stats;
                }
            });
            return group;
        }

        // A portrait imported as a UI sprite: mipmaps so the small list icons stay smooth, no compression
        // so the outlines stay clean. Missing pictures leave the card empty and are reported.
        private static Sprite Portrait(string name)
        {
            string path = Portraits + "/" + name + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("CollectionScreenBuilder: no picture at " + path + "; run Tools/ArtGen/build_collection_portraits.py");
                return null;
            }
            if (importer.textureType != TextureImporterType.Sprite || !importer.mipmapEnabled
                || importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = true;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 512;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void WriteEntries(SerializedProperty array, List<(CollectionScreen.Entry entry, Sprite icon, Sprite head)> items)
        {
            array.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++)
            {
                CollectionScreen.Entry entry = items[i].entry;
                SerializedProperty item = array.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("name").stringValue = entry.name;
                item.FindPropertyRelative("description").stringValue = entry.description;
                item.FindPropertyRelative("structure").objectReferenceValue = entry.structure;
                item.FindPropertyRelative("squad").objectReferenceValue = entry.squad;
                SetArray(item.FindPropertyRelative("pictures"), entry.pictures);
                SetArray(item.FindPropertyRelative("heads"), entry.heads);
                item.FindPropertyRelative("headHeight").floatValue = entry.headHeight;
                item.FindPropertyRelative("pictureScale").floatValue = entry.pictureScale;
                item.FindPropertyRelative("button").objectReferenceValue = entry.button;
                item.FindPropertyRelative("outline").objectReferenceValue = entry.outline;
            }
        }

        // A tab button with an amber bar under it that CollectionScreen shows on the open tab.
        private static UnityEngine.UI.Button Tab(RectTransform parent, string name, string label, float x, out GameObject mark)
        {
            UnityEngine.UI.Button button = MenuButton(name, parent, label);
            Object.DestroyImmediate(button.GetComponent<UnityEngine.UI.LayoutElement>());
            Place((RectTransform)button.transform, TopLeft, TopLeft, new Vector2(x, -196f), new Vector2(236f, 56f));
            button.GetComponentInChildren<TMP_Text>().fontSize = 24f;
            AddSound(button);
            RectTransform bar = Child("Selected", button.transform);
            Place(bar, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(236f, 5f));
            NewImage(bar, null, Amber, false);
            mark = bar.gameObject;
            return button;
        }

        private static RectTransform List(RectTransform parent, string name)
        {
            RectTransform list = Child(name, parent);
            Place(list, TopLeft, TopLeft, new Vector2(150f, -270f), new Vector2(520f, 570f));
            var layout = list.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.spacing = 4f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return list;
        }

        // One line of the list: the tower or squad picture, its name, and its price on the right.
        private static void Row(RectTransform list, CollectionScreen.Entry entry, Sprite icon, Sprite head, int cost)
        {
            UnityEngine.UI.Button button = MenuButton("Entry " + entry.name, list, entry.name.ToUpperInvariant() + "<pos=80%><size=85%>" + cost + "</size>");
            var element = button.GetComponent<UnityEngine.UI.LayoutElement>();
            element.preferredHeight = 48f;
            element.minHeight = 48f;
            TMP_Text text = button.GetComponentInChildren<TMP_Text>();
            text.fontSize = 22f;
            text.characterSpacing = 3f;
            text.rectTransform.offsetMin = new Vector2(76f, 0f);
            AddSound(button);

            const float size = 46f;
            RectTransform iconRect = Child("Icon", button.transform);
            Place(iconRect, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40f, 2f), new Vector2(size, size));
            UnityEngine.UI.Image iconImage = NewImage(iconRect, icon, Color.white, false);
            iconImage.preserveAspect = true;
            iconImage.enabled = icon != null;
            if (head != null)
            {
                RectTransform headRect = Child("Head", iconRect);
                Place(headRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, (entry.headHeight - 0.5f) * size), new Vector2(size, size));
                NewImage(headRect, head, Color.white, false).preserveAspect = true;
            }

            entry.button = button;
            entry.outline = button.transform.Find("Outline").GetComponent<UnityEngine.UI.Image>();
            entry.outline.color = Steel;
        }

        // One level: its name on top, the picture, and the stats under it.
        private static CollectionScreen.Card Card(RectTransform parent, int index, Vector2 position, Vector2 size)
        {
            RectTransform root = Child("Level " + (index + 1), parent);
            Place(root, TopLeft, TopLeft, position, size);
            Color fill = Night;
            fill.a = 0.9f;
            NewImage(root, frameFill, fill, true);
            RectTransform line = Child("Outline", root);
            Stretch(line);
            NewImage(line, frameLine, Steel, true);

            TMP_Text title = NewText("Title", root, "", labelFont, 26f, Amber);
            title.characterSpacing = 6f;
            title.alignment = TextAlignmentOptions.Center;
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(size.x, 36f));

            const float picture = 200f;
            RectTransform pictureRect = Child("Picture", root);
            // Pivot on the bottom edge so a bigger pictureScale grows up into the empty top, not over the stats.
            Place(pictureRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, -46f - picture), new Vector2(picture, picture));
            UnityEngine.UI.Image pictureImage = NewImage(pictureRect, null, Color.white, false);
            pictureImage.preserveAspect = true;
            RectTransform headRect = Child("Head", pictureRect);
            Place(headRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(picture, picture));
            UnityEngine.UI.Image headImage = NewImage(headRect, null, Color.white, false);
            headImage.preserveAspect = true;

            TMP_Text stats = NewText("Stats", root, "", bodyFont, 22f, TextLight);
            stats.alignment = TextAlignmentOptions.TopLeft;
            stats.lineSpacing = 2f;
            Place(stats.rectTransform, TopLeft, TopLeft, new Vector2(24f, -254f), new Vector2(size.x - 40f, 184f));

            return new CollectionScreen.Card { root = root.gameObject, title = title, picture = pictureImage, head = headImage, stats = stats };
        }

        private static void AddSound(Component button)
        {
            var so = new SerializedObject(button.gameObject.AddComponent<ButtonSound>());
            so.FindProperty("cue").intValue = (int)UiCue.Click;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
