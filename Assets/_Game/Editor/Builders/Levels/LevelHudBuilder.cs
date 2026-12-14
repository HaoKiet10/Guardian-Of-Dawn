using System.Collections.Generic;
using GuardianOfDawn.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using static GuardianOfDawn.Editor.UiKit;

namespace GuardianOfDawn.Editor
{
    // Builds the in-level HUD canvas (GDD 9.1, 9.2) and wires it to LevelHud: top bar, build bar with
    // tower icons and hints, structure panel, wall actions, dawn button, banner, pause and end screens.
    internal static class LevelHudBuilder
    {
        // The night forecast drawn on the map (RouteForecast): one hidden badge copied for each entrance used
        // tomorrow. A round badge with the leading wax inside (clipped to the disc) and a pointer on its rim
        // aimed the way they walk. No text, so it covers as little of the map as possible.
        private static void BuildRouteForecast(Transform root, LevelRun run, Camera mapCamera, WaxPath[] routes, Vector2 mapSize)
        {
            RectTransform area = Child("RouteForecast", root);
            Stretch(area);

            RectTransform sign = Child("Sign", area);
            Stretch(sign);
            var center = new Vector2(0.5f, 0.5f);

            RectTransform badge = Child("Badge", sign);
            Place(badge, center, center, Vector2.zero, new Vector2(64f, 64f));

            RectTransform shadow = Child("Shadow", badge);
            Place(shadow, center, center, new Vector2(3f, -4f), new Vector2(68f, 68f));
            Color shade = Night;
            shade.a = 0.5f;
            NewImage(shadow, disc, shade, false);

            // The pointer sits under the disc, so only its tip shows past the rim.
            RectTransform pointerRt = Child("Pointer", badge);
            Place(pointerRt, center, center, new Vector2(40f, 0f), new Vector2(34f, 34f));
            NewImage(pointerRt, pointer, Danger, false);

            RectTransform plate = Child("Disc", badge);
            Stretch(plate);
            Color plateFill = Panel;
            plateFill.a = 0.95f;
            NewImage(plate, disc, plateFill, false);
            var mask = plate.gameObject.AddComponent<UnityEngine.UI.Mask>();
            mask.showMaskGraphic = true;

            // The wax sheets leave room around the body, so the portrait is drawn larger than the disc and clipped.
            RectTransform portraitRt = Child("Portrait", plate);
            Place(portraitRt, center, center, new Vector2(0f, -6f), new Vector2(96f, 96f));
            UnityEngine.UI.Image portrait = NewImage(portraitRt, null, Color.white, false);
            portrait.preserveAspect = true;

            RectTransform rim = Child("Ring", badge);
            Stretch(rim);
            UnityEngine.UI.Image ringImage = NewImage(rim, ring, Danger, false);

            var marker = sign.gameObject.AddComponent<RouteMarker>();
            Set(marker, so =>
            {
                so.FindProperty("badge").objectReferenceValue = badge;
                so.FindProperty("pointer").objectReferenceValue = pointerRt;
                so.FindProperty("ring").objectReferenceValue = ringImage;
                so.FindProperty("portrait").objectReferenceValue = portrait;
            });
            sign.gameObject.SetActive(false);

            var forecast = area.gameObject.AddComponent<RouteForecast>();
            Set(forecast, so =>
            {
                so.FindProperty("run").objectReferenceValue = run;
                so.FindProperty("mapCamera").objectReferenceValue = mapCamera;
                SetArray(so.FindProperty("routes"), routes);
                so.FindProperty("library").objectReferenceValue = AssetDatabase.LoadAssetAtPath<WaxArtLibrary>(LevelArtBuilder.WaxLibraryPath);
                so.FindProperty("mapSize").vector2Value = mapSize;
                so.FindProperty("template").objectReferenceValue = marker;
            });
        }

