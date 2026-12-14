using System.Collections.Generic;
using GuardianOfDawn.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static GuardianOfDawn.Editor.UiKit;

namespace GuardianOfDawn.Editor
{
    // The squad cards on the level HUD (GDD 9.1, item 6): up to three small tiles in a row at the bottom
    // left, above the research button. Each tile's portrait is the squad's skill button, with its rank stars,
    // its health split by soldier and its XP; the name and numbers show in a tag on hover. LevelHudBuilder adds
    // them to new levels; the menu item (re)builds them in the level scenes already built, without rebuilding
    // those scenes.
    internal static class SquadCardBuilder
    {
        private const int MaxCards = 3;
        // Three tiles side by side, as wide as the research button under them.
        private const float Tile = 88f;
        private const float TileGap = 8f;
        private const float TileHeight = 120f;
        private const float BarsHeight = 22f;
        private const float FirstCardY = 258f;
        private const string StarSprite = "Assets/_Game/UI/Squads/squad_rank_star.png";

        [MenuItem("Guardian Of Dawn/Levels/Rebuild Squad Cards In Level Scenes")]
        private static void AddToLevelScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string start = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            foreach (EditorBuildSettingsScene entry in EditorBuildSettings.scenes)
            {
                var scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
                LevelHud hud = Object.FindAnyObjectByType<LevelHud>(FindObjectsInactive.Include);
                if (hud == null) continue;
                // Replaces cards built by an older layout.
                SquadCardPanel old = hud.GetComponentInChildren<SquadCardPanel>(true);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                PrepareUi();
                Build(hud.transform, Object.FindAnyObjectByType<LevelRun>());
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("SquadCardBuilder: added the squad cards to " + entry.path);
            }
            if (!string.IsNullOrEmpty(start)) EditorSceneManager.OpenScene(start, OpenSceneMode.Single);
        }

        // Call after PrepareUi (fonts and sprites).
        internal static SquadCardPanel Build(Transform hudRoot, LevelRun run)
        {
            Sprite solid = NewSprite("ui_solid", 4, 4, 0, (x, y) => 1f);
            Sprite star = AssetDatabase.LoadAssetAtPath<Sprite>(StarSprite);
            SquadCommand command = run != null ? run.GetComponent<SquadCommand>() : null;

            RectTransform panelRect = Child("SquadCards", hudRoot);
            Place(panelRect, Vector2.zero, Vector2.zero, new Vector2(60f, FirstCardY),
                  new Vector2(MaxCards * Tile + (MaxCards - 1) * TileGap, TileHeight));
            var panel = panelRect.gameObject.AddComponent<SquadCardPanel>();

            var cards = new SquadCard[MaxCards];
            for (int i = 0; i < MaxCards; i++)
            {
                cards[i] = Card(panelRect, i, solid, star);
                // Hidden until a squad takes the card.
                cards[i].gameObject.SetActive(false);
            }
            Set(panel, so =>
            {
                SetArray(so.FindProperty("cards"), cards);
                so.FindProperty("run").objectReferenceValue = run;
                so.FindProperty("command").objectReferenceValue = command;
            });
            if (run != null) TrainTile(panelRect, run, command);
            return panel;
        }

