using System.Collections.Generic;
using GuardianOfDawn.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static GuardianOfDawn.Editor.UiKit;

namespace GuardianOfDawn.Editor
{
    // Builds the Level HUD prefab (GDD 9.1, 9.2), used by every level scene. The canvas root has LevelHud;
    // each part of the HUD is a full-screen child with its own component: Scrims, RouteForecast, TopBar,
    // BossBar, WallActions, Dawn, Hint, BuildBar, TowerPanel, SquadCards, Research, Banner, PauseMenu,
    // EndScreen and Fade, drawn in that order. Nothing in it is level-specific: the build buttons and
    // research rows are made from templates when the level starts, and the level is found in the scene.
    // Edit the prefab by hand, or rebuild it here (which replaces hand edits).
    internal static class LevelHudBuilder
    {
        internal const string PrefabPath = "Assets/_Game/Prefabs/UI/Level HUD.prefab";
        private const string StructurePrefabs = "Assets/_Game/Prefabs/Structures";
        private const string ScenesFolder = "Assets/Scenes";

        [MenuItem("Guardian Of Dawn/UI/Rebuild Level HUD Prefab")]
        private static void RebuildPrefabMenu()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Level HUD prefab",
                    "This replaces " + PrefabPath + " and any hand edits made to it. Continue?", "Rebuild", "Cancel")) return;
            BuildPrefab();
        }

        // Swaps the HUD in every level scene for an instance of the prefab, in the same place in the hierarchy.
        [MenuItem("Guardian Of Dawn/UI/Use Level HUD Prefab In Level Scenes")]
        internal static void UseInLevelScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string start = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) BuildPrefab();
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { ScenesFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                LevelRun run = Object.FindAnyObjectByType<LevelRun>();
                if (run == null) continue;
                LevelHud old = Object.FindAnyObjectByType<LevelHud>(FindObjectsInactive.Include);
                Transform parent = old != null ? old.transform.parent : null;
                int sibling = old != null ? old.transform.GetSiblingIndex() : -1;
                if (old != null) Object.DestroyImmediate(old.gameObject);
                LevelHud hud = PlaceInScene(run);
                if (parent != null) hud.transform.SetParent(parent, false);
                if (sibling >= 0) hud.transform.SetSiblingIndex(sibling);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("LevelHudBuilder: " + path + " uses the Level HUD prefab");
            }
            if (!string.IsNullOrEmpty(start)) EditorSceneManager.OpenScene(start, OpenSceneMode.Single);
        }

        // An instance of the prefab in the open scene, named "HUD", linked to the level (building the prefab
        // first if it doesn't exist yet).
        internal static LevelHud PlaceInScene(LevelRun run)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) prefab = BuildPrefab();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = "HUD";
            var hud = go.GetComponent<LevelHud>();
            Set(hud, so =>
            {
                so.FindProperty("run").objectReferenceValue = run;
                so.FindProperty("selector").objectReferenceValue = run != null ? Object.FindAnyObjectByType<PlotSelector>() : null;
                so.FindProperty("squads").objectReferenceValue = run != null ? run.GetComponent<SquadCommand>() : null;
            });
            return hud;
        }

        internal static GameObject BuildPrefab()
        {
            PrepareUi();
            FillStructureIcons();
            EnsureFolder(System.IO.Path.GetDirectoryName(PrefabPath).Replace('\\', '/'));
            GameObject root = BuildHud();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log("LevelHudBuilder: built " + PrefabPath);
            return prefab;
        }

        // The build bar's tower pictures live on each StructureDefinition (tier 0 base and head), so the HUD
        // can draw any structure without editor-only data.
        private static void FillStructureIcons()
        {
            foreach (TowerCatalog.Tower tower in TowerCatalog.Towers)
            {
                var structure = AssetDatabase.LoadAssetAtPath<Structure>(StructurePrefabs + "/" + tower.prefab + ".prefab");
                if (structure == null || structure.Definition == null) continue;
                string sheet = TowerCatalog.TowerArt + "/" + tower.artFolder + "/" + tower.artPrefix + "_t0_";
                Sprite[] bases = LevelArtBuilder.Sheet(sheet + "base_idle.png", out _);
                Sprite[] heads = tower.hasHead ? LevelArtBuilder.Sheet(sheet + "head_idle.png", out _) : null;
                Set(structure.Definition, so =>
                {
                    so.FindProperty("icon").objectReferenceValue = bases != null && bases.Length > 0 ? bases[0] : null;
                    so.FindProperty("iconHead").objectReferenceValue = heads != null && heads.Length > 0 ? heads[0] : null;
                    // Both sheets use 128 px cells; the head sits at the base pivot (37.5% up) plus its offset.
                    so.FindProperty("iconHeadHeight").floatValue = 0.375f + tower.headOffset.y;
                });
            }
            AssetDatabase.SaveAssets();
        }

        // A full-screen child of the HUD that holds one part.
        private static RectTransform Part(string name, Transform root)
        {
            RectTransform part = Child(name, root);
            Stretch(part);
            return part;
        }

        private static GameObject BuildHud()
        {
            var canvasGo = new GameObject("HUD", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            canvasGo.AddComponent<LevelHud>();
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
            Color barBack = Steel;
            barBack.a = 0.7f;

            // ----- scrims so the HUD reads on any part of the map -----
            RectTransform scrims = Part("Scrims", root);
            RectTransform top = Child("ScrimTop", scrims);
            top.anchorMin = new Vector2(0f, 1f);
            top.anchorMax = Vector2.one;
            top.anchoredPosition = new Vector2(0f, -95f);
            top.sizeDelta = new Vector2(0f, 190f);
            // The gradient sprite is dark at the bottom; flipped, it is dark at the top edge.
            top.localScale = new Vector3(1f, -1f, 1f);
            scrim.a = 0.92f;
            NewImage(top, gradientV, scrim, false);
            RectTransform bottom = Child("ScrimBottom", scrims);
            bottom.anchorMin = Vector2.zero;
            bottom.anchorMax = new Vector2(1f, 0f);
            bottom.pivot = new Vector2(0.5f, 0f);
            bottom.sizeDelta = new Vector2(0f, 260f);
            NewImage(bottom, gradientV, scrim, false);

            // ----- on the map: where tomorrow's wax come in (under every other HUD element) -----
            BuildRouteForecast(root);

            // ----- top bar -----
            RectTransform topBar = Part("TopBar", root);
            TMP_Text resourcesCaption = NewText("ResourcesCaption", topBar, "TÀI NGUYÊN", bodyFont, 18f, quiet);
            resourcesCaption.characterSpacing = 6f;
            Place(resourcesCaption.rectTransform, topLeft, topLeft, new Vector2(60f, -24f), new Vector2(300f, 24f));
            TMP_Text resources = NewText("Resources", topBar, "0", titleFont, 56f, Amber);
            Place(resources.rectTransform, topLeft, topLeft, new Vector2(60f, -46f), new Vector2(300f, 60f));
            TMP_Text day = NewText("Day", topBar, "NGÀY 1 / 10", titleFont, 50f, TextLight);
            day.alignment = TextAlignmentOptions.Center;
            Place(day.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(600f, 56f));
            TMP_Text phase = NewText("Phase", topBar, "ĐÊM · CHUẨN BỊ", bodyFont, 20f, Amber);
            phase.alignment = TextAlignmentOptions.Center;
            phase.characterSpacing = 8f;
            Place(phase.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(600f, 26f));
            RectTransform wallBar = Child("WallBar", topBar);
            Place(wallBar, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -106f), new Vector2(480f, 14f));
            NewImage(wallBar, null, barBack, false);
            RectTransform wallFill = Child("Fill", wallBar);
            Stretch(wallFill);
            UnityEngine.UI.Image wallFillImage = NewImage(wallFill, null, Amber, false);
            TMP_Text wallLabel = NewText("WallLabel", topBar, "TƯỜNG THÀNH", labelFont, 18f, TextLight);
            wallLabel.alignment = TextAlignmentOptions.Center;
            wallLabel.characterSpacing = 4f;
            Place(wallLabel.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -126f), new Vector2(480f, 24f));
            UnityEngine.UI.Button pause = HudButton("PauseButton", topBar, "II", 30f, out _, out _);
            Place((RectTransform)pause.transform, topRight, topRight, new Vector2(-60f, -28f), new Vector2(72f, 56f));
            UnityEngine.UI.Button speed = HudButton("SpeedButton", topBar, "×1", 30f, out TMP_Text speedLabel, out _);
            Place((RectTransform)speed.transform, topRight, topRight, new Vector2(-144f, -28f), new Vector2(96f, 56f));
            Set(topBar.gameObject.AddComponent<HudTopBar>(), so =>
            {
                so.FindProperty("resourcesLabel").objectReferenceValue = resources;
                so.FindProperty("dayLabel").objectReferenceValue = day;
                so.FindProperty("phaseLabel").objectReferenceValue = phase;
                so.FindProperty("wallFill").objectReferenceValue = wallFill;
                so.FindProperty("wallFillImage").objectReferenceValue = wallFillImage;
                so.FindProperty("wallLabel").objectReferenceValue = wallLabel;
                so.FindProperty("speedButton").objectReferenceValue = speed;
                so.FindProperty("speedLabel").objectReferenceValue = speedLabel;
                so.FindProperty("pauseButton").objectReferenceValue = pause;
            });

            // ----- boss health, under the top bar -----
            RectTransform bossPart = Part("BossBar", root);
            RectTransform bossBar = Child("Bar", bossPart);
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
            Set(bossPart.gameObject.AddComponent<HudBossBar>(), so =>
            {
                so.FindProperty("bar").objectReferenceValue = bossBar.gameObject;
                so.FindProperty("fill").objectReferenceValue = bossFill;
                so.FindProperty("label").objectReferenceValue = bossLabel;
            });
            bossBar.gameObject.SetActive(false);

            // ----- bottom left at night: wall actions -----
            RectTransform wallPart = Part("WallActions", root);
            RectTransform wallPanel = Child("Panel", wallPart);
            Place(wallPanel, bottomLeft, bottomLeft, new Vector2(60f, 44f), new Vector2(280f, 128f));
            UnityEngine.UI.Button wallUpgrade = HudButton("WallUpgradeButton", wallPanel, "NÂNG TƯỜNG", 22f, out TMP_Text wallUpgradeLabel, out CanvasGroup wallUpgradeGroup);
            Place((RectTransform)wallUpgrade.transform, bottomLeft, bottomLeft, new Vector2(0f, 68f), new Vector2(280f, 56f));
            UnityEngine.UI.Button repair = HudButton("RepairButton", wallPanel, "SỬA TƯỜNG", 22f, out TMP_Text repairLabel, out CanvasGroup repairGroup);
            Place((RectTransform)repair.transform, bottomLeft, bottomLeft, Vector2.zero, new Vector2(280f, 56f));
            Set(wallPart.gameObject.AddComponent<HudWallPanel>(), so =>
            {
                so.FindProperty("panel").objectReferenceValue = wallPanel.gameObject;
                so.FindProperty("repairButton").objectReferenceValue = repair;
                so.FindProperty("repairLabel").objectReferenceValue = repairLabel;
                so.FindProperty("repairGroup").objectReferenceValue = repairGroup;
                so.FindProperty("upgradeButton").objectReferenceValue = wallUpgrade;
                so.FindProperty("upgradeLabel").objectReferenceValue = wallUpgradeLabel;
                so.FindProperty("upgradeGroup").objectReferenceValue = wallUpgradeGroup;
            });

            // ----- bottom right at night: dawn and tomorrow's forecast -----
            RectTransform dawnPart = Part("Dawn", root);
            UnityEngine.UI.Button dawn = HudButton("DawnButton", dawnPart, "ĐÓN BÌNH MINH", 30f, out _, out _);
            Place((RectTransform)dawn.transform, bottomRight, bottomRight, new Vector2(-60f, 44f), new Vector2(300f, 76f));
            Set(dawn.GetComponent<MenuButtonStyle>(), so =>
            {
                so.FindProperty("fillNormal").colorValue = Amber;
                so.FindProperty("fillHover").colorValue = new Color32(0xff, 0xf1, 0xc4, 0xff);
                so.FindProperty("labelNormal").colorValue = Night;
                so.FindProperty("labelHover").colorValue = Night;
                so.FindProperty("slidePixels").floatValue = 0f;
            });
            TMP_Text forecast = NewText("Forecast", dawnPart, "", bodyFont, 22f, TextLight);
            forecast.alignment = TextAlignmentOptions.BottomRight;
            forecast.textWrappingMode = TextWrappingModes.Normal;
            Place(forecast.rectTransform, bottomRight, bottomRight, new Vector2(-60f, 132f), new Vector2(420f, 90f));
            Set(dawnPart.gameObject.AddComponent<HudDawn>(), so =>
            {
                so.FindProperty("dawnButton").objectReferenceValue = dawn;
                so.FindProperty("forecastLabel").objectReferenceValue = forecast;
            });

            // ----- bottom centre: the hint line -----
            RectTransform hintPart = Part("Hint", root);
            RectTransform hintPanel = Child("Panel", hintPart);
            Place(hintPanel, bottomCenter, bottomCenter, new Vector2(0f, 60f), new Vector2(1100f, 40f));
            TMP_Text hint = NewText("Hint", hintPanel, "Bấm vào một nền móng đang sáng viền để xây công trình", bodyFont, 26f, quiet);
            hint.alignment = TextAlignmentOptions.Center;
            Stretch(hint.rectTransform);
            Set(hintPart.gameObject.AddComponent<HudHint>(), so =>
            {
                so.FindProperty("panel").objectReferenceValue = hintPanel.gameObject;
                so.FindProperty("label").objectReferenceValue = hint;
            });

            BuildBuildBar(root);
            BuildTowerPanel(root);

            // ----- bottom left, above the wall actions: the squad cards -----
            SquadCardBuilder.Build(root, LevelSceneBuilder.SquadPrefabsForHud());

            BuildResearch(root);

            // ----- banner -----
            RectTransform banner = Child("Banner", root);
            banner.anchorMin = new Vector2(0f, 0.5f);
            banner.anchorMax = new Vector2(1f, 0.5f);
            banner.pivot = center;
            banner.anchoredPosition = new Vector2(0f, 150f);
            banner.sizeDelta = new Vector2(0f, 210f);
            var bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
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
            Set(banner.gameObject.AddComponent<HudBanner>(), so =>
            {
                so.FindProperty("title").objectReferenceValue = bannerTitle;
                so.FindProperty("subtitle").objectReferenceValue = bannerSubtitle;
            });

            // ----- pause -----
            RectTransform pausePart = Part("PauseMenu", root);
            RectTransform pausePanel = Overlay("Panel", pausePart, new Vector2(520f, 640f), out RectTransform pauseBox);
            TMP_Text pauseTitle = NewText("Title", pauseBox, "TẠM DỪNG", titleFont, 72f, Amber);
            pauseTitle.alignment = TextAlignmentOptions.Center;
            Place(pauseTitle.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(480f, 84f));
            UnityEngine.UI.Button resume = HudButton("ResumeButton", pauseBox, "TIẾP TỤC", 28f, out _, out _);
            Place((RectTransform)resume.transform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(400f, 64f));
            UnityEngine.UI.Button pauseRestart = HudButton("RestartButton", pauseBox, "CHƠI LẠI", 28f, out _, out _);
            Place((RectTransform)pauseRestart.transform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -228f), new Vector2(400f, 64f));
            UnityEngine.UI.Button pauseMenu = HudButton("MenuButton", pauseBox, "VỀ MENU CHÍNH", 28f, out _, out _);
            Place((RectTransform)pauseMenu.transform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -306f), new Vector2(400f, 64f));
            VolumeRows(pauseBox, 60f, -394f, 400f, 54f, 24f);
            Set(pausePart.gameObject.AddComponent<HudPauseMenu>(), so =>
            {
                so.FindProperty("panel").objectReferenceValue = pausePanel.gameObject;
                so.FindProperty("resumeButton").objectReferenceValue = resume;
                so.FindProperty("restartButton").objectReferenceValue = pauseRestart;
                so.FindProperty("menuButton").objectReferenceValue = pauseMenu;
            });
            pausePanel.gameObject.SetActive(false);

            // ----- win / lose -----
            RectTransform endPart = Part("EndScreen", root);
            RectTransform endPanel = Overlay("Panel", endPart, new Vector2(900f, 440f), out RectTransform endBox);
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
            Set(endPart.gameObject.AddComponent<HudEndScreen>(), so =>
            {
                so.FindProperty("panel").objectReferenceValue = endPanel.gameObject;
                so.FindProperty("title").objectReferenceValue = endTitle;
                so.FindProperty("body").objectReferenceValue = endBody;
                so.FindProperty("restartButton").objectReferenceValue = endRestart;
                so.FindProperty("menuButton").objectReferenceValue = endMenu;
            });
            endPanel.gameObject.SetActive(false);

            // ----- fade, over everything -----
            RectTransform fade = Child("Fade", root);
            Stretch(fade);
            NewImage(fade, null, Night, false).raycastTarget = true;
            var fadeGroup = fade.gameObject.AddComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
            fadeGroup.interactable = false;
            fade.gameObject.AddComponent<ScreenFade>();

            return canvasGo;
        }

        // ----- bottom centre at night, on an empty foundation: the build bar and its hint -----
        private static void BuildBuildBar(Transform root)
        {
            var topLeft = new Vector2(0f, 1f);
            var bottomCenter = new Vector2(0.5f, 0f);
            RectTransform part = Part("BuildBar", root);

            RectTransform buildPanel = Child("Panel", part);
            Place(buildPanel, bottomCenter, bottomCenter, new Vector2(0f, 44f), new Vector2(1154f, 150f));
            // A dark plate behind the row, so the buttons read against any part of the map.
            RectTransform buildPlate = Child("Plate", buildPanel);
            Stretch(buildPlate);
            buildPlate.offsetMin = new Vector2(-14f, -14f);
            buildPlate.offsetMax = new Vector2(14f, 14f);
            Color plateFill = Night;
            plateFill.a = 0.85f;
            NewImage(buildPlate, frameFill, plateFill, true);

            // One page of structures at a time between ‹ and › arrows, so each button is wide enough for a
            // large picture of the tower and its full name.
            const float arrowWidth = 56f;
            UnityEngine.UI.Button prev = HudButton("PrevButton", buildPanel, "‹", 44f, out _, out CanvasGroup prevGroup);
            Place((RectTransform)prev.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(arrowWidth, 150f));
            UnityEngine.UI.Button next = HudButton("NextButton", buildPanel, "›", 44f, out _, out CanvasGroup nextGroup);
            Place((RectTransform)next.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(arrowWidth, 150f));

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

            BuildButton template = BuildButtonTemplate(buildRow);

            RectTransform buildHint = Child("Hint", part);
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

            Set(part.gameObject.AddComponent<HudBuildBar>(), so =>
            {
                so.FindProperty("panel").objectReferenceValue = buildPanel.gameObject;
                so.FindProperty("row").objectReferenceValue = buildRow;
                so.FindProperty("template").objectReferenceValue = template;
                so.FindProperty("prevButton").objectReferenceValue = prev;
                so.FindProperty("prevGroup").objectReferenceValue = prevGroup;
                so.FindProperty("nextButton").objectReferenceValue = next;
                so.FindProperty("nextGroup").objectReferenceValue = nextGroup;
                so.FindProperty("hint").objectReferenceValue = buildHint.gameObject;
                so.FindProperty("hintTitle").objectReferenceValue = hintTitle;
                so.FindProperty("hintBody").objectReferenceValue = hintBody;
            });
            buildPanel.gameObject.SetActive(false);
            buildHint.gameObject.SetActive(false);
        }

        // The build button copied for each structure: the tower's picture (base, and head on top) trimmed by a
        // mask to the icon area, and its name and price under it. The art fills only about 62% x 70% of its
        // cell, so the cell is drawn larger than the button and the mask trims the empty margin.
        private static BuildButton BuildButtonTemplate(Transform row)
        {
            const float size = 134f;
            // Middle of the drawn tower, as a share of the cell height from the bottom (measured on the t0 art).
            const float artCentre = 0.45f;
            UnityEngine.UI.Button button = HudButton("Build Template", row, "TÊN\n<size=135%>0</size>", 19f, out TMP_Text label, out CanvasGroup group);
            label.lineSpacing = -12f;
            // Long names shrink to fit their button.
            label.enableAutoSizing = true;
            label.fontSizeMin = 14f;
            label.fontSizeMax = 20f;
            label.characterSpacing = 1f;
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = new Vector2(1f, 0f);
            labelRect.pivot = new Vector2(0.5f, 0f);
            labelRect.anchoredPosition = new Vector2(0f, 8f);
            labelRect.sizeDelta = new Vector2(-12f, 52f);

            RectTransform frame = Child("IconFrame", button.transform);
            frame.anchorMin = new Vector2(0f, 1f);
            frame.anchorMax = new Vector2(1f, 1f);
            frame.pivot = new Vector2(0.5f, 1f);
            frame.anchoredPosition = new Vector2(0f, -4f);
            frame.sizeDelta = new Vector2(-8f, 94f);
            frame.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            RectTransform iconRect = Child("Icon", frame);
            Place(iconRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, (0.5f - artCentre) * size), new Vector2(size, size));
            UnityEngine.UI.Image icon = NewImage(iconRect, null, Color.white, false);
            icon.preserveAspect = true;
            RectTransform headRect = Child("Head", iconRect);
            Place(headRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            UnityEngine.UI.Image head = NewImage(headRect, null, Color.white, false);
            head.preserveAspect = true;

            HoverHint hover = button.gameObject.AddComponent<HoverHint>();
            BuildButton buildButton = button.gameObject.AddComponent<BuildButton>();
            Set(buildButton, so =>
            {
                so.FindProperty("button").objectReferenceValue = button;
                so.FindProperty("group").objectReferenceValue = group;
                so.FindProperty("label").objectReferenceValue = label;
                so.FindProperty("icon").objectReferenceValue = icon;
                so.FindProperty("head").objectReferenceValue = head;
                so.FindProperty("hover").objectReferenceValue = hover;
            });
            button.gameObject.SetActive(false);
            return buildButton;
        }

        // ----- bottom centre on a built foundation: the selected structure -----
        private static void BuildTowerPanel(Transform root)
        {
            var topCenter = new Vector2(0.5f, 1f);
            var bottomCenter = new Vector2(0.5f, 0f);
            RectTransform part = Part("TowerPanel", root);
            RectTransform towerPanel = Child("Panel", part);
            Place(towerPanel, bottomCenter, bottomCenter, new Vector2(0f, 44f), new Vector2(760f, 150f));
            TMP_Text towerName = NewText("Name", towerPanel, "SÚNG MÁY", labelFont, 28f, Amber);
            towerName.alignment = TextAlignmentOptions.Center;
            towerName.characterSpacing = 4f;
            Place(towerName.rectTransform, topCenter, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(760f, 34f));
            TMP_Text towerStats = NewText("Stats", towerPanel, "", bodyFont, 22f, TextLight);
            towerStats.alignment = TextAlignmentOptions.Center;
            Place(towerStats.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(760f, 30f));
            UnityEngine.UI.Button upgrade = HudButton("UpgradeButton", towerPanel, "NÂNG CẤP", 22f, out TMP_Text upgradeLabel, out CanvasGroup upgradeGroup);
            Place((RectTransform)upgrade.transform, bottomCenter, new Vector2(1f, 0f), new Vector2(-6f, 0f), new Vector2(300f, 60f));
            UnityEngine.UI.Button sell = HudButton("SellButton", towerPanel, "DỠ BỎ", 22f, out TMP_Text sellLabel, out CanvasGroup sellGroup);
            Place((RectTransform)sell.transform, bottomCenter, Vector2.zero, new Vector2(6f, 0f), new Vector2(300f, 60f));
            Set(part.gameObject.AddComponent<HudTowerPanel>(), so =>
            {
                so.FindProperty("panel").objectReferenceValue = towerPanel.gameObject;
                so.FindProperty("nameLabel").objectReferenceValue = towerName;
                so.FindProperty("statsLabel").objectReferenceValue = towerStats;
                so.FindProperty("upgradeButton").objectReferenceValue = upgrade;
                so.FindProperty("upgradeLabel").objectReferenceValue = upgradeLabel;
                so.FindProperty("upgradeGroup").objectReferenceValue = upgradeGroup;
                so.FindProperty("sellButton").objectReferenceValue = sell;
                so.FindProperty("sellLabel").objectReferenceValue = sellLabel;
                so.FindProperty("sellGroup").objectReferenceValue = sellGroup;
            });
            towerPanel.gameObject.SetActive(false);
        }

        // ----- research: samples counter, the button at night, and the panel of nodes -----
        private static void BuildResearch(Transform root)
        {
            var topLeft = new Vector2(0f, 1f);
            var topCenter = new Vector2(0.5f, 1f);
            var bottomLeft = Vector2.zero;
            var bottomCenter = new Vector2(0.5f, 0f);
            Color quiet = TextLight;
            quiet.a = 0.75f;
            RectTransform part = Part("Research", root);

            TMP_Text samples = NewText("Samples", part, "", bodyFont, 20f, quiet);
            samples.characterSpacing = 3f;
            Place(samples.rectTransform, topLeft, topLeft, new Vector2(60f, -108f), new Vector2(420f, 26f));

            UnityEngine.UI.Button open = HudButton("ResearchButton", part, "NGHIÊN CỨU", 22f, out TMP_Text openLabel, out CanvasGroup openGroup);
            Place((RectTransform)open.transform, bottomLeft, bottomLeft, new Vector2(60f, 184f), new Vector2(280f, 56f));

            // The box's height is set when the level starts, from its number of nodes.
            RectTransform panel = Overlay("Panel", part, new Vector2(1000f, 330f), out RectTransform box);
            TMP_Text title = NewText("Title", box, "NGHIÊN CỨU", titleFont, 60f, Amber);
            title.alignment = TextAlignmentOptions.Center;
            Place(title.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(900f, 70f));
            TMP_Text note = NewText("Note", box, "Một nút mỗi đêm · trả bằng mẫu vật thu được khi hạ Dị Thể Sáp", bodyFont, 22f, quiet);
            note.alignment = TextAlignmentOptions.Center;
            Place(note.rectTransform, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(900f, 28f));

            // One row per node: its button on the left, what it does on the right.
            RectTransform rowRect = Child("Node Template", box);
            Place(rowRect, topLeft, topLeft, new Vector2(0f, -140f), new Vector2(1000f, 120f));
            UnityEngine.UI.Button nodeButton = HudButton("Button", rowRect, "NÚT", 22f, out TMP_Text nodeLabel, out CanvasGroup nodeGroup);
            Place((RectTransform)nodeButton.transform, topLeft, topLeft, new Vector2(40f, 0f), new Vector2(380f, 64f));
            TMP_Text effect = NewText("Effect", rowRect, "", bodyFont, 22f, TextLight);
            effect.textWrappingMode = TextWrappingModes.Normal;
            effect.alignment = TextAlignmentOptions.TopLeft;
            Place(effect.rectTransform, topLeft, topLeft, new Vector2(440f, 0f), new Vector2(520f, 110f));
            ResearchRow template = rowRect.gameObject.AddComponent<ResearchRow>();
            Set(template, so =>
            {
                so.FindProperty("button").objectReferenceValue = nodeButton;
                so.FindProperty("label").objectReferenceValue = nodeLabel;
                so.FindProperty("group").objectReferenceValue = nodeGroup;
                so.FindProperty("effect").objectReferenceValue = effect;
            });
            rowRect.gameObject.SetActive(false);

            UnityEngine.UI.Button close = HudButton("CloseButton", box, "ĐÓNG", 24f, out _, out _);
            Place((RectTransform)close.transform, bottomCenter, bottomCenter, new Vector2(0f, 28f), new Vector2(280f, 60f));

            Set(part.gameObject.AddComponent<HudResearch>(), so =>
            {
                so.FindProperty("samplesLabel").objectReferenceValue = samples;
                so.FindProperty("openButton").objectReferenceValue = open;
                so.FindProperty("openLabel").objectReferenceValue = openLabel;
                so.FindProperty("openGroup").objectReferenceValue = openGroup;
                so.FindProperty("panel").objectReferenceValue = panel.gameObject;
                so.FindProperty("box").objectReferenceValue = box;
                so.FindProperty("closeButton").objectReferenceValue = close;
                so.FindProperty("template").objectReferenceValue = template;
            });
            panel.gameObject.SetActive(false);
        }

        // The night forecast drawn on the map (RouteForecast): one hidden badge copied for each entrance used
        // tomorrow. A round badge with the leading wax inside (clipped to the disc) and a pointer on its rim
        // aimed the way they walk. No text, so it covers as little of the map as possible. The level, its
        // routes and the map camera are found in the scene when it starts.
        private static void BuildRouteForecast(Transform root)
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
                so.FindProperty("library").objectReferenceValue = AssetDatabase.LoadAssetAtPath<WaxArtLibrary>(LevelArtBuilder.WaxLibraryPath);
                so.FindProperty("template").objectReferenceValue = marker;
            });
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
