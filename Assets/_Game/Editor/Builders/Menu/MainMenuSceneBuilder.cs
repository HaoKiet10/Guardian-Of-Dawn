using System.IO;
using System.Linq;
using GuardianOfDawn.Audio;
using GuardianOfDawn.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TextCore.LowLevel;
using static GuardianOfDawn.Editor.UiKit;

namespace GuardianOfDawn.Editor
{
    // Builds the main menu scene (GDD 9.2, art bible section 7) from code: the UI sprites, the two
    // TextMeshPro font assets, the Canvas hierarchy and the wiring of the MainMenu component.
    // Sprites and font assets are only created when missing. The scene itself is rebuilt from
    // scratch every run, so change the layout here instead of editing MainMenu.unity by hand,
    // or stop running this once you start hand-editing the scene.
    //
    // Run from the menu: Guardian Of Dawn > Build Main Menu Scene
    // or in batch mode: -executeMethod GuardianOfDawn.Editor.MainMenuSceneBuilder.Build
    public static class MainMenuSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Menus/MainMenu.unity";
        // The still is the first frame of the looping film; it shows until the film is ready.
        private const string BackdropPath = "Assets/_Game/UI/Backgrounds/title_menu.png";
        // Made by the title art loop script; the still stays on its own if this is missing.
        private const string BackdropVideoPath = "Assets/_Game/UI/Backgrounds/title_menu_loop.mp4";
        // The main menu's buttons, drawn by the title art script at twice their on-screen size: wooden signs for
        // the rows, the red sun banner for the main action, and the soft light behind a hovered sign.
        private const string SignPlankPath = "Assets/_Game/UI/Sprites/ui_sign_plank.png";
        private const string SignBannerPath = "Assets/_Game/UI/Sprites/ui_sign_banner.png";
        private const string SignGlowPath = "Assets/_Game/UI/Sprites/ui_sign_glow.png";
        // Cream sign lettering with a dark outline and drop shadow so it reads on the wood and the red cloth.
        private const string SignLabelMaterialPath = "Assets/_Game/UI/Fonts/BarlowCondensed-SemiBold Sign.mat";
        private static readonly Color SignLabel = new Color32(0xff, 0xf4, 0xd6, 0xff);
        private static readonly Color SignTint = new Color(0.84f, 0.82f, 0.82f, 1f);
        private static readonly Color BannerTint = new Color(0.93f, 0.91f, 0.91f, 1f);
        private const float BannerLabelInset = 96f;
        // Made by Tools/Audio/compose_menu_theme.py; the menu stays silent if it is missing.
        private const string MusicPath = "Assets/_Game/Audio/Music/menu_theme.wav";
        // The expedition's regional map under the campaign screen's cards (Tools/MenuArt/make_campaign_board.py,
        // laid out on the card spots below); the plain blueprint board shows if it is missing.
        private const string CampaignMapPath = "Assets/_Game/UI/Backgrounds/campaign_board.png";
        // How much of the night wash lies over that map, and how dark the plate under each card's name is.
        private const float MapDim = 0.4f;
        private const float LabelPlateAlpha = 0.82f;
        // Made by Tools/Audio/compose_ui_sounds.py; buttons stay silent if these are missing.
        private const string ClickSoundPath = "Assets/_Game/Audio/UI/ui_click.wav";
        private const string SelectLevelSoundPath = "Assets/_Game/Audio/UI/level_select.wav";

        [MenuItem("Guardian Of Dawn/Build Main Menu Scene")]
        public static void Build()
        {
            if (!EnsureTextMeshPro("MainMenuSceneBuilder")) return;
            // The menu scene is rebuilt from scratch below, so only ask about other unsaved scenes.
            if (OtherSceneIsDirty(ScenePath) && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            PrepareUi();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PrepareUi();
            BuildCamera();
            BuildEventSystem();
            MusicPlayer music = BuildMusic();
            BuildUiAudio();
            BuildCanvas(music);

            SaveAndReopen(scene, ScenePath);
            AddSceneToBuild(ScenePath, true);
            Debug.Log("MainMenuSceneBuilder: done");
        }

        // ---------- scene ----------

        private static void BuildCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.position = new Vector3(0f, 0f, -10f);
            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Panel;
            go.AddComponent<AudioListener>();
        }

        // The menu theme on its own object: a 2D looping AudioSource driven by MusicPlayer.
        private static MusicPlayer BuildMusic()
        {
            AudioClip clip = MusicClip();
            if (clip == null)
            {
                Debug.LogWarning("MainMenuSceneBuilder: no menu music at " + MusicPath + "; run Tools/Audio/compose_menu_theme.py");
                return null;
            }

            var go = new GameObject("Music");
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            var player = go.AddComponent<MusicPlayer>();
            var so = new SerializedObject(player);
            so.FindProperty("track").objectReferenceValue = clip;
            so.ApplyModifiedPropertiesWithoutUndo();
            return player;
        }