        internal static void Build(LevelRun run, PlotSelector selector, LevelDefinition level, Camera mapCamera, WaxPath[] routes, Vector2 mapSize)
        {
            var canvasGo = new GameObject("HUD", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            Transform root = canvasGo.transform;

            var topLeft = new Vector2(0f, 1f);
            var topCenter = new Vector2(0.5f, 1f);
            var topRight = new Vector2(1f, 1f);
            var bottomLeft = Vector2.zero;
            var bottomCenter = new Vector2(0.5f, 0f);
            var bottomRight = new Vector2(1f, 0f);
            var center = new Vector2(0.5f, 0.5f);
            Color quiet = TextLight;
            quiet.a = 0.75f;
            Color scrim = Night;

            // ----- scrims so the HUD reads on any part of the map -----
            RectTransform top = Child("ScrimTop", root);
            top.anchorMin = new Vector2(0f, 1f);
            top.anchorMax = Vector2.one;
            top.anchoredPosition = new Vector2(0f, -95f);
            top.sizeDelta = new Vector2(0f, 190f);
            // The gradient sprite is dark at the bottom; flipped, it is dark at the top edge.
            top.localScale = new Vector3(1f, -1f, 1f);
            scrim.a = 0.92f;
            NewImage(top, gradientV, scrim, false);

            RectTransform bottom = Child("ScrimBottom", root);
            bottom.anchorMin = Vector2.zero;
            bottom.anchorMax = new Vector2(1f, 0f);
            bottom.pivot = new Vector2(0.5f, 0f);
            bottom.sizeDelta = new Vector2(0f, 260f);
            NewImage(bottom, gradientV, scrim, false);

            // ----- on the map: where tomorrow's wax come in (under every other HUD element) -----
            BuildRouteForecast(root, run, mapCamera, routes, mapSize);

            // ----- top left: resources -----
            TMP_Text resourcesCaption = NewText("ResourcesCaption", root, "TÀI NGUYÊN", bodyFont, 18f, quiet);
            resourcesCaption.characterSpacing = 6f;
            Place(resourcesCaption.rectTransform, topLeft, topLeft, new Vector2(60f, -24f), new Vector2(300f, 24f));
            TMP_Text resources = NewText("Resources", root, "0", titleFont, 56f, Amber);
            Place(resources.rectTransform, topLeft, topLeft, new Vector2(60f, -46f), new Vector2(300f, 60f));

            // ----- top center: day, phase, wall -----
            TMP_Text day = NewText("Day", root, "NGÀY 1 / 10", titleFont, 50f, TextLight);
            day.alignment = TextAlignmentOptions.Center;
            Place(day.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(600f, 56f));
            TMP_Text phase = NewText("Phase", root, "ĐÊM · CHUẨN BỊ", bodyFont, 20f, Amber);
            phase.alignment = TextAlignmentOptions.Center;
            phase.characterSpacing = 8f;
            Place(phase.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(600f, 26f));

            RectTransform wallBar = Child("WallBar", root);
            Place(wallBar, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -106f), new Vector2(480f, 14f));
            Color barBack = Steel;
            barBack.a = 0.7f;
            NewImage(wallBar, null, barBack, false);
            RectTransform wallFill = Child("Fill", wallBar);
            Stretch(wallFill);
            UnityEngine.UI.Image wallFillImage = NewImage(wallFill, null, Amber, false);
            TMP_Text wallLabel = NewText("WallLabel", root, "TƯỜNG THÀNH", labelFont, 18f, TextLight);
            wallLabel.alignment = TextAlignmentOptions.Center;
            wallLabel.characterSpacing = 4f;
            Place(wallLabel.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -126f), new Vector2(480f, 24f));

            // ----- top right: speed, pause -----
            UnityEngine.UI.Button pause = HudButton("PauseButton", root, "II", 30f, out _, out _);
            Place((RectTransform)pause.transform, topRight, topRight, new Vector2(-60f, -28f), new Vector2(72f, 56f));
            UnityEngine.UI.Button speed = HudButton("SpeedButton", root, "×1", 30f, out TMP_Text speedLabel, out _);
            Place((RectTransform)speed.transform, topRight, topRight, new Vector2(-144f, -28f), new Vector2(96f, 56f));

