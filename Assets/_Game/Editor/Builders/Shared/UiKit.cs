using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GuardianOfDawn.Audio;
using GuardianOfDawn.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TextCore.LowLevel;

namespace GuardianOfDawn.Editor
{
    // Shared pieces for the scene builders: the UI palette, fonts and generated sprites,
    // widget and layout helpers, serialized-field helpers and scene list helpers.
    internal static class UiKit
    {
        internal const string SpriteFolder = "Assets/_Game/UI/Sprites";
        internal const string FontFolder = "Assets/_Game/UI/Fonts";
        internal const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        // Palette of the start screen proposal (ui-v2): night, wax amber, ink.
        internal static readonly Color Night = new Color32(0x07, 0x07, 0x0d, 0xff);
        internal static readonly Color Panel = new Color32(0x0b, 0x0a, 0x12, 0xff);
        internal static readonly Color Amber = new Color32(0xf2, 0xa3, 0x3a, 0xff);
        internal static readonly Color Steel = new Color32(0x55, 0x52, 0x4f, 0xff);
        internal static readonly Color TextLight = new Color32(0xe9, 0xe4, 0xda, 0xff);
        internal static readonly Color Danger = new Color32(0xff, 0x4a, 0x2e, 0xff);

        internal static Sprite frameFill;
        internal static Sprite frameLine;
        internal static Sprite gradientH;
        internal static Sprite gradientV;
        internal static Sprite disc;
        internal static Sprite ring;
        internal static Sprite pointer;
        internal static TMP_FontAsset titleFont;
        internal static TMP_FontAsset bodyFont;
        internal static TMP_FontAsset labelFont;

        // TextMesh Pro needs its essential resources before the first text. Importing them recompiles,
        // so the builder stops and asks to be run again.
        internal static bool EnsureTextMeshPro(string builder)
        {
            if (File.Exists(TmpSettingsPath)) return true;
            TMP_PackageResourceImporter.ImportResources(true, false, false);
            Debug.LogWarning(builder + ": imported TMP Essential Resources. Run the menu item again.");
            return false;
        }

        // Makes the UI sprites and font assets (only the missing ones) and loads them into the fields above.
        // Call again after opening a new scene: that unloads assets nothing refers to yet.
        internal static void PrepareUi()
        {
            EnsureFolder(SpriteFolder);
            EnsureFolder(FontFolder);
            CreateSprites();
            CreateFonts();
        }

        // True when a scene other than the one about to be rebuilt has unsaved changes.
        internal static bool OtherSceneIsDirty(string scenePath)
        {
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var open = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (open.isDirty && open.path != scenePath) return true;
            }
            return false;
        }

        // Adds the scene to the build list. "first" puts it at the top, which is the scene the game starts in.
        internal static void AddSceneToBuild(string path, bool first)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            int existing = scenes.FindIndex(s => s.path == path);
            if (existing >= 0 && !(first && existing > 0)) return;
            if (existing >= 0) scenes.RemoveAt(existing);
            var entry = new EditorBuildSettingsScene(path, true);
            if (first) scenes.Insert(0, entry);
            else scenes.Add(entry);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // Saves a freshly built scene and reopens it: the first layout pass after saving marks a new scene
        // dirty, and reopening leaves it clean.
        internal static void SaveAndReopen(UnityEngine.SceneManagement.Scene scene, string path)
        {
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            EditorSceneManager.SaveScene(scene, path);
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(path);
        }

        internal static UnityEngine.UI.Button MenuButton(string name, Transform parent, string label)
        {
            RectTransform rt = Child(name, parent);
            var element = rt.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            element.preferredHeight = 70f;
            element.minHeight = 70f;

            Color fillColor = Panel;
            fillColor.a = 0.9f;
            UnityEngine.UI.Image fill = NewImage(rt, frameFill, fillColor, true);
            fill.raycastTarget = true;

            RectTransform line = Child("Outline", rt);
            Stretch(line);
            NewImage(line, frameLine, Amber, true);

            TMP_Text text = NewText("Label", rt, label, labelFont, 30f, TextLight);
            text.characterSpacing = 6f;
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(30f, 0f);
            text.rectTransform.offsetMax = new Vector2(-20f, 0f);

            var button = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.transition = UnityEngine.UI.Selectable.Transition.None;
            button.targetGraphic = fill;

            var style = rt.gameObject.AddComponent<MenuButtonStyle>();
            var so = new SerializedObject(style);
            so.FindProperty("fill").objectReferenceValue = fill;
            so.FindProperty("label").objectReferenceValue = text;
            so.FindProperty("fillNormal").colorValue = fillColor;
            so.FindProperty("fillHover").colorValue = Amber;
            so.FindProperty("labelNormal").colorValue = TextLight;
            so.FindProperty("labelHover").colorValue = Panel;
            so.ApplyModifiedPropertiesWithoutUndo();
            return button;
        }

