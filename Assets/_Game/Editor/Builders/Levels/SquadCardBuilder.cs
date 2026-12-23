using GuardianOfDawn.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static GuardianOfDawn.Editor.UiKit;

namespace GuardianOfDawn.Editor
{
    // The squad cards on the level HUD (GDD 9.1, item 6): up to three small tiles in a column on the
    // left, the first on top, above the research button. Each tile's portrait is the squad's skill button, with its rank stars,
    // its health split by soldier and its XP; the name and numbers show in a tag on hover. LevelHudBuilder adds
    // them to the Level HUD prefab.
    internal static class SquadCardBuilder
    {
        private const int MaxCards = 3;
        private const float Tile = 88f;
        private const float TileGap = 12f;
        // The whole column is drawn this much larger than the sizes here.
        private const float Scale = 1.3f;
        private const float TileHeight = 120f;
        private const float BarsHeight = 22f;
        private const float FirstCardY = 258f;
        private const string StarSprite = "Assets/_Game/UI/Squads/squad_rank_star.png";

        private static float FromBottom(int index) => (MaxCards - 1 - index) * (TileHeight + TileGap);

        // Call after PrepareUi (fonts and sprites).
        // The panels find the level through the HUD when it starts, so nothing here links to a scene.
        internal static SquadCardPanel Build(Transform hudRoot)
        {
            Sprite solid = NewSprite("ui_solid", 4, 4, 0, (x, y) => 1f);
            Sprite star = AssetDatabase.LoadAssetAtPath<Sprite>(StarSprite);

            RectTransform panelRect = Child("SquadCards", hudRoot);
            Place(panelRect, Vector2.zero, Vector2.zero, new Vector2(60f, FirstCardY),
                  new Vector2(Tile, MaxCards * TileHeight + (MaxCards - 1) * TileGap));
            panelRect.localScale = new Vector3(Scale, Scale, 1f);
            var panel = panelRect.gameObject.AddComponent<SquadCardPanel>();

            var cards = new SquadCard[MaxCards];
            for (int i = 0; i < MaxCards; i++)
            {
                cards[i] = Card(panelRect, i, solid, star);
                // Hidden until a squad takes the card.
                cards[i].gameObject.SetActive(false);
            }
            Set(panel, so => SetArray(so.FindProperty("cards"), cards));
            BuyTiles(panel);
            return panel;
        }

