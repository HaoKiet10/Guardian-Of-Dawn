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
        private const string BackdropPath = "Assets/_Game/UI/Backgrounds/title_background.png";
        // Made by Tools/Audio/compose_menu_theme.py; the menu stays silent if it is missing.
        private const string MusicPath = "Assets/_Game/Audio/Music/menu_theme.wav";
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

            var titleAnchor = new Vector2(0f, 0.6f);
            // Two lines keep the title inside the dark left side of the key art.
            const string titleText = "GUARDIAN\nOF DAWN";
            TMP_Text shadow = NewText("TitleShadow", main, titleText, titleFont, 150f, new Color32(0x05, 0x05, 0x0a, 0xd9));
            Place(shadow.rectTransform, titleAnchor, new Vector2(0f, 0.5f), new Vector2(155f, 114f), new Vector2(900f, 320f));
            shadow.characterSpacing = 2f;
            shadow.lineSpacing = -22f;
            TMP_Text title = NewText("Title", main, titleText, titleFont, 150f, Amber);
            Place(title.rectTransform, titleAnchor, new Vector2(0f, 0.5f), new Vector2(150f, 120f), new Vector2(900f, 320f));
            title.characterSpacing = 2f;
            title.lineSpacing = -22f;

            RectTransform rule = Child("TitleRule", main);
            Place(rule, titleAnchor, new Vector2(0f, 0.5f), new Vector2(154f, -52f), new Vector2(560f, 3f));
            NewImage(rule, null, Amber, false);

            Color taglineColor = TextLight;
            taglineColor.a = 0.85f;
            TMP_Text tagline = NewText("Tagline", main, "Mặt trời đã quay lưng với nhân loại. Giữ vững bức tường cho đến bình minh cuối cùng.", bodyFont, 30f, taglineColor);
            Place(tagline.rectTransform, titleAnchor, new Vector2(0f, 0.5f), new Vector2(154f, -86f), new Vector2(1200f, 44f));

            RectTransform column = Child("Buttons", main);
            Place(column, titleAnchor, new Vector2(0f, 1f), new Vector2(150f, -140f), new Vector2(440f, 292f));
            var layout = column.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            // The column is as tall as the buttons it shows (Tiếp tục hides without a save), so the progress label
            // under it always sits just below the last one.
            column.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>().verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            UnityEngine.UI.Button continueButton = MenuButton("ContinueButton", column, "TIẾP TỤC");
            UnityEngine.UI.Button newCampaignButton = MenuButton("NewCampaignButton", column, "CHIẾN DỊCH MỚI");
            UnityEngine.UI.Button collectionButton = MenuButton("CollectionButton", column, "BỘ SƯU TẬP");
            UnityEngine.UI.Button tutorialButton = MenuButton("TutorialButton", column, "HƯỚNG DẪN");
            UnityEngine.UI.Button settingsButton = MenuButton("SettingsButton", column, "CÀI ĐẶT");
            UnityEngine.UI.Button quitButton = MenuButton("QuitButton", column, "THOÁT");
            // Six buttons: shorter than the usual menu button to stay on a wide screen.
            foreach (var element in column.GetComponentsInChildren<UnityEngine.UI.LayoutElement>())
            {
                element.preferredHeight = 52f;
                element.minHeight = 52f;
            }
            AddSound(continueButton, UiCue.SelectLevel);
            AddSound(newCampaignButton, UiCue.Click);
            AddSound(collectionButton, UiCue.Click);
            AddSound(tutorialButton, UiCue.Click);
            AddSound(settingsButton, UiCue.Click);
            AddSound(quitButton, UiCue.Click);

            Color quiet = TextLight;
            quiet.a = 0.7f;
            // Hangs under the last button, outside the layout, so it moves with the column (Tiếp tục hides without
            // a save) instead of sitting at the screen edge where the column could cover it.
            TMP_Text progress = NewText("ProgressLabel", column, "CHƯA CÓ CHIẾN DỊCH NÀO ĐƯỢC LƯU", bodyFont, 20f, quiet);
            progress.characterSpacing = 6f;
            progress.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
            Place(progress.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(4f, -14f), new Vector2(900f, 28f));

            TMP_Text version = NewText("VersionLabel", main, "v" + PlayerSettings.bundleVersion, bodyFont, 18f, quiet);
            version.alignment = TextAlignmentOptions.MidlineRight;
            Place(version.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 56f), new Vector2(300f, 28f));

            // ----- settings screen -----
            RectTransform settings = Child("Settings", root);
            Stretch(settings);
            var settingsGroup = settings.gameObject.AddComponent<CanvasGroup>();

            RectTransform panel = Child("Panel", settings);
            Place(panel, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(150f, -20f), new Vector2(660f, 440f));
            Color panelFill = Panel;
            panelFill.a = 0.96f;
            NewImage(panel, frameFill, panelFill, true).raycastTarget = true;
            RectTransform panelLine = Child("Outline", panel);
            Stretch(panelLine);
            NewImage(panelLine, frameLine, Amber, true);

            var topLeft = new Vector2(0f, 1f);
            TMP_Text header = NewText("Header", panel, "CÀI ĐẶT", titleFont, 60f, Amber);
            Place(header.rectTransform, topLeft, topLeft, new Vector2(44f, -34f), new Vector2(500f, 70f));

            TMP_Text volumeLabel = NewText("VolumeLabel", panel, "ÂM LƯỢNG", labelFont, 26f, TextLight);
            volumeLabel.characterSpacing = 4f;
            Place(volumeLabel.rectTransform, topLeft, topLeft, new Vector2(44f, -140f), new Vector2(220f, 40f));
            UnityEngine.UI.Slider slider = NewSlider("VolumeSlider", panel);
            Place((RectTransform)slider.transform, topLeft, topLeft, new Vector2(270f, -142f), new Vector2(270f, 36f));
            TMP_Text volumeValue = NewText("VolumeValue", panel, "80%", labelFont, 26f, Amber);
            volumeValue.alignment = TextAlignmentOptions.MidlineRight;
            Place(volumeValue.rectTransform, topLeft, topLeft, new Vector2(540f, -140f), new Vector2(76f, 40f));

            TMP_Text fullscreenLabel = NewText("FullscreenLabel", panel, "TOÀN MÀN HÌNH", labelFont, 26f, TextLight);
            fullscreenLabel.characterSpacing = 4f;
            Place(fullscreenLabel.rectTransform, topLeft, topLeft, new Vector2(44f, -214f), new Vector2(220f, 40f));
            UnityEngine.UI.Toggle toggle = NewToggle("FullscreenToggle", panel);
            Place((RectTransform)toggle.transform, topLeft, topLeft, new Vector2(270f, -214f), new Vector2(40f, 40f));

            UnityEngine.UI.Button backButton = MenuButton("BackButton", panel, "QUAY LẠI");
            Object.DestroyImmediate(backButton.GetComponent<UnityEngine.UI.LayoutElement>());
            Place((RectTransform)backButton.transform, Vector2.zero, Vector2.zero, new Vector2(44f, 40f), new Vector2(260f, 64f));
            AddSound(backButton, UiCue.Click);

            // ----- campaign map screen (GDD 5.4, UI-02; art bible: Dawnhold at night, blueprint, pins, desk lamp) -----
            MapEntry[] maps = Maps();
            RectTransform campaign = Child("CampaignMap", root);
            Stretch(campaign);
            var campaignGroup = campaign.gameObject.AddComponent<CanvasGroup>();
            BuildCampaignBoard(campaign);

            TMP_Text campaignHeader = NewText("Header", campaign, "BẢN ĐỒ CHIẾN DỊCH", titleFont, 64f, Amber);
            Place(campaignHeader.rectTransform, topLeft, topLeft, new Vector2(150f, -60f), new Vector2(1000f, 80f));
            campaignHeader.characterSpacing = 2f;
            TMP_Text campaignSub = NewText("Subtitle", campaign, "Hành trình của đoàn viễn chinh từ Dawnhold tới Đài thiên văn.", bodyFont, 28f, taglineColor);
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
            so.FindProperty("volumeSlider").objectReferenceValue = slider;
            so.FindProperty("volumeValueLabel").objectReferenceValue = volumeValue;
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
        internal static void BuildCampaignBoard(RectTransform campaign)
        {
            RectTransform board = Child("Board", campaign);
            Stretch(board);
            NewImage(board, null, Night, false).raycastTarget = true;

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

            Color scrim = Panel;
            scrim.a = 0.88f;
            RectTransform left = Child("ScrimLeft", backdrop);
            left.anchorMin = Vector2.zero;
            left.anchorMax = new Vector2(0.62f, 1f);
            left.offsetMin = Vector2.zero;
            left.offsetMax = Vector2.zero;
            NewImage(left, gradientH, scrim, false);

            scrim.a = 0.75f;
            RectTransform bottom = Child("ScrimBottom", backdrop);
            bottom.anchorMin = Vector2.zero;
            bottom.anchorMax = new Vector2(1f, 0.26f);
            bottom.offsetMin = Vector2.zero;
            bottom.offsetMax = Vector2.zero;
            NewImage(bottom, gradientV, scrim, false);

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