        // A "+" tile in every card slot, shown while the slot has no squad, and the menu of squad types it
        // opens (SquadTrainPanel).
        private static void TrainTile(RectTransform panelRect, LevelRun run, SquadCommand command)
        {
            var bottomLeft = Vector2.zero;
            Color quiet = TextLight;
            quiet.a = 0.75f;

            var slots = new SquadTrainPanel.Slot[MaxCards];
            for (int i = 0; i < MaxCards; i++)
            {
                RectTransform tile = Child("Empty Slot " + (i + 1), panelRect);
                Place(tile, bottomLeft, bottomLeft, new Vector2(i * (Tile + TileGap), BarsHeight), new Vector2(Tile, Tile));
                UnityEngine.UI.Image tileBack = NewImage(tile, frameFill, new Color(Night.r, Night.g, Night.b, 0.75f), true);
                tileBack.raycastTarget = true;
                var addButton = tile.gameObject.AddComponent<UnityEngine.UI.Button>();
                addButton.targetGraphic = tileBack;
                addButton.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
                var group = tile.gameObject.AddComponent<CanvasGroup>();
                RectTransform tileLine = Child("Outline", tile);
                Stretch(tileLine);
                NewImage(tileLine, frameLine, Amber, true);
                TMP_Text plus = NewText("Plus", tile, "+", titleFont, 54f, Amber);
                plus.alignment = TextAlignmentOptions.Center;
                Place(plus.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(Tile, 56f));
                TMP_Text caption = NewText("Caption", tile, "ĐỘI MỚI", labelFont, 15f, quiet);
                caption.alignment = TextAlignmentOptions.Center;
                caption.characterSpacing = 2f;
                Place(caption.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(Tile, 20f));
                TMP_Text key = NewText("Key", tile, (i + 1).ToString(), labelFont, 18f, quiet);
                key.alignment = TextAlignmentOptions.TopLeft;
                Place(key.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(9f, -5f), new Vector2(24f, 24f));
                slots[i] = new SquadTrainPanel.Slot { button = addButton, group = group };
            }
            // Empty slots sit under the squad cards, so a card that takes the slot covers its tile.
            for (int i = MaxCards - 1; i >= 0; i--) slots[i].button.transform.SetAsFirstSibling();

            // The menu stands above the tile: one row per squad type, the first type on top.
            IReadOnlyList<Squad> prefabs = run.SquadPrefabs;
            const float rowHeight = 68f;
            const float rowGap = 6f;
            const float rowWidth = 300f;
            RectTransform chooser = Child("Chooser", panelRect);
            float menuHeight = prefabs.Count * rowHeight + (prefabs.Count - 1) * rowGap + 44f;
            Place(chooser, bottomLeft, bottomLeft, new Vector2(0f, BarsHeight + Tile + 34f), new Vector2(rowWidth, menuHeight));
            Color fill = Panel;
            fill.a = 0.94f;
            NewImage(chooser, frameFill, fill, true);
            RectTransform chooserLine = Child("Outline", chooser);
            Stretch(chooserLine);
            NewImage(chooserLine, frameLine, Steel, true);
            TMP_Text title = NewText("Title", chooser, "HUẤN LUYỆN ĐỘI", labelFont, 18f, TextLight);
            title.characterSpacing = 3f;
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -8f), new Vector2(rowWidth - 28f, 26f));

            var options = new SquadTrainPanel.Option[prefabs.Count];
            for (int i = 0; i < prefabs.Count; i++)
            {
                SquadDefinition type = prefabs[i].Definition;
                RectTransform row = Child(type.name, chooser);
                Place(row, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -38f - i * (rowHeight + rowGap)), new Vector2(rowWidth - 16f, rowHeight));
                UnityEngine.UI.Image rowBack = NewImage(row, frameFill, new Color(Steel.r, Steel.g, Steel.b, 0.35f), true);
                rowBack.raycastTarget = true;
                var button = row.gameObject.AddComponent<UnityEngine.UI.Button>();
                button.targetGraphic = rowBack;
                button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
                var group = row.gameObject.AddComponent<CanvasGroup>();

                // The soldier, framed and trimmed like on the cards.
                RectTransform face = Child("Face", row);
                Place(face, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(rowHeight - 12f, rowHeight - 12f));
                NewImage(face, frameFill, Night, true);
                face.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
                RectTransform art = Child("Portrait", face);
                Place(art, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 9f), new Vector2(110f, 110f));
                UnityEngine.UI.Image portrait = NewImage(art, type.Sprite, Color.white, false);
                portrait.preserveAspect = true;

                float textX = rowHeight + 4f;
                TMP_Text name = NewText("Name", row, type.DisplayName.ToUpperInvariant(), labelFont, 19f, TextLight);
                name.characterSpacing = 2f;
                Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(textX, -8f), new Vector2(150f, 24f));
                string where = type.PostKind == SquadPostKind.Wall ? "Đứng trên tường"
                    : type.PostKind == SquadPostKind.Support ? "Đứng cạnh tháp và tường" : "Đứng dọc đường";
                TMP_Text role = NewText("Post", row, where, bodyFont, 14f, quiet);
                Place(role.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(textX, -34f), new Vector2(150f, 20f));
                TMP_Text cost = NewText("Cost", row, type.TrainCost.ToString(), titleFont, 28f, Amber);
                cost.alignment = TextAlignmentOptions.Right;
                Place(cost.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -8f), new Vector2(70f, 32f));
                TMP_Text note = NewText("Note", row, "", bodyFont, 12f, Danger);
                note.alignment = TextAlignmentOptions.Right;
                Place(note.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 6f), new Vector2(110f, 18f));

                options[i] = new SquadTrainPanel.Option { prefab = prefabs[i], button = button, group = group, cost = cost, note = note };
            }

            var train = panelRect.gameObject.AddComponent<SquadTrainPanel>();
            Set(train, so =>
            {
                so.FindProperty("run").objectReferenceValue = run;
                so.FindProperty("command").objectReferenceValue = command;
                so.FindProperty("chooser").objectReferenceValue = chooser;
                SerializedProperty slotList = so.FindProperty("slots");
                slotList.arraySize = slots.Length;
                for (int i = 0; i < slots.Length; i++)
                {
                    SerializedProperty item = slotList.GetArrayElementAtIndex(i);
                    item.FindPropertyRelative("button").objectReferenceValue = slots[i].button;
                    item.FindPropertyRelative("group").objectReferenceValue = slots[i].group;
                }
                so.FindProperty("slotStep").floatValue = Tile + TileGap;
                SerializedProperty list = so.FindProperty("options");
                list.arraySize = options.Length;
                for (int i = 0; i < options.Length; i++)
                {
                    SerializedProperty item = list.GetArrayElementAtIndex(i);
                    item.FindPropertyRelative("prefab").objectReferenceValue = options[i].prefab;
                    item.FindPropertyRelative("button").objectReferenceValue = options[i].button;
                    item.FindPropertyRelative("group").objectReferenceValue = options[i].group;
                    item.FindPropertyRelative("cost").objectReferenceValue = options[i].cost;
                    item.FindPropertyRelative("note").objectReferenceValue = options[i].note;
                }
            });
            chooser.gameObject.SetActive(false);
        }

        private static SquadCard Card(RectTransform parent, int index, Sprite solid, Sprite star)
        {
            Color quiet = TextLight;
            quiet.a = 0.75f;
            Color back = Steel;
            back.a = 0.7f;
            var bottomLeft = Vector2.zero;
            var centre = new Vector2(0.5f, 0.5f);

            RectTransform card = Child("Card " + (index + 1), parent);
            Place(card, bottomLeft, bottomLeft, new Vector2(index * (Tile + TileGap), 0f), new Vector2(Tile, TileHeight));
            var group = card.gameObject.AddComponent<CanvasGroup>();

            // Bottom: the health split by soldier, then a thin XP line.
            const int segments = 3;
            const float segmentGap = 3f;
            float segmentWidth = (Tile - segmentGap * (segments - 1)) / segments;
            var healthFills = new UnityEngine.UI.Image[segments];
            for (int s = 0; s < segments; s++)
            {
                RectTransform seg = Child("Soldier " + (s + 1), card);
                Place(seg, bottomLeft, bottomLeft, new Vector2(s * (segmentWidth + segmentGap), 8f), new Vector2(segmentWidth, 10f));
                NewImage(seg, solid, back, false);
                RectTransform segFill = Child("Fill", seg);
                Stretch(segFill);
                healthFills[s] = Filled(segFill, solid, new Color(0.45f, 0.9f, 0.35f, 1f), UnityEngine.UI.Image.FillMethod.Horizontal);
            }
            RectTransform xpBar = Child("Xp", card);
            Place(xpBar, bottomLeft, bottomLeft, Vector2.zero, new Vector2(Tile, 4f));
            NewImage(xpBar, solid, back, false);
            RectTransform xpFillRect = Child("Fill", xpBar);
            Stretch(xpFillRect);
            UnityEngine.UI.Image xpFill = Filled(xpFillRect, solid, Amber, UnityEngine.UI.Image.FillMethod.Horizontal);

            // The portrait is the skill button: the soldier framed and trimmed, a dark sweep while the skill
            // recharges, the seconds left, and a pulsing rim when it is ready.
            RectTransform skillRect = Child("Skill", card);
            Place(skillRect, bottomLeft, bottomLeft, new Vector2(0f, BarsHeight), new Vector2(Tile, Tile));
            UnityEngine.UI.Image skillBack = NewImage(skillRect, frameFill, Night, true);
            skillBack.raycastTarget = true;
            var skillButton = skillRect.gameObject.AddComponent<UnityEngine.UI.Button>();
            skillButton.targetGraphic = skillBack;
            skillButton.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            var skillGroup = skillRect.gameObject.AddComponent<CanvasGroup>();
            RectTransform mask = Child("Mask", skillRect);
            Stretch(mask);
            mask.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            RectTransform art = Child("Portrait", mask);
            // The soldier fills about the middle 40% of its 128 px cell, standing on the lower part.
            Place(art, centre, centre, new Vector2(0f, 14f), new Vector2(170f, 170f));
            UnityEngine.UI.Image portrait = NewImage(art, null, Color.white, false);
            portrait.preserveAspect = true;
            RectTransform sweepRect = Child("Cooldown", skillRect);
            Stretch(sweepRect);
            UnityEngine.UI.Image sweep = Filled(sweepRect, frameFill, new Color(0f, 0f, 0f, 0.72f), UnityEngine.UI.Image.FillMethod.Radial360);
            sweep.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
            sweep.fillClockwise = false;
            sweep.fillAmount = 0f;
            TMP_Text cooldown = NewText("Seconds", skillRect, "", titleFont, 40f, TextLight);
            cooldown.alignment = TextAlignmentOptions.Center;
            Stretch(cooldown.rectTransform);
            RectTransform line = Child("Outline", skillRect);
            Stretch(line);
            NewImage(line, frameLine, Steel, true);
            RectTransform glowRect = Child("Ready", skillRect);
            Stretch(glowRect);
            Color clear = Amber;
            clear.a = 0f;
            UnityEngine.UI.Image glow = NewImage(glowRect, frameLine, clear, true);
            RectTransform selected = Child("Selected", skillRect);
            Stretch(selected);
            UnityEngine.UI.Image selectedOutline = NewImage(selected, frameLine, TextLight, true);
            selectedOutline.enabled = false;
            TMP_Text key = NewText("Key", skillRect, (index + 1).ToString(), labelFont, 18f, quiet);
            key.alignment = TextAlignmentOptions.TopLeft;
            Place(key.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(9f, -5f), new Vector2(24f, 24f));

            // The rank stars along the portrait's top edge.
            var stars = new UnityEngine.UI.Image[SquadDefinition.MaxRank];
            for (int s = 0; s < stars.Length; s++)
            {
                RectTransform starRect = Child("Star " + (s + 1), card);
                Place(starRect, bottomLeft, new Vector2(0.5f, 0.5f), new Vector2(Tile / 2f + (s - 1) * 20f, BarsHeight + Tile), new Vector2(22f, 22f));
                stars[s] = NewImage(starRect, star, Color.white, false);
            }

            // The tag above the tile: name, skill and XP numbers, shown while hovered or selected.
            RectTransform tag = Child("Details", card);
            Place(tag, new Vector2(0f, 1f), bottomLeft, new Vector2(0f, 14f), new Vector2(200f, 70f));
            var details = tag.gameObject.AddComponent<CanvasGroup>();
            details.blocksRaycasts = false;
            details.interactable = false;
            Color fill = Panel;
            fill.a = 0.92f;
            NewImage(tag, frameFill, fill, true);
            TMP_Text name = NewText("Name", tag, "SQUAD", labelFont, 20f, TextLight);
            name.characterSpacing = 3f;
            Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -6f), new Vector2(180f, 24f));
            TMP_Text skillName = NewText("Skill", tag, "", bodyFont, 15f, Amber);
            skillName.characterSpacing = 1f;
            Place(skillName.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -28f), new Vector2(180f, 20f));
            TMP_Text xpLabel = NewText("XpLabel", tag, "XP 0 / 10", bodyFont, 15f, quiet);
            xpLabel.characterSpacing = 2f;
            Place(xpLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -46f), new Vector2(180f, 20f));

            var squadCard = card.gameObject.AddComponent<SquadCard>();
            Set(squadCard, so =>
            {
                so.FindProperty("details").objectReferenceValue = details;
                so.FindProperty("group").objectReferenceValue = group;
                so.FindProperty("selectedOutline").objectReferenceValue = selectedOutline;
                so.FindProperty("portrait").objectReferenceValue = portrait;
                so.FindProperty("nameLabel").objectReferenceValue = name;
                SetArray(so.FindProperty("stars"), stars);
                SetArray(so.FindProperty("healthFills"), healthFills);
                so.FindProperty("xpFill").objectReferenceValue = xpFill;
                so.FindProperty("xpLabel").objectReferenceValue = xpLabel;
                so.FindProperty("skillButton").objectReferenceValue = skillButton;
                so.FindProperty("skillGroup").objectReferenceValue = skillGroup;
                so.FindProperty("cooldownSweep").objectReferenceValue = sweep;
                so.FindProperty("cooldownLabel").objectReferenceValue = cooldown;
                so.FindProperty("skillLabel").objectReferenceValue = skillName;
                so.FindProperty("readyGlow").objectReferenceValue = glow;
            });
            return squadCard;
        }

        private static UnityEngine.UI.Image Filled(RectTransform rt, Sprite sprite, Color color, UnityEngine.UI.Image.FillMethod method)
        {
            UnityEngine.UI.Image image = NewImage(rt, sprite, color, false);
            image.type = UnityEngine.UI.Image.Type.Filled;
            image.fillMethod = method;
            image.fillOrigin = 0;
            image.fillAmount = 1f;
            return image;
        }
    }
}
