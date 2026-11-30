using System.IO;
using System.Linq;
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
            BuildCanvas();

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

        private static void BuildCanvas()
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
            TMP_Text tagline = NewText("Tagline", main, "Hằng tinh đã phản bội. Bóng tối là tuyến phòng thủ cuối cùng.", bodyFont, 30f, taglineColor);
            Place(tagline.rectTransform, titleAnchor, new Vector2(0f, 0.5f), new Vector2(154f, -86f), new Vector2(1200f, 44f));

            RectTransform column = Child("Buttons", main);
            Place(column, titleAnchor, new Vector2(0f, 1f), new Vector2(150f, -156f), new Vector2(440f, 322f));
            var layout = column.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.spacing = 14f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            UnityEngine.UI.Button continueButton = MenuButton("ContinueButton", column, "TIẾP TỤC");
            UnityEngine.UI.Button newCampaignButton = MenuButton("NewCampaignButton", column, "CHIẾN DỊCH MỚI");
            UnityEngine.UI.Button settingsButton = MenuButton("SettingsButton", column, "CÀI ĐẶT");
            UnityEngine.UI.Button quitButton = MenuButton("QuitButton", column, "THOÁT");

            Color quiet = TextLight;
            quiet.a = 0.7f;
            TMP_Text progress = NewText("ProgressLabel", main, "CHƯA CÓ CHIẾN DỊCH NÀO ĐƯỢC LƯU", bodyFont, 20f, quiet);
            progress.characterSpacing = 6f;
            Place(progress.rectTransform, Vector2.zero, Vector2.zero, new Vector2(154f, 56f), new Vector2(900f, 28f));

            TMP_Text version = NewText("VersionLabel", main, "v0.1", bodyFont, 18f, quiet);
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
            so.FindProperty("settingsButton").objectReferenceValue = settingsButton;
            so.FindProperty("quitButton").objectReferenceValue = quitButton;
            so.FindProperty("progressLabel").objectReferenceValue = progress;
            so.FindProperty("versionLabel").objectReferenceValue = version;
            so.FindProperty("settingsGroup").objectReferenceValue = settingsGroup;
            so.FindProperty("volumeSlider").objectReferenceValue = slider;
            so.FindProperty("volumeValueLabel").objectReferenceValue = volumeValue;
            so.FindProperty("fullscreenToggle").objectReferenceValue = toggle;
            so.FindProperty("backButton").objectReferenceValue = backButton;
            so.FindProperty("fade").objectReferenceValue = fadeGroup;
            so.ApplyModifiedPropertiesWithoutUndo();

            settings.gameObject.SetActive(false);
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