            // ----- bottom left: wall actions -----
            RectTransform wallPanel = Child("WallPanel", root);
            Place(wallPanel, bottomLeft, bottomLeft, new Vector2(60f, 44f), new Vector2(280f, 128f));
            UnityEngine.UI.Button wallUpgrade = HudButton("WallUpgradeButton", wallPanel, "NÂNG TƯỜNG", 22f, out TMP_Text wallUpgradeLabel, out CanvasGroup wallUpgradeGroup);
            Place((RectTransform)wallUpgrade.transform, bottomLeft, bottomLeft, new Vector2(0f, 68f), new Vector2(280f, 56f));
            UnityEngine.UI.Button repair = HudButton("RepairButton", wallPanel, "SỬA TƯỜNG", 22f, out TMP_Text repairLabel, out CanvasGroup repairGroup);
            Place((RectTransform)repair.transform, bottomLeft, bottomLeft, Vector2.zero, new Vector2(280f, 56f));

            // ----- bottom right: dawn -----
            UnityEngine.UI.Button dawn = HudButton("DawnButton", root, "ĐÓN BÌNH MINH", 30f, out _, out _);
            Place((RectTransform)dawn.transform, bottomRight, bottomRight, new Vector2(-60f, 44f), new Vector2(300f, 76f));
            Set(dawn.GetComponent<MenuButtonStyle>(), so =>
            {
                so.FindProperty("fillNormal").colorValue = Amber;
                so.FindProperty("fillHover").colorValue = new Color32(0xff, 0xf1, 0xc4, 0xff);
                so.FindProperty("labelNormal").colorValue = Night;
                so.FindProperty("labelHover").colorValue = Night;
                so.FindProperty("slidePixels").floatValue = 0f;
            });

            TMP_Text forecast = NewText("Forecast", root, "", bodyFont, 22f, TextLight);
            forecast.alignment = TextAlignmentOptions.BottomRight;
            forecast.textWrappingMode = TextWrappingModes.Normal;
            Place(forecast.rectTransform, bottomRight, bottomRight, new Vector2(-60f, 132f), new Vector2(420f, 90f));

            // ----- bottom center: hint, build bar, selected structure -----
            RectTransform hintPanel = Child("HintPanel", root);
            Place(hintPanel, bottomCenter, bottomCenter, new Vector2(0f, 60f), new Vector2(1100f, 40f));
            TMP_Text hint = NewText("Hint", hintPanel, "Bấm vào một nền móng đang sáng viền để xây công trình", bodyFont, 26f, quiet);
            hint.alignment = TextAlignmentOptions.Center;
            Stretch(hint.rectTransform);

            RectTransform buildPanel = Child("BuildPanel", root);
            Place(buildPanel, bottomCenter, bottomCenter, new Vector2(0f, 44f), new Vector2(1154f, 150f));
            // A dark plate behind the row, so the buttons read against any part of the map.
            RectTransform buildPlate = Child("Plate", buildPanel);
            Stretch(buildPlate);
            buildPlate.offsetMin = new Vector2(-14f, -14f);
            buildPlate.offsetMax = new Vector2(14f, 14f);
            Color plateFill = Night;
            plateFill.a = 0.85f;
            NewImage(buildPlate, frameFill, plateFill, true);

            // One page of structures at a time between ‹ and › arrows (LevelHud pages them), so each button is
            // wide enough for a large picture of the tower and its full name.
            const float arrowWidth = 56f;
            UnityEngine.UI.Button buildPrev = HudButton("PrevButton", buildPanel, "‹", 44f, out _, out CanvasGroup buildPrevGroup);
            Place((RectTransform)buildPrev.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(arrowWidth, 150f));
            UnityEngine.UI.Button buildNext = HudButton("NextButton", buildPanel, "›", 44f, out _, out CanvasGroup buildNextGroup);
            Place((RectTransform)buildNext.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(arrowWidth, 150f));