        // The UI sound player every ButtonSound in the scene asks for its cues.
        private static void BuildUiAudio()
        {
            var go = new GameObject("UiAudio");
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            var so = new SerializedObject(go.AddComponent<UiAudio>());
            so.FindProperty("click").objectReferenceValue = SoundClip(ClickSoundPath);
            so.FindProperty("selectLevel").objectReferenceValue = SoundClip(SelectLevelSoundPath);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddSound(Component button, UiCue cue)
        {
            var so = new SerializedObject(button.gameObject.AddComponent<ButtonSound>());
            so.FindProperty("cue").intValue = (int)cue;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Short UI sounds are decoded once when loaded, so they play with no delay.
        private static AudioClip SoundClip(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null)
            {
                Debug.LogWarning("MainMenuSceneBuilder: no UI sound at " + path + "; run Tools/Audio/compose_ui_sounds.py");
                return null;
            }
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (settings.loadType != AudioClipLoadType.DecompressOnLoad || settings.compressionFormat != AudioCompressionFormat.ADPCM)
            {
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.ADPCM;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        // Music streams from disk as Vorbis instead of sitting decoded in memory.
        private static AudioClip MusicClip()
        {
            var importer = AssetImporter.GetAtPath(MusicPath) as AudioImporter;
            if (importer == null) return null;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (settings.loadType != AudioClipLoadType.Streaming || settings.compressionFormat != AudioCompressionFormat.Vorbis)
            {
                settings.loadType = AudioClipLoadType.Streaming;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.6f;
                importer.defaultSampleSettings = settings;
                importer.loadInBackground = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath);
        }

        private static void BuildCanvas(MusicPlayer music)
        {
            var canvasGo = new GameObject("MainMenu", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            Transform root = canvasGo.transform;

            BuildBackdrop(root);

            // ----- main screen -----
            RectTransform main = Child("Main", root);
            Stretch(main);
            var mainGroup = main.gameObject.AddComponent<CanvasGroup>();

            // Layout: the title block in the top left over the dark sky, the menu as a compact list anchored to the
            // bottom left, and the right of the screen left to the key art. The main action is the red sun banner from
            // the castle walls; the rest are wooden signs like the fences in the art, lit warm on hover.
            var topLeft = new Vector2(0f, 1f);
            Color subtitleColor = TextLight;
            subtitleColor.a = 0.85f;
            Color quiet = TextLight;
            quiet.a = 0.7f;

            TMP_Text kicker = NewText("Kicker", main, "DAWNHOLD  ·  TUYẾN PHÒNG THỦ CUỐI CÙNG", labelFont, 22f, Amber);
            kicker.characterSpacing = 12f;
            Place(kicker.rectTransform, topLeft, topLeft, new Vector2(156f, -96f), new Vector2(1000f, 30f));

            // Two lines keep the title inside the dark left side of the key art. A warm offset layer under the
            // dark shadow gives the letters a molten edge against the night sky.
            const string titleText = "GUARDIAN\nOF DAWN";
            var titleSize = new Vector2(1000f, 330f);
            TMP_Text glow = NewText("TitleGlow", main, titleText, titleFont, 150f, new Color32(0xff, 0x5a, 0x1f, 0x59));
            Place(glow.rectTransform, topLeft, topLeft, new Vector2(146f, -128f), titleSize);
            TMP_Text shadow = NewText("TitleShadow", main, titleText, titleFont, 150f, new Color32(0x05, 0x05, 0x0a, 0xd9));
            Place(shadow.rectTransform, topLeft, topLeft, new Vector2(156f, -138f), titleSize);
            TMP_Text title = NewText("Title", main, titleText, titleFont, 150f, Amber);
            Place(title.rectTransform, topLeft, topLeft, new Vector2(150f, -130f), titleSize);
            foreach (TMP_Text layer in new[] { glow, shadow, title })
            {
                layer.characterSpacing = 2f;
                layer.lineSpacing = -22f;
                layer.alignment = TextAlignmentOptions.TopLeft;
            }

            RectTransform rule = Child("TitleRule", main);
            Place(rule, topLeft, new Vector2(0f, 0.5f), new Vector2(154f, -448f), new Vector2(120f, 4f));
            NewImage(rule, null, Amber, false);
            RectTransform ruleFade = Child("TitleRuleFade", main);
            Place(ruleFade, topLeft, new Vector2(0f, 0.5f), new Vector2(274f, -448f), new Vector2(460f, 2f));
            NewImage(ruleFade, gradientH, new Color(Amber.r, Amber.g, Amber.b, 0.6f), false);

            // Grows upward from its bottom edge, so hiding Tiếp tục (no save) never leaves a gap above the list.
            RectTransform column = Child("Buttons", main);
            Place(column, Vector2.zero, Vector2.zero, new Vector2(150f, 150f), new Vector2(460f, 0f));
            var layout = column.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.LowerLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            column.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>().verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            UnityEngine.UI.Button continueButton = PrimaryButton("ContinueButton", column, "TIẾP TỤC");
            UnityEngine.UI.Button newCampaignButton = ListButton("NewCampaignButton", column, "CHIẾN DỊCH MỚI");
            UnityEngine.UI.Button collectionButton = ListButton("CollectionButton", column, "BỘ SƯU TẬP");
            UnityEngine.UI.Button tutorialButton = ListButton("TutorialButton", column, "HƯỚNG DẪN");
            UnityEngine.UI.Button settingsButton = ListButton("SettingsButton", column, "CÀI ĐẶT");
            UnityEngine.UI.Button quitButton = ListButton("QuitButton", column, "THOÁT");
            // Without a save Tiếp tục hides, and Chiến dịch mới becomes the red banner.
            Set(newCampaignButton.gameObject.AddComponent<MenuPrimaryIfNoSave>(), so =>
            {
                so.FindProperty("style").objectReferenceValue = newCampaignButton.GetComponent<MenuButtonStyle>();
                so.FindProperty("element").objectReferenceValue = newCampaignButton.GetComponent<UnityEngine.UI.LayoutElement>();
                so.FindProperty("primaryHeight").floatValue = 84f;
                so.FindProperty("fillNormal").colorValue = BannerTint;
                so.FindProperty("fillHover").colorValue = Color.white;
                so.FindProperty("label").colorValue = SignLabel;
                so.FindProperty("primarySprite").objectReferenceValue = SignSprite(SignBannerPath, new Vector4(180f, 0f, 80f, 0f));
                so.FindProperty("primaryLabelInset").floatValue = BannerLabelInset;
            });
            AddSound(continueButton, UiCue.SelectLevel);
            AddSound(newCampaignButton, UiCue.Click);
            AddSound(collectionButton, UiCue.Click);
            AddSound(tutorialButton, UiCue.Click);
            AddSound(settingsButton, UiCue.Click);
            AddSound(quitButton, UiCue.Click);

            // Under the list, fixed to the bottom edge: the list grows upward, so the two never meet.
            TMP_Text progress = NewText("ProgressLabel", main, "CHƯA CÓ CHIẾN DỊCH NÀO ĐƯỢC LƯU", bodyFont, 20f, quiet);
            progress.characterSpacing = 6f;
            Place(progress.rectTransform, Vector2.zero, Vector2.zero, new Vector2(154f, 96f), new Vector2(900f, 28f));

            TMP_Text version = NewText("VersionLabel", main, "v" + PlayerSettings.bundleVersion, bodyFont, 18f, quiet);
            version.alignment = TextAlignmentOptions.MidlineRight;
            Place(version.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 56f), new Vector2(300f, 28f));

            // ----- settings screen -----
            RectTransform settings = Child("Settings", root);
            Stretch(settings);
            var settingsGroup = settings.gameObject.AddComponent<CanvasGroup>();

            RectTransform panel = Child("Panel", settings);
            Place(panel, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(150f, -20f), new Vector2(660f, 626f));
            Color panelFill = Panel;
            panelFill.a = 0.96f;
            NewImage(panel, frameFill, panelFill, true).raycastTarget = true;
            RectTransform panelLine = Child("Outline", panel);
            Stretch(panelLine);
            NewImage(panelLine, frameLine, Amber, true);

            TMP_Text header = NewText("Header", panel, "CÀI ĐẶT", titleFont, 60f, Amber);
            Place(header.rectTransform, topLeft, topLeft, new Vector2(44f, -34f), new Vector2(500f, 70f));

            VolumeRows(panel, 44f, -140f, 572f, 62f, 26f);

            TMP_Text fullscreenLabel = NewText("FullscreenLabel", panel, "TOÀN MÀN HÌNH", labelFont, 26f, TextLight);
            fullscreenLabel.characterSpacing = 4f;
            Place(fullscreenLabel.rectTransform, topLeft, topLeft, new Vector2(44f, -400f), new Vector2(220f, 40f));
            UnityEngine.UI.Toggle toggle = NewToggle("FullscreenToggle", panel);
            Place((RectTransform)toggle.transform, topLeft, topLeft, new Vector2(261f, -400f), new Vector2(40f, 40f));

            UnityEngine.UI.Button backButton = MenuButton("BackButton", panel, "QUAY LẠI");
            Object.DestroyImmediate(backButton.GetComponent<UnityEngine.UI.LayoutElement>());
            Place((RectTransform)backButton.transform, Vector2.zero, Vector2.zero, new Vector2(44f, 40f), new Vector2(260f, 64f));
            AddSound(backButton, UiCue.Click);

            // ----- campaign map screen (GDD 5.4, UI-02; art bible: Dawnhold at night, blueprint, pins, desk lamp) -----
            MapEntry[] maps = Maps();
            RectTransform campaign = Child("CampaignMap", root);
            Stretch(campaign);
            var campaignGroup = campaign.gameObject.AddComponent<CanvasGroup>();
            BuildCampaignBoard(campaign, AssetDatabase.LoadAssetAtPath<Sprite>(CampaignMapPath));

            TMP_Text campaignHeader = NewText("Header", campaign, "BẢN ĐỒ CHIẾN DỊCH", titleFont, 64f, Amber);
            Place(campaignHeader.rectTransform, topLeft, topLeft, new Vector2(150f, -60f), new Vector2(1000f, 80f));
            campaignHeader.characterSpacing = 2f;
            TMP_Text campaignSub = NewText("Subtitle", campaign, "Hành trình của đoàn viễn chinh từ Dawnhold tới Đài thiên văn.", bodyFont, 28f, subtitleColor);
            Place(campaignSub.rectTransform, topLeft, topLeft, new Vector2(154f, -142f), new Vector2(1200f, 40f));
            TMP_Text devTag = NewText("DevTag", campaign, "BẢN DEV · MỞ KHÓA TẤT CẢ", bodyFont, 20f, quiet);
            devTag.characterSpacing = 6f;
            devTag.alignment = TextAlignmentOptions.MidlineRight;
            Place(devTag.rectTransform, Vector2.one, Vector2.one, new Vector2(-60f, -70f), new Vector2(500f, 28f));

            // The march: Dawnhold, then the maps in order. Positions are on the 1920x1080 reference, from the centre.
            var start = new Vector2(-790f, -300f);
            Vector2[] spots = { new Vector2(-560f, -90f), new Vector2(-210f, -290f), new Vector2(70f, 40f), new Vector2(420f, -230f), new Vector2(690f, 130f) };
            RectTransform route = Child("Route", campaign);
            Stretch(route);
            Vector2 previous = start;
            for (int i = 0; i < maps.Length && i < spots.Length; i++)
            {
                DashedLine(route, previous, spots[i]);
                previous = spots[i];
            }
            CampaignStart(campaign, start);

            var levelButtons = new UnityEngine.UI.Button[maps.Length];
            var levelStatus = new TMP_Text[maps.Length];
            for (int i = 0; i < maps.Length; i++)
            {
                Vector2 spot = i < spots.Length ? spots[i] : new Vector2(-700f + 300f * i, 300f);
                levelButtons[i] = CampaignCard(campaign, maps[i], spot, out levelStatus[i]);
                AddSound(levelButtons[i], UiCue.SelectLevel);
            }

            UnityEngine.UI.Button campaignBackButton = MenuButton("BackButton", campaign, "QUAY LẠI");
            Object.DestroyImmediate(campaignBackButton.GetComponent<UnityEngine.UI.LayoutElement>());
            Place((RectTransform)campaignBackButton.transform, Vector2.zero, Vector2.zero, new Vector2(150f, 50f), new Vector2(260f, 64f));
            AddSound(campaignBackButton, UiCue.Click);

            // ----- collection screen: every structure and squad with its stats by level -----
            CanvasGroup collectionGroup = CollectionScreenBuilder.Build(root, out UnityEngine.UI.Button collectionBackButton);

            // ----- fade -----
            RectTransform fade = Child("Fade", root);
            Stretch(fade);
            NewImage(fade, null, Panel, false).raycastTarget = true;
            var fadeGroup = fade.gameObject.AddComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
            fadeGroup.interactable = false;

            var menu = canvasGo.AddComponent<MainMenu>();
            var so = new SerializedObject(menu);
            so.FindProperty("mainGroup").objectReferenceValue = mainGroup;
            so.FindProperty("continueButton").objectReferenceValue = continueButton;
            so.FindProperty("newCampaignButton").objectReferenceValue = newCampaignButton;
            so.FindProperty("campaignGroup").objectReferenceValue = campaignGroup;
            so.FindProperty("campaignBackButton").objectReferenceValue = campaignBackButton;
            SerializedProperty levels = so.FindProperty("levels");
            levels.arraySize = maps.Length;
            for (int i = 0; i < maps.Length; i++)
            {
                SerializedProperty entry = levels.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("number").intValue = maps[i].number;
                entry.FindPropertyRelative("label").stringValue = maps[i].name;
                entry.FindPropertyRelative("scene").stringValue = maps[i].scene;
                entry.FindPropertyRelative("button").objectReferenceValue = levelButtons[i];
                entry.FindPropertyRelative("status").objectReferenceValue = levelStatus[i];
            }
            so.FindProperty("tutorialButton").objectReferenceValue = tutorialButton;
            so.FindProperty("settingsButton").objectReferenceValue = settingsButton;
            so.FindProperty("collectionButton").objectReferenceValue = collectionButton;
            so.FindProperty("collectionGroup").objectReferenceValue = collectionGroup;
            so.FindProperty("collectionBackButton").objectReferenceValue = collectionBackButton;
            so.FindProperty("quitButton").objectReferenceValue = quitButton;
            so.FindProperty("progressLabel").objectReferenceValue = progress;
            so.FindProperty("versionLabel").objectReferenceValue = version;
            so.FindProperty("settingsGroup").objectReferenceValue = settingsGroup;
            so.FindProperty("fullscreenToggle").objectReferenceValue = toggle;
            so.FindProperty("backButton").objectReferenceValue = backButton;
            so.FindProperty("fade").objectReferenceValue = fadeGroup;
            so.FindProperty("music").objectReferenceValue = music;
            so.ApplyModifiedPropertiesWithoutUndo();

            settings.gameObject.SetActive(false);
            campaign.gameObject.SetActive(false);
            collectionGroup.gameObject.SetActive(false);
        }

        private struct MapEntry
        {
            public int number;
            public string name;
            public int days;
            public string scene;
            public string artPath;
        }

        // Every map folder under Assets/Art/Maps, in campaign order. A map's scene is the one the level
        // builder writes (Assets/Scenes/<Folder>/<Folder>.unity); maps without it show as not built.
        private static MapEntry[] Maps()
        {
            return MapLayout.AllFolders()
                .Select(folder =>
                {
                    MapLayout layout = MapLayout.Load(folder);
                    string name = Path.GetFileName(folder.TrimEnd('/'));
                    bool built = File.Exists("Assets/Scenes/" + name + "/" + name + ".unity");
                    return new MapEntry
                    {
                        number = layout.Id,
                        name = layout.Name.ToUpperInvariant(),
                        days = layout.Days,
                        scene = built ? name : "",
                        artPath = layout.BackgroundPath,
                    };
                })
                .OrderBy(map => map.number)
                .ToArray();
        }

        // ---------- campaign map ----------

        private static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);

        // The planning table: night-blue paper, a faint blueprint grid and a warm lamp pool on the left.
        // With a `map`, the painted map lies on the table instead (its grid and lamp light are baked in).
        internal static void BuildCampaignBoard(RectTransform campaign, Sprite map = null)
        {
            RectTransform board = Child("Board", campaign);
            Stretch(board);
            NewImage(board, map, map != null ? Color.white : Night, false).raycastTarget = true;
            if (map == null) BlueprintGridAndLamp(board);
            else
            {
                // The painted map is busy and bright; a night wash keeps it behind the cards instead of beside them.
                RectTransform dim = Child("Dim", board);
                Stretch(dim);
                NewImage(dim, null, new Color(Night.r, Night.g, Night.b, MapDim), false);
            }

            Color edge = Panel;
            edge.a = 0.8f;
            RectTransform bottom = Child("ShadeBottom", board);
            bottom.anchorMin = Vector2.zero;
            bottom.anchorMax = new Vector2(1f, 0.22f);
            bottom.offsetMin = Vector2.zero;
            bottom.offsetMax = Vector2.zero;
            NewImage(bottom, gradientV, edge, false);
            RectTransform top = Child("ShadeTop", board);
            top.anchorMin = new Vector2(0f, 0.78f);
            top.anchorMax = Vector2.one;
            top.offsetMin = Vector2.zero;
            top.offsetMax = Vector2.zero;
            top.localScale = new Vector3(1f, -1f, 1f);
            NewImage(top, gradientV, edge, false);
        }

        private static void BlueprintGridAndLamp(RectTransform board)
        {
            RectTransform grid = Child("Grid", board);
            Stretch(grid);
            Color minor = Steel;
            minor.a = 0.10f;
            Color major = Steel;
            major.a = 0.22f;
            const float step = 60f;
            for (int x = 0; x * step <= 1920f; x++)
            {
                RectTransform line = Child("V" + x, grid);
                Place(line, new Vector2(0f, 0.5f), Centre, new Vector2(x * step, 0f), new Vector2(x % 4 == 0 ? 2f : 1f, 1080f));
                NewImage(line, null, x % 4 == 0 ? major : minor, false);
            }
            for (int y = 0; y * step <= 1080f; y++)
            {
                RectTransform line = Child("H" + y, grid);
                Place(line, new Vector2(0.5f, 0f), Centre, new Vector2(0f, y * step), new Vector2(1920f, y % 4 == 0 ? 2f : 1f));
                NewImage(line, null, y % 4 == 0 ? major : minor, false);
            }

            Color lamp = Amber;
            lamp.a = 0.10f;
            RectTransform glow = Child("LampGlow", board);
            glow.anchorMin = Vector2.zero;
            glow.anchorMax = new Vector2(0.55f, 1f);
            glow.offsetMin = Vector2.zero;
            glow.offsetMax = Vector2.zero;
            NewImage(glow, gradientH, lamp, false);
        }

        // The expedition's march between two stops, drawn as short amber dashes.
        private static void DashedLine(RectTransform parent, Vector2 from, Vector2 to)
        {
            Color dashColor = Amber;
            dashColor.a = 0.65f;
            Vector2 delta = to - from;
            float length = delta.magnitude;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            const float dash = 16f;
            const float gap = 12f;
            int count = Mathf.FloorToInt(length / (dash + gap));
            for (int i = 0; i < count; i++)
            {
                float t = (i * (dash + gap) + dash * 0.5f) / length;
                RectTransform piece = Child("Dash", parent);
                Place(piece, Centre, Centre, Vector2.Lerp(from, to, t), new Vector2(dash, 4f));
                piece.localRotation = Quaternion.Euler(0f, 0f, angle);
                NewImage(piece, null, dashColor, false);
            }
        }

        private static void CampaignStart(RectTransform parent, Vector2 position)
        {
            RectTransform mark = Child("Dawnhold", parent);
            Place(mark, Centre, Centre, position, new Vector2(26f, 26f));
            mark.localRotation = Quaternion.Euler(0f, 0f, 45f);
            NewImage(mark, null, Amber, false);
            TMP_Text label = NewText("DawnholdLabel", parent, "DAWNHOLD", labelFont, 24f, Amber);
            label.characterSpacing = 6f;
            label.alignment = TextAlignmentOptions.Center;
            Place(label.rectTransform, Centre, Centre, position + new Vector2(0f, -40f), new Vector2(240f, 32f));
        }

        // One stop: a photo of the map pinned to the table, its number, name and day count underneath.
        private static UnityEngine.UI.Button CampaignCard(RectTransform parent, MapEntry map, Vector2 position, out TMP_Text status)
        {
            const float width = 300f;
            const float height = 180f;
            RectTransform node = Child("Map " + map.number, parent);
            Place(node, Centre, Centre, position, new Vector2(width, height + 80f));
            node.gameObject.AddComponent<CanvasGroup>();

            RectTransform card = Child("Card", node);
            Place(card, new Vector2(0.5f, 1f), Centre, new Vector2(0f, -height * 0.5f), new Vector2(width, height));

            Color shadowColor = Panel;
            shadowColor.a = 0.7f;
            RectTransform shadow = Child("Shadow", card);
            Place(shadow, Centre, Centre, new Vector2(8f, -10f), new Vector2(width, height));
            // The frame has cut corners, so the shadow and the photo take the same shape; square ones poke out past it.
            NewImage(shadow, frameFill, shadowColor, true);

            RectTransform clip = Child("Photo", card);
            Stretch(clip);
            UnityEngine.UI.Image clipImage = NewImage(clip, frameFill, Color.white, true);
            clipImage.raycastTarget = true;
            clip.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;

            RectTransform photo = Child("Art", clip);
            Stretch(photo);
            Sprite art = AssetDatabase.LoadAssetAtPath<Sprite>(map.artPath);
            UnityEngine.UI.Image photoImage = NewImage(photo, art, art != null ? Color.white : Steel, false);
            photoImage.raycastTarget = true;

            RectTransform frame = Child("Frame", card);
            Stretch(frame);
            UnityEngine.UI.Image frameImage = NewImage(frame, frameLine, Amber, true);

            RectTransform badge = Child("Badge", card);
            Place(badge, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(-14f, 14f), new Vector2(52f, 52f));
            NewImage(badge, frameFill, Amber, true);
            TMP_Text number = NewText("Number", badge, map.number.ToString(), titleFont, 40f, Panel);
            number.alignment = TextAlignmentOptions.Center;
            Stretch(number.rectTransform);

            RectTransform pin = Child("Pin", card);
            Place(pin, new Vector2(0.5f, 1f), Centre, new Vector2(0f, -4f), new Vector2(18f, 18f));
            pin.localRotation = Quaternion.Euler(0f, 0f, 45f);
            NewImage(pin, null, Danger, false);

            // A dark plate under the name and status, so they read on any terrain of the map behind.
            RectTransform plate = Child("LabelPlate", node);
            Place(plate, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(width + 30f, 80f));
            NewImage(plate, frameFill, new Color(Panel.r, Panel.g, Panel.b, LabelPlateAlpha), true);

            TMP_Text name = NewText("Name", node, map.name, labelFont, 30f, TextLight);
            name.characterSpacing = 4f;
            name.alignment = TextAlignmentOptions.Center;
            Place(name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(width + 120f, 40f));

            Color quietText = TextLight;
            quietText.a = 0.7f;
            status = NewText("Status", node, map.days + " NGÀY", bodyFont, 22f, quietText);
            status.characterSpacing = 4f;
            status.alignment = TextAlignmentOptions.Center;
            Place(status.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(width, 30f));

            var button = node.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.transition = UnityEngine.UI.Selectable.Transition.None;
            button.targetGraphic = photoImage;

            var hover = node.gameObject.AddComponent<CampaignNode>();
            var so = new SerializedObject(hover);
            so.FindProperty("card").objectReferenceValue = card;
            so.FindProperty("frame").objectReferenceValue = frameImage;
            so.ApplyModifiedPropertiesWithoutUndo();
            return button;
        }

        // The menu's main action: the red sun banner, taller than the signs under it.
        private static UnityEngine.UI.Button PrimaryButton(string name, Transform parent, string label)
        {
            UnityEngine.UI.Button button = SignButton(name, parent, label, SignSprite(SignBannerPath, new Vector4(180f, 0f, 80f, 0f)), BannerTint, 84f, 34f);
            button.GetComponentInChildren<TMP_Text>().rectTransform.offsetMin = new Vector2(BannerLabelInset, 0f);
            return button;
        }

        // A menu row: a wooden sign that warms up under a soft light on hover.
        private static UnityEngine.UI.Button ListButton(string name, Transform parent, string label)
        {
            UnityEngine.UI.Button button = SignButton(name, parent, label, SignSprite(SignPlankPath, new Vector4(80f, 0f, 80f, 0f)), SignTint, 62f, 28f);
            button.GetComponentInChildren<TMP_Text>().rectTransform.offsetMin = new Vector2(54f, 0f);
            return button;
        }

        private static UnityEngine.UI.Button SignButton(string name, Transform parent, string label, Sprite art, Color tint, float height, float fontSize)
        {
            UnityEngine.UI.Button button = MenuButton(name, parent, label);
            var element = button.GetComponent<UnityEngine.UI.LayoutElement>();
            element.preferredHeight = height;
            element.minHeight = height;
            Object.DestroyImmediate(button.transform.Find("Outline").gameObject);

            var fill = (UnityEngine.UI.Image)button.targetGraphic;
            fill.sprite = art;
            fill.type = UnityEngine.UI.Image.Type.Sliced;
            fill.pixelsPerUnitMultiplier = 2f;  // the art is drawn at twice its on-screen size
            fill.color = tint;

            // Soft lantern light behind the sign, faded in by MenuButtonStyle on hover.
            RectTransform light = Child("Glow", button.transform);
            light.SetAsFirstSibling();
            Stretch(light);
            light.offsetMin = new Vector2(-22f, -16f);
            light.offsetMax = new Vector2(22f, 16f);
            light.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
            Color lamp = Amber;
            lamp.a = 0f;
            UnityEngine.UI.Image glowImage = NewImage(light, SignSprite(SignGlowPath, new Vector4(100f, 100f, 100f, 100f)), lamp, true);

            TMP_Text text = button.GetComponentInChildren<TMP_Text>();
            text.fontSize = fontSize;
            text.color = SignLabel;
            text.characterSpacing = 4f;
            Material outline = SignLabelMaterial();
            if (outline != null) text.fontSharedMaterial = outline;

            Set(button.GetComponent<MenuButtonStyle>(), so =>
            {
                so.FindProperty("fillNormal").colorValue = tint;
                so.FindProperty("fillHover").colorValue = Color.white;
                so.FindProperty("labelNormal").colorValue = SignLabel;
                so.FindProperty("labelHover").colorValue = SignLabel;
                so.FindProperty("slidePixels").floatValue = 8f;
                so.FindProperty("glow").objectReferenceValue = glowImage;
                so.FindProperty("glowAlpha").floatValue = 0.55f;
            });
            return button;
        }

        // Imports a sign sprite once: a UI sprite with no mipmaps and the given 9-slice border (left, bottom, right, top).
        private static Sprite SignSprite(string path, Vector4 border)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new FileNotFoundException("Missing menu sign sprite", path);
            if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled || importer.spriteBorder != border)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.spriteBorder = border;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // A copy of the label font's material with a dark outline and a soft drop shadow, made once.
        private static Material SignLabelMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(SignLabelMaterialPath);
            if (material != null) return material;
            if (labelFont == null || labelFont.material == null) return null;
            material = new Material(labelFont.material) { name = "BarlowCondensed-SemiBold Sign" };
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.2f);
            material.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(0x2c, 0x22, 0x40, 0xff));
            material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.07f, 0.05f, 0.12f, 0.8f));
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.5f);
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.7f);
            material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.2f);
            AssetDatabase.CreateAsset(material, SignLabelMaterialPath);
            return material;
        }

        // The painted key art, slightly overscanned so the slow drift never shows an edge.
        private static void BuildBackdrop(Transform root)
        {
            RectTransform backdrop = Child("Backdrop", root);
            Stretch(backdrop);

            Sprite art = BackdropSprite();
            RectTransform fit = Child("ArtFit", backdrop);
            Stretch(fit);
            var fitter = fit.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            fitter.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = art.rect.width / art.rect.height;

            RectTransform image = Child("Art", fit);
            Stretch(image);
            image.localScale = new Vector3(1.06f, 1.06f, 1f);
            NewImage(image, art, Color.white, false);
            var drift = new SerializedObject(image.gameObject.AddComponent<BackdropDrift>());
            drift.FindProperty("range").vector2Value = new Vector2(26f, 9f);
            drift.ApplyModifiedPropertiesWithoutUndo();

            // The looping film sits on the still and drifts with it.
            var film = AssetDatabase.LoadAssetAtPath<UnityEngine.Video.VideoClip>(BackdropVideoPath);
            if (film != null)
            {
                RectTransform video = Child("Film", image);
                Stretch(video);
                var raw = video.gameObject.AddComponent<UnityEngine.UI.RawImage>();
                raw.raycastTarget = false;
                var player = new SerializedObject(video.gameObject.AddComponent<BackdropVideo>());
                player.FindProperty("clip").objectReferenceValue = film;
                player.ApplyModifiedPropertiesWithoutUndo();
            }

            Color scrim = Panel;
            scrim.a = 0.85f;
            RectTransform left = Child("ScrimLeft", backdrop);
            left.anchorMin = Vector2.zero;
            left.anchorMax = new Vector2(0.55f, 1f);
            left.offsetMin = Vector2.zero;
            left.offsetMax = Vector2.zero;
            NewImage(left, gradientH, scrim, false);

            scrim.a = 0.7f;
            RectTransform bottom = Child("ScrimBottom", backdrop);
            bottom.anchorMin = Vector2.zero;
            bottom.anchorMax = new Vector2(1f, 0.3f);
            bottom.offsetMin = Vector2.zero;
            bottom.offsetMax = Vector2.zero;
            NewImage(bottom, gradientV, scrim, false);

            // The menu list sits over the busy valley: a second wash keeps its rows readable.
            scrim.a = 0.85f;
            RectTransform menu = Child("ScrimMenu", backdrop);
            menu.anchorMin = Vector2.zero;
            menu.anchorMax = new Vector2(0.42f, 0.58f);
            menu.offsetMin = Vector2.zero;
            menu.offsetMax = Vector2.zero;
            // Darkest in the bottom-left corner, fading out in a quarter circle so it has no visible edge.
            Sprite corner = NewSprite("ui_corner_fade", 256, 256, 0, (x, y) => Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(new Vector2(x, y).magnitude / 256f)));
            NewImage(menu, corner, scrim, false);

            scrim.a = 0.45f;
            RectTransform top = Child("ScrimTop", backdrop);
            top.anchorMin = new Vector2(0f, 0.8f);
            top.anchorMax = Vector2.one;
            top.offsetMin = Vector2.zero;
            top.offsetMax = Vector2.zero;
            top.localScale = new Vector3(1f, -1f, 1f);
            NewImage(top, gradientV, scrim, false);
        }

        private static Sprite BackdropSprite()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(BackdropPath);
            if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 4096;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(BackdropPath);
        }

        // ---------- widgets ----------

        // ---------- helpers ----------

        // ---------- fonts ----------

        // ---------- sprites ----------

    }
}