        // Under every card, the tile that buys the squad while the player doesn't have it (SquadBuyTile): the soldier
        // like on the card, the price on a strip along the bottom, and a tag above it. Also adds them to a panel that
        // is already in the prefab.
        internal static void BuyTiles(SquadCardPanel panel)
        {
            var bottomLeft = Vector2.zero;
            var topLeft = new Vector2(0f, 1f);
            var centre = new Vector2(0.5f, 0.5f);
            Color quiet = TextLight;
            quiet.a = 0.75f;

            var tiles = new SquadBuyTile[MaxCards];
            for (int i = 0; i < MaxCards; i++)
            {
                RectTransform tile = Child("Buy " + (i + 1), panel.transform);
                Place(tile, bottomLeft, bottomLeft, new Vector2(0f, FromBottom(i) + BarsHeight), new Vector2(Tile, Tile));
                UnityEngine.UI.Image back = NewImage(tile, frameFill, Night, true);
                back.raycastTarget = true;
                var button = tile.gameObject.AddComponent<UnityEngine.UI.Button>();
                button.targetGraphic = back;
                button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };

                RectTransform mask = Child("Mask", tile);
                Stretch(mask);
                mask.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
                RectTransform art = Child("Portrait", mask);
                Place(art, centre, centre, Vector2.zero, new Vector2(Tile, Tile));
                UnityEngine.UI.Image portrait = NewImage(art, null, Color.white, false);
                portrait.preserveAspect = true;
                RectTransform strip = Child("Price", tile);
                Place(strip, bottomLeft, bottomLeft, new Vector2(9f, 8f), new Vector2(Tile - 18f, 22f));
                UnityEngine.UI.Image stripImage = NewImage(strip, NewSprite("ui_solid", 4, 4, 0, (x, y) => 1f), Amber, false);
                TMP_Text price = NewText("Label", strip, "MUA 60", labelFont, 17f, Night);
                price.alignment = TextAlignmentOptions.Center;
                Stretch(price.rectTransform);
                RectTransform line = Child("Outline", tile);
                Stretch(line);
                NewImage(line, frameLine, Steel, true);

                RectTransform tag = Child("Details", tile);
                Place(tag, Vector2.one, topLeft, new Vector2(10f, 0f), new Vector2(200f, 70f));
                var details = tag.gameObject.AddComponent<CanvasGroup>();
                details.blocksRaycasts = false;
                details.interactable = false;
                details.alpha = 0f;
                Color fill = Panel;
                fill.a = 0.92f;
                NewImage(tag, frameFill, fill, true);
                TMP_Text name = NewText("Name", tag, "SQUAD", labelFont, 20f, TextLight);
                name.characterSpacing = 3f;
                Place(name.rectTransform, topLeft, topLeft, new Vector2(12f, -6f), new Vector2(180f, 24f));
                TMP_Text place = NewText("Place", tag, "", bodyFont, 15f, quiet);
                Place(place.rectTransform, topLeft, topLeft, new Vector2(12f, -28f), new Vector2(180f, 20f));
                TMP_Text note = NewText("Note", tag, "", bodyFont, 15f, Amber);
                note.characterSpacing = 1f;
                Place(note.rectTransform, topLeft, topLeft, new Vector2(12f, -46f), new Vector2(180f, 20f));

                tiles[i] = tile.gameObject.AddComponent<SquadBuyTile>();
                Set(tiles[i], so =>
                {
                    so.FindProperty("button").objectReferenceValue = button;
                    so.FindProperty("portrait").objectReferenceValue = portrait;
                    so.FindProperty("priceStrip").objectReferenceValue = stripImage;
                    so.FindProperty("priceLabel").objectReferenceValue = price;
                    so.FindProperty("details").objectReferenceValue = details;
                    so.FindProperty("nameLabel").objectReferenceValue = name;
                    so.FindProperty("placeLabel").objectReferenceValue = place;
                    so.FindProperty("noteLabel").objectReferenceValue = note;
                });
                tile.gameObject.SetActive(false);
            }
            // Under the cards, so a card's tag is drawn over the tile next to it.
            for (int i = MaxCards - 1; i >= 0; i--) tiles[i].transform.SetAsFirstSibling();
            Set(panel, so => SetArray(so.FindProperty("buyTiles"), tiles));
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
            Place(card, bottomLeft, bottomLeft, new Vector2(0f, FromBottom(index)), new Vector2(Tile, TileHeight));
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
            Place(art, centre, centre, Vector2.zero, new Vector2(Tile, Tile));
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

            // The tag beside the tile: name, skill and XP numbers, shown while hovered or selected.
            RectTransform tag = Child("Details", card);
            Place(tag, Vector2.one, new Vector2(0f, 1f), new Vector2(10f, BarsHeight + Tile - TileHeight), new Vector2(200f, 70f));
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
            HealButton(squadCard);
            return squadCard;
        }

        // A strip along the bottom of the portrait, shown at night while the squad is hurt: heals it for the price
        // written on it. Also adds it to a card that is already in the prefab.
        internal static void HealButton(SquadCard card)
        {
            RectTransform strip = Child("Heal", card.transform);
            Place(strip, Vector2.zero, Vector2.zero, new Vector2(3f, BarsHeight + 3f), new Vector2(Tile - 6f, 28f));
            UnityEngine.UI.Image back = NewImage(strip, NewSprite("ui_solid", 4, 4, 0, (x, y) => 1f), new Color32(0x2a, 0x6b, 0x2f, 0xf2), false);
            back.raycastTarget = true;
            var button = strip.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = back;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            // Too expensive: a dark strip, still solid, so the red price stays readable.
            UnityEngine.UI.ColorBlock colors = button.colors;
            colors.disabledColor = new Color(0.3f, 0.12f, 0.35f, 1f);
            button.colors = colors;
            TMP_Text label = NewText("Label", strip, "HỒI MÁU 30", labelFont, 16f, TextLight);
            label.alignment = TextAlignmentOptions.Center;
            Stretch(label.rectTransform);
            Set(card, so =>
            {
                so.FindProperty("healButton").objectReferenceValue = button;
                so.FindProperty("healLabel").objectReferenceValue = label;
            });
            strip.gameObject.SetActive(false);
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