            RectTransform buildRow = Child("Row", buildPanel);
            Stretch(buildRow);
            buildRow.offsetMin = new Vector2(arrowWidth + 10f, 0f);
            buildRow.offsetMax = new Vector2(-arrowWidth - 10f, 0f);
            var row = buildRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            row.spacing = 10f;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = true;
            var buildButtons = new List<UnityEngine.UI.Button>();
            var buildGroups = new List<CanvasGroup>();
            var hints = new List<HoverHint>();
            for (int i = 0; i < level.BuildOptions.Length; i++)
            {
                LevelDefinition.BuildOption option = level.BuildOptions[i];
                string text = option.label.ToUpperInvariant() + "\n<size=135%>" + option.prefab.Definition.BuildCost + "</size>";
                UnityEngine.UI.Button button = HudButton("Build " + option.prefab.name, buildRow, text, 19f, out TMP_Text buildLabel, out CanvasGroup group);
                buildLabel.lineSpacing = -12f;
                // Long names shrink to fit their button.
                buildLabel.enableAutoSizing = true;
                buildLabel.fontSizeMin = 14f;
                buildLabel.fontSizeMax = 20f;
                buildLabel.characterSpacing = 1f;
                RectTransform labelRect = buildLabel.rectTransform;
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = new Vector2(1f, 0f);
                labelRect.pivot = new Vector2(0.5f, 0f);
                labelRect.anchoredPosition = new Vector2(0f, 8f);
                labelRect.sizeDelta = new Vector2(-12f, 52f);
                TowerCatalog.Tower? tower = TowerCatalog.ForPrefab(option.prefab.name);
                if (tower.HasValue) TowerIcon(button.transform, tower.Value);
                buildButtons.Add(button);
                buildGroups.Add(group);
                hints.Add(button.gameObject.AddComponent<HoverHint>());
            }

            RectTransform buildHint = Child("BuildHint", root);
            Place(buildHint, bottomCenter, bottomCenter, new Vector2(0f, 206f), new Vector2(1154f, 150f));
            Color hintFill = Panel;
            hintFill.a = 0.95f;
            NewImage(buildHint, frameFill, hintFill, true);
            RectTransform hintLine = Child("Outline", buildHint);
            Stretch(hintLine);
            NewImage(hintLine, frameLine, Amber, true);
            TMP_Text hintTitle = NewText("Title", buildHint, "", labelFont, 26f, Amber);
            hintTitle.characterSpacing = 4f;
            Place(hintTitle.rectTransform, topLeft, topLeft, new Vector2(28f, -14f), new Vector2(1100f, 34f));
            TMP_Text hintBody = NewText("Body", buildHint, "", bodyFont, 22f, TextLight);
            hintBody.textWrappingMode = TextWrappingModes.Normal;
            hintBody.alignment = TextAlignmentOptions.TopLeft;
            Place(hintBody.rectTransform, topLeft, topLeft, new Vector2(28f, -52f), new Vector2(1100f, 92f));
            buildHint.gameObject.SetActive(false);

            RectTransform towerPanel = Child("TowerPanel", root);
            Place(towerPanel, bottomCenter, bottomCenter, new Vector2(0f, 44f), new Vector2(760f, 150f));
            TMP_Text towerName = NewText("Name", towerPanel, "SÚNG MÁY", labelFont, 28f, Amber);
            towerName.alignment = TextAlignmentOptions.Center;
            towerName.characterSpacing = 4f;
            Place(towerName.rectTransform, topCenter, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(760f, 34f));
            TMP_Text towerStats = NewText("Stats", towerPanel, "", bodyFont, 22f, TextLight);
            towerStats.alignment = TextAlignmentOptions.Center;
            Place(towerStats.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(760f, 30f));
            UnityEngine.UI.Button upgrade = HudButton("UpgradeButton", towerPanel, "NÂNG CẤP", 22f, out TMP_Text upgradeLabel, out CanvasGroup upgradeGroup);
            Place((RectTransform)upgrade.transform, bottomCenter, bottomRight, new Vector2(-6f, 0f), new Vector2(300f, 60f));
            UnityEngine.UI.Button sell = HudButton("SellButton", towerPanel, "DỠ BỎ", 22f, out TMP_Text sellLabel, out CanvasGroup sellGroup);
            Place((RectTransform)sell.transform, bottomCenter, bottomLeft, new Vector2(6f, 0f), new Vector2(300f, 60f));