        internal static UnityEngine.UI.Slider NewSlider(string name, Transform parent)
        {
            RectTransform rt = Child(name, parent);

            RectTransform track = Child("Background", rt);
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.sizeDelta = new Vector2(0f, 8f);
            NewImage(track, null, Steel, false);

            RectTransform fillArea = Child("Fill Area", rt);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.offsetMin = new Vector2(0f, -4f);
            fillArea.offsetMax = new Vector2(-10f, 4f);
            RectTransform fill = Child("Fill", fillArea);
            fill.sizeDelta = new Vector2(10f, 0f);
            NewImage(fill, null, Amber, false);

            RectTransform handleArea = Child("Handle Slide Area", rt);
            Stretch(handleArea);
            handleArea.offsetMin = new Vector2(10f, 0f);
            handleArea.offsetMax = new Vector2(-10f, 0f);
            RectTransform handle = Child("Handle", handleArea);
            handle.sizeDelta = new Vector2(20f, 0f);
            UnityEngine.UI.Image handleImage = NewImage(handle, null, TextLight, false);
            handleImage.raycastTarget = true;

            var slider = rt.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.8f;
            return slider;
        }

        // The four volume rows (GDD 10.4) from top down: label, slider, percentage. x and y are from the
        // parent's top left; width is the whole row's.
        internal static void VolumeRows(Transform parent, float x, float y, float width, float step, float fontSize)
        {
            var topLeft = new Vector2(0f, 1f);
            float label = width * 0.38f, value = 76f;
            foreach ((AudioKind kind, string text) in new[]
            {
                (AudioKind.Master, "ÂM LƯỢNG"), (AudioKind.Music, "NHẠC"), (AudioKind.Effects, "HIỆU ỨNG"), (AudioKind.Interface, "GIAO DIỆN"),
            })
            {
                TMP_Text name = NewText(kind + "VolumeLabel", parent, text, labelFont, fontSize, TextLight);
                name.characterSpacing = 4f;
                Place(name.rectTransform, topLeft, topLeft, new Vector2(x, y), new Vector2(label, 40f));
                UnityEngine.UI.Slider slider = NewSlider(kind + "VolumeSlider", parent);
                Place((RectTransform)slider.transform, topLeft, topLeft, new Vector2(x + label, y - 2f), new Vector2(width - label - value, 36f));
                TMP_Text percent = NewText(kind + "VolumeValue", parent, "80%", labelFont, fontSize, Amber);
                percent.alignment = TextAlignmentOptions.MidlineRight;
                Place(percent.rectTransform, topLeft, topLeft, new Vector2(x + width - value, y), new Vector2(value, 40f));

                var so = new SerializedObject(slider.gameObject.AddComponent<VolumeSlider>());
                so.FindProperty("kind").enumValueIndex = (int)kind;
                so.FindProperty("valueLabel").objectReferenceValue = percent;
                so.ApplyModifiedPropertiesWithoutUndo();
                y -= step;
            }
        }

        internal static UnityEngine.UI.Toggle NewToggle(string name, Transform parent)
        {
            RectTransform rt = Child(name, parent);
            UnityEngine.UI.Image box = NewImage(rt, frameFill, new Color32(0x0f, 0x0c, 0x18, 0xff), true);
            box.raycastTarget = true;

            RectTransform line = Child("Outline", rt);
            Stretch(line);
            NewImage(line, frameLine, Amber, true);

            RectTransform check = Child("Checkmark", rt);
            Stretch(check);
            check.offsetMin = new Vector2(10f, 10f);
            check.offsetMax = new Vector2(-10f, -10f);
            UnityEngine.UI.Image checkImage = NewImage(check, null, Amber, false);

            var toggle = rt.gameObject.AddComponent<UnityEngine.UI.Toggle>();
            toggle.targetGraphic = box;
            toggle.graphic = checkImage;
            toggle.isOn = true;
            return toggle;
        }

        internal static RectTransform Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        internal static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        internal static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        internal static UnityEngine.UI.Image NewImage(RectTransform rt, Sprite sprite, Color color, bool sliced)
        {
            var image = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }

        internal static TMP_Text NewText(string name, Transform parent, string content, TMP_FontAsset font, float size, Color color)
        {
            RectTransform rt = Child(name, parent);
            var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        internal static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        internal static void CreateFonts()
        {
            titleFont = FontAsset("BigShouldersStencilDisplay-ExtraBold");
            labelFont = FontAsset("BarlowCondensed-SemiBold");
            bodyFont = FontAsset("BarlowCondensed-Medium");
        }

        internal static TMP_FontAsset FontAsset(string fontName)
        {
            string assetPath = FontFolder + "/" + fontName + " SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null)
            {
                return existing;
            }

            var font = AssetDatabase.LoadAssetAtPath<Font>(FontFolder + "/" + fontName + ".ttf");
            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048);
            AssetDatabase.CreateAsset(asset, assetPath);
            asset.material.name = fontName + " Material";
            asset.atlasTexture.name = fontName + " Atlas";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        internal static void CreateSprites()
        {
            frameFill = NewSprite("ui_frame_fill", 64, 64, 22, (x, y) => InsideFrame(x, y, 64f, 12f, 0f) ? 1f : 0f);
            frameLine = NewSprite("ui_frame_line", 64, 64, 22, (x, y) => InsideFrame(x, y, 64f, 12f, 0f) && !InsideFrame(x, y, 64f, 12f, 2f) ? 1f : 0f);
            gradientH = NewSprite("ui_gradient_h", 256, 4, 0, (x, y) => Mathf.SmoothStep(1f, 0f, x / 256f));
            gradientV = NewSprite("ui_gradient_v", 4, 256, 0, (x, y) => Mathf.SmoothStep(1f, 0f, y / 256f));
            // Round badge parts: a filled disc, a ring for its rim, and a pointer triangle aimed at +x.
            disc = NewSprite("ui_disc", 128, 128, 0, (x, y) => Vector2.Distance(new Vector2(x, y), new Vector2(64f, 64f)) <= 60f ? 1f : 0f);
            ring = NewSprite("ui_ring", 128, 128, 0, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(64f, 64f));
                return d <= 62f && d >= 52f ? 1f : 0f;
            });
            pointer = NewSprite("ui_pointer", 64, 64, 0, (x, y) => x >= 12f && x <= 56f && Mathf.Abs(y - 32f) <= (56f - x) * 0.6f ? 1f : 0f);
        }

        // A square with all four corners cut at 45 degrees, shrunk inwards by inset pixels.
        internal static bool InsideFrame(float x, float y, float size, float cut, float inset)
        {
            float fromLeft = x;
            float fromRight = size - x;
            float fromBottom = y;
            float fromTop = size - y;
            if (Mathf.Min(Mathf.Min(fromLeft, fromRight), Mathf.Min(fromBottom, fromTop)) < inset)
            {
                return false;
            }
            float diagonal = cut + inset * 1.41421356f;
            return fromLeft + fromBottom >= diagonal && fromRight + fromBottom >= diagonal
                && fromLeft + fromTop >= diagonal && fromRight + fromTop >= diagonal;
        }

        // White sprite whose alpha comes from the function, sampled 4x4 per pixel for smooth edges.
        internal static Sprite NewSprite(string name, int width, int height, int border, System.Func<float, float, float> alpha)
        {
            string path = SpriteFolder + "/" + name + ".png";
            if (!File.Exists(path))
            {
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                for (int py = 0; py < height; py++)
                {
                    for (int px = 0; px < width; px++)
                    {
                        float sum = 0f;
                        for (int sy = 0; sy < 4; sy++)
                        {
                            for (int sx = 0; sx < 4; sx++)
                            {
                                sum += alpha(px + (sx + 0.5f) / 4f, py + (sy + 0.5f) / 4f);
                            }
                        }
                        texture.SetPixel(px, py, new Color(1f, 1f, 1f, sum / 16f));
                    }
                }
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path);

                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = new Vector4(border, border, border, border);
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        internal static void BuildEventSystem()
        {
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        internal static void Set(Object target, System.Action<SerializedObject> write)
        {
            var so = new SerializedObject(target);
            write(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetArray<T>(SerializedProperty array, T[] values) where T : Object
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        // Every [x, y] pair in a piece of JSON, in order.
        internal static List<Vector2> Pairs(string json)
        {
            var pairs = new List<Vector2>();
            foreach (Match match in Regex.Matches(json, @"\[\s*(-?[\d.]+)\s*,\s*(-?[\d.]+)\s*\]"))
            {
                pairs.Add(new Vector2(
                    float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                    float.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)));
            }
            return pairs;
        }

        // A white 1 x 1 unit sprite for bars and tints.
        internal static Sprite UnitSquare()
        {
            string path = SpriteFolder + "/ui_white.png";
            if (!File.Exists(path))
            {
                var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                texture.SetPixels(Enumerable.Repeat(Color.white, 16).ToArray());
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path);

                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 4f;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        internal static SpriteRenderer Quad(string name, Transform parent, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = UnitSquare();
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        internal static SpriteRenderer Outline(string name, Transform parent, Vector2 size, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = frameLine;
            renderer.drawMode = SpriteDrawMode.Sliced;
            // The frame sprite is drawn for UI at 100 pixels per unit; scale it down so its line stays thin on the map.
            go.transform.localScale = new Vector3(0.5f, 0.5f, 1f);
            renderer.size = size * 2f;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }
    }
}