            // ----- banner -----
            RectTransform banner = Child("Banner", root);
            banner.anchorMin = new Vector2(0f, 0.5f);
            banner.anchorMax = new Vector2(1f, 0.5f);
            banner.pivot = center;
            banner.anchoredPosition = new Vector2(0f, 150f);
            banner.sizeDelta = new Vector2(0f, 210f);
            var bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.blocksRaycasts = false;
            bannerGroup.interactable = false;
            scrim.a = 0.72f;
            NewImage(banner, null, scrim, false);
            TMP_Text bannerTitle = NewText("Title", banner, "BÌNH MINH", titleFont, 104f, Amber);
            bannerTitle.alignment = TextAlignmentOptions.Center;
            Place(bannerTitle.rectTransform, center, center, new Vector2(0f, 26f), new Vector2(1600f, 120f));
            TMP_Text bannerSubtitle = NewText("Subtitle", banner, "", bodyFont, 30f, TextLight);
            bannerSubtitle.alignment = TextAlignmentOptions.Center;
            Place(bannerSubtitle.rectTransform, center, center, new Vector2(0f, -60f), new Vector2(1600f, 40f));

            // ----- pause -----
            RectTransform pausePanel = Overlay("PausePanel", root, new Vector2(520f, 430f), out RectTransform pauseBox);
            TMP_Text pauseTitle = NewText("Title", pauseBox, "TẠM DỪNG", titleFont, 72f, Amber);
            pauseTitle.alignment = TextAlignmentOptions.Center;
            Place(pauseTitle.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(480f, 84f));
            UnityEngine.UI.Button resume = HudButton("ResumeButton", pauseBox, "TIẾP TỤC", 28f, out _, out _);
            Place((RectTransform)resume.transform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(400f, 64f));
            UnityEngine.UI.Button pauseRestart = HudButton("RestartButton", pauseBox, "CHƠI LẠI", 28f, out _, out _);
            Place((RectTransform)pauseRestart.transform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -228f), new Vector2(400f, 64f));
            UnityEngine.UI.Button pauseMenu = HudButton("MenuButton", pauseBox, "VỀ MENU CHÍNH", 28f, out _, out _);
            Place((RectTransform)pauseMenu.transform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -306f), new Vector2(400f, 64f));

            // ----- win / lose -----
            RectTransform endPanel = Overlay("EndPanel", root, new Vector2(900f, 440f), out RectTransform endBox);
            TMP_Text endTitle = NewText("Title", endBox, "BÌNH MINH ĐÃ QUA", titleFont, 84f, Amber);
            endTitle.alignment = TextAlignmentOptions.Center;
            Place(endTitle.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(860f, 96f));
            TMP_Text endBody = NewText("Body", endBox, "", bodyFont, 28f, TextLight);
            endBody.alignment = TextAlignmentOptions.Center;
            endBody.textWrappingMode = TextWrappingModes.Normal;
            Place(endBody.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(800f, 110f));
            UnityEngine.UI.Button endRestart = HudButton("RestartButton", endBox, "CHƠI LẠI", 28f, out _, out _);
            Place((RectTransform)endRestart.transform, bottomCenter, bottomRight, new Vector2(-8f, 48f), new Vector2(340f, 68f));
            UnityEngine.UI.Button endMenu = HudButton("MenuButton", endBox, "VỀ MENU CHÍNH", 28f, out _, out _);
            Place((RectTransform)endMenu.transform, bottomCenter, bottomLeft, new Vector2(8f, 48f), new Vector2(340f, 68f));

            // ----- fade -----
            RectTransform fade = Child("Fade", root);
            Stretch(fade);
            NewImage(fade, null, Night, false).raycastTarget = true;
            var fadeGroup = fade.gameObject.AddComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
            fadeGroup.interactable = false;

            // ----- map extras: samples, research, boss health (only shown when the level uses them) -----
            TMP_Text samples = NewText("Samples", root, "", bodyFont, 20f, quiet);
            samples.characterSpacing = 3f;
            Place(samples.rectTransform, topLeft, topLeft, new Vector2(60f, -108f), new Vector2(420f, 26f));

            UnityEngine.UI.Button research = HudButton("ResearchButton", root, "NGHIÊN CỨU", 22f, out TMP_Text researchLabel, out CanvasGroup researchGroup);
            Place((RectTransform)research.transform, bottomLeft, bottomLeft, new Vector2(60f, 184f), new Vector2(280f, 56f));

            ResearchNode[] nodes = level.ResearchNodes ?? new ResearchNode[0];
            RectTransform researchPanel = Overlay("ResearchPanel", root, new Vector2(1000f, 200f + 130f * nodes.Length), out RectTransform researchBox);
            TMP_Text researchTitle = NewText("Title", researchBox, "NGHIÊN CỨU", titleFont, 60f, Amber);
            researchTitle.alignment = TextAlignmentOptions.Center;
            Place(researchTitle.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(900f, 70f));
            TMP_Text researchNote = NewText("Note", researchBox, "Một nút mỗi đêm · trả bằng mẫu vật thu được khi hạ Dị Thể Sáp", bodyFont, 22f, quiet);
            researchNote.alignment = TextAlignmentOptions.Center;
            Place(researchNote.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(900f, 28f));
            var nodeButtons = new List<UnityEngine.UI.Button>();
            var nodeLabels = new List<TMP_Text>();
            var nodeGroups = new List<CanvasGroup>();
            var nodeBodies = new List<TMP_Text>();
            for (int i = 0; i < nodes.Length; i++)
            {
                float y = -140f - 130f * i;
                UnityEngine.UI.Button nodeButton = HudButton("Node " + nodes[i].Id, researchBox, nodes[i].DisplayName, 22f, out TMP_Text nodeLabel, out CanvasGroup nodeGroup);
                Place((RectTransform)nodeButton.transform, topLeft, topLeft, new Vector2(40f, y), new Vector2(380f, 64f));
                TMP_Text body = NewText("Effect", researchBox, nodes[i].Effect, bodyFont, 22f, TextLight);
                body.textWrappingMode = TextWrappingModes.Normal;
                body.alignment = TextAlignmentOptions.TopLeft;
                Place(body.rectTransform, topLeft, topLeft, new Vector2(440f, y), new Vector2(520f, 110f));
                nodeButtons.Add(nodeButton);
                nodeLabels.Add(nodeLabel);
                nodeGroups.Add(nodeGroup);
                nodeBodies.Add(body);
            }
            UnityEngine.UI.Button researchClose = HudButton("CloseButton", researchBox, "ĐÓNG", 24f, out _, out _);
            Place((RectTransform)researchClose.transform, bottomCenter, bottomCenter, new Vector2(0f, 28f), new Vector2(280f, 60f));

            RectTransform bossBar = Child("BossBar", root);
            Place(bossBar, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(640f, 56f));
            TMP_Text bossLabel = NewText("Name", bossBar, "", labelFont, 22f, TextLight);
            bossLabel.alignment = TextAlignmentOptions.Center;
            bossLabel.characterSpacing = 4f;
            Place(bossLabel.rectTransform, topCenter, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(640f, 28f));
            RectTransform bossBack = Child("Back", bossBar);
            Place(bossBack, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(640f, 16f));
            NewImage(bossBack, null, barBack, false);
            RectTransform bossFill = Child("Fill", bossBack);
            Stretch(bossFill);
            NewImage(bossFill, null, new Color32(0xd9, 0x5a, 0xe6, 0xff), false);

            // ----- bottom left, above the research button: the squad cards -----
            SquadCardBuilder.Build(root, run);

            var hud = canvasGo.AddComponent<LevelHud>();
            Set(hud, so =>
            {
                so.FindProperty("buildPrevButton").objectReferenceValue = buildPrev;
                so.FindProperty("buildPrevGroup").objectReferenceValue = buildPrevGroup;
                so.FindProperty("buildNextButton").objectReferenceValue = buildNext;
                so.FindProperty("buildNextGroup").objectReferenceValue = buildNextGroup;
                so.FindProperty("samplesLabel").objectReferenceValue = samples;
                so.FindProperty("researchButton").objectReferenceValue = research;
                so.FindProperty("researchLabel").objectReferenceValue = researchLabel;
                so.FindProperty("researchGroup").objectReferenceValue = researchGroup;
                so.FindProperty("researchPanel").objectReferenceValue = researchPanel.gameObject;
                so.FindProperty("researchCloseButton").objectReferenceValue = researchClose;
                SetArray(so.FindProperty("researchNodeButtons"), nodeButtons.ToArray());
                SetArray(so.FindProperty("researchNodeLabels"), nodeLabels.ToArray());
                SetArray(so.FindProperty("researchNodeGroups"), nodeGroups.ToArray());
                SetArray(so.FindProperty("researchNodeBodies"), nodeBodies.ToArray());
                so.FindProperty("bossBar").objectReferenceValue = bossBar.gameObject;
                so.FindProperty("bossFill").objectReferenceValue = bossFill;
                so.FindProperty("bossLabel").objectReferenceValue = bossLabel;
                so.FindProperty("run").objectReferenceValue = run;
                so.FindProperty("selector").objectReferenceValue = selector;
                so.FindProperty("resourcesLabel").objectReferenceValue = resources;
                so.FindProperty("dayLabel").objectReferenceValue = day;
                so.FindProperty("phaseLabel").objectReferenceValue = phase;
                so.FindProperty("wallFill").objectReferenceValue = wallFill;
                so.FindProperty("wallFillImage").objectReferenceValue = wallFillImage;
                so.FindProperty("wallLabel").objectReferenceValue = wallLabel;
                so.FindProperty("speedButton").objectReferenceValue = speed;
                so.FindProperty("speedLabel").objectReferenceValue = speedLabel;
                so.FindProperty("pauseButton").objectReferenceValue = pause;
                so.FindProperty("hintPanel").objectReferenceValue = hintPanel.gameObject;
                so.FindProperty("hintLabel").objectReferenceValue = hint;
                so.FindProperty("buildPanel").objectReferenceValue = buildPanel.gameObject;
                SetArray(so.FindProperty("buildButtons"), buildButtons.ToArray());
                SetArray(so.FindProperty("buildGroups"), buildGroups.ToArray());
                so.FindProperty("buildHint").objectReferenceValue = buildHint.gameObject;
                so.FindProperty("buildHintTitle").objectReferenceValue = hintTitle;
                so.FindProperty("buildHintBody").objectReferenceValue = hintBody;
                so.FindProperty("towerPanel").objectReferenceValue = towerPanel.gameObject;
                so.FindProperty("towerNameLabel").objectReferenceValue = towerName;
                so.FindProperty("towerStatsLabel").objectReferenceValue = towerStats;
                so.FindProperty("upgradeButton").objectReferenceValue = upgrade;
                so.FindProperty("upgradeLabel").objectReferenceValue = upgradeLabel;
                so.FindProperty("upgradeGroup").objectReferenceValue = upgradeGroup;
                so.FindProperty("sellButton").objectReferenceValue = sell;
                so.FindProperty("sellLabel").objectReferenceValue = sellLabel;
                so.FindProperty("sellGroup").objectReferenceValue = sellGroup;
                so.FindProperty("wallPanel").objectReferenceValue = wallPanel.gameObject;
                so.FindProperty("repairButton").objectReferenceValue = repair;
                so.FindProperty("repairLabel").objectReferenceValue = repairLabel;
                so.FindProperty("repairGroup").objectReferenceValue = repairGroup;
                so.FindProperty("wallUpgradeButton").objectReferenceValue = wallUpgrade;
                so.FindProperty("wallUpgradeLabel").objectReferenceValue = wallUpgradeLabel;
                so.FindProperty("wallUpgradeGroup").objectReferenceValue = wallUpgradeGroup;
                so.FindProperty("dawnButton").objectReferenceValue = dawn;
                so.FindProperty("forecastLabel").objectReferenceValue = forecast;
                so.FindProperty("banner").objectReferenceValue = bannerGroup;
                so.FindProperty("bannerTitle").objectReferenceValue = bannerTitle;
                so.FindProperty("bannerSubtitle").objectReferenceValue = bannerSubtitle;
                so.FindProperty("pausePanel").objectReferenceValue = pausePanel.gameObject;
                so.FindProperty("resumeButton").objectReferenceValue = resume;
                so.FindProperty("pauseRestartButton").objectReferenceValue = pauseRestart;
                so.FindProperty("pauseMenuButton").objectReferenceValue = pauseMenu;
                so.FindProperty("endPanel").objectReferenceValue = endPanel.gameObject;
                so.FindProperty("endTitle").objectReferenceValue = endTitle;
                so.FindProperty("endBody").objectReferenceValue = endBody;
                so.FindProperty("endRestartButton").objectReferenceValue = endRestart;
                so.FindProperty("endMenuButton").objectReferenceValue = endMenu;
                so.FindProperty("fade").objectReferenceValue = fadeGroup;
            });

            for (int i = 0; i < hints.Count; i++)
            {
                int index = i;
                Set(hints[i], so =>
                {
                    so.FindProperty("hud").objectReferenceValue = hud;
                    so.FindProperty("index").intValue = index;
                });
            }

            buildPanel.gameObject.SetActive(false);
            towerPanel.gameObject.SetActive(false);
            pausePanel.gameObject.SetActive(false);
            endPanel.gameObject.SetActive(false);
            researchPanel.gameObject.SetActive(false);
            bossBar.gameObject.SetActive(false);
        }

        // A menu-style button with a centred label that the HUD can dim when it can't be used.
        private static UnityEngine.UI.Button HudButton(string name, Transform parent, string label, float fontSize, out TMP_Text text, out CanvasGroup group)
        {
            UnityEngine.UI.Button button = MenuButton(name, parent, label);
            if (parent.GetComponent<UnityEngine.UI.LayoutGroup>() == null)
            {
                Object.DestroyImmediate(button.GetComponent<UnityEngine.UI.LayoutElement>());
            }
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            group = button.gameObject.AddComponent<CanvasGroup>();

            text = button.GetComponentInChildren<TMP_Text>();
            text.fontSize = fontSize;
            text.characterSpacing = 3f;
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.offsetMin = Vector2.zero;
            text.rectTransform.offsetMax = Vector2.zero;
            Set(button.GetComponent<MenuButtonStyle>(), so => so.FindProperty("slidePixels").floatValue = 0f);
            return button;
        }

        // The tower's tier 0 art on its build button: the base, and the turning head on top facing the camera.
        // Both sheets use 128 px cells, so the head sits at the base pivot (37.5% up) plus the README offset.
        // The art fills only about 62% x 70% of its cell, so the cell is drawn larger than the button and a mask
        // trims the empty margin: the tower itself fills the icon area and reads at a glance.
        private static void TowerIcon(Transform button, TowerCatalog.Tower tower)
        {
            const float size = 134f;
            // Middle of the drawn tower, as a share of the cell height from the bottom (measured on the t0 art).
            const float artCentre = 0.45f;
            string sheet = TowerCatalog.TowerArt + "/" + tower.artFolder + "/" + tower.artPrefix + "_t0_";

            RectTransform frame = Child("IconFrame", button);
            frame.anchorMin = new Vector2(0f, 1f);
            frame.anchorMax = new Vector2(1f, 1f);
            frame.pivot = new Vector2(0.5f, 1f);
            frame.anchoredPosition = new Vector2(0f, -4f);
            frame.sizeDelta = new Vector2(-8f, 94f);
            frame.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();

            RectTransform icon = Child("Icon", frame);
            Place(icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, (0.5f - artCentre) * size), new Vector2(size, size));
            NewImage(icon, LevelArtBuilder.Sheet(sheet + "base_idle.png", out _)[0], Color.white, false).preserveAspect = true;
            if (!tower.hasHead) return;

            RectTransform head = Child("Head", icon);
            Place(head, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, (0.375f + tower.headOffset.y - 0.5f) * size), new Vector2(size, size));
            NewImage(head, LevelArtBuilder.Sheet(sheet + "head_idle.png", out _)[0], Color.white, false).preserveAspect = true;
        }

        // A full-screen dim that blocks the map, with a framed box in the middle.
        private static RectTransform Overlay(string name, Transform parent, Vector2 boxSize, out RectTransform box)
        {
            RectTransform overlay = Child(name, parent);
            Stretch(overlay);
            Color dim = Night;
            dim.a = 0.78f;
            NewImage(overlay, null, dim, false).raycastTarget = true;

            box = Child("Box", overlay);
            Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, boxSize);
            Color fill = Panel;
            fill.a = 0.97f;
            NewImage(box, frameFill, fill, true);
            RectTransform line = Child("Outline", box);
            Stretch(line);
            NewImage(line, frameLine, Amber, true);
            return overlay;
        }
    }
}
